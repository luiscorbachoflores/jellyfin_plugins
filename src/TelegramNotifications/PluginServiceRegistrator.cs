using System.Linq;
using Jellyfin.Plugin.TelegramNotifications.Core;
using Jellyfin.Plugin.TelegramNotifications.Events;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Events;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.TelegramNotifications;

public class PluginServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<TelegramClient>();
        serviceCollection.AddSingleton<Dispatcher>();
        serviceCollection.AddHostedService(p => p.GetRequiredService<Dispatcher>());
        serviceCollection.AddHostedService<LibraryWatcher>();
        serviceCollection.AddHostedService<ActivityWatcher>();
        serviceCollection.AddHostedService<ServerWatcher>();

        foreach (var consumer in typeof(ServerConsumers).GetInterfaces()
                     .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEventConsumer<>)))
        {
            serviceCollection.AddScoped(consumer, typeof(ServerConsumers));
        }
    }
}
