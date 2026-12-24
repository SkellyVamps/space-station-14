using System.Numerics;
using Content.Client.Stylesheets;
using Content.Shared.Input;
using Content.Shared.Radio.Components;
using Content.Shared.Voice.Components;
using Robust.Client.Input;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Client.UserInterface.CustomControls;
using Robust.Shared.Timing;

namespace Content.Client.Voice;

/// <summary>
/// A handheld radio's menu: frequency, microphone, speaker, volume, and its talk key.
/// </summary>
public sealed class VoiceHandheldRadioBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private VoiceHandheldRadioWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<VoiceHandheldRadioWindow>();
        _window.Setup(EntMan, Owner);
        _window.FrequencyChanged += frequency => SendPredictedMessage(new VoiceHandheldRadioFrequencyMessage(frequency));
        _window.VolumeChanged += volume => SendPredictedMessage(new VoiceHandheldRadioVolumeMessage(volume));
        _window.MicrophoneToggled += enabled => SendPredictedMessage(new VoiceHandheldRadioMicrophoneMessage(enabled));
        _window.SpeakerToggled += enabled => SendPredictedMessage(new VoiceHandheldRadioSpeakerMessage(enabled));
    }
}

public sealed partial class VoiceHandheldRadioWindow : DefaultWindow
{
    [Dependency] private IInputManager _input = default!;

    private IEntityManager? _entMan;
    private EntityUid _radio;

    private readonly Label _frequency;
    private readonly Button _microphone;
    private readonly Button _speaker;
    private readonly Slider _volume;
    private readonly Label _volumeLabel;
    private readonly KeyRebindButton _key;

    public event Action<int>? FrequencyChanged;
    public event Action<float>? VolumeChanged;
    public event Action<bool>? MicrophoneToggled;
    public event Action<bool>? SpeakerToggled;

    public VoiceHandheldRadioWindow()
    {
        IoCManager.InjectDependencies(this);
        Title = Loc.GetString("voice-handheld-title");
        MinSize = new Vector2(360, 0);

        _frequency = new Label
        {
            StyleClasses = { StyleClass.LabelHeading },
            MinWidth = 80,
            Align = Label.AlignMode.Center,
            VerticalAlignment = VAlignment.Center,
        };

        Button Step(string text, int step)
        {
            var button = new Button { Text = text, MinWidth = 42 };
            button.OnPressed += _ => Retune(step);
            return button;
        }

        _microphone = new Button { ToggleMode = true, HorizontalExpand = true };
        _microphone.OnToggled += args => MicrophoneToggled?.Invoke(args.Pressed);
        _speaker = new Button { ToggleMode = true, HorizontalExpand = true };
        _speaker.OnToggled += args => SpeakerToggled?.Invoke(args.Pressed);

        _volume = new Slider
        {
            MinValue = 0,
            MaxValue = 100,
            Rounded = true,
            HorizontalExpand = true,
            VerticalAlignment = VAlignment.Center,
        };
        _volume.OnValueChanged += range =>
        {
            UpdateVolumeLabel(range.Value / 100f);
            VolumeChanged?.Invoke(range.Value / 100f);
        };
        _volumeLabel = new Label { StyleClasses = { StyleClass.LabelSubText } };

        _key = new KeyRebindButton(_input, ContentKeyFunctions.VoiceHandheldPushToTalk)
        {
            HorizontalAlignment = HAlignment.Left,
        };

        Contents.AddChild(new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            SeparationOverride = 6,
            Children =
            {
                new Label { Text = Loc.GetString("voice-handheld-frequency") },
                new BoxContainer
                {
                    Orientation = BoxContainer.LayoutOrientation.Horizontal,
                    HorizontalAlignment = HAlignment.Center,
                    SeparationOverride = 4,
                    Children =
                    {
                        Step("-1", -10),
                        Step("-0.1", -1),
                        _frequency,
                        Step("+0.1", 1),
                        Step("+1", 10),
                    },
                },
                new BoxContainer
                {
                    Orientation = BoxContainer.LayoutOrientation.Horizontal,
                    SeparationOverride = 4,
                    Children = { _microphone, _speaker },
                },
                new BoxContainer
                {
                    Orientation = BoxContainer.LayoutOrientation.Horizontal,
                    SeparationOverride = 6,
                    Children =
                    {
                        new Label { Text = Loc.GetString("voice-handheld-volume"), VerticalAlignment = VAlignment.Center },
                        _volume,
                    },
                },
                _volumeLabel,
                new BoxContainer
                {
                    Orientation = BoxContainer.LayoutOrientation.Horizontal,
                    SeparationOverride = 6,
                    Children =
                    {
                        new Label { Text = Loc.GetString("voice-handheld-key"), VerticalAlignment = VAlignment.Center },
                        _key,
                    },
                },
                new Label
                {
                    Text = Loc.GetString("voice-handheld-hint"),
                    StyleClasses = { StyleClass.LabelSubText },
                    ClipText = false,
                },
            },
        });
    }

    public void Setup(IEntityManager entMan, EntityUid radio)
    {
        _entMan = entMan;
        _radio = radio;
        Refresh(force: true);
    }

    private void Retune(int step)
    {
        if (_entMan?.TryGetComponent(_radio, out VoiceHandheldRadioComponent? radio) != true)
            return;

        var frequency = Math.Clamp(radio!.Frequency + step,
            VoiceHandheldRadioComponent.MinFrequency, VoiceHandheldRadioComponent.MaxFrequency);
        FrequencyChanged?.Invoke(frequency);
    }

    protected override void FrameUpdate(FrameEventArgs args)
    {
        base.FrameUpdate(args);
        Refresh(force: false);
    }

    private void Refresh(bool force)
    {
        if (_entMan == null || !_entMan.TryGetComponent(_radio, out VoiceHandheldRadioComponent? radio))
            return;

        var frequency = VoiceHandheldRadioComponent.FormatFrequency(radio.Frequency);
        if (_frequency.Text != frequency)
            _frequency.Text = frequency;

        var micOn = _entMan.TryGetComponent(_radio, out RadioMicrophoneComponent? mic) && mic.Enabled;
        _microphone.Pressed = micOn;
        _microphone.Text = Loc.GetString(micOn ? "voice-handheld-mic-on" : "voice-handheld-mic-off");
        _microphone.ToolTip = Loc.GetString("voice-handheld-mic-tooltip");

        var speakerOn = _entMan.TryGetComponent(_radio, out RadioSpeakerComponent? speaker) && speaker.Enabled;
        _speaker.Pressed = speakerOn;
        _speaker.Text = Loc.GetString(speakerOn ? "voice-handheld-speaker-on" : "voice-handheld-speaker-off");

        if (force || !_volume.Grabbed)
        {
            _volume.SetValueWithoutEvent(MathF.Round(radio.Volume * 100f));
            UpdateVolumeLabel(radio.Volume);
        }

        _key.UpdateText();
    }

    private void UpdateVolumeLabel(float volume)
    {
        _volumeLabel.Text = Loc.GetString(volume > VoiceHandheldRadioComponent.TalkVolumeThreshold
                ? "voice-handheld-volume-talk"
                : "voice-handheld-volume-whisper",
            ("percent", (int) MathF.Round(volume * 100f)));
    }
}
