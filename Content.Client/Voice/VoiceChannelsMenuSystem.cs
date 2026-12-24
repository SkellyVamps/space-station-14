using Content.Shared.Voice;
using Robust.Client.UserInterface;
using Robust.Shared.Timing;

namespace Content.Client.Voice;

/// <summary>
/// Client side of the Headset channels menu: opens its window when we use our headset, and keeps the listener counts
/// fresh while the menu is on screen (in the window or the PDA program).
/// </summary>
public sealed partial class VoiceChannelsMenuSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;

    private static readonly TimeSpan RequestInterval = TimeSpan.FromSeconds(2);

    private VoiceChannelsWindow? _window;
    private TimeSpan _nextRequest;

    /// <summary>
    /// How many people listen on each channel, as the server last told us. Null until it has.
    /// </summary>
    public Dictionary<string, int>? Counts { get; private set; }

    /// <summary>
    /// Our channels that can't reach a telecom server right now, as the server last told us.
    /// </summary>
    public readonly HashSet<string> Unreachable = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeNetworkEvent<VoiceOpenChannelsMenuEvent>(OnOpenMenu);
        SubscribeNetworkEvent<VoiceChannelCountsEvent>(OnCounts);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _window?.Close();
        _window = null;
    }

    private void OnOpenMenu(VoiceOpenChannelsMenuEvent ev)
    {
        OpenWindow();
    }

    private void OnCounts(VoiceChannelCountsEvent ev)
    {
        Counts = ev.Counts;
        Unreachable.Clear();
        Unreachable.UnionWith(ev.Unreachable);
    }

    /// <summary>
    /// Opens the Headset channels window, or brings it to the front.
    /// </summary>
    public void OpenWindow()
    {
        if (_window is { IsOpen: true })
        {
            _window.MoveToFront();
            return;
        }

        _window = new VoiceChannelsWindow();
        _window.OnClose += () => _window = null;
        _window.OpenCentered();
    }

    public bool WindowOpen => _window is { IsOpen: true };

    public void CloseWindow()
    {
        _window?.Close();
        _window = null;
    }

    /// <summary>
    /// Called every frame by a menu on screen: asks the server for the counts every few seconds.
    /// </summary>
    public void WantCounts()
    {
        var now = _timing.RealTime;
        if (now < _nextRequest)
            return;

        _nextRequest = now + RequestInterval;
        RaiseNetworkEvent(new VoiceRequestChannelCountsEvent());
    }
}
