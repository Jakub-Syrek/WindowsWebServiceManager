# Integrating WindowsWebServiceManager with WindowsServiceDirector

## TL;DR — czy to łatwe?

**Tak, ale wymaga 2 małych dostosowań pod konwencję Directora.** Architektura już jest zgodna (`Microsoft.NET.Sdk` + .NET 8, DI extension method, strategie, `Result` pattern). Brakuje dwóch rzeczy żeby pasować jak EDB/SolarWinds:

1. **Drugi przeciążony `AddWebServiceManagement(...)`** który nie wymaga `IConfiguration` — bo Director woła extension method bez configu i sam wstrzykuje credentials.
2. **Obiekt-fasada w stylu `IWebService`** z metodami zorientowanymi na pojedynczą operację (analogicznie do `IEdbService.SetServiceToManagedAsync`), żeby `CommandOrchestrator` mógł go wstrzyknąć i nie musiał znać CLI Spectre tego projektu.

Reszta to mechaniczne wpięcie: ProjectReference + nowe pole w `CommandArguments` + nowa klasa `WebCommand : IServiceCommand` + dwie linijki w `CommandOrchestrator`.

Szacowany czas: **30–60 min** zakładając że Director kompiluje się czysto na starcie.

---

## Wzorzec Directora — szybkie przypomnienie

Director (`C:\Users\jaqbs\source\repos\WindowsServiceDirector`) to CLI-orchestrator:

- ProjectReference do każdego managera w `WindowsServiceDirector.csproj`
- W `Program.cs` woła extension methods typu `services.AddEdbServiceManagement()` / `services.AddSolarWindsServiceManagement()` i wstrzykuje credentials z CLI
- Każdy manager udostępnia jedną cienką fasadę (`IEdbService`, `ISolarWindsService`) z metodami `SetServiceToManagedAsync(serviceId)` / `SetServiceToUnmanagedAsync(serviceId)`
- Każdy manager jest opakowany w `IServiceCommand` (np. `EdbCommand`) który tłumaczy `CommandArguments` na wywołanie fasady i zwraca `OperationResult`
- `CommandOrchestrator` warunkowo woła kolejne komendy: Windows → EDB → SolarWinds (i tu — `→ Web`)

---

## Krok po kroku

### A. W projekcie `WindowsWebServiceManager`

#### A.1. Dodać fasadę `IWebService`

**Nowy plik:** `C:\Users\jaqbs\source\repos\WindowsWebServiceManager\Services\IWebService.cs`

```csharp
namespace WindowsWebServiceManager.Services;

using System.Threading;
using System.Threading.Tasks;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

/// <summary>
/// Director-facing facade. Operates on a single web-app identifier (matches the
/// shape of <c>IEdbService</c> / <c>ISolarWindsService</c>) so the orchestrator
/// can stay manager-agnostic. The implementation routes to the per-type
/// <see cref="IWebAppManager"/> via <see cref="IWebAppManagerFactory"/>.
/// </summary>
public interface IWebService
{
    Task<Result> StartAsync(string appId, CancellationToken ct);
    Task<Result> StopAsync(string appId, CancellationToken ct);
    Task<Result> RestartAsync(string appId, CancellationToken ct);
    Task<Result> ClearCacheAsync(string appId, CacheResetMethod method, CancellationToken ct);
    Task<Result<WebAppState>> GetStateAsync(string appId, CancellationToken ct);
}
```

#### A.2. Implementacja fasady

**Nowy plik:** `C:\Users\jaqbs\source\repos\WindowsWebServiceManager\Services\WebService.cs`

