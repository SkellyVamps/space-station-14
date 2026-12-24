using Content.Shared.ActionBlocker;
using Content.Shared.CCVar;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Interaction.Events;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Voice;
using Content.Shared.Voice.Components;
using Robust.Server.Player;
using Robust.Shared.Configuration;
using Robust.Shared.Enums;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Server.Voice;

/// <summary>
/// Server side of the Headset channels menu (the voice PDA program): using the headset you wear opens it, and while it's
/// open it shows how many people listen on each channel.
/// </summary>
public sealed partial class VoiceChannelsMenuSystem : EntitySystem
{
    [Dependency] private ActionBlockerSystem _blocker = default!;
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _players = default!;
    [Dependency] private SharedHandsSystem _hands = default!;
    [Dependency] private VoiceSystem _voice = default!;
    [Dependency] private VoiceRadioSystem _radio = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    /// <summary>
    /// A client asking more often than this gets the counts it already has.
    /// </summary>
    private static readonly TimeSpan MinRequestInterval = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Counting walks every player, so it's done at most this often and shared by everyone asking.
    /// </summary>
    private static readonly TimeSpan CountInterval = TimeSpan.FromSeconds(1);

    private readonly Dictionary<NetUserId, TimeSpan> _lastRequest = new();
    private readonly Dictionary<string, int> _counts = new();
    private TimeSpan? _countedAt;
    private bool _enabled;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<HeadsetComponent, ActivateInWorldEvent>(OnActivate);
        SubscribeNetworkEvent<VoiceRequestChannelCountsEvent>(OnRequestCounts);

        _players.PlayerStatusChanged += OnPlayerStatusChanged;
        Subs.CVar(_cfg, CCVars.VoiceEnabled, v => _enabled = v, true);
    }

    public override void Shutdown()
    {
        base.Shutdown();
        _players.PlayerStatusChanged -= OnPlayerStatusChanged;
    }

    private void OnPlayerStatusChanged(object? sender, SessionStatusEventArgs e)
    {
        if (e.NewStatus == SessionStatus.Disconnected)
            _lastRequest.Remove(e.Session.UserId);
    }

    #region Opening from the headset

    /// <summary>
    /// Only the headset on your ears opens the menu. One in your hand is put on instead, like any clothing, so that
    /// headsets can be swapped quickly. (The use in hand key does that by itself: don't handle it here.)
    /// </summary>
    private void OnActivate(Entity<HeadsetComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex)
            return;

        // Only your own headset: one on a table is picked up as usual, and one in a pocket is just carried.
        if (Transform(ent.Owner).ParentUid != args.User)
            return;

        if (ent.Comp.IsEquipped)
        {
            args.Handled = TryOpenMenu(args.User);
            return;
        }

        if (!_hands.IsHolding(args.User, ent.Owner) || !_blocker.CanUseHeldEntity(args.User, ent.Owner))
            return;

        // The event and not UseInHandInteraction, which comes back here when nothing handles it.
        var use = new UseInHandEvent(args.User);
        RaiseLocalEvent(ent.Owner, use, true);
        args.Handled = use.Handled;
    }

    /// <summary>
    /// Opens <paramref name="user"/>'s Headset channels menu on their screen.
    /// </summary>
    public bool TryOpenMenu(EntityUid user)
    {
        if (!_enabled || !TryComp(user, out ActorComponent? actor))
            return false;

        RaiseNetworkEvent(new VoiceOpenChannelsMenuEvent(), actor.PlayerSession);
        return true;
    }

    #endregion

    #region Listener counts

    private void OnRequestCounts(VoiceRequestChannelCountsEvent ev, EntitySessionEventArgs args)
    {
        var now = _timing.RealTime;
        var user = args.SenderSession.UserId;
        if (_lastRequest.TryGetValue(user, out var last) && now - last < MinRequestInterval)
            return;

        _lastRequest[user] = now;

        if (_countedAt is not { } counted || now - counted >= CountInterval)
        {
            _countedAt = now;
            CountListeners(_counts);
        }

        var unreachable = new List<string>();
        if (args.SenderSession.AttachedEntity is { } entity)
            GetUnreachable(entity, unreachable);

        RaiseNetworkEvent(new VoiceChannelCountsEvent(new Dictionary<string, int>(_counts), unreachable),
            args.SenderSession);
    }

    /// <summary>
    /// How many players can hear each radio channel: in game, with a radio that receives it, and not muting it.
    /// Observers hear everything and aren't counted.
    /// </summary>
    public void CountListeners(Dictionary<string, int> counts)
    {
        counts.Clear();
        foreach (var session in _players.Sessions)
        {
            if (session.Status != SessionStatus.InGame
                || session.AttachedEntity is not { } entity
                || !TryComp(entity, out VoiceSpeakerComponent? speaker)
                || speaker.Ghost)
            {
                continue;
            }

            foreach (var channel in speaker.ListenChannels)
            {
                if (_voice.IsRadioChannelMuted(session.UserId, channel.Id))
                    continue;

                counts[channel.Id] = counts.GetValueOrDefault(channel.Id) + 1;
            }

            // A voice-only channel counts the people in it: allowed, and with it as primary or secondary.
            foreach (var channel in speaker.VoiceChannels)
            {
                if (_voice.IsTunedTo(session.UserId, channel.Id) && !_voice.IsRadioChannelMuted(session.UserId, channel.Id))
                    counts[channel.Id] = counts.GetValueOrDefault(channel.Id) + 1;
            }
        }
    }

    /// <summary>
    /// The channels in <paramref name="entity"/>'s menu that can't reach a telecom server right now, so nobody would
    /// hear them (and they can't hear anyone). A voice-only channel works exactly when its radio channel does.
    /// </summary>
    public void GetUnreachable(EntityUid entity, List<string> output)
    {
        output.Clear();
        if (!TryComp(entity, out VoiceSpeakerComponent? speaker))
            return;

        var checkedChannels = new Dictionary<string, bool>();
        bool Reachable(ProtoId<RadioChannelPrototype> channel)
        {
            if (!checkedChannels.TryGetValue(channel.Id, out var reachable))
            {
                reachable = _radio.IsReachable(entity, channel);
                checkedChannels[channel.Id] = reachable;
            }

            return reachable;
        }

        foreach (var channel in speaker.ListenChannels)
        {
            if (!Reachable(channel))
                output.Add(channel.Id);
        }

        foreach (var channel in speaker.RadioChannels)
        {
            if (!Reachable(channel) && !output.Contains(channel.Id))
                output.Add(channel.Id);
        }

        foreach (var channel in speaker.VoiceChannels)
        {
            if (_proto.TryIndex(channel, out var proto) && !Reachable(proto.Parent))
                output.Add(channel.Id);
        }
    }

    #endregion
}
