using Robust.Shared.Console;

namespace Content.Client.Voice;

/// <summary>
/// Opens the Headset channels menu, the same one using your headset or the PDA program shows.
/// </summary>
public sealed partial class VoiceChannelsCommand : LocalizedEntityCommands
{
    [Dependency] private VoiceChannelsMenuSystem _menu = default!;

    public override string Command => "voicechannels";

    public override void Execute(IConsoleShell shell, string argStr, string[] args)
    {
        _menu.OpenWindow();
    }
}
