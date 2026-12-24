using System.Numerics;
using Content.Client.Stylesheets;
using Content.Shared.CCVar;
using Content.Shared.Input;
using Content.Shared.Radio;
using Content.Shared.Voice;
using Content.Shared.Voice.Components;
using Robust.Client.Graphics;
using Robust.Shared.Utility;
using Robust.Client.GameObjects;
using Robust.Client.Input;
using Robust.Client.Player;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.Configuration;
using Robust.Shared.Input;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client.Voice;

/// <summary>
/// The Headset channels menu: a primary and a secondary radio channel side by side, each with its own push-to-talk key
/// (rebindable right here), which ear hears it, its volume, and the list of channels to pick from with how many people
/// listen on each. Shown in the PDA program and in the window using your headset opens.
/// </summary>
public sealed partial class VoiceChannelsControl : BoxContainer
{
    [Dependency] private IEntityManager _entMan = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IInputManager _input = default!;
    [Dependency] private IGameTiming _timing = default!;

    public static readonly Color Selected = Color.FromHex("#2F6B3A");
    public static readonly Color Panel = Color.FromHex("#1B1B21");
    public static readonly Color Row = Color.FromHex("#25252D");
    public static readonly Color RowHover = Color.FromHex("#30303A");
    private static readonly Color MutedColor = Color.FromHex("#E04545");
    private static readonly Color AdminMutedColor = Color.FromHex("#A05BE0");

    private readonly VoiceRangeSlider _range;
    private readonly Button _mute;
    private readonly ChannelColumn _primary;
    private readonly ChannelColumn _secondary;
    private readonly Label _noRadio;

    private VoiceTransmitSystem? _transmit;
    private VoicePlaybackSystem? _playback;
    private VoiceIndicatorSystem? _indicator;
    private VoiceChannelsMenuSystem? _menu;

    public VoiceChannelsControl()
    {
        IoCManager.InjectDependencies(this);
        Orientation = LayoutOrientation.Vertical;
        HorizontalExpand = true;
        VerticalExpand = true;
        SeparationOverride = 4;

        _range = new VoiceRangeSlider { HorizontalExpand = true };
        _range.OnValueChanged += range =>
            Transmit?.SetRange((VoiceRangeMode) Math.Clamp((int) MathF.Round(range.Value), 0, 2));

        _mute = new Button { MinWidth = 70, Margin = new Thickness(4, 0, 0, 0) };
        _mute.OnPressed += _ =>
        {
            if (Transmit is { } transmit)
                transmit.SetSelfMuted(!transmit.SelfMuted);
        };

        _primary = new ChannelColumn(this, primary: true);
        _secondary = new ChannelColumn(this, primary: false);

        _noRadio = new Label
        {
            Text = Loc.GetString("voice-channels-no-radio"),
            StyleClasses = { StyleClass.LabelSubText },
            HorizontalAlignment = HAlignment.Center,
            Visible = false,
        };

        AddChild(new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            Children = { _range, _mute },
        });

        AddChild(new BoxContainer
        {
            Orientation = LayoutOrientation.Horizontal,
            VerticalExpand = true,
            SeparationOverride = 4,
            Children =
            {
                _primary,
                _primary.Volume,
                _secondary.Volume,
                _secondary,
            },
        });

