// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

#nullable disable

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Newtonsoft.Json.Linq;
using osu.Framework.Bindables;
using osu.Framework.Development;
using osu.Framework.Extensions;
using osu.Framework.Extensions.ExceptionExtensions;
using osu.Framework.Extensions.ObjectExtensions;
using osu.Framework.Graphics.Containers;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Game.Configuration;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Online.Chat;
using osu.Game.Online.Notifications.WebSocket;
using osu.Game.Online.Server;
using osu.Game.Rulesets;
using osu.Game.Overlays.Notifications;

namespace osu.Game.Online.API
{
    public partial class APIAccess : CompositeComponent, IAPIProvider
    {
        private readonly OsuGameBase game;
        private readonly OsuConfigManager config;

        private readonly string versionHash;

        private OAuth authentication;

        private readonly Queue<APIRequest> queue = new Queue<APIRequest>();

        private readonly bool disableNetwork;

        private readonly IServerAccountStore accountStore;

        private readonly RulesetHashCache rulesetHashCache;

        /// <summary>
        /// Holds configuration for online endpoints. This is a bindable so that online clients
        /// (spectator, multiplayer, metadata) can react to server switches at runtime.
        /// </summary>
        public IBindable<EndpointConfiguration> Endpoints => endpoints;

        private readonly Bindable<EndpointConfiguration> endpoints;

        private IServer activeServer;

        private ServerConfiguration activeServerConfiguration = new ServerConfiguration();

        /// <summary>
        /// The server-side user ID of the last successful login, used when persisting accounts.
        /// </summary>
        private long storedUserId;

        /// <summary>
        /// The API response version.
        /// See: https://osu.ppy.sh/docs/index.html#api-versions
        /// </summary>
        public int APIVersion { get; }

        public Exception LastLoginError { get; private set; }

        public string ProvidedUsername { get; private set; }

        public string ScoreProcessingNoticeUrl { get; private set; } = string.Empty;

        public SessionVerificationMethod? SessionVerificationMethod { get; private set; }

        public string SecondFactorCode { get; private set; }

        private string password;

        public IBindable<APIUser> LocalUser => localUserState.User;

        public ILocalUserState LocalUserState => localUserState;
        private readonly LocalUserState localUserState;

        public INotificationsClient NotificationsClient { get; }

        public Language Language => game.CurrentLanguage.Value;

        protected bool HasLogin => authentication.Token.Value != null || (!string.IsNullOrEmpty(ProvidedUsername) && !string.IsNullOrEmpty(password));

        /// <summary>
        /// Whether the active server requires Integrity Mode but this session was started without it.
        /// This should be prevented at startup; the check is a defensive fallback.
        /// </summary>
        private bool integrityModeMismatch => activeServer.Capabilities.RequiresIntegrityMode && !game.IntegrityModeActive;

        private readonly CancellationTokenSource cancellationToken = new CancellationTokenSource();
        private readonly Logger log;

        [CanBeNull]
        public Action<Notification> PostNotification { get; set; }

