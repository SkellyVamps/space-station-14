using System.Numerics;
using Content.Client.Stylesheets;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Input;

namespace Content.Client.Voice;

/// <summary>
/// One line of the voice panel: someone being heard, or ourselves.
/// </summary>
/// <param name="Key">Stays the same while it's the same person heard the same way, so their card is kept.</param>
/// <param name="Route">How they're heard (channel name...), or null when in person.</param>
/// <param name="Level">How loud they are right now, 0-1.</param>
public readonly record struct VoicePanelSpeaker(string Key, string Name, string? Route, Color Color, float Level,
    bool Talking);

/// <summary>
/// Small HUD panel the player can drag anywhere: a card for everyone talking right now (nearby, on the radio, through
/// an intercom, and yourself) with a live waveform. Channels and other settings are in the Headset channels PDA
/// program (<see cref="VoiceChannelsControl"/>).
/// </summary>
/// <remarks>
/// Deliberately not a <see cref="BaseWindow"/>: windows are closed by Escape and "close all windows", and this panel is
/// part of the HUD.
/// </remarks>
public sealed class VoiceRadioPanel : Control
{
    private const float PanelWidth = 230f;
    private const int MaxCards = 8;

    private readonly BoxContainer _speakers;
    private readonly Dictionary<string, VoiceSpeakerCard> _cards = new();
    private readonly HashSet<string> _seen = new();
    private readonly List<VoiceSpeakerCard> _expired = new();

    /// <summary>
    /// The player dropped the panel somewhere new.
    /// </summary>
    public event Action<Vector2>? Moved;

    public VoiceRadioPanel()
    {
        MouseFilter = MouseFilterMode.Stop;
        MinWidth = PanelWidth;

        var background = new StyleBoxFlat
        {
            BackgroundColor = Color.FromHex("#0E0E12").WithAlpha(0.88f),
        };
        background.SetContentMarginOverride(StyleBox.Margin.All, 5);

        var header = new Label
        {
            Text = Loc.GetString("voice-radio-panel-title"),
            StyleClasses = { StyleClass.LabelKeyText },
            ToolTip = Loc.GetString("voice-radio-panel-title-tooltip"),
        };

        _speakers = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 2,
            Margin = new Thickness(0, 2, 0, 0),
        };

        // A slim header to grab it by, then the cards, each on its own dark strip.
        AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            Children =
            {
                new PanelContainer { PanelOverride = background, Children = { header } },
                _speakers,
            },
        });
    }

    /// <summary>
    /// Shows who is talking right now. Cards of people who stopped stay a moment and fade out.
    /// </summary>
    public void UpdateSpeakers(List<VoicePanelSpeaker> speakers, float frameTime)
    {
        _seen.Clear();
        foreach (var speaker in speakers)
        {
            if (!_cards.TryGetValue(speaker.Key, out var card))
            {
                if (_cards.Count >= MaxCards)
                    continue;

                card = new VoiceSpeakerCard(speaker.Key);
                _cards[speaker.Key] = card;
                _speakers.AddChild(card);
            }

            _seen.Add(speaker.Key);
            card.Update(frameTime, speaker.Talking, speaker.Level, speaker.Name, speaker.Route, speaker.Color);
        }

        // Gone from the list (stream ended): let the card fade out on its own.
        foreach (var (key, card) in _cards)
        {
            if (!_seen.Contains(key))
                card.Fade(frameTime);

            if (card.Expired)
                _expired.Add(card);
        }

        foreach (var card in _expired)
        {
            _cards.Remove(card.Key);
            card.Orphan();
        }

        _expired.Clear();
    }

    #region Dragging

    // Drag from anywhere.
    private bool _dragging;
    private Vector2 _dragOffset;

    public bool IsOpen => Parent != null;

    protected override void KeyBindDown(GUIBoundKeyEventArgs args)
    {
        base.KeyBindDown(args);

        if (args.Function != EngineKeyFunctions.UIClick || Parent == null)
            return;

        _dragging = true;
        _dragOffset = args.PointerLocation.Position / UIScale - Position;
        args.Handle();
    }

    protected override void KeyBindUp(GUIBoundKeyEventArgs args)
    {
        base.KeyBindUp(args);

        if (args.Function != EngineKeyFunctions.UIClick || !_dragging)
            return;

        _dragging = false;
        Moved?.Invoke(Position);
    }

    protected override void MouseMove(GUIMouseMoveEventArgs args)
    {
        base.MouseMove(args);

        if (!_dragging || Parent == null)
            return;

        var position = args.GlobalPosition - _dragOffset;
        position = Vector2.Clamp(position, Vector2.Zero, Vector2.Max(Vector2.Zero, Parent.Size - Size));
        LayoutContainer.SetPosition(this, position);
    }

    #endregion
}