        AddChild(_noRadio);
    }

    internal VoiceTransmitSystem? Transmit => _transmit ??= System<VoiceTransmitSystem>();
    internal VoicePlaybackSystem? Playback => _playback ??= System<VoicePlaybackSystem>();
    internal VoiceIndicatorSystem? Indicator => _indicator ??= System<VoiceIndicatorSystem>();
    internal VoiceChannelsMenuSystem? Menu => _menu ??= System<VoiceChannelsMenuSystem>();
    internal IInputManager Input => _input;
    internal IConfigurationManager Cfg => _cfg;

    private T? System<T>() where T : EntitySystem
    {
        return _entMan.EntitySysManager.TryGetEntitySystem(out T? system) ? system : null;
    }

    internal (string Name, Color Color) GetChannel(string id)
    {
        var info = GetInfo(id);
        return (info.Name, info.Color);
    }

    internal VoiceChannelInfo GetInfo(string id) => VoiceChannelInfo.Get(_proto, id);

    internal ProtoId<RadioChannelPrototype>? ParentOf(ProtoId<VoiceChannelPrototype> channel)
    {
        if (_proto.TryIndex(channel, out var proto))
            return proto.Parent;

        return null;
    }

    internal Texture? GetIcon(SpriteSpecifier? icon)
    {
        return icon != null && _entMan.EntitySysManager.TryGetEntitySystem(out SpriteSystem? sprites)
            ? sprites.Frame0(icon)
            : null;
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);

        if (!VisibleInTree || Transmit is not { } transmit || Playback is not { } playback)
            return;

        Menu?.WantCounts();

        _range.SetSelected(transmit.Range, VoiceIndicatorOverlay.RangeColor(transmit.Range));
        if (!_range.Grabbed && (int) MathF.Round(_range.Value) != (int) transmit.Range)
            _range.SetValueWithoutEvent((int) transmit.Range);

        UpdateMute(transmit);

        _entMan.TryGetComponent(_player.LocalEntity, out VoiceSpeakerComponent? speaker);
        var talk = speaker?.RadioChannels ?? new List<ProtoId<RadioChannelPrototype>>();
        var listen = speaker?.ListenChannels ?? new List<ProtoId<RadioChannelPrototype>>();
        var voice = speaker?.VoiceChannels ?? new List<ProtoId<VoiceChannelPrototype>>();

        _noRadio.Visible = talk.Count == 0 && listen.Count == 0;
        _primary.Update(talk, listen, voice, playback.GetPrimaryChannel(), speaker?.DefaultRadioChannel?.Id);
        _secondary.Update(talk, listen, voice, playback.GetSecondaryChannel(), null);
    }

    private void UpdateMute(VoiceTransmitSystem transmit)
    {
        string text;
        string tooltip;
        Color? tint;
        if (transmit.AdminMuted)
        {
            text = Loc.GetString("voice-panel-mute-admin");
            tooltip = transmit.AdminMuteExpires is { } expires
                ? Loc.GetString("voice-panel-mute-admin-tooltip-timed",
                    ("minutes", Math.Max(1, (int) Math.Ceiling((expires - _timing.RealTime).TotalMinutes))))
                : Loc.GetString("voice-panel-mute-admin-tooltip");
            tint = (int) (_timing.RealTime.TotalSeconds * 2) % 2 == 0 ? AdminMutedColor : MutedColor;
        }
        else if (transmit.SelfMuted)
        {
            text = Loc.GetString("voice-panel-mute-on");
            tooltip = Loc.GetString("voice-panel-mute-on-tooltip");
            tint = MutedColor;
        }
        else
        {
            text = Loc.GetString("voice-panel-mute-off");
            tooltip = Loc.GetString("voice-panel-mute-off-tooltip");
            tint = null;
        }

        if (_mute.Text != text)
            _mute.Text = text;

        _mute.ToolTip = tooltip;
        _mute.ModulateSelfOverride = tint;
    }

    /// <summary>
    /// One side of the menu: the primary channel (main radio key) or the secondary one (second radio key).
    /// </summary>
    private sealed class ChannelColumn : BoxContainer
    {
        private readonly VoiceChannelsControl _owner;
        private readonly bool _primary;
        private readonly BoundKeyFunction _function;
        private readonly CVarDef<int> _earCVar;

        private readonly KeyRebindButton _key;
        private readonly Label _name;
        private readonly PanelContainer _swatch;
        private readonly TextureRect _icon;
        private readonly Button _clear;
        private readonly EarModeButton[] _ears = new EarModeButton[4];
        private readonly BoxContainer _rows;
        private readonly List<ChannelRow> _rowControls = new();
        private readonly List<ProtoId<RadioChannelPrototype>> _shownTalk = new();
        private readonly List<ProtoId<RadioChannelPrototype>> _shownListen = new();
        private readonly List<ProtoId<VoiceChannelPrototype>> _shownVoice = new();

        public readonly VolumeBar Volume;

        private string? _channel;

        public ChannelColumn(VoiceChannelsControl owner, bool primary)
        {
            _owner = owner;
            _primary = primary;
            _function = primary ? ContentKeyFunctions.VoiceRadioPushToTalk : ContentKeyFunctions.VoiceRadioPushToTalk2;
            _earCVar = primary ? CCVars.VoiceRadioPrimaryEar : CCVars.VoiceRadioSecondaryEar;

            Orientation = LayoutOrientation.Vertical;
            HorizontalExpand = true;
            SeparationOverride = 3;

            var align = primary ? HAlignment.Left : HAlignment.Right;

            var title = new Label
            {
                Text = Loc.GetString(primary ? "voice-channels-primary" : "voice-channels-secondary"),
                StyleClasses = { StyleClass.LabelKeyText },
                VerticalAlignment = VAlignment.Center,
            };
            _key = new KeyRebindButton(owner.Input, _function)
            {
                Margin = new Thickness(4, 0),
                VerticalAlignment = VAlignment.Center,
            };

            var header = new BoxContainer
            {
                Orientation = LayoutOrientation.Horizontal,
                HorizontalAlignment = align,
            };
            if (primary)
            {
                header.AddChild(title);
                header.AddChild(_key);
            }
            else
            {
                header.AddChild(_key);
                header.AddChild(title);
            }

            _swatch = new PanelContainer
            {
                MinSize = new Vector2(10, 14),
                VerticalAlignment = VAlignment.Center,
                Margin = new Thickness(2, 0),
            };
            _name = new Label { VerticalAlignment = VAlignment.Center };
            _icon = new TextureRect
            {
                Stretch = TextureRect.StretchMode.KeepCentered,
                TextureScale = new Vector2(2, 2),
                MinSize = new Vector2(18, 18),
                VerticalAlignment = VAlignment.Center,
                Visible = false,
            };
            _clear = new Button
            {
                Text = "✖",
                StyleClasses = { StyleClass.ButtonSmall },
                ToolTip = Loc.GetString(primary ? "voice-channels-clear-primary" : "voice-channels-clear-secondary"),
                VerticalAlignment = VAlignment.Center,
            };
            _clear.OnPressed += _ => SelectChannel(null);

            var current = new BoxContainer
            {
                Orientation = LayoutOrientation.Horizontal,
                HorizontalAlignment = align,
                SeparationOverride = 4,
            };
            if (primary)
            {
                current.AddChild(_swatch);
                current.AddChild(_icon);
                current.AddChild(_name);
                current.AddChild(_clear);
            }
            else
            {
                current.AddChild(_clear);
                current.AddChild(_name);
                current.AddChild(_icon);
                current.AddChild(_swatch);
            }

            // Left column reads left, both, right, off; the right one mirrors it.
            VoiceEar[] order = primary
                ? [VoiceEar.Left, VoiceEar.Both, VoiceEar.Right, VoiceEar.Off]
                : [VoiceEar.Off, VoiceEar.Left, VoiceEar.Both, VoiceEar.Right];
            var ears = new BoxContainer
            {
                Orientation = LayoutOrientation.Horizontal,
                SeparationOverride = 3,
            };
            foreach (var ear in order)
            {
                var button = new EarModeButton(ear);
                button.Pressed += () =>
                {
                    owner.Cfg.SetCVar(_earCVar, (int) ear);
                    owner.Cfg.SaveToFile();
                };
                _ears[(int) ear] = button;
                ears.AddChild(button);
            }

            _rows = new BoxContainer
            {
                Orientation = LayoutOrientation.Vertical,
                SeparationOverride = 1,
            };

            var list = new PanelContainer
            {
                VerticalExpand = true,
                PanelOverride = new StyleBoxFlat { BackgroundColor = Panel },
                Children =
                {
                    new ScrollContainer
                    {
                        HScrollEnabled = false,
                        VerticalExpand = true,
                        Children = { _rows },
                    },
                },
            };

            AddChild(header);
            AddChild(current);
            AddChild(ears);
            AddChild(list);

            Volume = new VolumeBar
            {
                MinWidth = 14,
                VerticalExpand = true,
                Margin = new Thickness(0, 58, 0, 0),
            };
            Volume.ValueChanged += value =>
            {
                if (_channel != null)
                    owner.Indicator?.SetChannelVolume(_channel, value);
            };
        }

        private void SelectChannel(string? channel)
        {
            if (_primary)
            {
                if (_owner.Transmit is { } transmit)
                    transmit.SelectedRadioChannel = channel;
            }
            else
            {
                _owner.Cfg.SetCVar(CCVars.VoiceRadioKey2Channel, channel ?? string.Empty);
                _owner.Cfg.SaveToFile();
            }
        }

        public void Update(List<ProtoId<RadioChannelPrototype>> talk, List<ProtoId<RadioChannelPrototype>> listen,
            List<ProtoId<VoiceChannelPrototype>> voice, string? channel, string? defaultChannel)
        {
            _channel = channel;

            if (!ListEquals(_shownTalk, talk) || !ListEquals(_shownListen, listen) || !ListEquals(_shownVoice, voice))
                Rebuild(talk, listen, voice);

            var unreachable = _owner.Menu?.Unreachable;

            // The channel we talk on with this column's key.
            if (channel != null)
            {
                var info = _owner.GetInfo(channel);
                var isDefault = _primary && channel == defaultChannel
                                         && _owner.Transmit?.SelectedRadioChannel == null;
                _name.Text = isDefault ? Loc.GetString("voice-channels-default", ("channel", info.Name)) : info.Name;
                var down = unreachable?.Contains(channel) == true;
                _name.FontColorOverride = down ? Color.Gray : Color.White;
                _name.ToolTip = down ? Loc.GetString("voice-channels-unreachable") : null;

                var icon = _owner.GetIcon(info.Icon);
                _icon.Texture = icon;
                _icon.Visible = icon != null;
                _icon.ModulateSelfOverride = down ? Color.Gray : null;
                _swatch.PanelOverride = new StyleBoxFlat { BackgroundColor = down ? Color.Gray : info.Color };
                _swatch.Visible = icon == null;
            }
            else
            {
                _name.Text = Loc.GetString("voice-channels-none");
                _name.FontColorOverride = Color.Gray;
                _name.ToolTip = null;
                _swatch.Visible = false;
                _icon.Visible = false;
            }

            _clear.Visible = _primary ? _owner.Transmit?.SelectedRadioChannel != null : channel != null;

            var ear = VoicePlaybackSystem.ToEar(_owner.Cfg.GetCVar(_earCVar));
            foreach (var button in _ears)
            {
                button.Selected = button.Ear == ear;
            }

            Volume.Disabled = channel == null || ear == VoiceEar.Off;
            if (!Volume.Grabbed)
                Volume.Value = channel == null ? 1f : _owner.Playback?.GetChannelVolume(channel) ?? 1f;
            Volume.ToolTip = channel == null
                ? null
                : Loc.GetString("voice-radio-panel-volume-tooltip", ("channel", _owner.GetChannel(channel).Name));

            _key.UpdateText();

            var counts = _owner.Menu?.Counts;
            foreach (var row in _rowControls)
            {
                row.Selected = row.Channel == channel;
                row.Reachable = unreachable?.Contains(row.Channel) != true;
                row.Count = counts == null ? null : counts.GetValueOrDefault(row.Channel);
            }
        }

        private void Rebuild(List<ProtoId<RadioChannelPrototype>> talk, List<ProtoId<RadioChannelPrototype>> listen,
            List<ProtoId<VoiceChannelPrototype>> voice)
        {
            _shownTalk.Clear();
            _shownTalk.AddRange(talk);
            _shownListen.Clear();
            _shownListen.AddRange(listen);
            _shownVoice.Clear();
            _shownVoice.AddRange(voice);

            _rows.RemoveAllChildren();
            _rowControls.Clear();

            // One list of the channels to talk on: the voice channels (coordination, teams, jobs). A department's own
            // radio channel isn't listed when it has voice channels (it would read as their heading); a radio channel
            // without any (Syndicate, CentCom, a handheld radio) is listed itself so it can still be picked. Channels
            // we only hear aren't listed: there's nothing to pick them for.
            foreach (var id in talk)
            {
                var hasVoice = false;
                foreach (var sub in voice)
                {
                    if (_owner.ParentOf(sub) != id)
                        continue;

                    hasVoice = true;
                    AddRow(sub.Id, true);
                }

                if (!hasVoice)
                    AddRow(id.Id, true);
            }
        }

        private void AddRow(string channel, bool canTalk)
        {
            var info = _owner.GetInfo(channel);
            var row = new ChannelRow(channel, info.Name, info.Color, _owner.GetIcon(info.Icon), canTalk, info.VoiceOnly);
            row.Picked += () => SelectChannel(channel);
            _rowControls.Add(row);
            _rows.AddChild(row);
        }

        private static bool ListEquals<T>(List<T> a, List<T> b) where T : IEquatable<T>
        {
            if (a.Count != b.Count)
                return false;

            for (var i = 0; i < a.Count; i++)
            {
                if (!a[i].Equals(b[i]))
                    return false;
            }

            return true;
        }
    }
}

