using System.Globalization;
using System.Numerics;
using Content.Shared.CCVar;
using Content.Shared.Examine;
using Content.Shared.IdentityManagement;
using Content.Shared.Stealth.Components;
using Content.Shared.Input;
using Content.Shared.Radio;
using Content.Shared.Voice;
using Content.Shared.Voice.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Shared.Graphics;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;
using Robust.Shared.Containers;
using Robust.Shared.Network;
using Robust.Shared.Enums;
using Robust.Shared.Input.Binding;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.Voice;

/// <summary>
/// Speaking indicators: the level meters over speakers' heads and the movable voice panel, according to the player's
/// settings.
/// Also tells the server which radio channels the player doesn't want to hear.
/// </summary>
public sealed partial class VoiceIndicatorSystem : EntitySystem
{
    [Dependency] private IOverlayManager _overlays = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IEyeManager _eye = default!;
    [Dependency] private SharedTransformSystem _xform = default!;
    [Dependency] private IUserInterfaceManager _ui = default!;
    [Dependency] private IClientNetManager _net = default!;
    [Dependency] private VoicePlaybackSystem _playback = default!;
    [Dependency] private VoiceTransmitSystem _transmit = default!;
    [Dependency] private ExamineSystemShared _examine = default!;
    [Dependency] private SharedContainerSystem _container = default!;

    private VoiceIndicatorOverlay? _overlay;
    private VoiceRadioPanel? _panel;

    private readonly List<HeardVoice> _heard = new();
    private readonly List<VoicePanelSpeaker> _panelSpeakers = new();
    private readonly HashSet<string> _muted = new();
    private readonly Dictionary<string, float> _volumeScratch = new();
    private TimeSpan? _saveAt;

    private bool _showPanel;
    private bool _clientEnabled;
    private bool _serverEnabled;
    private bool _radioEnabled;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<LocalPlayerAttachedEvent>(OnLocalPlayerAttached);

        CommandBinds.Builder
            .Bind(ContentKeyFunctions.VoiceToggleRadioPanel, InputCmdHandler.FromDelegate(_ => ToggleRadioPanel()))
            .Register<VoiceIndicatorSystem>();

        Subs.CVar(_cfg, CCVars.VoiceShowIndicators, SetOverlayEnabled, true);
        Subs.CVar(_cfg, CCVars.VoiceShowRangeCircle, SetRangeCircleEnabled, true);
        Subs.CVar(_cfg, CCVars.VoiceShowRadioPanel, v => _showPanel = v, true);
        Subs.CVar(_cfg, CCVars.VoiceClientEnabled, v => _clientEnabled = v, true);
        Subs.CVar(_cfg, CCVars.VoiceEnabled, v => _serverEnabled = v, true);
        Subs.CVar(_cfg, CCVars.VoiceRadioEnabled, v => _radioEnabled = v, true);
        // Channels are now muted by setting their ears to off in Headset channels; the old per-channel list has no
        // menu any more, so start without it.
        if (_cfg.GetCVar(CCVars.VoiceRadioMutedChannels).Length > 0)
            _cfg.SetCVar(CCVars.VoiceRadioMutedChannels, string.Empty);

