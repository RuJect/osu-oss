# Authentication model

The client supports three authentication modes: disabled, Android-style local signing, and redirect signing using the official managed auth module.

## Trust boundaries

- **Official release files.** Redirect signing obtains the official managed auth module and its companion assemblies from the release matching the running version. Downloads use the configured HTTPS release endpoint. Files are cached per version and only become usable after a complete set for that version has been published.
- **Measurement redirect.** Before the official module is loaded, the client installs the redirect shim so the module measures the installed client assemblies. On Linux and macOS the process is restarted with the shim preloaded; on Windows the shim is loaded in-process.
- **Syscall isolation.** On Linux, the redirect signer starts a separate supervisor process and installs a seccomp user-notification filter. The supervisor allows syscalls from verified official-module mapping ranges and applies the configured network and process-creation policy. Decisions fail closed for unexpected architectures and unknown syscalls; `clone3` is rejected so libc falls back to the inspectable `clone` path. If the filter or supervisor cannot be established, redirect signing does not start unless isolation is explicitly disabled (`AUTHISOLATE=0`) or put in audit mode (`AUTHISOLATE=audit`). The supervisor does not depend on the game assemblies.
- **Plugin and script code.** Plugins and scripts execute in the client process. Plugin permissions restrict access to host-provided API surfaces; they are not a process sandbox for arbitrary C# code.

## Files and lifetime

Official auth files are stored under the client's special storage `auth-blobs` directory. A version marker records the release and each file's expected size and content hash, and is written only after all required files have been published. The cache is ready only while every file matches that manifest. Interrupted, cancelled, or invalid downloads do not produce a ready cache, and a corrupt or incomplete cache is downloaded again when requested.

Temporary archives and extraction directories are private to a single download attempt and are removed when the attempt completes, fails, or is cancelled. Concurrent download requests are serialized and publish a complete set once. A redownload marker records an explicit request to replace the cache when files are still in use.

## Logging and diagnostics

Auth logs describe lifecycle transitions, versions, and failure categories. Tokens, authorization headers, cookies, signed query parameters, and user-specific absolute paths are redacted before they reach logs or user-facing notifications. Full exception stack traces from auth operations are not written to the auth log.