/// <summary>
/// A channel in the list: its colour (or job icon), name, and on the right how many people are in it. Click to talk on
/// it with this column's key. A channel that can't reach its telecom server is greyed, with a broken link in place of
/// the number.
/// </summary>
public sealed class ChannelRow : Control
{
    public readonly string Channel;
    private readonly bool _canTalk;
    private readonly string _name;
    private readonly Label _label;
    private readonly Label _count;
    private readonly BrokenLinkIcon _broken;
    private readonly Control _marker;
    private readonly Color _color;
    private bool _hovered;
    private bool _reachable = true;

    public bool Selected;

    public bool Reachable
    {
        set
        {
            if (_reachable == value)
                return;

            _reachable = value;
            _count.Visible = value;
            _broken.Visible = !value;
            _label.FontColorOverride = value && _canTalk ? Color.White : Color.Gray;
            _marker.ModulateSelfOverride = value ? null : Color.Gray;
            ToolTip = value ? TooltipText() : Loc.GetString("voice-channels-unreachable");
        }
    }

    public int? Count
    {
        set
        {
            var text = value?.ToString() ?? "-";
            if (_count.Text != text)
                _count.Text = text;
        }
    }

    public event Action? Picked;

    public ChannelRow(string channel, string name, Color color, Texture? icon, bool canTalk, bool voiceOnly)
    {
        Channel = channel;
        _canTalk = canTalk;
        _name = name;
        _color = color;
        MouseFilter = MouseFilterMode.Stop;
        MinHeight = 18;
        ToolTip = TooltipText();

        _marker = icon != null
            ? new TextureRect
            {
                Texture = icon,
                // Job icons are 8x8: double them so they read.
                TextureScale = new Vector2(2, 2),
                Stretch = TextureRect.StretchMode.KeepCentered,
                MinSize = new Vector2(16, 16),
                VerticalAlignment = VAlignment.Center,
            }
            : new Control { MinSize = new Vector2(16, 16) };

        _label = new Label
        {
            Text = name,
            ClipText = true,
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
            FontColorOverride = canTalk ? Color.White : Color.Gray,
        };

        _count = new Label
        {
            Text = "-",
            StyleClasses = { StyleClass.LabelSubText },
            MinWidth = 18,
            Align = Label.AlignMode.Right,
            VerticalAlignment = VAlignment.Center,
        };

        _broken = new BrokenLinkIcon
        {
            MinSize = new Vector2(22, 16),
            VerticalAlignment = VAlignment.Center,
            Visible = false,
        };

        AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Horizontal,
            SeparationOverride = 4,
            // Room for the department colour strip drawn down the left edge.
            Margin = new Thickness(6, 1, 5, 1),
            Children = { _marker, _label, _count, _broken },
        });
    }

    private string TooltipText()
    {
        return _canTalk
            ? Loc.GetString("voice-channels-row-tooltip", ("channel", _name))
            : Loc.GetString("voice-channels-row-listen-only", ("channel", _name));
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);
        var color = Selected ? VoiceChannelsControl.Selected
            : _hovered && _canTalk ? VoiceChannelsControl.RowHover
            : VoiceChannelsControl.Row;
        handle.DrawRect(new UIBox2(Vector2.Zero, PixelSize), color);

        // The channel's colour, so a department's channels read as one even all in one list.
        var strip = _reachable ? _color : Color.Gray;
        handle.DrawRect(new UIBox2(0, 0, 3 * UIScale, PixelSize.Y), strip);
    }

    protected override void MouseEntered()
    {
        base.MouseEntered();
        _hovered = true;
    }

    protected override void MouseExited()
    {
        base.MouseExited();
        _hovered = false;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (args.Function != EngineKeyFunctions.UIClick || !_canTalk)
            return;

        Picked?.Invoke();
        args.Handle();
    }
}

