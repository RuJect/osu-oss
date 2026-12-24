// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace osu.Game.Auth.Redirect.Provisioning
{
    internal interface IAuthProcessHandle : System.IDisposable
    {
        bool HasExited { get; }

        int ExitCode { get; }

        Task WaitForExitAsync(CancellationToken token);

        void Kill(bool entireProcessTree);
    }

    internal interface IAuthProcessRunner
    {
        IAuthProcessHandle? Start(ProcessStartInfo startInfo);
    }

    internal sealed class DefaultAuthProcessRunner : IAuthProcessRunner
    {
        public IAuthProcessHandle? Start(ProcessStartInfo startInfo)
        {
            Process? process = Process.Start(startInfo);
            return process == null ? null : new DefaultAuthProcessHandle(process);
        }

        private sealed class DefaultAuthProcessHandle : IAuthProcessHandle
        {
            private readonly Process process;

            public DefaultAuthProcessHandle(Process process)
            {
                this.process = process;
            }

            public bool HasExited => process.HasExited;

            public int ExitCode => process.ExitCode;

            public Task WaitForExitAsync(CancellationToken token) => process.WaitForExitAsync(token);

            public void Kill(bool entireProcessTree) => process.Kill(entireProcessTree);

            public void Dispose() => process.Dispose();
        }
    }
}
