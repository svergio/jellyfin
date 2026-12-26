using Jellyfin.Plugin.AnimeGo.Channels;
using Jellyfin.Plugin.AnimeGo.Resolvers;
using Jellyfin.Plugin.AnimeGo.Services;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Channels;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.AnimeGo;

public class ServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<AnimeGoCache>();
        serviceCollection.AddSingleton<AnimeGoClient>();
        serviceCollection.AddSingleton<IStreamResolver, CvhStreamResolver>();
        serviceCollection.AddSingleton<IStreamResolver, AniBoomStreamResolver>();
        serviceCollection.AddSingleton<IStreamResolver, KodikStreamResolver>();
        serviceCollection.AddSingleton<StreamResolverRouter>();
        serviceCollection.AddSingleton<IChannel, AnimeGoChannel>();
    }
}
