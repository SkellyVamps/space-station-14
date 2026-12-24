using Content.Shared.DoAfter;
using Content.Shared.Inventory;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.Voice;

/// <summary>
/// Raised on a speaker (and relayed to worn equipment) to collect everything that modifies their voice.
/// Status effects, implants or traits can subscribe to add their own filters.
/// </summary>
public sealed class VoiceModifiersEvent : EntityEventArgs, IInventoryRelayEvent
{
    public SlotFlags TargetSlots => SlotFlags.WITHOUT_POCKET;

    /// <summary>
    /// Only collect the body's own voice (species, implants), ignoring equipment, disguises and status.
    /// Used when recording someone's voice for impersonation.
    /// </summary>
    public bool InnateOnly;

    /// <summary>
    /// Summed offsets added to the base profile.
    /// </summary>
    public VoiceProfile ProfileOffset;

    /// <summary>
    /// If set, replaces the character's own base profile (disguises, impersonation).
    /// Highest priority wins.
    /// </summary>
    public VoiceProfile? ProfileOverride;

    public int OverridePriority = int.MinValue;

    /// <summary>
    /// Filters from the speaker's own body (species, implants, status effects). Replaced by
    /// <see cref="FilterOverride"/> when impersonating someone else.
    /// </summary>
    public List<ProtoId<VoiceFilterPrototype>> InnateFilters = new();

    /// <summary>
    /// Filters from things in front of the mouth: masks, helmets, voice boxes. Always applied.
    /// </summary>
    public List<ProtoId<VoiceFilterPrototype>> Filters = new();

    /// <summary>
    /// Set by an override that also replaces innate filters (impersonating another species' voice).
    /// </summary>
    public List<ProtoId<VoiceFilterPrototype>>? FilterOverride;

    public void Override(VoiceProfile profile, int priority, List<ProtoId<VoiceFilterPrototype>>? filters = null)
    {
        if (priority < OverridePriority)
            return;

        ProfileOverride = profile;
        OverridePriority = priority;
        FilterOverride = filters;
    }
}

/// <summary>
/// Raised on a listener (and relayed to worn equipment) to find out how well they hear local voice.
/// </summary>
public sealed class VoiceHearingEvent : EntityEventArgs, IInventoryRelayEvent
{
    public SlotFlags TargetSlots => SlotFlags.WITHOUT_POCKET;

    public float Gain = 1f;

    /// <summary>
    /// Combined muffling, 0-1. Use <see cref="AddMuffle"/>.
    /// </summary>
    public float Muffle;

    public bool Deaf;

    public void AddMuffle(float amount)
    {
        Muffle = 1f - (1f - Muffle) * (1f - Math.Clamp(amount, 0f, 1f));
    }
}

/// <summary>
/// Client asks the server to locally mute or change the volume of the player controlling an entity. The server keeps
/// this per account, so it persists across that player's bodies, and simply stops sending their voice when muted.
/// The client never learns who the player is.
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceSetPlayerVolumeEvent(NetEntity target, float volume) : EntityEventArgs
{
    public NetEntity Target = target;

    /// <summary>
    /// 0 mutes; 1 is normal; up to 2.
    /// </summary>
    public float Volume = volume;
}

/// <summary>
/// Server tells the client its per-player volume settings changed for an entity, so UI can reflect it.
/// </summary>
[Serializable, NetSerializable]
public sealed class VoicePlayerVolumeChangedEvent(NetEntity target, float volume) : EntityEventArgs
{
    public NetEntity Target = target;
    public float Volume = volume;
}

/// <summary>
/// Server tells a client whether it is voice muted by an admin, so the UI can explain why it can't talk.
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceAdminMuteStateEvent(bool muted, TimeSpan? remaining) : EntityEventArgs
{
    public bool Muted = muted;

    /// <summary>
    /// How long the mute still lasts, or null if until lifted. (Not a time: client and server clocks differ.)
    /// </summary>
    public TimeSpan? Remaining = remaining;
}

/// <summary>
/// Recording someone's voice into a <see cref="Components.VoiceImpersonatorComponent"/>.
/// </summary>
[Serializable, NetSerializable]
public sealed partial class VoiceSampleDoAfterEvent : SimpleDoAfterEvent;

/// <summary>
/// Client tells the server which radio channels it doesn't want to hear voice on. The server stops sending radio
/// voice on those channels to this player. Text radio is unaffected.
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceSetRadioMutedChannelsEvent(List<string> channels) : EntityEventArgs
{
    public List<string> Channels = channels;
}

/// <summary>
/// Raised on a speaker to find out whether anyone can understand what they say. When not, their voice is never sent
/// to anyone and their creature's speech sound plays instead, matching what text chat does with them.
/// </summary>
[ByRefEvent]
public record struct VoiceIntelligibilityEvent(bool Unintelligible = false);

