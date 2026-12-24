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
            SpriteSpecifier? icon = voice.Icon is { } iconId && proto.TryIndex(iconId, out var jobIcon)
                ? jobIcon.Icon
                : null;
            return new VoiceChannelInfo(voice.LocalizedName, color, icon, true);
        }

        return proto.TryIndex<RadioChannelPrototype>(id, out var channel)
            ? new VoiceChannelInfo(channel.LocalizedName, channel.Color, null, false)
            : new VoiceChannelInfo(id, Color.LightGray, null, false);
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