```csharp
namespace WindowsWebServiceManager.Services;

using System.Threading;
using System.Threading.Tasks;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services.CacheReset;

public sealed class WebService : IWebService
{
    private readonly IWebAppRepository _repo;
    private readonly IWebAppManagerFactory _factory;
    private readonly CacheResetCoordinator _cache;

    public WebService(
        IWebAppRepository repo,
        IWebAppManagerFactory factory,
        CacheResetCoordinator cache)
    {
        _repo = repo;
        _factory = factory;
        _cache = cache;
    }

    public async Task<Result> StartAsync(string appId, CancellationToken ct)
    {
        var app = await Find(appId, ct);
        if (app is null) return NotFound(appId);
        return await _factory.Resolve(app.Type).StartAsync(app, ct);
    }

    public async Task<Result> StopAsync(string appId, CancellationToken ct)
    {
        var app = await Find(appId, ct);
        if (app is null) return NotFound(appId);
        return await _factory.Resolve(app.Type).StopAsync(app, ct);
    }

    public async Task<Result> RestartAsync(string appId, CancellationToken ct)
    {
        var app = await Find(appId, ct);
        if (app is null) return NotFound(appId);
        return await _factory.Resolve(app.Type).RestartAsync(app, ct);
    }

    public async Task<Result> ClearCacheAsync(string appId, CacheResetMethod method, CancellationToken ct)
    {
        var app = await Find(appId, ct);
        if (app is null) return NotFound(appId);
        return await _cache.ExecuteAsync(app, method, ct);
    }

    public async Task<Result<WebAppState>> GetStateAsync(string appId, CancellationToken ct)
    {
        var app = await Find(appId, ct);
        if (app is null)
            return new Result<WebAppState>.Failure(new WebAppNotFoundException(appId), $"App '{appId}' not found");
        return await _factory.Resolve(app.Type).GetStateAsync(app, ct);
    }

    private Task<WebAppDescriptor?> Find(string appId, CancellationToken ct) => _repo.FindAsync(appId, ct);
    private static Result NotFound(string appId) => Result.Fail(new WebAppNotFoundException(appId), $"App '{appId}' not found");
}
```

#### A.3. Drugie przeciążenie `AddWebServiceManagement` bez `IConfiguration`

Director wstrzykuje config sam (`services.Configure<...>(context.Configuration.GetSection(...))` ma już zrobione na poziomie `Host.CreateDefaultBuilder`). Potrzebujemy wariantu, który tego nie wymaga.

**Edycja:** `C:\Users\jaqbs\source\repos\WindowsWebServiceManager\ServiceCollectionExtensions.cs`

Dodaj obok istniejącej metody:

```csharp
/// <summary>
/// Director-friendly overload — assumes the caller has already bound
/// <c>WebServiceManager</c> configuration (or will register
/// <see cref="WebServiceManagerOptions"/> manually). Registers services + the
/// <see cref="IWebService"/> facade. Safe to call after the caller has
/// invoked <c>services.Configure&lt;WebServiceManagerOptions&gt;(...)</c>.
/// </summary>
public static IServiceCollection AddWebServiceManagement(this IServiceCollection services)
{
    if (services == null) throw new ArgumentNullException(nameof(services));

    services.AddOptions<WebServiceManagerOptions>()
        .PostConfigure(opts =>
        {
            opts.ServiceAccount = opts.ServiceAccount.ApplyEnvironment(Environment.GetEnvironmentVariable);
            opts.Validate();
        });

    services.AddSingleton(sp =>
        sp.GetRequiredService<Microsoft.Extensions.Options.IOptions<WebServiceManagerOptions>>().Value);

    services.AddHttpClient();

    services.AddSingleton<IHealthCheckService, HealthCheckService>();
    services.AddSingleton<IIisDiscoveryService, IisDiscoveryService>();
    services.AddSingleton<IWebAppRepository, WebAppRepository>();
    services.AddSingleton<IIisServerManagerFactory, IisServerManagerFactory>();
    services.AddSingleton<IProcessRunner, ProcessRunner>();
    services.AddSingleton<IWindowsImpersonator, WindowsImpersonator>();

    services.AddSingleton<IWebAppManager, IisWebAppManager>();
    services.AddSingleton<IWebAppManager, KestrelProcessManager>();
    services.AddSingleton<IWebAppManager, WindowsServiceWebAppManager>();
    services.AddSingleton<IWebAppManager, DockerWebAppManager>();
    services.AddSingleton<IWebAppManagerFactory, WebAppManagerFactory>();

    services.AddSingleton<ICacheResetStrategy, RecycleCacheReset>();
    services.AddSingleton<ICacheResetStrategy, HttpCacheReset>();
    services.AddSingleton<ICacheResetStrategy, FileCacheReset>();
    services.AddSingleton<CacheResetCoordinator>();

    // Director-facing facade
    services.AddSingleton<IWebService, WebService>();

    return services;
}
```

Istniejąca metoda `AddWebServiceManagement(IConfiguration configuration)` powinna teraz delegować:

```csharp
public static IServiceCollection AddWebServiceManagement(this IServiceCollection services, IConfiguration configuration)
{
    if (configuration == null) throw new ArgumentNullException(nameof(configuration));
    services.Configure<WebServiceManagerOptions>(configuration.GetSection("WebServiceManager"));
    services.AddWebServiceManagement();

    // CLI-only registrations (Director doesn't need these)
    services.AddSingleton<ConsoleRenderer>();
    services.AddSingleton<CommandDispatcher>();
    services.AddSingleton<ListCommand>();
    services.AddSingleton<StatusCommand>();
    services.AddSingleton<StartCommand>();
    services.AddSingleton<StopCommand>();
    services.AddSingleton<RestartCommand>();
    services.AddSingleton<ClearCacheCommand>();

    return services;
}
```