        public APIAccess(OsuGameBase game, OsuConfigManager config, IServerManager serverManager, string versionHash, bool disableNetwork = false, IServerAccountStore accountStore = null,
                         RulesetHashCache rulesetHashCache = null)
        {
            this.game = game;
            this.config = config;
            this.versionHash = versionHash;
            this.disableNetwork = disableNetwork;
            this.accountStore = accountStore;
            this.rulesetHashCache = rulesetHashCache;

            APIVersion = game.AssemblyVersion.Major * 10000 + game.AssemblyVersion.Minor;

            activeServer = serverManager.ActiveServer.Value;
            activeServerConfiguration = new ServerConfiguration(activeServer.Endpoints);
            endpoints = new Bindable<EndpointConfiguration>(activeServerConfiguration);

            serverManager.ActiveServerChanged += onActiveServerChanged;

            NotificationsClient = setUpNotificationsClient();

            authentication = new OAuth(endpoints.Value.APIClientID, endpoints.Value.APIClientSecret, endpoints.Value.APIUrl);

            log = Logger.GetLogger(LoggingTarget.Network);
            log.Add($@"API endpoint root: {endpoints.Value.APIUrl}");
            log.Add($@"API request version: {APIVersion}");
            log.Add($@"Active server: {activeServer.Name} ({activeServer.Id})");

            // Legacy credentials are read first so that they can be migrated into the per-server store.
            // They are only relevant to Bancho; other servers must never reuse Bancho's token.
            if (activeServer.Id == "bancho")
            {
                ProvidedUsername = config.Get<string>(OsuSetting.Username);
                authentication.TokenString = config.Get<string>(OsuSetting.Token);
            }

            loadAccount(activeServer.Id, allowLegacyMigration: true);
            authentication.Token.ValueChanged += onTokenChanged;

            AddInternal(localUserState = new LocalUserState(this, config));

            if (!disableNetwork && HasLogin)
            {
                // Early call to ensure the local user / "logged in" state is correct immediately.
                localUserState.SetPlaceholderLocalUser(ProvidedUsername);

                // This is required so that Queue() requests during startup sequence don't fail due to "not logged in".
                state.Value = APIState.Connecting;
            }

            var thread = new Thread(run)
            {
                Name = "APIAccess",
                IsBackground = true
            };

            state.BindValueChanged(val =>
            {
                // assume that any change from a failing state means that the previously set outage message is no longer valid.
                if (val.NewValue != APIState.Failing)
                    userFacingOutageMessage.Value = null;
            });

            if (!disableNetwork)
                thread.Start();
        }

        /// <summary>
        /// Legacy constructor used when the server subsystem is not wired (e.g. tests, tournament client).
        /// The endpoints are static and cannot be switched at runtime.
        /// </summary>
        public APIAccess(OsuGameBase game, OsuConfigManager config, EndpointConfiguration endpoints, string versionHash, bool disableNetwork = false, IServerAccountStore accountStore = null,
                         RulesetHashCache rulesetHashCache = null)
            : this(game, config, new StaticServerManager(endpoints), versionHash, disableNetwork, accountStore, rulesetHashCache)
        {
        }

        /// <summary>
        /// Called when the user switches the active server at runtime.
        /// Disconnects from the old server and reconnects to the new one.
        /// </summary>
        /// <remarks>
        /// Switching between servers with different auth requirements still requires a restart,
        /// because the proprietary auth isolation cannot be unloaded once installed. Servers
        /// which require Integrity Mode must also be selected at startup, so they are never
        /// accepted as a live switch.
        /// </remarks>
        private void onActiveServerChanged(IServer server)
        {
            if (server.Capabilities.RequiresIntegrityMode)
            {
                log.Add($@"Refusing to switch to server {server.Name} ({server.Id}) at runtime because it requires Integrity Mode.", LogLevel.Important);
                return;
            }

            activeServer = server;
            activeServerConfiguration = new ServerConfiguration(server.Endpoints);
            endpoints.Value = activeServerConfiguration;

            // Update the OAuth provider to use the new server's credentials.
            var oldAuth = authentication;
            oldAuth.Token.ValueChanged -= onTokenChanged;

            authentication = new OAuth(activeServerConfiguration.APIClientID, activeServerConfiguration.APIClientSecret, activeServerConfiguration.APIUrl);

            ProvidedUsername = string.Empty;
            password = null;
            storedUserId = 0;

            loadAccount(server.Id, allowLegacyMigration: false);
            authentication.Token.ValueChanged += onTokenChanged;

            log.Add($@"Active server switched to {server.Name} ({server.Id})");
            log.Add($@"API endpoint root: {activeServerConfiguration.APIUrl}");

            // Flush the request queue and force a reconnection.
            flushQueue();
            localUserState.ClearLocalUser();
            state.Value = APIState.Offline;
        }