/// <summary>
/// A chain link broken in two, in red: the channel can't reach its telecom server.
/// </summary>
public sealed class BrokenLinkIcon : Control
{
    private static readonly Color Red = Color.FromHex("#E04545");

    public BrokenLinkIcon()
    {
        ToolTip = Loc.GetString("voice-channels-unreachable");
        MouseFilter = MouseFilterMode.Pass;
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var scale = UIScale * 1.35f;
        var center = (Vector2) PixelSize / 2f;

        // Two half links, tilted, pulled apart.
        Link(handle, center + new Vector2(-4.5f, 1.5f) * scale, scale, -1);
        Link(handle, center + new Vector2(4.5f, -1.5f) * scale, scale, 1);

        // Little sparks in the gap.
        handle.DrawLine(center + new Vector2(-1, -4) * scale, center + new Vector2(0, -2) * scale, Red);
        handle.DrawLine(center + new Vector2(1, 4) * scale, center + new Vector2(0, 2) * scale, Red);
    }

    /// <summary>
    /// A U-shaped half of a chain link opening towards the gap (<paramref name="side"/> -1: opening right).
    /// </summary>
    private static void Link(DrawingHandleScreen handle, Vector2 at, float scale, int side)
    {
        var w = 4f * scale;
        var h = 2.5f * scale;
        var back = at + new Vector2(side * w / 2f, 0);
        var open = at - new Vector2(side * w / 2f, 0);

        // Top and bottom bars, and the closed end.
        for (var t = 0; t < 2; t++)
        {
            var offset = new Vector2(0, t);
            handle.DrawLine(new Vector2(open.X, at.Y - h) + offset, new Vector2(back.X, at.Y - h) + offset, Red);
            handle.DrawLine(new Vector2(open.X, at.Y + h) + offset, new Vector2(back.X, at.Y + h) + offset, Red);
        }

        handle.DrawLine(new Vector2(back.X, at.Y - h), new Vector2(back.X, at.Y + h), Red);
        handle.DrawLine(new Vector2(back.X + side, at.Y - h), new Vector2(back.X + side, at.Y + h), Red);
    }
}

