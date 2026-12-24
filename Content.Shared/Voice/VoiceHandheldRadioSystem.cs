using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Radio.EntitySystems;
using Content.Shared.Voice.Components;

namespace Content.Shared.Voice;

/// <summary>
/// Handheld radios: their menu (frequency, volume, microphone, speaker), and frequencies keeping radios apart.
/// </summary>
public sealed partial class VoiceHandheldRadioSystem : EntitySystem
{
    [Dependency] private SharedRadioDeviceSystem _radioDevice = default!;

    public override void Initialize()
    {
        base.Initialize();

        Subs.BuiEvents<VoiceHandheldRadioComponent>(VoiceHandheldRadioUiKey.Key, subs =>
        {
            subs.Event<VoiceHandheldRadioFrequencyMessage>(OnFrequency);
            subs.Event<VoiceHandheldRadioVolumeMessage>(OnVolume);
            subs.Event<VoiceHandheldRadioMicrophoneMessage>(OnMicrophone);
            subs.Event<VoiceHandheldRadioSpeakerMessage>(OnSpeaker);
        });

        SubscribeLocalEvent<RadioReceiveAttemptEvent>(OnReceiveAttempt);
    }

    private void OnFrequency(Entity<VoiceHandheldRadioComponent> ent, ref VoiceHandheldRadioFrequencyMessage args)
    {
        SetFrequency(ent, args.Frequency);
    }

    private void OnVolume(Entity<VoiceHandheldRadioComponent> ent, ref VoiceHandheldRadioVolumeMessage args)
    {
        if (!float.IsFinite(args.Volume))
            return;

        var volume = MathF.Round(Math.Clamp(args.Volume, 0f, 1f), 2);
        if (MathF.Abs(volume - ent.Comp.Volume) < 0.001f)
            return;

        ent.Comp.Volume = volume;
        Dirty(ent);
    }

    private void OnMicrophone(Entity<VoiceHandheldRadioComponent> ent, ref VoiceHandheldRadioMicrophoneMessage args)
    {
        if (TryComp(ent, out RadioMicrophoneComponent? mic) && mic.Enabled != args.Enabled)
            _radioDevice.SetMicrophoneEnabled((ent.Owner, mic), args.Actor, args.Enabled);
    }

    private void OnSpeaker(Entity<VoiceHandheldRadioComponent> ent, ref VoiceHandheldRadioSpeakerMessage args)
    {
        if (TryComp(ent, out RadioSpeakerComponent? speaker) && speaker.Enabled != args.Enabled)
            _radioDevice.SetSpeakerEnabled((ent.Owner, speaker), args.Actor, args.Enabled);
    }

    public void SetFrequency(Entity<VoiceHandheldRadioComponent> ent, int frequency)
    {
        frequency = Math.Clamp(frequency, VoiceHandheldRadioComponent.MinFrequency, VoiceHandheldRadioComponent.MaxFrequency);
        if (ent.Comp.Frequency == frequency)
            return;

        ent.Comp.Frequency = frequency;
        Dirty(ent);
    }

    /// <summary>
    /// A handheld radio only hears another handheld radio on its own frequency. Receivers without one (an intercom,
    /// a borg's built-in radio) hear every frequency of the channel, as before.
    /// </summary>
    private void OnReceiveAttempt(ref RadioReceiveAttemptEvent args)
    {
        if (args.Cancelled
            || !TryComp(args.RadioSource, out VoiceHandheldRadioComponent? source)
            || !TryComp(args.RadioReceiver, out VoiceHandheldRadioComponent? receiver))
        {
            return;
        }

        if (source.Frequency != receiver.Frequency)
            args.Cancelled = true;
    }
}
