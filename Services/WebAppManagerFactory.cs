namespace WindowsWebServiceManager.Services;

using System.Collections.Generic;
using System.Linq;
using WindowsWebServiceManager.Common;

public sealed class WebAppManagerFactory : IWebAppManagerFactory
{
    private readonly IReadOnlyDictionary<WebAppType, IWebAppManager> _byType;

    public WebAppManagerFactory(IEnumerable<IWebAppManager> managers)
    {
        _byType = managers.ToDictionary(m => m.SupportedType);
    }

    public IWebAppManager Resolve(WebAppType type)
    {
        if (_byType.TryGetValue(type, out var mgr)) return mgr;
        throw new UnsupportedOperationException($"No manager registered for hosting type '{type}'");
    }
}