/// <summary>
/// A headphones button: which ear hears the channel (sound waves on that side), or off (struck through).
/// </summary>
public sealed class EarModeButton : Control
{
    public VoiceEar Ear;
    public bool Selected;
    public bool Small;
    private bool _hovered;

    public event Action? Pressed;

    public EarModeButton(VoiceEar ear)
    {
        Ear = ear;
        MouseFilter = MouseFilterMode.Stop;
        MinSize = new Vector2(34, 24);
        HorizontalExpand = true;
        ToolTip = Loc.GetString(ear switch
        {
            VoiceEar.Left => "voice-channels-ear-left",
            VoiceEar.Right => "voice-channels-ear-right",
            VoiceEar.Off => "voice-channels-ear-off",
            _ => "voice-channels-ear-both",
        });
    }

    protected override void MouseEntered()
    {
        base.MouseEntered();
        _hovered = true;
    }

    protected override void MouseExited()
    {
        base.MouseExited();
        _hovered = false;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (args.Function != EngineKeyFunctions.UIClick)
            return;

        Pressed?.Invoke();
        args.Handle();
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        if (!Small)
        {
            var background = Selected ? VoiceChannelsControl.Selected
                : _hovered ? VoiceChannelsControl.RowHover
                : VoiceChannelsControl.Panel;
            handle.DrawRect(new UIBox2(Vector2.Zero, PixelSize), background);
        }

        var scale = UIScale * (Small ? 0.85f : 1.25f);
        var center = (Vector2) PixelSize / 2f;
        var color = Small && Ear == VoiceEar.Off ? Color.Gray : Color.White;
        if (_hovered && Small)
            color = Color.FromHex("#9FE09F");

        // Headband: a half circle over the head.
        var radius = 6f * scale;
        var headCenter = center + new Vector2(0, 1f * scale);
        Vector2? last = null;
        for (var i = 0; i <= 12; i++)
        {
            var angle = MathF.PI + MathF.PI * i / 12f;
            var point = headCenter + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius;
            if (last is { } from)
                Thick(handle, from, point, color, scale);
            last = point;
        }

        // Ear cups.
        var cup = new Vector2(2.5f, 5f) * scale;
        var leftCup = headCenter + new Vector2(-radius, 2f * scale);
        var rightCup = headCenter + new Vector2(radius, 2f * scale);
        handle.DrawRect(new UIBox2(leftCup - cup / 2f, leftCup + cup / 2f), color);
        handle.DrawRect(new UIBox2(rightCup - cup / 2f, rightCup + cup / 2f), color);

        // Sound waves beside the ears that hear it.
        if (Ear is VoiceEar.Left or VoiceEar.Both)
            Wave(handle, leftCup, -1, color, scale);
        if (Ear is VoiceEar.Right or VoiceEar.Both)
            Wave(handle, rightCup, 1, color, scale);

        if (Ear == VoiceEar.Off)
        {
            var off = Small ? Color.FromHex("#E04545") : color;
            Thick(handle, center + new Vector2(-6, 6) * scale, center + new Vector2(6, -6) * scale, off, scale);
        }
    }