#### A.4. (Opcjonalnie) Test fasady

```csharp
// Tests/WebServiceFacadeTests.cs — sanity check: Start z nieznanym Id → Failure
```

---

### B. W projekcie `WindowsServiceDirector`

#### B.1. ProjectReference

**Edycja:** `C:\Users\jaqbs\source\repos\WindowsServiceDirector\WindowsServiceDirector.csproj`

```xml
<ItemGroup>
  <ProjectReference Include="..\WindowsServiceSolarWindsManager\...\WindowsServiceSolarWindsManager.csproj" />
  <ProjectReference Include="..\WindowsEDBServiceManager\WindowsEDBServiceManager.csproj" />
  <ProjectReference Include="..\WindowsWebServiceManager\WindowsWebServiceManager.csproj" />
</ItemGroup>
```

#### B.2. Rozszerz `CommandArguments`

**Edycja:** `C:\Users\jaqbs\source\repos\WindowsServiceDirector\Models\CommandArguments.cs`

Dodaj pola:

```csharp
public string? WebAppId { get; set; }            // np. "orders-api" lub "iis-pool:DefaultAppPool"
public string? WebAction { get; set; }           // start | stop | restart | status | clearCache
public string? WebCacheMethod { get; set; }      // recycle | http | purgeFiles  (gdy WebAction = clearCache)
```

#### B.3. Parser CLI

**Edycja:** `C:\Users\jaqbs\source\repos\WindowsServiceDirector\Services\ArgumentParser.cs`

Dodaj walidacje (wzorując się na `EdbAction`):

```csharp
private static readonly HashSet<string> ValidWebActions = new(StringComparer.OrdinalIgnoreCase)
    { "start", "stop", "restart", "status", "clearCache" };

private static readonly HashSet<string> ValidWebCacheMethods = new(StringComparer.OrdinalIgnoreCase)
    { "recycle", "http", "purgeFiles" };

// w pętli parsującej argumenty:
case "--webAppId": args.WebAppId = NextValue(...); break;
case "--webAction": args.WebAction = NextValue(...); break;
case "--webCacheMethod": args.WebCacheMethod = NextValue(...); break;

// w Validate:
if (args.WebAction != null && !ValidWebActions.Contains(args.WebAction))
    throw new ArgumentException($"Invalid --webAction: {args.WebAction}");
if (args.WebAction != null && string.IsNullOrWhiteSpace(args.WebAppId))
    throw new ArgumentException("--webAction requires --webAppId");
```

#### B.4. Nowa komenda `WebCommand`

**Nowy plik:** `C:\Users\jaqbs\source\repos\WindowsServiceDirector\Commands\WebCommand.cs`

```csharp
namespace WindowsServiceDirector.Commands;

using System;
using System.Threading;
using System.Threading.Tasks;
using WindowsServiceDirector.Models;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services;

public sealed class WebCommand : IServiceCommand
{
    private readonly IWebService _web;
    public WebCommand(IWebService web) { _web = web; }

    public async Task<OperationResult> ExecuteAsync(CommandArguments args, CancellationToken ct)
    {
        var result = new OperationResult
        {
            System = "Web",
            Operation = args.WebAction ?? "(none)",
            ServiceName = args.WebAppId ?? "(none)"
        };

        if (string.IsNullOrWhiteSpace(args.WebAction) || string.IsNullOrWhiteSpace(args.WebAppId))
        {
            result.Status = "skipped";
            return result;
        }

        try
        {
            var r = args.WebAction.ToLowerInvariant() switch
            {
                "start"      => await _web.StartAsync(args.WebAppId, ct),
                "stop"       => await _web.StopAsync(args.WebAppId, ct),
                "restart"    => await _web.RestartAsync(args.WebAppId, ct),
                "clearcache" => await _web.ClearCacheAsync(args.WebAppId, ParseCacheMethod(args.WebCacheMethod), ct),
                "status"     => (await _web.GetStateAsync(args.WebAppId, ct)).Match(
                                     s => WindowsWebServiceManager.Common.Result.Ok(),
                                     (ex, m) => WindowsWebServiceManager.Common.Result.Fail(ex, m)),
                _ => WindowsWebServiceManager.Common.Result.Fail($"Unknown action: {args.WebAction}")
            };

            r.Tap(
                () => { result.Status = "completed"; result.Result = $"{args.WebAction} OK"; },
                (ex, msg) => { result.Status = "failed"; result.ErrorDetails = msg; });
        }
        catch (Exception ex)
        {
            result.Status = "error";
            result.ErrorDetails = ex.Message;
        }
        return result;
    }

    private static CacheResetMethod ParseCacheMethod(string? raw) => raw?.ToLowerInvariant() switch
    {
        "http" or "httpendpoint"     => CacheResetMethod.HttpEndpoint,
        "purgefiles" or "purge"      => CacheResetMethod.PurgeFiles,
        _                            => CacheResetMethod.Recycle
    };
}
```

