using Content.Shared.Radio;
using Content.Shared.StatusIcon;
using Content.Shared.Voice;
using Content.Shared.Voice.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Client.Voice;

/// <summary>
/// How a channel looks in the voice UI: a radio channel, or a voice-only channel inside one (named after itself,
/// coloured like its radio channel, with its job icon if it has one).
/// </summary>
public readonly record struct VoiceChannelInfo(string Name, Color Color, SpriteSpecifier? Icon, bool VoiceOnly)
{
    public static VoiceChannelInfo Get(IPrototypeManager proto, string id)
    {
        if (proto.TryIndex<VoiceChannelPrototype>(id, out var voice))
        {
            var color = proto.TryIndex(voice.Parent, out var parent) ? parent.Color : Color.LightGray;
            // A job channel shows its job; the rest show their group's main job, like their radio channel.
            var icon = JobIcon(proto, voice.Icon) ?? RadioIcon(proto, voice.Parent.Id);
            return new VoiceChannelInfo(voice.LocalizedName, color, icon, true);
        }

        return proto.TryIndex<RadioChannelPrototype>(id, out var channel)
            ? new VoiceChannelInfo(channel.LocalizedName, channel.Color, RadioIcon(proto, id), false)
            : new VoiceChannelInfo(id, Color.LightGray, null, false);
    }

    private static SpriteSpecifier? RadioIcon(IPrototypeManager proto, string radioChannel)
    {
        return proto.TryIndex<VoiceRadioIconPrototype>(radioChannel, out var icon) ? JobIcon(proto, icon.Icon) : null;
    }

    private static SpriteSpecifier? JobIcon(IPrototypeManager proto, ProtoId<JobIconPrototype>? id)
    {
        return id is { } iconId && proto.TryIndex(iconId, out var jobIcon) ? jobIcon.Icon : null;
    }

    /// <summary>
    /// Whether the speaker can talk on <paramref name="id"/>: one of its radio channels or voice-only channels.
    /// </summary>
    public static bool CanTalkOn(VoiceSpeakerComponent speaker, string id)
    {
        return speaker.RadioChannels.Contains(new ProtoId<RadioChannelPrototype>(id))
               || speaker.VoiceChannels.Contains(new ProtoId<VoiceChannelPrototype>(id));
    }
}