        Subs.CVar(_cfg, CCVars.VoiceRadioMutedChannels, OnMutedChannelsChanged, true);
        Subs.CVar(_cfg, CCVars.VoiceRadioPrimaryEar, v => _primaryEar = VoicePlaybackSystem.ToEar(v), true);
        Subs.CVar(_cfg, CCVars.VoiceRadioSecondaryEar, v => _secondaryEar = VoicePlaybackSystem.ToEar(v), true);
        Subs.CVar(_cfg, CCVars.VoiceRadioPanelPosition, _ => PlacePanel());
    }

    public override void Shutdown()
    {
        base.Shutdown();
        CommandBinds.Unregister<VoiceIndicatorSystem>();
        _showMeters = false;
        _showRangeCircle = false;
        UpdateOverlay();

        if (_panel != null)
        {
            _ui.WindowRoot.OnResized -= PlacePanel;
            _panel.Orphan();
            _panel = null;
        }
    }

    private bool _showMeters;
    private bool _showRangeCircle;

    private void SetOverlayEnabled(bool enabled)
    {
        _showMeters = enabled;
        UpdateOverlay();
    }

    private void SetRangeCircleEnabled(bool enabled)
    {
        _showRangeCircle = enabled;
        UpdateOverlay();
    }

    /// <summary>
    /// One overlay draws both the level meters and the range circle; it's there while either is wanted.
    /// </summary>
    private void UpdateOverlay()
    {
        if (_showMeters || _showRangeCircle)
        {
            _overlay ??= new VoiceIndicatorOverlay(EntityManager, _player, _proto);
            _overlay.ShowMeters = _showMeters;
            _overlay.ShowRangeCircle = _showRangeCircle;
            if (!_overlays.HasOverlay<VoiceIndicatorOverlay>())
                _overlays.AddOverlay(_overlay);
        }
        else if (_overlay != null)
        {
            _overlays.RemoveOverlay(_overlay);
        }
    }

    #region Radio listening

    private void OnMutedChannelsChanged(string value)
    {
        _muted.Clear();
        foreach (var channel in VoicePlaybackSystem.ParseChannelList(value))
        {
            _muted.Add(channel);
        }

        SendMutedChannels();
    }

    private void OnLocalPlayerAttached(LocalPlayerAttachedEvent ev)
    {
        // The server forgets on disconnect, so tell it again once we're in game.
        SendMutedChannels();
    }

    private void SendMutedChannels()
    {
        _sentMuted.Clear();
        _sentValid = false;
        _tunedValid = false;
        SyncServerMuted();
    }

    /// <summary>
    /// Tells the server the channels we don't want voice on: the ones turned off in the channel list, and a primary
    /// or secondary channel whose ears are set to off. Only sends when that changed.
    /// </summary>
    private void SyncServerMuted()
    {
        if (!_net.IsConnected || _player.LocalSession?.Status != SessionStatus.InGame)
            return;

        _mutedScratch.Clear();
        _mutedScratch.UnionWith(_muted);
        if (_primaryEar == VoiceEar.Off && _playback.GetPrimaryChannel() is { } primary)
            _mutedScratch.Add(primary);
        if (_secondaryEar == VoiceEar.Off && _playback.GetSecondaryChannel() is { } secondary)
            _mutedScratch.Add(secondary);

        SyncTuned();

        if (_sentValid && _sentMuted.SetEquals(_mutedScratch))
            return;

        _sentMuted.Clear();
        _sentMuted.UnionWith(_mutedScratch);
        _sentValid = true;
        RaiseNetworkEvent(new VoiceSetRadioMutedChannelsEvent(new List<string>(_sentMuted)));
    }

    /// <summary>
    /// Tells the server our primary and secondary channels, so we hear the voice-only channels among them.
    /// </summary>
    private void SyncTuned()
    {
        var primary = _playback.GetPrimaryChannel();
        var secondary = _playback.GetSecondaryChannel();
        if (_tunedValid && primary == _sentPrimary && secondary == _sentSecondary)
            return;

        _tunedValid = true;
        _sentPrimary = primary;
        _sentSecondary = secondary;

        var channels = new List<string>(2);
        if (primary != null)
            channels.Add(primary);
        if (secondary != null && secondary != primary)
            channels.Add(secondary);

        RaiseNetworkEvent(new VoiceSetTunedChannelsEvent(channels));
    }

    private string? _sentPrimary;
    private string? _sentSecondary;
    private bool _tunedValid;

    private readonly HashSet<string> _sentMuted = new();
    private readonly HashSet<string> _mutedScratch = new();
    private bool _sentValid;
    private VoiceEar _primaryEar = VoiceEar.Both;
    private VoiceEar _secondaryEar = VoiceEar.Both;

    /// <summary>
    /// Whether the player chose not to hear voice on <paramref name="channel"/>.
    /// </summary>
    public bool IsListening(string channel) => !_muted.Contains(channel);

    public void SetListening(string channel, bool listening)
    {
        var changed = listening ? _muted.Remove(channel) : _muted.Add(channel);
        if (!changed)
            return;

        var list = new List<string>(_muted);
        list.Sort(string.CompareOrdinal);
        _cfg.SetCVar(CCVars.VoiceRadioMutedChannels, string.Join(',', list));
        _cfg.SaveToFile();
    }

    /// <summary>
    /// Sets the player's volume for a radio channel (0-2, 1 = normal).
    /// </summary>
    public void SetChannelVolume(string channel, float volume)
    {
        VoicePlaybackSystem.ParseChannelVolumes(_cfg.GetCVar(CCVars.VoiceRadioChannelVolumes), _volumeScratch);

        volume = MathF.Round(Math.Clamp(volume, 0f, 2f), 2);
        if (MathF.Abs(volume - 1f) < 0.01f)
            _volumeScratch.Remove(channel);
        else
            _volumeScratch[channel] = volume;

        var parts = new List<string>();
        foreach (var (id, value) in _volumeScratch)
        {
            parts.Add(id + "=" + value.ToString("0.##", CultureInfo.InvariantCulture));
        }

        parts.Sort(string.CompareOrdinal);
        _cfg.SetCVar(CCVars.VoiceRadioChannelVolumes, string.Join(',', parts));

        // Sliders change continuously; write the file once they settle.
        _saveAt = _timing.RealTime + TimeSpan.FromSeconds(1);
    }

    #endregion

    #region Radio panel

    /// <summary>
    /// Shows or hides the radio panel (its keybind, F4 by default). Remembered between sessions.
    /// </summary>
    public void ToggleRadioPanel()
    {
        _cfg.SetCVar(CCVars.VoiceShowRadioPanel, !_cfg.GetCVar(CCVars.VoiceShowRadioPanel));
        _cfg.SaveToFile();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_saveAt is { } saveAt && _timing.RealTime >= saveAt)
        {
            _saveAt = null;
            _cfg.SaveToFile();
        }

        SyncServerMuted();

        // Always available in game, whether or not you have a radio right now; the player hides it with its key.
        var show = _showPanel && _clientEnabled && _serverEnabled && _player.LocalEntity != null;

        if (!show)
        {
            if (_panel is { IsOpen: true })
                _panel.Orphan();

            return;
        }

        if (_panel == null)
            CreatePanel();

        if (!_panel!.IsOpen)
        {
            _ui.WindowRoot.AddChild(_panel);
            PlacePanel();
        }

        CollectPanelSpeakers();
        _panel.UpdateSpeakers(_panelSpeakers, frameTime);
    }

    private void CollectPanelSpeakers()
    {
        _panelSpeakers.Clear();
        _heard.Clear();
        _playback.GetHeardVoices(_heard);

        foreach (var voice in _heard)
        {
            var level = voice.Levels.Overall;
            switch (voice.Mode)
            {
                case VoiceReceiveMode.Local:
                    // Only named if you can see who it is; otherwise you just hear a voice.
                    var name = TryGetEntity(voice.Speaker, out var uid) && CanSee(uid.Value, _eye.CurrentEye)
                        ? Identity.Name(uid.Value, EntityManager, _player.LocalEntity)
                        : Loc.GetString("voice-panel-unknown");
                    _panelSpeakers.Add(new VoicePanelSpeaker("L" + voice.StreamId, name, RangeLabel(voice.Range),
                        VoiceIndicatorOverlay.RangeColor(voice.Range), level, voice.Talking));
                    break;
                case VoiceReceiveMode.Radio:
                case VoiceReceiveMode.Loudspeaker:
                    var (channel, color) = GetChannel(voice.Channel);
                    var route = voice.Mode == VoiceReceiveMode.Radio
                        ? channel
                        : Loc.GetString("voice-panel-route-loudspeaker", ("channel", channel));
                    var radioName = string.IsNullOrEmpty(voice.Name) ? Loc.GetString("voice-panel-unknown") : voice.Name;
                    _panelSpeakers.Add(new VoicePanelSpeaker((voice.Mode == VoiceReceiveMode.Radio ? "R" : "D") + voice.StreamId,
                        radioName, route, color, level, voice.Talking));
                    break;
            }
        }

        // Ourselves, at the bottom.
        if (_transmit.KeyBlocked)
        {
            _panelSpeakers.Add(new VoicePanelSpeaker("self", Loc.GetString("voice-panel-you"),
                Loc.GetString(_transmit.AdminMuted ? "voice-panel-route-admin-muted"
                    : _transmit.SelfMuted ? "voice-panel-route-muted"
                    : "voice-panel-route-cant-speak"),
                VoiceIndicatorOverlay.BlockedColor, 0f, true));
        }
        else if (_transmit.Transmitting || !_transmit.SelfLevels.IsSilent)
        {
            var route = RangeLabel(_transmit.Range);
            var color = VoiceIndicatorOverlay.RangeColor(_transmit.Range);
            if (_transmit.TransmitChannel is { } channelId)
            {
                (route, color) = GetChannel(channelId);
                if (_transmit.TransmittingDevice)
                    route = Loc.GetString("voice-panel-route-intercom", ("channel", route));
            }

            _panelSpeakers.Add(new VoicePanelSpeaker("self", Loc.GetString("voice-panel-you"), route, color,
                _transmit.SelfLevels.Overall, _transmit.Transmitting));
        }
    }

    /// <summary>
    /// Shown next to people heard in person when they aren't just talking.
    /// </summary>
    private string? RangeLabel(VoiceRangeMode range)
    {
        return range switch
        {
            VoiceRangeMode.Whisper => Loc.GetString("voice-range-whisper"),
            VoiceRangeMode.Shout => Loc.GetString("voice-range-shout"),
            _ => null,
        };
    }

    private (string Name, Color Color) GetChannel(string? id)
    {
        if (id == null)
            return (Loc.GetString("voice-panel-route-radio"), Color.LightGray);

        var info = VoiceChannelInfo.Get(_proto, id);
        return (info.Name, info.Color);
    }

    /// <summary>
    /// Whether the player could see <paramref name="speaker"/> from <paramref name="eye"/>, the same way the game
    /// decides whether to show them. Indicators never reveal more than that.
    /// </summary>
    public bool CanSee(EntityUid speaker, IEye eye)
    {
        // Hidden in a locker, a bag, a mech...: you hear them, but you don't know who it is.
        if (_container.IsEntityOrParentInContainer(speaker))
            return false;

        if (TryComp(speaker, out SpriteComponent? sprite) && !sprite.Visible)
            return false;

        if (TryComp(speaker, out StealthComponent? stealth) && stealth.Enabled)
            return false;

        // Ghosts and admins with field of view off see everything anyway.
        if (!eye.DrawFov)
            return true;

        var position = _xform.GetMapCoordinates(speaker);
        return position.MapId == eye.Position.MapId
               && _examine.InRangeUnOccluded(eye.Position, position, 0f, null);
    }

    private void CreatePanel()
    {
        _panel = new VoiceRadioPanel();

        _panel.Moved += position =>
        {
            var value = position.X.ToString("0", CultureInfo.InvariantCulture) + "," +
                        position.Y.ToString("0", CultureInfo.InvariantCulture);
            if (value == _cfg.GetCVar(CCVars.VoiceRadioPanelPosition))
                return;

            _cfg.SetCVar(CCVars.VoiceRadioPanelPosition, value);
            _cfg.SaveToFile();
        };

        _ui.WindowRoot.OnResized += PlacePanel;
    }

    /// <summary>
    /// Puts the panel where the player last left it, or the default spot, kept on screen.
    /// </summary>
    private void PlacePanel()
    {
        if (_panel is not { IsOpen: true } panel || panel.Parent is not { } root)
            return;

        panel.Measure(new Vector2(float.PositiveInfinity, float.PositiveInfinity));
        var size = panel.DesiredSize;

        if (!TryParsePosition(_cfg.GetCVar(CCVars.VoiceRadioPanelPosition), out var position))
            position = new Vector2(root.Size.X * 0.15f, root.Size.Y * 0.2f);

        position = Vector2.Clamp(position, Vector2.Zero, Vector2.Max(Vector2.Zero, root.Size - size));
        LayoutContainer.SetPosition(panel, position);
    }

    public static bool TryParsePosition(string value, out Vector2 position)
    {
        position = default;
        var parts = value.Split(',');
        if (parts.Length != 2
            || !float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x)
            || !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y)
            || !float.IsFinite(x) || !float.IsFinite(y))
        {
            return false;
        }

        position = new Vector2(x, y);
        return true;
    }

    #endregion
}
