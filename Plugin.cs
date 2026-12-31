using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace JolieJournal;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/joliejournal", Short = "/jj";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager Commands { get; private set; } = null!;
    [PluginService] internal static IDataManager DataManager { get; private set; } = null!;
    [PluginService] internal static ICondition Condition { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IObjectTable Objects { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static ISigScanner Scanner { get; private set; } = null!;
    [PluginService] internal static ITextureProvider Textures { get; private set; } = null!;
    [PluginService] internal static IGameGui GameGui { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private readonly Config config = PluginInterface.GetPluginConfig() as Config ?? new Config();
    private readonly Stage stage = new();
    private readonly Window window;

    public Plugin()
    {
        window = new Window(stage, config);
        Commands.AddHandler(Command, new CommandInfo((_, _) => window.Toggle()) { HelpMessage = "Ouvre Jolie-Journal. Plus court : /jj" });
        Commands.AddHandler(Short, new CommandInfo((_, _) => window.Toggle()) { ShowInHelp = false });
        MapButton.Refresh();
        PluginInterface.UiBuilder.Draw += Draw;
        PluginInterface.UiBuilder.OpenMainUi += window.Open;
    }

    public void Dispose()
    {
        PluginInterface.UiBuilder.Draw -= Draw;
        PluginInterface.UiBuilder.OpenMainUi -= window.Open;
        Commands.RemoveHandler(Command);
        Commands.RemoveHandler(Short);
        window.Dispose();
        Framework.RunOnFrameworkThread(stage.Dispose).Wait(2000);
    }

    private void Draw()
    {
        if (MapButton.Draw(config)) window.Toggle();
        window.Draw();
        Escape.Draw();
    }
}
