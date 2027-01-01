using MediaBrowser.Controller;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace PrerollPlus;

public sealed class ServiceRegistrator : IPluginServiceRegistrator
{
    public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
    {
        serviceCollection.AddSingleton<ClipRegistry>();
        serviceCollection.AddSingleton<ClipLibrary>();
        serviceCollection.AddSingleton<TitleLibrary>();
        serviceCollection.AddHostedService<ClipWatcher>();
    }
}
