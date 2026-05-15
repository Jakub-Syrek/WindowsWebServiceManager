namespace WindowsWebServiceManager.Services;

using System.Collections.Generic;
using WindowsWebServiceManager.Models;

public interface IIisDiscoveryService
{
    IReadOnlyList<WebAppDescriptor> DiscoverApplications();
}
