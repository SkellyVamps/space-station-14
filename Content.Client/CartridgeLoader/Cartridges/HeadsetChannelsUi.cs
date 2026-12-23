using Content.Client.UserInterface.Fragments;
using Content.Client.Voice;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client.CartridgeLoader.Cartridges;

/// <summary>
/// The Headset channels PDA program: the voice radio menu (<see cref="VoiceChannelsControl"/>). It shows the PDA
/// user's own voice settings, so the server sends it no state.
/// </summary>
public sealed partial class HeadsetChannelsUi : UIFragment
{
    private Control? _root;

    public override Control GetUIFragmentRoot()
    {
        return _root!;
    }

    public override void Setup(BoundUserInterface userInterface, EntityUid? fragmentOwner)
    {
        _root = new PanelContainer
        {
            HorizontalExpand = true,
            VerticalExpand = true,
            Margin = new Thickness(4),
            Children = { new VoiceChannelsControl() },
        };
    }

    public override void UpdateState(BoundUserInterfaceState state)
    {
    }
}
