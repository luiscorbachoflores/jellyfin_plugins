using Jellyfin.Plugin.Wrapped.Core;
using Jellyfin.Plugin.Wrapped.Web;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.Wrapped;

public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<WrappedService>();
        serviceCollection.AddSingleton<DesignFiles>();
        serviceCollection.AddSingleton<IStartupFilter, WrappedStartupFilter>();
    }
}
