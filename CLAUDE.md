# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

`WindowsWebServiceManager` (assembly name `wwsm`) is a .NET 8 Windows-only console tool that manages web apps hosted as IIS sites/pools, self-hosted Kestrel processes, Windows services, or Docker containers — all through one CLI.

Target framework is `net8.0-windows`; `CA1416` (platform-specific API) is intentionally suppressed in `WindowsWebServiceManager.csproj` because IIS / ServiceController APIs are Windows-only.

## Commands

Build / run from the repo root:

- `dotnet build` — restores + builds. Output: `bin\Debug\net8.0-windows\wwsm.exe`.
- `dotnet run -- <verb> [args]` — runs the CLI. Example: `dotnet run -- list`, `dotnet run -- status orders-api`.
- `dotnet publish -c Release` — produces a release build.

There is **no test project** in this repo — do not invent `dotnet test` workflows.

CLI verbs (dispatched in `Cli/CommandDispatcher.cs`): `list`/`ls`, `status`, `start`, `stop`, `restart`, `clear-cache`/`clearcache`/`reset-cache`, `help`. Run `wwsm help` for the canonical usage.

## Architecture

Composition root is `ServiceCollectionExtensions.AddWebServiceManagement` (called from `Program.cs` via `Host.CreateDefaultBuilder`). Everything else is resolved through DI — when adding a new manager, strategy, or CLI command, register it there or it won't reach the dispatcher.

Two strategy-pattern families drive the design; both are wired by registering multiple implementations of the same interface and resolving by an enum key:

1. **`IWebAppManager` per `WebAppType`** (`Iis`, `Kestrel`, `WindowsService`, `Docker`). `WebAppManagerFactory` builds a `Dictionary<WebAppType, IWebAppManager>` from all DI-registered managers by their `SupportedType` property. To support a new hosting model: add an enum value to `Common/WebAppType.cs`, implement `IWebAppManager` under `Services/Managers/`, and register it in `ServiceCollectionExtensions`.
2. **`ICacheResetStrategy` per `CacheResetMethod`** (`Recycle`, `HttpEndpoint`, `PurgeFiles`). `CacheResetCoordinator` resolves them the same way and additionally asks each strategy `IsApplicable(app)` so the CLI can present only methods configured for the current app. `RecycleCacheReset.IsApplicable` always returns `true` because it falls back to `IWebAppManager.RestartAsync` — for IIS app pools it instead calls the static `IisWebAppManager.RecyclePool` for an in-process recycle that drops cache without killing requests.

Application inventory comes from `WebAppRepository`, which merges `appsettings.json` (`WebServiceManager:Applications`) with IIS auto-discovery (`IisDiscoveryService`, toggled by `WebServiceManager:IisAutoDiscovery`). The merged list is **cached for the process lifetime** after the first call; static-config descriptors win on Id collisions with discovered ones. Auto-discovered IIS apps use synthetic Ids `iis-site:<name>` / `iis-pool:<name>`.

Error handling uses a custom **Result / Result<T>** discriminated-union pattern in `Common/Result.cs` (`Success` / `Failure` records with `Match` / `Bind` / `Tap`). Managers and strategies return `Result` rather than throwing across boundaries — preserve this when adding code. The CLI layer is the one place that pattern-matches results into exit codes and Spectre output. Note the dispatcher still wraps execution in try/catch as a safety net.

Health checking: `HealthCheckService` uses `IHttpClientFactory` (named clients `health` and `cache`) with a per-options timeout (`WebServiceManager:HealthCheck:TimeoutSeconds`). Managers fold health results into the final `WebAppStatus` — a `Running` process whose `HealthUrl` returns non-2xx is reported as `Unhealthy`, not `Running`.

Kestrel process identification is by **full `MainModule.FileName` path match** (case-insensitive), not by process name, so two Kestrel apps with the same exe filename in different folders are distinguishable. This is in `KestrelProcessManager.FindProcess`.

Docker manager shells out to the `docker` CLI via `ProcessStartInfo` and parses `docker inspect -f "{{.State.Status}}"`; there is no Docker SDK dependency. The host machine must have `docker` on PATH.

## Configuration

`appsettings.json` is copied to output (`CopyToOutputDirectory=Always`) and is the runtime config source. The `WebServiceManager` section binds to `WebServiceManagerOptions` (`Common/WebServiceManagerOptions.cs`) and is validated at startup — `WebServiceManagerOptions.Validate()` throws on bad timeouts/retries. When adding new options, add validation there too.

Per-app `WebAppDescriptor` fields are type-specific (`ServiceName` for Windows services, `ContainerName` for Docker, `Process.ExecutablePath` for Kestrel, `IisSiteName`/`IisAppPoolName` for IIS) — managers explicitly check the field they need and return a `Failure` if absent rather than throwing.

## Conventions

- File-scoped `namespace` declarations throughout; nullable enabled.
- All services are registered as `Singleton` — preserve that unless there is a reason to introduce per-call state.
- Use `Spectre.Console` (`ConsoleRenderer`) for CLI output — don't write directly to `Console.Out` in CLI commands. All rendered strings go through `Markup.Escape` to avoid breaking on user-supplied names.
- Logging is via `Microsoft.Extensions.Logging` with the simple console provider; default level is `Warning` with `WindowsWebServiceManager` boosted to `Information`.