        /// <summary>
        /// Loads the stored account for a server, migrating legacy credentials when applicable.
        /// </summary>
        private void loadAccount(string serverId, bool allowLegacyMigration)
        {
            if (accountStore == null)
                return;

            ServerAccount account = accountStore.Get(serverId);

            if (account == null && allowLegacyMigration && serverId == "bancho")
            {
                string legacyToken = authentication.TokenString ?? string.Empty;

                if (!string.IsNullOrEmpty(ProvidedUsername) || !string.IsNullOrEmpty(legacyToken))
                {
                    account = new ServerAccount
                    {
                        ServerId = serverId,
                        Username = ProvidedUsername,
                        Token = legacyToken,
                    };

                    accountStore.Save(account);
                    log.Add(@"Migrated legacy Bancho credentials into the per-server account store.");
                }
            }

            if (account == null)
                return;

            ProvidedUsername = account.Username;
            storedUserId = account.UserId;

            if (config.Get<bool>(OsuSetting.SavePassword))
            {
                authentication.TokenString = account.Token;
                password = account.Password;
            }
        }

        /// <summary>
        /// Persists the currently entered username/password for the active server.
        /// </summary>
        private void persistLogin()
        {
            if (accountStore == null || activeServer == null)
                return;

            bool savePassword = config.Get<bool>(OsuSetting.SavePassword);

            ServerAccount account = accountStore.Get(activeServer.Id) ?? new ServerAccount { ServerId = activeServer.Id };
            account.Username = ProvidedUsername;
            account.Token = string.Empty;
            account.Password = savePassword ? password ?? string.Empty : string.Empty;
            account.UserId = storedUserId;
            accountStore.Save(account);

            if (activeServer.Id == "bancho")
                config.SetValue(OsuSetting.Username, config.Get<bool>(OsuSetting.SaveUsername) ? ProvidedUsername : string.Empty);
        }

        /// <summary>
        /// Persists the token for the active server, preserving the stored password.
        /// </summary>
        private void persistToken(string token)
        {
            if (accountStore == null || activeServer == null)
                return;

            ServerAccount existing = accountStore.Get(activeServer.Id);

            if (existing == null && string.IsNullOrEmpty(token) && string.IsNullOrEmpty(ProvidedUsername))
                return;

            ServerAccount account = existing ?? new ServerAccount { ServerId = activeServer.Id };

            bool savePassword = config.Get<bool>(OsuSetting.SavePassword);
            account.Username = ProvidedUsername;
            account.UserId = storedUserId;
            account.Token = token;
            account.Password = savePassword ? password ?? existing?.Password ?? string.Empty : string.Empty;

            accountStore.Save(account);
        }

        /// <summary>
        /// Persists the server-side user ID after a successful login.
        /// </summary>
        private void persistUser(long userId)
        {
            storedUserId = userId;

            if (accountStore == null || activeServer == null)
                return;

            ServerAccount account = accountStore.Get(activeServer.Id);

            if (account == null)
                return;

            account.UserId = userId;
            accountStore.Save(account);
        }

        private WebSocketNotificationsClientConnector setUpNotificationsClient()
        {
            var connector = new WebSocketNotificationsClientConnector(this);

            connector.MessageReceived += msg =>
            {
                switch (msg.Event)
                {
                    case @"verified":
                        if (state.Value == APIState.RequiresSecondFactorAuth)
                            state.Value = APIState.Online;
                        break;

                    case @"logout":
                        if (state.Value == APIState.Online)
                            Logout();

                        break;
                }
            };

            return connector;
        }

        private void onTokenChanged(ValueChangedEvent<OAuthToken> e)
        {
            bool savePassword = config.Get<bool>(OsuSetting.SavePassword);
            string token = savePassword ? authentication.TokenString : string.Empty;

            // Keep the upstream config in sync for Bancho so existing code paths and settings
            // continue to behave as before. Other servers use the account store exclusively.
            if (activeServer == null || activeServer.Id == "bancho")
                config.SetValue(OsuSetting.Token, token);

            persistToken(token);
        }

        void IAPIProvider.Schedule(Action action) => base.Schedule(action);

        public string AccessToken => disableNetwork ? null : authentication.RequestAccessToken();

        public Guid SessionIdentifier { get; } = Guid.NewGuid();

        /// <summary>
        /// Number of consecutive requests which failed due to network issues.
        /// </summary>
        private int failureCount;

        private readonly Stopwatch livenessStopwatch = new Stopwatch();

