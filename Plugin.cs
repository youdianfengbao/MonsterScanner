using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using System.Threading;
using System.Threading.Tasks;

namespace MonsterScanner;

public sealed class Plugin(IDalamudPluginInterface pluginInterface, ICommandManager cmd) : IAsyncDalamudPlugin
{
    public static Config Config { get; private set; } = null!;

    private readonly WindowSystem WindowSystem = new("MonsterScanner");
    private MainWindow? _wndMain;
    private Scanner? _scanner;

    public async Task LoadAsync(CancellationToken cancellationToken)
    {
        if (!pluginInterface.ConfigDirectory.Exists)
            pluginInterface.ConfigDirectory.Create();

        Service.Initialize(pluginInterface);

        Config = new Config();
        Config.Load(pluginInterface.ConfigFile);
        Config.Modified += () => Config.Save(pluginInterface.ConfigFile);

        _scanner = new Scanner(Config);
        _wndMain = new MainWindow(_scanner, Config);
        WindowSystem.AddWindow(_wndMain);

        cmd.AddHandler("/mscan", new((_, _) => _wndMain.IsOpen ^= true) { HelpMessage = "Toggle MonsterScanner window" });

        pluginInterface.UiBuilder.Draw += WindowSystem.Draw;
        pluginInterface.UiBuilder.OpenMainUi += () => _wndMain.IsOpen = true;
    }

    public async ValueTask DisposeAsync()
    {
        cmd.RemoveHandler("/mscan");
        WindowSystem.RemoveAllWindows();
        _scanner?.Dispose();
        _wndMain?.Dispose();
    }
}
