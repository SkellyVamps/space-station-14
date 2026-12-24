using System.Numerics;
using Robust.Client.UserInterface.CustomControls;

namespace Content.Client.Voice;

/// <summary>
/// The Headset channels menu in its own window, opened by using your headset.
/// </summary>
public sealed class VoiceChannelsWindow : DefaultWindow
{
    public readonly VoiceChannelsControl Channels;

    public VoiceChannelsWindow()
    {
        Title = Loc.GetString("voice-channels-title");
        MinSize = new Vector2(520, 360);
        SetSize = new Vector2(600, 520);
        Channels = new VoiceChannelsControl();
        Contents.AddChild(Channels);
    }
}