        /// <summary>
        /// The main API thread loop, which will continue to run until the game is shut down.
        /// </summary>
        private void run()
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                if (state.Value == APIState.Failing)
                {
                    log.Add($@"{nameof(APIAccess)} is in a failing state, waiting a bit before we try again...");
                    Thread.Sleep(5000);

                    // if the liveness probe actively returns a failure state, there's no need to be retrying anything
                    if (!probeLiveness(out _))
                        continue;

                    // In any other circumstance, let's attempt the full reconnection flow.
                }

                // Ensure that we have valid credentials.
                // If not, setting the offline state will allow the game to prompt the user to provide new credentials.
                if (!HasLogin)
                {
                    state.Value = APIState.Offline;
                    Thread.Sleep(50);
                    continue;
                }

                Debug.Assert(HasLogin);

                // Ensure that we are in an online state. If not, attempt to connect.
                if (state.Value != APIState.Online)
                {
                    attemptConnect();

                    if (state.Value != APIState.Online)
                    {
                        Thread.Sleep(50);
                        continue;
                    }
                }

                // hard bail if we can't get a valid access token.
                if (authentication.RequestAccessToken() == null)
                {
                    Logout();
                    continue;
                }

                if (livenessStopwatch.Elapsed.TotalMinutes >= 1)
                {
                    bool alive = probeLiveness(out string reason);

                    if (!alive)
                    {
                        triggerOutage(reason);
                        livenessStopwatch.Stop();
                        continue;
                    }

                    livenessStopwatch.Restart();
                }

