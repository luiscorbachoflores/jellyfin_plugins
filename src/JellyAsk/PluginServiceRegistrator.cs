using System.IO;
using Jellyfin.Plugin.JellyAsk.Api;
using Jellyfin.Plugin.JellyAsk.Web;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.JellyAsk;

public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<IStartupFilter, JellyAskStartupFilter>();
        serviceCollection.AddHttpClient();
        serviceCollection.AddSingleton(provider => new RequestStore(Path.Combine(
            provider.GetRequiredService<IApplicationPaths>().PluginsPath, "JellyAsk.Data", "requests.json")));
    }
}