    private static void Wave(DrawingHandleScreen handle, Vector2 cup, int side, Color color, float scale)
    {
        // A small bracket: ( or ).
        var x = cup.X + side * 4f * scale;
        var top = new Vector2(x, cup.Y - 3f * scale);
        var mid = new Vector2(x + side * 1.5f * scale, cup.Y);
        var bottom = new Vector2(x, cup.Y + 3f * scale);
        Thick(handle, top, mid, color, scale);
        Thick(handle, mid, bottom, color, scale);
    }

    private static void Thick(DrawingHandleScreen handle, Vector2 from, Vector2 to, Color color, float scale)
    {
        handle.DrawLine(from, to, color);
        if (scale >= 1f)
            handle.DrawLine(from + new Vector2(1, 0), to + new Vector2(1, 0), color);
    }
}

/// <summary>
/// A vertical volume bar (0-2, 1 = normal in the middle): drag or click to set.
/// </summary>
public sealed class VolumeBar : Control
{
    private float _value = 1f;

    public bool Grabbed { get; private set; }
    public bool Disabled;

    public float Value
    {
        get => _value;
        set => _value = Math.Clamp(value, 0f, 2f);
    }

    public event Action<float>? ValueChanged;

    public VolumeBar()
    {
        MouseFilter = MouseFilterMode.Stop;
    }

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);
        if (args.Function != EngineKeyFunctions.UIClick || Disabled)
            return;

        Grabbed = true;
        SetFrom(args.RelativePosition.Y);
        args.Handle();
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);
        if (args.Function == EngineKeyFunctions.UIClick)
            Grabbed = false;
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);
        if (Grabbed)
            SetFrom(args.RelativePosition.Y);
    }

    private void SetFrom(float y)
    {
        var fraction = 1f - Math.Clamp(y / Math.Max(1f, Size.Y), 0f, 1f);
        var value = fraction * 2f;
        // Snap to normal near the middle, so it's easy to get back.
        if (MathF.Abs(value - 1f) < 0.06f)
            value = 1f;

        Value = value;
        ValueChanged?.Invoke(Value);
    }

    protected override void Draw(DrawingHandleScreen handle)
    {
        base.Draw(handle);

        var size = (Vector2) PixelSize;
        var trackWidth = 4f * UIScale;
        var x = size.X / 2f;
        handle.DrawRect(new UIBox2(x - trackWidth / 2f, 0, x + trackWidth / 2f, size.Y), VoiceChannelsControl.Panel);

        var y = size.Y * (1f - _value / 2f);
        var fill = Disabled ? Color.FromHex("#3A3A44") : VoiceChannelsControl.Selected;
        handle.DrawRect(new UIBox2(x - trackWidth / 2f, y, x + trackWidth / 2f, size.Y), fill);

        // Normal volume mark.
        handle.DrawRect(new UIBox2(0, size.Y / 2f, size.X * 0.25f, size.Y / 2f + UIScale), Color.Gray);

        var knob = 4f * UIScale;
        handle.DrawRect(new UIBox2(0, y - knob, size.X, y + knob), Disabled ? Color.Gray : Color.FromHex("#D8D8D8"));
    }
}