                processQueuedRequests();
                Thread.Sleep(50);
            }
        }

        /// <summary>
        /// Query the liveness probe to check whether to transition to / remain in <see cref="APIState.Failing"/> state.
        /// </summary>
        /// <returns>
        /// <see langword="true"/> if the liveness probe is disabled, returns that online functions are available, returns an unknown response, or cannot be reached.
        /// <see langword="false"/> if the liveness probe explicitly returns that online functions are not available. A user-facing message may be returned via <paramref name="reason"/>.
        /// </returns>
        private bool probeLiveness([CanBeNull] out string reason)
        {
            if (Endpoints.Value.LivenessProbeUrl == null)
            {
                reason = null;
                return true;
            }

            var req = new OsuJsonWebRequest<LivenessProbeResponse>(Endpoints.Value.LivenessProbeUrl);

            try
            {
                req.Perform();
            }
            catch (Exception ex)
            {
                Logger.Log($"Liveness probe failed: {ex}", LoggingTarget.Network);
                reason = null;
                return true;
            }

            if (req.Aborted || req.ResponseObject == null)
            {
                reason = null;
                return true;
            }

            reason = req.ResponseObject.Reason;
            return req.ResponseObject.Status != LivenessProbeResponse.LivenessStatus.Down;
        }

        private void triggerOutage(string reason)
        {
            state.Value = APIState.Failing;
            LocalisableString userFacingMessage = reason ?? NotificationsStrings.ServerOutageExplanation;

            userFacingOutageMessage.Value = userFacingMessage;

            Schedule(() =>
            {
                if (PostNotification != null)
                    PostNotification?.Invoke(new OutageNotification(userFacingMessage));
                else
                    log.Add(userFacingMessage.ToString(), LogLevel.Important);
            });
        }

        /// <summary>
        /// Dequeue from the queue and run each request synchronously until the queue is empty.
        /// </summary>
        private void processQueuedRequests()
        {
            while (true)
            {
                APIRequest req;

                lock (queue)
                {
                    if (queue.Count == 0) return;

                    req = queue.Dequeue();
                }

                handleRequest(req);
            }
        }

        /// <summary>
        /// From a non-connected state, perform a full connection flow, obtaining OAuth tokens and populating the local user and friends.
        /// </summary>
        /// <remarks>
        /// This method takes control of <see cref="state"/> and transitions from <see cref="APIState.Connecting"/> to either
        /// - <see cref="APIState.RequiresSecondFactorAuth"/> (pending 2fa)
        /// - <see cref="APIState.Online"/>  (successful connection)
        /// - <see cref="APIState.Failing"/> (failed connection but retrying)
        /// - <see cref="APIState.Offline"/> (failed and can't retry, clear credentials and require user interaction)
        /// </remarks>
        /// <returns>Whether the connection attempt was successful.</returns>
        private void attemptConnect()
        {
            if (LocalUser.IsDefault)
                Scheduler.Add(localUserState.SetPlaceholderLocalUser, ProvidedUsername, false);

            // save the username at this point, if the user requested for it to be.
            if (activeServer == null || activeServer.Id == "bancho")
                config.SetValue(OsuSetting.Username, config.Get<bool>(OsuSetting.SaveUsername) ? ProvidedUsername : string.Empty);

            // only check the liveness probe when actually connecting, and not when waiting for the second factor.
            // `attemptConnect()` runs on a tight 50ms loop while waiting for the second factor,
            // so probing during that time would result in a lot of traffic hitting the probe.
            if (state.Value != APIState.RequiresSecondFactorAuth && !probeLiveness(out string reason))
            {
                triggerOutage(reason);
                return;
            }

            if (!authentication.HasValidAccessToken)
            {
                state.Value = APIState.Connecting;
                LastLoginError = null;

                try
                {
                    authentication.AuthenticateWithLogin(ProvidedUsername, password);
                }
                catch (WebRequestFlushedException)
                {
                    return;
                }
                catch (Exception e)
                {
                    //todo: this fails even on network-related issues. we should probably handle those differently.
                    LastLoginError = e;
                    log.Add($@"Login failed for username {ProvidedUsername} ({LastLoginError.Message})!");

                    Logout();
                    return;
                }
            }

            switch (state.Value)
            {
                case APIState.RequiresSecondFactorAuth:
                {
                    if (string.IsNullOrEmpty(SecondFactorCode))
                        return;

                    state.Value = APIState.Connecting;
                    LastLoginError = null;

                    var verificationRequest = new VerifySessionRequest(SecondFactorCode);

                    verificationRequest.Success += () => state.Value = APIState.Online;
                    verificationRequest.Failure += ex =>
                    {
                        state.Value = APIState.RequiresSecondFactorAuth;

                        if (verificationRequest.RequiredVerificationMethod != null)
                        {
                            SessionVerificationMethod = verificationRequest.RequiredVerificationMethod;
                            LastLoginError = new APIException($"Must use {SessionVerificationMethod.GetDescription().ToLowerInvariant()} to complete verification.", ex);
                        }
                        else
                        {
                            LastLoginError = ex;
                        }

                        SecondFactorCode = null;
                    };

                    if (!handleRequest(verificationRequest))
                    {
                        state.Value = APIState.Failing;
                        return;
                    }

                    if (state.Value != APIState.Online)
                        return;

                    break;
                }

                default:
                {
                    var userReq = new GetMeRequest();

                    userReq.Failure += ex =>
                    {
                        if (ex is APIException apiException && apiException.StatusCode < HttpStatusCode.InternalServerError)
                        {
                            LastLoginError = ex;
                            log.Add($@"Login failed for username {ProvidedUsername} on user retrieval ({LastLoginError.Message})!");
                            Logout();
                        }
                        else if (ex is WebException webException && webException.Message == @"Unauthorized")
                        {
                            log.Add(@"Login no longer valid");
                            Logout();
                        }
                        else if (ex is not WebRequestFlushedException)
                        {
                            state.Value = APIState.Failing;
                        }
                    };

                    userReq.Success += me =>
                    {
                        Debug.Assert(ThreadSafety.IsUpdateThread);

                        localUserState.SetLocalUser(me);
                        ScoreProcessingNoticeUrl = me.ScoreProcessingNoticeUrl;
                        SessionVerificationMethod = me.SessionVerificationMethod;
                        persistUser(me.Id);
                        state.Value = SessionVerificationMethod == null ? APIState.Online : APIState.RequiresSecondFactorAuth;
                        livenessStopwatch.Restart();
                        failureCount = 0;
                    };

                    if (!handleRequest(userReq))
                    {
                        state.Value = APIState.Failing;
                        return;
                    }

                    break;
                }
            }

            // The Success callback event is fired on the main thread, so we should wait for that to run before proceeding.
            // Without this, we will end up circulating this Connecting loop multiple times and queueing up many web requests
            // before actually going online.
            while (State.Value == APIState.Connecting && !cancellationToken.IsCancellationRequested)
                Thread.Sleep(500);
        }

        public void Perform(APIRequest request)
        {
            if (disableNetwork)
            {
                request.AttachAPI(this);
                request.Fail(new WebException(@"Network access is disabled."));
                return;
            }

            if (integrityModeMismatch)
            {
                request.AttachAPI(this);
                request.Fail(new WebException(@"The active server requires Integrity Mode; restart the game in Integrity Mode."));
                return;
            }

            try
            {
                request.AttachAPI(this);
                request.Perform();
            }
            catch (Exception e)
            {
                // todo: fix exception handling
                request.Fail(e);
            }
        }

        public Task PerformAsync(APIRequest request)
        {
            if (disableNetwork)
            {
                Perform(request);
                return Task.CompletedTask;
            }

            return Task.Factory.StartNew(() => Perform(request), TaskCreationOptions.LongRunning);
        }

        public void Login(string username, string password)
        {
            Debug.Assert(State.Value == APIState.Offline);

            ProvidedUsername = username;
            this.password = password;

            persistLogin();
        }

        public void AuthenticateSecondFactor(string code)
        {
            Debug.Assert(State.Value == APIState.RequiresSecondFactorAuth);

            SecondFactorCode = code;
        }

        public IHubClientConnector GetHubConnector(string clientName, string endpoint) =>
            new HubClientConnector(clientName, endpoint, this, versionHash, rulesetHashCache);

        public IChatClient GetChatClient() => new WebSocketChatClient(this);

        public RegistrationRequest.RegistrationRequestErrors CreateAccount(string email, string username, string password)
        {
            Debug.Assert(State.Value == APIState.Offline);

            if (disableNetwork)
                return new RegistrationRequest.RegistrationRequestErrors { Message = @"Network access is disabled." };

            var req = new RegistrationRequest
            {
                Url = $@"{Endpoints.Value.APIUrl}/users",
                Method = HttpMethod.Post,
                Username = username,
                Email = email,
                Password = password
            };

            try
            {
                req.Perform();
            }
            catch (Exception e)
            {
                try
                {
                    return JObject.Parse(req.GetResponseString().AsNonNull()).SelectToken(@"form_error", true).AsNonNull().ToObject<RegistrationRequest.RegistrationRequestErrors>();
                }
                catch
                {
                    try
                    {
                        // attempt to parse a non-form error message
                        var response = JObject.Parse(req.GetResponseString().AsNonNull());

                        string redirect = (string)response.SelectToken(@"url", false);
                        string message = (string)response.SelectToken(@"error", false);

                        if (!string.IsNullOrEmpty(redirect) || !string.IsNullOrEmpty(message))
                        {
                            return new RegistrationRequest.RegistrationRequestErrors
                            {
                                Redirect = redirect,
                                Message = message,
                            };
                        }

                        // if we couldn't deserialize the error message let's throw the original exception outwards.
                        e.Rethrow();
                    }
                    catch
                    {
                        // if we couldn't deserialize the error message let's throw the original exception outwards.
                        e.Rethrow();
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Handle a single API request.
        /// Ensures all exceptions are caught and dealt with correctly.
        /// </summary>
        /// <param name="req">The request.</param>
        /// <returns>true if the request succeeded.</returns>
        private bool handleRequest(APIRequest req)
        {
            // Allow the active server to override / intercept the request.
            // This enables custom servers to provide their own request handling without
            // falling back to the standard HTTP pipeline.
            if (activeServer != null && activeServer.HandleRequest(req, this))
                return true;

            try
            {
                req.AttachAPI(this);
                req.Perform();

                if (req.CompletionState != APIRequestCompletionState.Completed)
                    return false;

                // Reset failure count if this request succeeded.
                failureCount = 0;
                return true;
            }
            catch (HttpRequestException re)
            {
                log.Add($"{nameof(HttpRequestException)} while performing request {req}: {re.Message}");
                handleFailure();
                return false;
            }
            catch (SocketException se)
            {
                log.Add($"{nameof(SocketException)} while performing request {req}: {se.Message}");
                handleFailure();
                return false;
            }
            catch (WebException we)
            {
                log.Add($"{nameof(WebException)} while performing request {req}: {we.Message}");
                handleWebException(we);
                return false;
            }
            catch (WebRequestFlushedException wrf)
            {
                log.Add(wrf.Message);
                return false;
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Error occurred while handling an API request.");
                return false;
            }
        }

        private readonly Bindable<APIState> state = new Bindable<APIState>();

        /// <summary>
        /// The current connectivity state of the API.
        /// </summary>
        public IBindable<APIState> State => state;

        public IBindable<LocalisableString?> UserFacingOutageMessage => userFacingOutageMessage;

        private readonly Bindable<LocalisableString?> userFacingOutageMessage = new Bindable<LocalisableString?>(string.Empty);

        private void handleWebException(WebException we)
        {
            HttpStatusCode statusCode = (we.Response as HttpWebResponse)?.StatusCode
                                        ?? (we.Status == WebExceptionStatus.UnknownError ? HttpStatusCode.NotAcceptable : HttpStatusCode.RequestTimeout);

            // special cases for un-typed but useful message responses.
            switch (we.Message)
            {
                case "Unauthorized":
                case "Forbidden":
                    statusCode = HttpStatusCode.Unauthorized;
                    break;
            }

            switch (statusCode)
            {
                case HttpStatusCode.Unauthorized:
                    Logout();
                    break;

                case HttpStatusCode.RequestTimeout:
                    handleFailure();
                    break;
            }
        }

        private void handleFailure()
        {
            failureCount++;
            log.Add($@"API failure count is now {failureCount}");

            if (failureCount >= 3)
            {
                state.Value = APIState.Failing;
                flushQueue();
            }
        }

        public bool IsLoggedIn => State.Value > APIState.Offline;

        public void Queue(APIRequest request)
        {
            lock (queue)
            {
                request.AttachAPI(this);

                if (integrityModeMismatch)
                {
                    request.Fail(new WebException(@"The active server requires Integrity Mode; restart the game in Integrity Mode."));
                    return;
                }

                if (state.Value == APIState.Offline)
                {
                    request.Fail(new WebException(@"User not logged in"));
                    return;
                }

                queue.Enqueue(request);
            }
        }

        private void flushQueue(bool failOldRequests = true)
        {
            lock (queue)
            {
                var oldQueueRequests = queue.ToArray();

                queue.Clear();

                if (failOldRequests)
                {
                    foreach (var req in oldQueueRequests)
                        req.Fail(new WebRequestFlushedException(state.Value));
                }
            }
        }

        public void Logout()
        {
            password = null;
            SecondFactorCode = null;
            authentication.Clear();

            // Explicitly logging out (or failing to authenticate) must not leave a saved
            // password behind, otherwise the next start would silently sign back in.
            clearStoredPassword();

            localUserState.ClearLocalUser();

            state.Value = APIState.Offline;
            flushQueue();
        }

        /// <summary>
        /// Removes the stored password for the active server, keeping the username and token.
        /// </summary>
        private void clearStoredPassword()
        {
            if (accountStore == null || activeServer == null)
                return;

            ServerAccount account = accountStore.Get(activeServer.Id);

            if (account == null || string.IsNullOrEmpty(account.Password))
                return;

            account.Password = string.Empty;
            accountStore.Save(account);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            flushQueue();
            cancellationToken.Cancel();
        }

        internal class WebRequestFlushedException : Exception
        {
            public WebRequestFlushedException(APIState state)
                : base($@"Request failed from flush operation (state {state})")
            {
            }
        }
    }

    internal class GuestUser : APIUser
    {
        public GuestUser()
        {
            Username = @"Guest";
            Id = SYSTEM_USER_ID;
        }
    }

    public enum APIState
    {
        /// <summary>
        /// We cannot login (not enough credentials).
        /// </summary>
        Offline,

        /// <summary>
        /// We are having connectivity issues.
        /// </summary>
        Failing,

        /// <summary>
        /// Waiting on second factor authentication.
        /// </summary>
        RequiresSecondFactorAuth,

        /// <summary>
        /// We are in the process of (re-)connecting.
        /// </summary>
        Connecting,

        /// <summary>
        /// We are online.
        /// </summary>
        Online
    }
}
