using Content.Shared.Radio;
using Content.Shared.Roles;
using Content.Shared.StatusIcon;
using Robust.Shared.Prototypes;

namespace Content.Shared.Voice;

/// <summary>
/// A voice-only channel inside a radio channel: a department's coordination or team channel, or one for a job. Only
/// people who can talk on <see cref="Parent"/> (and have one of <see cref="Jobs"/>, if set) can use it, and they hear
/// it while it's their primary or secondary channel. It goes through the same telecom server as its parent, so it
/// works exactly when the parent does.
/// </summary>
[Prototype]
public sealed partial class VoiceChannelPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    /// <summary>
    /// The radio channel it belongs to: you need a headset (or other radio) that can talk on it. (Not called
    /// "parent" in YAML: that's prototype inheritance.)
    /// </summary>
    [DataField("radioChannel", required: true)]
    public ProtoId<RadioChannelPrototype> Parent;

    /// <summary>
    /// Only these jobs can use it. Empty: everyone who can talk on <see cref="Parent"/>.
    /// </summary>
    [DataField]
    public List<ProtoId<JobPrototype>> Jobs = new();

    /// <summary>
    /// Shown next to the name instead of the channel colour (job channels show their job's icon).
    /// </summary>
    [DataField]
    public ProtoId<JobIconPrototype>? Icon;

    /// <summary>
    /// Position under its radio channel in the menu, lowest first.
    /// </summary>
    [DataField]
    public int Order;

    [ViewVariables]
    public string LocalizedName => Loc.GetString(Name);
}

/// <summary>
/// The icon a radio channel shows in Headset channels: its group's main job (Command the captain's star, Security the
/// security officer...). Its voice channels without their own icon show it too. The id is the radio channel's id.
/// </summary>
[Prototype]
public sealed partial class VoiceRadioIconPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public ProtoId<JobIconPrototype> Icon;
}