/// <summary>
/// Shows the key bound to a voice function; click it and press a key to rebind it (Escape cancels). Saved like the
/// controls menu does.
/// </summary>
public sealed class KeyRebindButton : Button
{
    private readonly IInputManager _input;
    private readonly BoundKeyFunction _function;
    private bool _listening;

    public KeyRebindButton(IInputManager input, BoundKeyFunction function)
    {
        _input = input;
        _function = function;
        StyleClasses.Add(StyleClass.ButtonSmall);
        ToolTip = Loc.GetString("voice-channels-key-tooltip");
        OnPressed += _ => StartListening();
        UpdateText();
    }

    public void UpdateText()
    {
        var text = _listening
            ? Loc.GetString("voice-channels-key-press")
            : _input.TryGetKeyBinding(_function, out var binding)
                ? binding.GetKeyString()
                : Loc.GetString("voice-channels-key-unbound");
        if (Text != text)
            Text = text;
    }

    private void StartListening()
    {
        if (_listening)
            return;

        _listening = true;
        _input.FirstChanceOnKeyEvent += OnKey;
        UpdateText();
    }

    private void StopListening()
    {
        if (!_listening)
            return;

        _listening = false;
        _input.FirstChanceOnKeyEvent -= OnKey;
        UpdateText();
    }

