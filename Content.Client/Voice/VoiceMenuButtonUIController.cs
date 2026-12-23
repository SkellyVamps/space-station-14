using Content.Client.UserInterface.Controls;
using Content.Client.UserInterface.Systems.MenuBar.Widgets;
using Robust.Client.UserInterface.Controllers;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Timing;

namespace Content.Client.Voice;

/// <summary>
/// The microphone button in the top menu bar: mutes and unmutes your microphone, like its keybind, and shows pressed
/// while muted. Channels are in the Headset channels PDA program.
/// </summary>
public sealed partial class VoiceMenuButtonUIController : UIController
{
    [Dependency] private IEntityManager _entMan = default!;

    private MenuButton? VoiceButton => UIManager.GetActiveUIWidgetOrNull<GameTopMenuBar>()?.VoiceButton;

    public void LoadButton()
    {
        if (VoiceButton is not { } button)
            return;

        button.OnPressed += OnButtonPressed;
    }

    public void UnloadButton()
    {
        if (VoiceButton is not { } button)
            return;

        button.OnPressed -= OnButtonPressed;
    }

    private VoiceTransmitSystem? Transmit =>
        _entMan.EntitySysManager.TryGetEntitySystem(out VoiceTransmitSystem? transmit) ? transmit : null;

    private void OnButtonPressed(BaseButton.ButtonEventArgs args)
    {
        if (Transmit is { } transmit)
            transmit.SetSelfMuted(!transmit.SelfMuted);
    }

    public override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (VoiceButton is not { } button || Transmit is not { } transmit)
            return;

        var muted = transmit.SelfMuted || transmit.AdminMuted;
        if (button.Pressed != muted)
            button.Pressed = muted;
    }
}
