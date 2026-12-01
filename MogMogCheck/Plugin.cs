using System.Threading;
using System.Threading.Tasks;
using Dalamud.Plugin;
using Microsoft.Extensions.DependencyInjection;

namespace MogMogCheck;

[AutoConstruct]
public partial class Plugin : IAsyncDalamudPlugin
{
    private readonly IDalamudPluginInterface _pluginInterface;
    private Host _host;

    [AutoPostConstruct]
    private void Initialize()
    {
        _host = new HostBuilder()
            .ConfigureServices(services =>
            {
                services.AddFallbackProvider(_pluginInterface);
                services.AddSingleton(_pluginInterface);
                services.AddHaselCommon();
                services.AddMogMogCheck();
            })
            .Build();
    }

    public Task LoadAsync(CancellationToken cancellationToken)
    {
        return _host.StartAsync(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await _host.StopAsync().ConfigureAwait(false);
        }
        finally
        {
            await _host.DisposeAsync().ConfigureAwait(false);
        }
    }
}