/// <summary>
/// How far a player's voice carries: whispering for the people right next to you, shouting across a room.
/// </summary>
public enum VoiceRangeMode : byte
{
    Whisper = 0,
    Talk = 1,
    Shout = 2,
}

/// <summary>
/// Client to server: the player switched between whispering, talking and shouting.
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceSetRangeEvent(VoiceRangeMode mode) : EntityEventArgs
{
    public VoiceRangeMode Mode = mode;
}

/// <summary>
/// Client to server: give me a link to connect the voice webpage (or the standalone voice app) as my microphone.
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceExternalLinkRequestEvent : EntityEventArgs;

/// <summary>
/// Server to client: where the voice webpage is, and the code that ties it to this player. The page reads the code
/// from the link; the standalone app can be given the whole link or just the code.
/// </summary>
/// <param name="baseUrl">The server's public web address, or null if not configured: the client then uses the address
/// it connected to.</param>
[Serializable, NetSerializable]
public sealed class VoiceExternalLinkEvent(string? baseUrl, string code) : EntityEventArgs
{
    public string? BaseUrl = baseUrl;
    public string Code = code;
}

/// <summary>
/// Client to server: forget the voice webpage / app connection and go back to the game's own microphone.
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceExternalDisconnectEvent : EntityEventArgs;

/// <summary>
/// Server to client: whether a voice webpage or app is connected as this player's microphone, and whether it's sending
/// voice right now (and how loud, 0-255, for the speaking indicators).
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceExternalStatusEvent(bool connected, string? kind, bool talking, byte level) : EntityEventArgs
{
    public bool Connected = connected;

    /// <summary>
    /// "web" or "app".
    /// </summary>
    public string? Kind = kind;

    public bool Talking = talking;
    public byte Level = level;
}

/// <summary>
/// Client to server: what the player's talk keys are doing, while their microphone is a voice webpage or app. The
/// server only lets that audio through accordingly. Sent when it changes.
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceExternalKeyEvent : EntityEventArgs
{
    /// <summary>
    /// A talk key (or an intercom's button) is held, and the player may talk.
    /// </summary>
    public bool Keyed;

    /// <summary>
    /// Voice activation: talk whenever louder than <see cref="ActivationThreshold"/>, without holding a key.
    /// </summary>
    public bool VoiceActivation;

    public float ActivationThreshold;
    public int ActivationReleaseMs;

    public bool Radio;
    public string? RadioChannel;
    public NetEntity? Device;

    public bool SameAs(VoiceExternalKeyEvent? other)
    {
        return other != null
               && Keyed == other.Keyed
               && VoiceActivation == other.VoiceActivation
               && Math.Abs(ActivationThreshold - other.ActivationThreshold) < 0.01f
               && ActivationReleaseMs == other.ActivationReleaseMs
               && Radio == other.Radio
               && RadioChannel == other.RadioChannel
               && Device == other.Device;
    }
}

/// <summary>
/// Client to server: play my voice webpage / app microphone back to me (and nobody else) through my voice, or through
/// <see cref="Profile"/> and <see cref="Filters"/> when previewing a character. Stop with <see cref="Enabled"/> false.
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceExternalTestEvent(bool enabled, VoiceProfile? profile, List<ProtoId<VoiceFilterPrototype>>? filters)
    : EntityEventArgs
{
    public bool Enabled = enabled;
    public VoiceProfile? Profile = profile;
    public List<ProtoId<VoiceFilterPrototype>>? Filters = filters;
}

/// <summary>
/// Client asks how many people listen on each radio channel, for the Headset channels menu. Sent every few seconds
/// while that menu is open.
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceRequestChannelCountsEvent : EntityEventArgs;

/// <summary>
/// How many players can hear each radio channel right now (with a headset or other radio, and not muted).
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceChannelCountsEvent(Dictionary<string, int> counts, List<string> unreachable) : EntityEventArgs
{
    /// <summary>
    /// For a radio channel, how many can hear it; for a voice channel, how many have it as primary or secondary.
    /// </summary>
    public Dictionary<string, int> Counts = counts;

    /// <summary>
    /// The asking player's channels that can't reach a telecom server right now (none on this station, or unpowered),
    /// so nobody would hear them.
    /// </summary>
    public List<string> Unreachable = unreachable;
}

/// <summary>
/// Client tells the server its primary and secondary channels, so it hears the voice-only channels it's tuned to.
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceSetTunedChannelsEvent(List<string> channels) : EntityEventArgs
{
    public List<string> Channels = channels;
}

/// <summary>
/// Server tells a player to open their Headset channels menu: they used their headset.
/// </summary>
[Serializable, NetSerializable]
public sealed class VoiceOpenChannelsMenuEvent : EntityEventArgs;