    protected override void ExitedTree()
    {
        base.ExitedTree();
        StopListening();
    }

    private void OnKey(KeyEventArgs keyEvent, KeyEventType type)
    {
        keyEvent.Handle();
        if (type != KeyEventType.Up)
            return;

        var key = keyEvent.Key;
        if (key == Keyboard.Key.Escape)
        {
            StopListening();
            return;
        }

        // The click that opened this already went by; ignore mouse buttons so a stray click doesn't bind them.
        if (key is Keyboard.Key.MouseLeft or Keyboard.Key.MouseRight)
            return;

        var mods = new Keyboard.Key[3];
        var i = 0;
        if (keyEvent.Control && key != Keyboard.Key.Control)
            mods[i++] = Keyboard.Key.Control;
        if (keyEvent.Shift && key != Keyboard.Key.Shift)
            mods[i++] = Keyboard.Key.Shift;
        if (keyEvent.Alt && key != Keyboard.Key.Alt)
            mods[i++] = Keyboard.Key.Alt;

        foreach (var existing in new List<IKeyBinding>(_input.GetKeyBindings(_function)))
        {
            _input.RemoveBinding(existing);
        }

        _input.RegisterBinding(new KeyBindingRegistration
        {
            Function = _function,
            BaseKey = key,
            Mod1 = mods[0],
            Mod2 = mods[1],
            Mod3 = mods[2],
            Type = KeyBindingType.State,
        });
        _input.SaveToUserData();
        StopListening();
    }
}