#### B.5. Wpięcie w DI i orkiestrator

**Edycja:** `C:\Users\jaqbs\source\repos\WindowsServiceDirector\Program.cs`

Po istniejącym `services.AddEdbServiceManagement(...)` / `services.AddSolarWindsServiceManagement(...)`:

```csharp
services.AddWebServiceManagement();  // facade only, no IConfiguration needed
services.AddSingleton<WebCommand>();
```

Jeśli chcesz nadpisać `WebServiceManager:Applications` z CLI lub innego źródła — zrób to przed `AddWebServiceManagement()` przez standardowe `services.Configure<WebServiceManagerOptions>(...)`. Domyślnie odczyta z `appsettings.json` jeśli Director ma sekcję `WebServiceManager`.

**Edycja:** `C:\Users\jaqbs\source\repos\WindowsServiceDirector\Services\CommandOrchestrator.cs`

Po sekcji SolarWinds (ok. linii 113–124) dodaj:

```csharp
if (!string.IsNullOrWhiteSpace(args.WebAction))
{
    var webResult = await _webCommand.ExecuteAsync(args, ct);
    results.Add(webResult);
}
```

i wstrzyknij `WebCommand` w konstruktorze.

---

## Konfiguracja w Director

Dodaj do `WindowsServiceDirector/appsettings.json`:

```json
{
  "WebServiceManager": {
    "IisAutoDiscovery": false,
    "Applications": [
      {
        "Id": "orders-api",
        "Type": "Kestrel",
        "HealthUrl": "http://localhost:5010/health",
        "Process": { "ExecutablePath": "C:\\apps\\orders\\Orders.Api.exe" }
      }
    ]
  }
}
```

Aplikacje webowe są referenceowane przez `Id` — Director woła `--webAppId orders-api --webAction restart` i nie musi znać szczegółów typu hostingu.

---

## Przykładowe wywołania Directora po integracji

```powershell
# Pełna ścieżka: start serwisu + ustaw EDB managed + restartuj webaplikację
WindowsServiceDirector.exe `
    --service MySvc --server localhost --action start `
    --edbAction setTrue --edbName admin --edbPassword *** `
    --webAppId orders-api --webAction restart

# Sam web (bez Windows/EDB/SW)
WindowsServiceDirector.exe --action status `
    --webAppId orders-api --webAction restart

# Reset cache po HTTP endpoint
WindowsServiceDirector.exe --action status `
    --webAppId orders-api --webAction clearCache --webCacheMethod http
```

W output JSON pojawi się dodatkowy wpis:

```json
{
  "system": "Web",
  "operation": "restart",
  "serviceName": "orders-api",
  "status": "completed",
  "result": "restart OK"
}
```

---

## Weryfikacja

1. **Build solution Directora** — `dotnet build C:\Users\jaqbs\source\repos\WindowsServiceDirector\WindowsServiceDirector.sln`. Spodziewane 0 errors.
2. **Smoke test (web-only)** — `WindowsServiceDirector.exe --action status --webAppId <id> --webAction status` na maszynie z istniejącym appsettings — powinno zwrócić JSON z `system: "Web"`.
3. **Test integracyjny** — dodaj wpis `Kestrel` wskazujący na `wwsm-testtarget.exe` (z `WindowsWebServiceManager\TestTarget`) i sprawdź `--webAction restart`.
4. **Złożona orkiestracja** — uruchom razem Windows + EDB + Web; `OrchestrationResult` powinien zawierać 3 wpisy w `results[]`.

## Co zostawić bez zmian

- **CLI Spectre w `wwsm.exe`** — działa niezależnie, Director go nie konsumuje (nie wprowadzaj zależności od `Spectre.Console` do fasady).
- **`Result<T>` / `Result`** — Director ma własny `OperationResult`, mapowanie jest w `WebCommand`.
- **Tests** — istniejące 99 testów dla wwsm dalej zielone; nowa fasada zasługuje na ~5 prostych testów (mock `IWebAppRepository` + `IWebAppManagerFactory`).
