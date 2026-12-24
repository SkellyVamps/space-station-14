using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared.Voice.Components;

/// <summary>
/// A handheld radio with a frequency, a speaker volume and its own menu. Two handheld radios only hear each other on
/// the same frequency, for text and voice alike. Its talk key transmits through it while you hold or wear it.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VoiceHandheldRadioComponent : Component
{
    /// <summary>
    /// In tenths of MHz: 1459 is 145.9.
    /// </summary>
    [DataField, AutoNetworkedField]
    public int Frequency = DefaultFrequency;

    /// <summary>
    /// Speaker volume, 0-1. Above <see cref="TalkVolumeThreshold"/> the radio plays at talking range, otherwise at
    /// whispering range.
    /// </summary>
    [DataField, AutoNetworkedField]
    public float Volume = 0.5f;

    public const int MinFrequency = 1441;
    public const int MaxFrequency = 1489;
    public const int DefaultFrequency = 1459;
    public const float TalkVolumeThreshold = 0.2f;

    /// <summary>
    /// Whether the speaker carries like talking (true) or only like a whisper.
    /// </summary>
    public bool LoudSpeaker => Volume > TalkVolumeThreshold;

    public static string FormatFrequency(int frequency) => $"{frequency / 10}.{frequency % 10}";
}

[Serializable, NetSerializable]
public enum VoiceHandheldRadioUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class VoiceHandheldRadioFrequencyMessage(int frequency) : BoundUserInterfaceMessage
{
    public readonly int Frequency = frequency;
}

[Serializable, NetSerializable]
public sealed class VoiceHandheldRadioVolumeMessage(float volume) : BoundUserInterfaceMessage
{
    public readonly float Volume = volume;
}

[Serializable, NetSerializable]
public sealed class VoiceHandheldRadioMicrophoneMessage(bool enabled) : BoundUserInterfaceMessage
{
    public readonly bool Enabled = enabled;
}

[Serializable, NetSerializable]
public sealed class VoiceHandheldRadioSpeakerMessage(bool enabled) : BoundUserInterfaceMessage
{
    public readonly bool Enabled = enabled;
}
