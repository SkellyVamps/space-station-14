using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Content.Client.Voice;
using Content.IntegrationTests.Fixtures;
using Content.Server.Atmos.EntitySystems;
using Content.Server.Radio.EntitySystems;
using Content.Server.Voice;
using Content.Server.Voice.Transcription;
using Content.Server.Voice.External;
using Content.Shared.Voice.Codecs;
using System.Threading;
using Content.Shared.CCVar;
using Content.Shared.Atmos;
using Content.Shared.Atmos.Components;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Players;
using Content.Shared.Radio;
using Content.Shared.Radio.Components;
using Content.Shared.Speech.EntitySystems;
using Content.Shared.Voice;
using Content.Shared.Voice.Components;
using Content.Shared.VoiceMask;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Network;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Voice;

/// <summary>
/// End-to-end voice routing: a dummy player "talks", the real client should (or should not) receive it.
/// Also covers packet validation through the real network and equipment-driven voice changes.
/// </summary>
[TestFixture]
[TestOf(typeof(VoiceSystem))]
public sealed class VoiceRoutingTest : GameTest
{
    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: VoiceTestRadioMob
  parent: MobHuman
  components:
  - type: IntrinsicRadioTransmitter
    channels: [ Common ]
  - type: IntrinsicRadioReceiver
  - type: ActiveRadio
    channels: [ Common ]
  - type: TelecomExempt

- type: entity
  id: VoiceTestHandheldTalker
  parent: MobHuman
  components:
  - type: IntrinsicRadioTransmitter
    channels: [ Handheld ]
  - type: TelecomExempt

- type: entity
  id: VoiceTestHandheldListener
  parent: VoiceTestHandheldTalker
  components:
  - type: IntrinsicRadioReceiver
  - type: ActiveRadio
    channels: [ Handheld ]

- type: entity
  id: VoiceTestIntercom
  components:
  - type: Intercom
    requiresPower: false
    currentChannel: Common
    supportedChannels: [ Common ]
  - type: RadioSpeaker
    channels: [ Common ]
  - type: TelecomExempt
  - type: UserInterface
    interfaces:
      enum.IntercomUiKey.Key:
        type: IntercomBoundUserInterface

- type: entity
  id: VoiceTestWallIntercom
  components:
  - type: Transform
    anchored: true
  - type: WallMount
  - type: Sprite
    sprite: Structures/Wallmounts/intercom.rsi
    state: base
  - type: Intercom
    requiresPower: false
    currentChannel: Handheld
    supportedChannels: [ Handheld ]
  - type: RadioSpeaker
    channels: [ Handheld ]
  - type: TelecomExempt
";

    public override PoolSettings PoolSettings => new() { DummyTicker = false, Connected = true, Dirty = true };

    private EntityUid _map;
    private Entity<MapGridComponent> _grid;
    private ICommonSession _clientSession = default!;
    private ICommonSession _dummy = default!;
    private EntityUid _listener;
    private EntityUid _speaker;
    private ushort _nextSequence = 1;

    private IEntityManager Ent => Pair.Server.EntMan;

    private byte[] _voiceFrame = default!;

    private async Task Setup(string mobProto = "MobHuman", int speakerX = 3)
    {
        var mapData = await Pair.CreateTestMap();
        _map = mapData.MapUid;
        _grid = mapData.Grid;

        // A real encoded frame of a quiet tone.
        var pcm = new short[ImaAdpcm.FrameSamples];
        for (var i = 0; i < pcm.Length; i++)
        {
            pcm[i] = (short) (MathF.Sin(i * 0.15f) * 3000);
        }

        var adpcm = new ImaAdpcm.State();
        _voiceFrame = new byte[ImaAdpcm.FrameBytes];
        ImaAdpcm.Encode(pcm, ref adpcm, _voiceFrame);

        _clientSession = Pair.Client.Session!;
        _dummy = await Pair.Server.AddDummySession();

        await Pair.Server.WaitPost(() =>
        {
            var mapSys = Ent.System<SharedMapSystem>();
            var tile = mapData.Tile.Tile;
            for (var x = -2; x <= 14; x++)
            {
                for (var y = -2; y <= 2; y++)
                {
                    mapSys.SetTile(_grid.Owner, _grid.Comp, new Vector2i(x, y), tile);
                }
            }

            var atmos = Ent.System<AtmosphereSystem>();
            var air = new GasMixture(Atmospherics.CellVolume) { Temperature = Atmospherics.T20C };
            air.AdjustMoles(Gas.Oxygen, Atmospherics.OxygenMolesStandard);
            air.AdjustMoles(Gas.Nitrogen, Atmospherics.NitrogenMolesStandard);
            atmos.SetMapAtmosphere(_map, false, air);
            atmos.RebuildGridAtmosphere((_grid.Owner, Ent.GetComponent<GridAtmosphereComponent>(_grid), _grid.Comp));

            var minds = Ent.System<SharedMindSystem>();
            _listener = Ent.SpawnAtPosition(mobProto, new EntityCoordinates(_grid.Owner, new Vector2(1.5f, 0.5f)));
            var mind = minds.CreateMind(_clientSession.UserId, "VoiceListener");
            minds.TransferTo(mind, _listener, mind: mind.Comp);
            Pair.Server.PlayerMan.SetAttachedEntity(_clientSession, _listener);

            _speaker = Ent.SpawnAtPosition(mobProto, new EntityCoordinates(_grid.Owner, new Vector2(speakerX + 0.5f, 0.5f)));
            Pair.Server.PlayerMan.JoinGame(_dummy);
            Pair.Server.PlayerMan.SetAttachedEntity(_dummy, _speaker);

            Ent.System<VoiceAudibilitySystem>().InvalidateAll();
        });

        await RunUntilSynced();
        await RunTicksSync(10);
    }

    /// <param name="fromServer">As the voice page / app path delivers it (its own rate limit), rather than a raw packet.</param>
    private async Task Speak(ICommonSession session, bool radio = false, ushort? seq = null, EntityUid? device = null,
        bool fromServer = false, string channel = null)
    {
        await Pair.Server.WaitPost(() =>
        {
            Ent.System<VoiceSystem>().HandleTransmit(session, new MsgVoiceTransmit
            {
                Flags = radio ? VoiceTransmitFlags.Radio
                    : device != null ? VoiceTransmitFlags.Device
                    : VoiceTransmitFlags.None,
                Device = device is { } d ? Ent.GetNetEntity(d) : NetEntity.Invalid,
                RadioChannel = radio ? channel : null,
                // Counting up like a real client; random numbers occasionally land in the "too old" range.
                Sequence = seq ?? _nextSequence++,
                Payload = _voiceFrame,
            }, fromServer);
        });

        await RunTicksSync(5);
    }

    private long ClientReceived => Pair.Client.EntMan.System<VoicePlaybackSystem>().PacketsReceived;

    [Test]
    public async Task NearbyPlayerHearsAndCanMute()
    {
        await Setup();

        // Both got speaker state.
        Assert.That(Ent.HasComponent<VoiceSpeakerComponent>(_listener));
        Assert.That(Ent.HasComponent<VoiceSpeakerComponent>(_speaker));
        await Pair.Client.WaitAssertion(() =>
        {
            var local = Pair.Client.Session!.AttachedEntity;
            Assert.That(local, Is.Not.Null);
            Assert.That(Pair.Client.EntMan.HasComponent<VoiceSpeakerComponent>(local!.Value),
                "The owner's client receives its own voice state.");
        });

        // Scenario A: two players close together hear each other.
        var before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before + 1));

        var last = Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value;
        Assert.That(last.Mode, Is.EqualTo(VoiceReceiveMode.Local));
        Assert.That(last.Speaker, Is.EqualTo(Ent.GetNetEntity(_speaker)));
        Assert.That(last.Gain, Is.GreaterThan(200));

        // Scenario H: the client mutes the speaker's player. Nothing more arrives.
        await Pair.Server.WaitPost(() =>
            Ent.System<VoiceModerationSystem>().SetListenerVolume(_clientSession.UserId, _dummy.UserId, 0f));

        before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before), "muted players' voice isn't even sent");

        // Unmute.
        await Pair.Server.WaitPost(() =>
            Ent.System<VoiceModerationSystem>().SetListenerVolume(_clientSession.UserId, _dummy.UserId, 1f));
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before + 1));

        // Admin voice mute stops the speaker entirely.
        await Pair.Server.WaitPost(() =>
            Ent.System<VoiceModerationSystem>().AdminMute(_dummy.UserId, _dummy.Name, TimeSpan.FromMinutes(5), "test", null));
        before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before));
    }

    private sealed class FakeTranscriber : IVoiceTranscriber
    {
        public int LastSampleCount;

        public Task LoadAsync(CancellationToken cancel) => Task.CompletedTask;

        public Task<string> TranscribeAsync(float[] samples, CancellationToken cancel)
        {
            LastSampleCount = samples.Length;
            return Task.FromResult("hello there");
        }

        public void Dispose()
        {
        }
    }

    [Test]
    public async Task SpeechIsTranscribedForTheAdminLogs()
    {
        await Setup();
        var transcription = Ent.System<VoiceTranscriptionSystem>();
        var fake = new FakeTranscriber();
        var logged = new List<(string Route, string Text)>();
        Action<NetUserId, string, string> onTranscribed = (user, route, text) =>
        {
            if (user == _dummy.UserId)
                logged.Add((route, text));
        };

        await Pair.Server.WaitPost(() =>
        {
            // Before switching it on, so the real model is never loaded.
            transcription.TranscriberOverride = fake;
            transcription.Transcribed += onTranscribed;
            Pair.Server.CfgMan.SetCVar(CCVars.VoiceTranscribe, true);
        });

        try
        {
            // Half a second of talking, then letting go.
            for (var i = 0; i < 25; i++)
            {
                await Speak(_dummy, fromServer: true);
            }

            await EndSpurt(_dummy);
            await WaitFor(() => logged.Count > 0);

            Assert.That(logged, Has.Count.EqualTo(1));
            Assert.That(logged[0], Is.EqualTo(("talking", "hello there")));
            // 25 frames of 20 ms, at the 16 kHz speech recognition expects.
            Assert.That(fake.LastSampleCount, Is.EqualTo(25 * 320));

            // A click (too short to be words) isn't sent to speech recognition.
            await Speak(_dummy, fromServer: true);
            await EndSpurt(_dummy);
            await RunTicksSync(20);
            Assert.That(logged, Has.Count.EqualTo(1));

            // Whispering is noted as such.
            await Pair.Server.WaitPost(() => Ent.System<VoiceSystem>().SetRange(_dummy, VoiceRangeMode.Whisper));
            for (var i = 0; i < 20; i++)
            {
                await Speak(_dummy, fromServer: true);
            }

            await EndSpurt(_dummy);
            await WaitFor(() => logged.Count > 1);
            Assert.That(logged[1].Route, Is.EqualTo("whispering"));
        }
        finally
        {
            await Pair.Server.WaitPost(() =>
            {
                Pair.Server.CfgMan.SetCVar(CCVars.VoiceTranscribe, false);
                transcription.Transcribed -= onTranscribed;
            });
        }
    }

    private async Task EndSpurt(ICommonSession session)
    {
        await Pair.Server.WaitPost(() =>
        {
            Ent.System<VoiceSystem>().HandleTransmit(session, new MsgVoiceTransmit
            {
                Flags = VoiceTransmitFlags.EndOfSpurt,
                Sequence = _nextSequence++,
            });
        });

        await RunTicksSync(2);
    }

    private async Task WaitFor(Func<bool> condition)
    {
        // Speech recognition runs on a background thread; results are logged on a later tick.
        for (var i = 0; i < 200 && !condition(); i++)
        {
            await RunTicksSync(1);
            await Task.Delay(10);
        }
    }

    [Test]
    public async Task VoiceWebpageMicrophoneIsHeard()
    {
        await Setup();
        var web = Pair.Server.ResolveDependency<VoiceWebManager>();

        // A page connects as the dummy player's microphone and sends a tone.
        var frame = new byte[ImaAdpcm.FrameBytes];
        var pcm = new short[ImaAdpcm.FrameSamples];
        for (var i = 0; i < pcm.Length; i++)
        {
            pcm[i] = (short) (Math.Sin(i * 0.2) * 6000);
        }

        var adpcm = new ImaAdpcm.State();
        ImaAdpcm.Encode(pcm, ref adpcm, frame);

        ushort seq = 0;
        async Task SendFrames(int count)
        {
            for (var i = 0; i < count; i++)
            {
                web.InjectForTest(new VoiceWebFrame(_dummy.UserId, seq++, frame));
            }

            await RunTicksSync(3);
        }

        web.InjectForTest(new VoiceWebConnectionChanged(_dummy.UserId, "web", true));
        await RunTicksSync(2);

        // Talk keys up: the page's audio goes nowhere.
        var before = ClientReceived;
        await SendFrames(5);
        Assert.That(ClientReceived, Is.EqualTo(before), "nothing without a talk key held");

        // Push to talk held in the game: it's heard like the game's own microphone.
        await Pair.Server.WaitPost(() => RaiseFromDummy(new VoiceExternalKeyEvent { Keyed = true }));
        await SendFrames(5);
        Assert.That(ClientReceived, Is.GreaterThanOrEqualTo(before + 5), "heard while the key is held");

        var last = Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value;
        Assert.That(last.Mode, Is.EqualTo(VoiceReceiveMode.Local));
        Assert.That(last.Speaker, Is.EqualTo(Ent.GetNetEntity(_speaker)));

        // Let go.
        await Pair.Server.WaitPost(() => RaiseFromDummy(new VoiceExternalKeyEvent { Keyed = false }));
        await SendFrames(1);
        before = ClientReceived;
        await SendFrames(5);
        Assert.That(ClientReceived, Is.EqualTo(before), "silent again once the key is released");

        // The player leaves: their link code stops working.
        var code = web.GetOrCreateCode(_dummy.UserId);
        web.Forget(_dummy.UserId);
        Assert.That(web.GetOrCreateCode(_dummy.UserId), Is.Not.EqualTo(code), "a new code after leaving");
    }

    private void RaiseFromDummy(VoiceExternalKeyEvent ev)
    {
        // As if the dummy player's client had sent it.
        Ent.System<VoiceExternalMicSystem>().SetKeys(_dummy.UserId, ev);
    }

    [Test]
    public async Task WhisperingAndShoutingChangeHowFarVoiceCarries()
    {
        // Five metres apart: talking reaches, a whisper doesn't.
        await Setup(speakerX: 6);
        var voice = Ent.System<VoiceSystem>();

        var before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before + 1), "talking carries five metres");

        await Pair.Server.WaitPost(() => voice.SetRange(_dummy, VoiceRangeMode.Whisper));
        before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before), "a whisper doesn't");

        // Thirteen metres: beyond talking range, within a shout.
        await Pair.Server.WaitPost(() =>
        {
            voice.SetRange(_dummy, VoiceRangeMode.Talk);
            Ent.System<SharedTransformSystem>().SetCoordinates(_speaker,
                new EntityCoordinates(_grid.Owner, new Vector2(14.5f, 0.5f)));
        });
        await RunTicksSync(5);
        await Task.Delay(300); // recipients are recomputed a few times a second

        before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before), "talking doesn't carry thirteen metres");

        await Pair.Server.WaitPost(() => voice.SetRange(_dummy, VoiceRangeMode.Shout));
        before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before + 1), "a shout does");

        // The client's whisper / talk / shout button reaches the server.
        await Pair.Client.WaitPost(() => Pair.Client.EntMan.System<VoiceTransmitSystem>().SetRange(VoiceRangeMode.Whisper));
        await RunTicksSync(10);
        Assert.That(Pair.Server.PlayerMan.TryGetSessionById(_clientSession.UserId, out var serverSession));
        Assert.That(voice.GetRange(serverSession!), Is.EqualTo(VoiceRangeMode.Whisper));
    }

    [Test]
    public async Task OutOfRangeAndWallsAreNotSent()
    {
        await Setup(speakerX: 12);

        // Scenario A: beyond max range, no packets are delivered.
        var before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before));

        await Pair.Server.WaitPost(() =>
        {
            Ent.System<SharedTransformSystem>().SetCoordinates(_speaker, new EntityCoordinates(_grid.Owner, new Vector2(4.5f, 0.5f)));
            for (var y = -2; y <= 2; y++)
            {
                Ent.SpawnAtPosition("WallSolid", new EntityCoordinates(_grid.Owner, new Vector2(2.5f, y + 0.5f)));
            }
        });
        await RunTicksSync(5);

        // Scenario B: separated by a solid wall.
        await Pair.Server.WaitAssertion(() =>
        {
            var listeners = Ent.System<VoiceSystem>().GetLocalListeners(_speaker);
            Assert.That(listeners.Any(l => l.Session == _clientSession), Is.False);
        });

        before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before));
    }

    [Test]
    public async Task RadioReachesFarAwayListeners()
    {
        // Scenario E: far apart (and the speaker is out in open space), but both on the Common channel.
        await Setup("VoiceTestRadioMob");

        await Pair.Server.WaitPost(() =>
        {
            Ent.System<SharedTransformSystem>().SetMapCoordinates(_speaker, new MapCoordinates(new Vector2(200, 200), Ent.GetComponent<TransformComponent>(_listener).MapID));
        });
        await RunTicksSync(30);

        Assert.That(Ent.GetComponent<VoiceSpeakerComponent>(_speaker).RadioChannels.Select(c => c.Id), Does.Contain("Common"));

        var before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before), "too far for local voice");

        await Speak(_dummy, radio: true);
        Assert.That(ClientReceived, Is.EqualTo(before + 1));

        var last = Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value;
        Assert.That(last.Mode, Is.EqualTo(VoiceReceiveMode.Radio));
        Assert.That(last.Channel, Is.EqualTo("Common"));
        Assert.That(last.Speaker, Is.EqualTo(NetEntity.Invalid), "radio never reveals the speaking entity");

        // The radio panel lists what each player can hear: their channels, or everything for an observer.
        await Pair.Server.WaitAssertion(() =>
        {
            Assert.That(Ent.GetComponent<VoiceSpeakerComponent>(_listener).ListenChannels.Select(c => c.Id),
                Does.Contain("Common"));

            var observer = Ent.SpawnEntity("MobObserver", MapCoordinates.Nullspace);
            var channels = new List<ProtoId<RadioChannelPrototype>>();
            Ent.System<VoiceRadioSystem>().GetReceiveChannels(observer, channels);
            Assert.That(channels, Has.Count.EqualTo(Pair.Server.ProtoMan.EnumeratePrototypes<RadioChannelPrototype>().Count()));
            Ent.DeleteEntity(observer);
        });

        // The listener turns off listening to Common in the radio panel: the server stops sending it.
        await Pair.Client.WaitPost(() =>
            Pair.Client.EntMan.System<VoiceIndicatorSystem>().SetListening("Common", false));
        await RunTicksSync(5);

        await Pair.Server.WaitAssertion(() =>
            Assert.That(Ent.System<VoiceSystem>().IsRadioChannelMuted(_clientSession.UserId, "Common")));

        before = ClientReceived;
        await Speak(_dummy, radio: true);
        Assert.That(ClientReceived, Is.EqualTo(before), "muted radio channels aren't sent");

        await Pair.Client.WaitPost(() =>
            Pair.Client.EntMan.System<VoiceIndicatorSystem>().SetListening("Common", true));
        await RunTicksSync(5);

        await Speak(_dummy, radio: true);
        Assert.That(ClientReceived, Is.EqualTo(before + 1));
    }

    [Test]
    public async Task CreaturesThatCantTalkAreNotTransmitted()
    {
        await Setup();

        var before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before + 1), "a person is heard");

        // Text speech fully replaced by "Squeak!": nobody can understand them, so no audio is sent at all.
        await Pair.Server.WaitPost(() => Ent.System<ReplacementAccentSystem>().ApplyAccent(_speaker, "mouse"));

        var replaced = Ent.System<VoiceSystem>().Stats.PacketsReplaced;
        before = ClientReceived;
        await Speak(_dummy);
        await Speak(_dummy, radio: true);
        Assert.That(ClientReceived, Is.EqualTo(before), "a creature's voice never reaches anyone");
        Assert.That(Ent.System<VoiceSystem>().Stats.PacketsReplaced, Is.EqualTo(replaced + 2));

        // Word replacements (pirate...) are still understandable.
        await Pair.Server.WaitPost(() => Ent.System<ReplacementAccentSystem>().ApplyAccent(_speaker, "pirate"));
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before + 1));

        // An actual hamster.
        await Pair.Server.WaitAssertion(() =>
        {
            var hamster = Ent.SpawnEntity("MobHamster", MapCoordinates.Nullspace);
            Assert.That(Ent.System<VoiceCreatureSystem>().IsUnintelligible(hamster));
            Ent.DeleteEntity(hamster);
        });
    }

    [Test]
    public async Task RadiosWithSpeakersPlayOutLoud()
    {
        // Nobody here has a radio receiver; the speaker is far away.
        await Setup("VoiceTestHandheldTalker");

        EntityUid radio = default;
        await Pair.Server.WaitPost(() =>
        {
            Ent.System<SharedTransformSystem>().SetMapCoordinates(_speaker,
                new MapCoordinates(new Vector2(200, 200), Ent.GetComponent<TransformComponent>(_listener).MapID));

            radio = Ent.SpawnAtPosition("RadioHandheld", new EntityCoordinates(_grid.Owner, new Vector2(2.5f, 0.5f)));
            Ent.System<RadioDeviceSystem>().SetSpeakerEnabled(radio, null, true, quiet: true);
        });
        await RunTicksSync(10);

        var before = ClientReceived;
        await Speak(_dummy, radio: true);
        Assert.That(ClientReceived, Is.EqualTo(before + 1), "a handheld radio with its speaker on plays it");

        var last = Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value;
        Assert.That(last.Mode, Is.EqualTo(VoiceReceiveMode.Loudspeaker));
        Assert.That(last.Speaker, Is.EqualTo(Ent.GetNetEntity(radio)), "it plays from the radio");
        Assert.That(last.Channel, Is.EqualTo("Handheld"));

        // Speaker off: silence (once the route is recomputed, a few times a second).
        await Pair.Server.WaitPost(() => Ent.System<RadioDeviceSystem>().SetSpeakerEnabled(radio, null, false, quiet: true));
        await Task.Delay(300);
        await RunTicksSync(10);
        before = ClientReceived;
        await Speak(_dummy, radio: true);
        Assert.That(ClientReceived, Is.EqualTo(before));
    }

    [Test]
    public async Task WallMountedIntercomPlaysIntoTheRoom()
    {
        // Nobody has a radio receiver; the speaker is far away and talks on the Handheld channel.
        await Setup("VoiceTestHandheldTalker");

        EntityUid intercom = default;
        await Pair.Server.WaitPost(() =>
        {
            Ent.System<SharedTransformSystem>().SetMapCoordinates(_speaker,
                new MapCoordinates(new Vector2(200, 200), Ent.GetComponent<TransformComponent>(_listener).MapID));

            // A wall along the top of the room with an intercom on it, facing down into the room, as on a station.
            var wallAt = new EntityCoordinates(_grid.Owner, new Vector2(3.5f, 2.5f));
            Ent.SpawnAtPosition("WallSolid", wallAt);
            intercom = Ent.SpawnAtPosition("VoiceTestWallIntercom", wallAt);
            Ent.System<RadioDeviceSystem>().SetSpeakerEnabled(intercom, null, true, quiet: true);
            Ent.System<VoiceAudibilitySystem>().InvalidateAll();
        });
        await Task.Delay(300);
        await RunTicksSync(10);

        var before = ClientReceived;
        await Speak(_dummy, radio: true);
        Assert.That(ClientReceived, Is.EqualTo(before + 1), "heard from the intercom on the wall, with no headset");

        var last = Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value;
        Assert.That(last.Mode, Is.EqualTo(VoiceReceiveMode.Loudspeaker));
        Assert.That(last.Speaker, Is.EqualTo(Ent.GetNetEntity(intercom)));
        Assert.That(last.Channel, Is.EqualTo("Handheld"));
    }

    [Test]
    public async Task TalkingNearRadioMicrophonesBroadcasts()
    {
        await Setup("VoiceTestHandheldListener");

        // The listener is far away and only reachable over the Handheld channel.
        await Pair.Server.WaitPost(() =>
        {
            Ent.System<SharedTransformSystem>().SetMapCoordinates(_listener,
                new MapCoordinates(new Vector2(200, 200), Ent.GetComponent<TransformComponent>(_speaker).MapID));
        });
        await RunTicksSync(10);

        var before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before), "too far, and no microphone yet");

        EntityUid radio = default;
        await Pair.Server.WaitPost(() =>
        {
            radio = Ent.SpawnAtPosition("RadioHandheld", new EntityCoordinates(_grid.Owner, new Vector2(4.5f, 0.5f)));
            Ent.System<RadioDeviceSystem>().SetMicrophoneEnabled(radio, null, true, quiet: true);
        });
        await Task.Delay(300); // microphones near a speaker are looked up a few times a second
        await RunTicksSync(10);

        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before + 1), "the microphone picked it up");

        var last = Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value;
        Assert.That(last.Mode, Is.EqualTo(VoiceReceiveMode.Radio));
        Assert.That(last.Channel, Is.EqualTo("Handheld"));
    }

    [Test]
    public async Task IntercomTransmitButtonBroadcasts()
    {
        // The listener is far away with a Common receiver; the speaker has no radio of their own.
        await Setup("VoiceTestRadioMob");

        EntityUid intercom = default;
        await Pair.Server.WaitPost(() =>
        {
            Ent.System<SharedTransformSystem>().SetMapCoordinates(_listener,
                new MapCoordinates(new Vector2(200, 200), Ent.GetComponent<TransformComponent>(_speaker).MapID));
            Ent.RemoveComponent<IntrinsicRadioTransmitterComponent>(_speaker);

            intercom = Ent.SpawnAtPosition("VoiceTestIntercom", new EntityCoordinates(_grid.Owner, new Vector2(4.5f, 0.5f)));
        });
        await RunTicksSync(10);

        var before = ClientReceived;
        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before), "plain talking next to an intercom isn't broadcast");

        await Speak(_dummy, device: intercom);
        Assert.That(ClientReceived, Is.EqualTo(before), "holding transmit needs the intercom's window open");

        await Pair.Server.WaitPost(() =>
            Ent.System<SharedUserInterfaceSystem>().OpenUi(intercom, IntercomUiKey.Key, _speaker));
        await RunTicksSync(5);
        Assert.That(Ent.System<SharedUserInterfaceSystem>().IsUiOpen(intercom, IntercomUiKey.Key, _speaker));

        await Speak(_dummy, device: intercom);
        Assert.That(ClientReceived, Is.EqualTo(before + 1), "holding transmit broadcasts on the intercom's channel");

        var last = Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value;
        Assert.That(last.Mode, Is.EqualTo(VoiceReceiveMode.Radio));
        Assert.That(last.Channel, Is.EqualTo("Common"));

        await Speak(_dummy);
        Assert.That(ClientReceived, Is.EqualTo(before + 1), "letting go stops it, even with the window open");

        // A second intercom with its speaker on next to the listener: they hear it from there as well as their headset.
        EntityUid other = default;
        await Pair.Server.WaitPost(() =>
        {
            // Swap places: the speaker and their intercom go far away, the listener comes back into the room.
            var xforms = Ent.System<SharedTransformSystem>();
            var mapId = Ent.GetComponent<TransformComponent>(_speaker).MapID;
            xforms.SetMapCoordinates(_speaker, new MapCoordinates(new Vector2(200, 200), mapId));
            xforms.SetMapCoordinates(intercom, new MapCoordinates(new Vector2(201, 200), mapId));
            xforms.SetCoordinates(_listener, new EntityCoordinates(_grid.Owner, new Vector2(1.5f, 0.5f)));

            other = Ent.SpawnAtPosition("VoiceTestIntercom", new EntityCoordinates(_grid.Owner, new Vector2(3.5f, 0.5f)));
            Ent.System<RadioDeviceSystem>().SetSpeakerEnabled(other, null, true, quiet: true);
            Ent.System<VoiceAudibilitySystem>().InvalidateAll();
        });
        await Task.Delay(300); // routes are recomputed a few times a second
        await RunTicksSync(10);

        before = ClientReceived;
        await Speak(_dummy, device: intercom);
        Assert.That(ClientReceived, Is.EqualTo(before + 2), "headset and the intercom speaker next to them");
        Assert.That(Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value.Speaker,
            Is.EqualTo(Ent.GetNetEntity(other)), "the out loud copy plays from that intercom");

        // Turning Common off in the voice panel silences their headset, not the intercom in the room.
        await Pair.Server.WaitPost(() =>
            Ent.System<VoiceSystem>().SetRadioMutedChannels(_clientSession.UserId, new List<string> { "Common" }));
        before = ClientReceived;
        await Speak(_dummy, device: intercom);
        Assert.That(ClientReceived, Is.EqualTo(before + 1), "still heard from the intercom");
        Assert.That(Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value.Mode,
            Is.EqualTo(VoiceReceiveMode.Loudspeaker));
        await Pair.Server.WaitPost(() => Ent.System<VoiceSystem>().SetRadioMutedChannels(_clientSession.UserId, null));
    }

    [Test]
    public async Task EquipmentChangesVoice()
    {
        await Setup();

        await Pair.Server.WaitAssertion(() =>
        {
            var inventory = Ent.System<InventorySystem>();
            var speaker = Ent.GetComponent<VoiceSpeakerComponent>(_speaker);
            Assert.That(speaker.Filters.Select(f => f.Id), Does.Not.Contain("GasMask"));

            // Scenario F: gas mask muffles the voice, removing it restores it immediately.
            var mask = Ent.SpawnAtPosition("ClothingMaskGas", Ent.GetComponent<TransformComponent>(_speaker).Coordinates);
            Assert.That(inventory.TryEquip(_speaker, mask, "mask", silent: true, force: true));
            Assert.That(speaker.Filters.Select(f => f.Id), Does.Contain("GasMask"));

            Assert.That(inventory.TryUnequip(_speaker, "mask", silent: true, force: true));
            Assert.That(speaker.Filters.Select(f => f.Id), Does.Not.Contain("GasMask"));

            // A voice-changing mask: inactive does nothing, active disguises the voice.
            var voiceMask = Ent.SpawnAtPosition("ClothingMaskGasVoiceChameleon", Ent.GetComponent<TransformComponent>(_speaker).Coordinates);
            Assert.That(inventory.TryEquip(_speaker, voiceMask, "mask", silent: true, force: true));
            var profileBefore = speaker.Profile;

            Ent.GetComponent<VoiceMaskComponent>(voiceMask).Active = true;
            Ent.System<VoiceProfileSystem>().Refresh(_speaker, speaker);
            Assert.That(speaker.Profile, Is.Not.EqualTo(profileBefore));
            Assert.That(speaker.Filters.Select(f => f.Id), Does.Contain("DisguiseSheen"));
            var disguised = speaker.Profile;

            // Impersonation: recorded voice + matching mask name.
            var impersonator = Ent.GetComponent<VoiceImpersonatorComponent>(voiceMask);
            var captain = new VoiceProfile(-3f, -2f, 0.2f);
            impersonator.Samples["Captain Test"] = new VoiceSample { Profile = captain };
            Ent.GetComponent<VoiceMaskComponent>(voiceMask).VoiceMaskName = "Captain Test";
            Ent.System<VoiceProfileSystem>().Refresh(_speaker, speaker);
            Assert.That(speaker.Profile, Is.EqualTo(captain));

            // Taking it off restores the character's own voice.
            Assert.That(inventory.TryUnequip(_speaker, "mask", silent: true, force: true));
            Assert.That(speaker.Profile, Is.EqualTo(profileBefore));
            Assert.That(speaker.Profile, Is.Not.EqualTo(disguised));
        });
    }

    [Test]
    public async Task SpeciesMasksAndStatusChangeVoice()
    {
        await Setup();

        await Pair.Server.WaitAssertion(() =>
        {
            var profiles = Ent.System<VoiceProfileSystem>();
            var coords = Ent.GetComponent<TransformComponent>(_speaker).Coordinates;

            // Every species except humans (the baseline) sounds a bit different.
            foreach (var mob in new[] { "MobVulpkanin", "MobGingerbread", "MobHorror" })
            {
                var uid = Ent.SpawnAtPosition(mob, coords);
                var (profile, filters) = profiles.Compose(uid);
                Assert.That(!profile.IsNeutral || filters.Count > 0, mob);
                Ent.DeleteEntity(uid);
            }

            var inventory = Ent.System<InventorySystem>();
            var speaker = Ent.GetComponent<VoiceSpeakerComponent>(_speaker);

            foreach (var (mask, filter) in new[]
                     {
                         ("ClothingMaskSterile", "ClothMask"),
                         ("ClothingMaskPlague", "PlagueMask"),
                         ("ClothingMaskFox", "HardMask"),
                     })
            {
                var item = Ent.SpawnAtPosition(mask, coords);
                Assert.That(inventory.TryEquip(_speaker, item, "mask", silent: true, force: true), mask);
                Assert.That(speaker.Filters.Select(f => f.Id), Does.Contain(filter), mask);
                Assert.That(inventory.TryUnequip(_speaker, "mask", silent: true, force: true), mask);
                Ent.DeleteEntity(item);
            }

            var clown = Ent.SpawnAtPosition("ClothingMaskClown", coords);
            var before = speaker.Profile;
            Assert.That(inventory.TryEquip(_speaker, clown, "mask", silent: true, force: true));
            Assert.That(speaker.Profile.Nasality, Is.GreaterThan(before.Nasality), "clown masks honk");
            Assert.That(inventory.TryUnequip(_speaker, "mask", silent: true, force: true));

            // Drunk and shaking change the voice; recording it for impersonation ignores that.
            var plain = profiles.Compose(_speaker).Profile;
            Assert.That(Ent.System<Content.Shared.StatusEffectNew.StatusEffectsSystem>()
                .TryAddStatusEffectDuration(_speaker, "StatusEffectDrunk", TimeSpan.FromMinutes(1)));
            Ent.EnsureComponent<Content.Shared.Jittering.JitteringComponent>(_speaker);

            var affected = profiles.Compose(_speaker).Profile;
            Assert.That(affected.Tremble, Is.GreaterThan(plain.Tremble));
            Assert.That(affected.Brightness, Is.LessThan(plain.Brightness));
            Assert.That(profiles.GetInnateVoice(_speaker).Profile, Is.EqualTo(plain));
        });
    }

    [Test]
    public async Task CharacterProfilesDiffer()
    {
        // Scenario G: different characters of the same human can have different voices.
        await Setup();

        await Pair.Server.WaitAssertion(() =>
        {
            var profiles = Ent.System<VoiceProfileSystem>();
            profiles.SetCharacterVoice(_listener, new VoiceProfile(4f, 1f));
            profiles.SetCharacterVoice(_speaker, new VoiceProfile(-4f, -1f, 0.5f));

            Assert.That(Ent.GetComponent<VoiceSpeakerComponent>(_listener).Profile.Pitch, Is.EqualTo(4f));
            Assert.That(Ent.GetComponent<VoiceSpeakerComponent>(_speaker).Profile.Pitch, Is.EqualTo(-4f));
        });
    }

    [Test]
    public async Task MalformedAndAbusivePacketsAreRejected()
    {
        // Scenario I. Audio only ever comes from players' voice pages / apps, through the server; this is the last
        // line of defence in the routing itself.
        await Setup();

        var voice = Ent.System<VoiceSystem>();
        var start = voice.Stats;

        var badIndex = (byte[]) _voiceFrame.Clone();
        badIndex[2] = 200;

        await Pair.Server.WaitPost(() =>
        {
            // Oversized.
            voice.HandleTransmit(_dummy, new MsgVoiceTransmit { Sequence = 1, Payload = new byte[900] });
            // Not a voice frame.
            voice.HandleTransmit(_dummy, new MsgVoiceTransmit { Sequence = 2, Payload = badIndex });
            // Empty without end-of-spurt.
            voice.HandleTransmit(_dummy, new MsgVoiceTransmit { Sequence = 3, Payload = Array.Empty<byte>() });
            // Duplicate sequence.
            voice.HandleTransmit(_dummy, new MsgVoiceTransmit { Sequence = 10, Payload = _voiceFrame });
            voice.HandleTransmit(_dummy, new MsgVoiceTransmit { Sequence = 10, Payload = _voiceFrame });
        });
        await RunTicksSync(2);

        var afterBad = voice.Stats;
        Assert.That(afterBad.PacketsReceived - start.PacketsReceived, Is.EqualTo(5));
        Assert.That(afterBad.PacketsRejected - start.PacketsRejected, Is.EqualTo(4));

        // Flood: 5 seconds of audio in one go.
        await Pair.Server.WaitPost(() =>
        {
            for (var i = 0; i < 250; i++)
            {
                voice.HandleTransmit(_dummy, new MsgVoiceTransmit { Sequence = (ushort) (100 + i), Payload = _voiceFrame });
            }
        });
        await RunTicksSync(2);

        Assert.That(voice.Stats.PacketsRejected - afterBad.PacketsRejected, Is.GreaterThan(200), "flood is rate limited");
    }

    [Test]
    public async Task VoiceChannelsReachOnlyThoseTunedIn()
    {
        await Setup("VoiceTestRadioMob");

        await Pair.Server.WaitPost(() =>
        {
            Ent.System<SharedTransformSystem>().SetMapCoordinates(_speaker,
                new MapCoordinates(new Vector2(200, 200), Ent.GetComponent<TransformComponent>(_listener).MapID));
        });
        await RunTicksSync(30);

        await Pair.Server.WaitAssertion(() =>
        {
            var channels = Ent.GetComponent<VoiceSpeakerComponent>(_speaker).VoiceChannels.Select(c => c.Id).ToList();
            Assert.That(channels, Does.Contain("VoiceCommon1"), "Common's team channels come with a Common radio");
            Assert.That(channels, Does.Not.Contain("VoiceSecCoordination"), "no Security radio, no Security channels");
            Assert.That(channels, Does.Not.Contain("VoiceSecCommand"));
        });

        var voice = Ent.System<VoiceSystem>();

        // Not tuned in: nothing, even with the radio channel itself working.
        var before = ClientReceived;
        await Speak(_dummy, radio: true, channel: "VoiceCommon1");
        Assert.That(ClientReceived, Is.EqualTo(before), "only people with the channel as primary or secondary hear it");

        // Tuned in as secondary: heard, under the voice channel's name.
        await Pair.Server.WaitPost(() =>
        {
            voice.SetTunedChannels(_clientSession.UserId, new[] { "Common", "VoiceCommon1" });
            voice.SetTunedChannels(_dummy.UserId, new[] { "VoiceCommon1" });
        });
        await Speak(_dummy, radio: true, channel: "VoiceCommon1");
        Assert.That(ClientReceived, Is.EqualTo(before + 1));
        var last = Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value;
        Assert.That(last.Mode, Is.EqualTo(VoiceReceiveMode.Radio));
        Assert.That(last.Channel, Is.EqualTo("VoiceCommon1"));

        // Another team channel isn't heard.
        await Speak(_dummy, radio: true, channel: "VoiceCommon2");
        Assert.That(ClientReceived, Is.EqualTo(before + 1));

        // A voice channel the speaker isn't allowed in isn't sent at all.
        await Speak(_dummy, radio: true, channel: "VoiceSecCoordination");
        Assert.That(ClientReceived, Is.EqualTo(before + 1));

        // The menu counts who's in it.
        await Pair.Server.WaitAssertion(() =>
        {
            var counts = new Dictionary<string, int>();
            Ent.System<Content.Server.Voice.VoiceChannelsMenuSystem>().CountListeners(counts);
            Assert.That(counts.GetValueOrDefault("VoiceCommon1"), Is.EqualTo(2));
            Assert.That(counts.GetValueOrDefault("VoiceCommon2"), Is.Zero);
        });
    }

    [Test]
    public async Task ChannelsWithoutATelecomServerAreUnreachable()
    {
        await Setup();

        EntityUid exempt = default;
        await Pair.Server.WaitPost(() =>
        {
            var headset = Ent.SpawnAtPosition("ClothingHeadsetGrey", new EntityCoordinates(_grid.Owner, new Vector2(1.5f, 0.5f)));
            Assert.That(Ent.System<InventorySystem>().TryEquip(_listener, headset, "ears", force: true));
            exempt = Ent.SpawnAtPosition("VoiceTestRadioMob", new EntityCoordinates(_grid.Owner, new Vector2(5.5f, 0.5f)));
        });
        await RunTicksSync(10);
        await Pair.Server.WaitPost(() =>
        {
            var profiles = Ent.System<VoiceProfileSystem>();
            profiles.Refresh(_listener, force: true);
            Ent.EnsureComponent<VoiceSpeakerComponent>(exempt);
            profiles.Refresh(exempt, force: true);
        });

        await Pair.Server.WaitAssertion(() =>
        {
            var menu = Ent.System<Content.Server.Voice.VoiceChannelsMenuSystem>();
            var unreachable = new List<string>();

            // A headset on a map without a telecom server: like text chat, its channels go nowhere.
            var speaker = Ent.GetComponent<VoiceSpeakerComponent>(_listener);
            Assert.That(speaker.ListenChannels.Select(c => c.Id), Does.Contain("Common"),
                $"talk: {string.Join(",", speaker.RadioChannels)} voice: {string.Join(",", speaker.VoiceChannels)}");
            menu.GetUnreachable(_listener, unreachable);
            Assert.That(unreachable, Does.Contain("Common"));
            Assert.That(unreachable, Does.Contain("VoiceCommon1"), "a voice channel goes down with its radio channel");

            // A radio that doesn't need a server.
            menu.GetUnreachable(exempt, unreachable);
            Assert.That(unreachable, Is.Empty);
        });
    }

    [Test]
    public async Task JobChannelsOnlyForTheirJobs()
    {
        await Setup();

        await Pair.Server.WaitAssertion(() =>
        {
            var profiles = Ent.System<VoiceProfileSystem>();
            var minds = Ent.System<SharedMindSystem>();
            var talk = new List<ProtoId<RadioChannelPrototype>> { "Security" };
            var output = new List<ProtoId<Content.Shared.Voice.VoiceChannelPrototype>>();

            var officer = Ent.SpawnAtPosition("MobHuman", new EntityCoordinates(_grid.Owner, new Vector2(6.5f, 0.5f)));
            var officerMind = minds.CreateMind(null, "Officer");
            minds.TransferTo(officerMind, officer, mind: officerMind.Comp);
            Ent.System<Content.Shared.Roles.SharedRoleSystem>().MindAddJobRole(officerMind, jobPrototype: "SecurityOfficer");

            profiles.GetVoiceChannels(officer, talk, output);
            var ids = output.Select(c => c.Id).ToList();
            Assert.That(ids, Does.Contain("VoiceSecCoordination"));
            Assert.That(ids, Does.Contain("VoiceSecTactical1"));
            Assert.That(ids, Does.Not.Contain("VoiceSecInvestigation"), "investigation is for detectives");
            Assert.That(ids, Does.Not.Contain("VoiceSecCommand"));

            var detective = Ent.SpawnAtPosition("MobHuman", new EntityCoordinates(_grid.Owner, new Vector2(7.5f, 0.5f)));
            var detectiveMind = minds.CreateMind(null, "Detective");
            minds.TransferTo(detectiveMind, detective, mind: detectiveMind.Comp);
            Ent.System<Content.Shared.Roles.SharedRoleSystem>().MindAddJobRole(detectiveMind, jobPrototype: "Detective");

            profiles.GetVoiceChannels(detective, talk, output);
            Assert.That(output.Select(c => c.Id), Does.Contain("VoiceSecInvestigation"));

            // Without the Security radio, none of them.
            profiles.GetVoiceChannels(detective, new List<ProtoId<RadioChannelPrototype>> { "Common" }, output);
            Assert.That(output.Select(c => c.Id), Does.Not.Contain("VoiceSecInvestigation"));
        });
    }

    [Test]
    public async Task HandheldRadioTalkKeyFrequencyAndVolume()
    {
        // No headsets anywhere: only handheld radios. The speaker is far away.
        await Setup("VoiceTestHandheldTalker");

        EntityUid held = default;
        EntityUid nearby = default;
        await Pair.Server.WaitPost(() =>
        {
            Ent.System<SharedTransformSystem>().SetMapCoordinates(_speaker,
                new MapCoordinates(new Vector2(200, 200), Ent.GetComponent<TransformComponent>(_listener).MapID));
            Ent.RemoveComponent<Content.Shared.Radio.Components.IntrinsicRadioTransmitterComponent>(_speaker);

            held = Ent.SpawnAtPosition("RadioHandheld", Ent.GetComponent<TransformComponent>(_speaker).Coordinates);
            Assert.That(Ent.System<Content.Shared.Hands.EntitySystems.SharedHandsSystem>().TryPickupAnyHand(_speaker, held));

            nearby = Ent.SpawnAtPosition("RadioHandheld", new EntityCoordinates(_grid.Owner, new Vector2(2.5f, 0.5f)));
            Ent.System<RadioDeviceSystem>().SetSpeakerEnabled(nearby, null, true, quiet: true);
        });
        await RunTicksSync(10);

        // The talk key: through the radio in hand, out of the one next to the listener.
        var before = ClientReceived;
        await Speak(_dummy, device: held);
        Assert.That(ClientReceived, Is.EqualTo(before + 1), "talking into a held handheld radio with its key");
        var last = Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value;
        Assert.That(last.Mode, Is.EqualTo(VoiceReceiveMode.Loudspeaker));
        Assert.That(last.Speaker, Is.EqualTo(Ent.GetNetEntity(nearby)));

        var radios = Ent.System<Content.Shared.Voice.VoiceHandheldRadioSystem>();

        // Another frequency: silence.
        await Pair.Server.WaitPost(() => radios.SetFrequency((nearby, Ent.GetComponent<VoiceHandheldRadioComponent>(nearby)), 1471));
        await Task.Delay(300);
        await RunTicksSync(10);
        before = ClientReceived;
        await Speak(_dummy, device: held);
        Assert.That(ClientReceived, Is.EqualTo(before), "radios on different frequencies don't hear each other");

        // Same frequency again, but the radio is a few steps away: heard while its volume is up (talking range)...
        await Pair.Server.WaitPost(() =>
        {
            radios.SetFrequency((nearby, Ent.GetComponent<VoiceHandheldRadioComponent>(nearby)), VoiceHandheldRadioComponent.DefaultFrequency);
            Ent.System<SharedTransformSystem>().SetCoordinates(nearby, new EntityCoordinates(_grid.Owner, new Vector2(5.5f, 0.5f)));
            Ent.System<VoiceAudibilitySystem>().InvalidateAll();
        });
        await Task.Delay(300);
        await RunTicksSync(10);
        before = ClientReceived;
        await Speak(_dummy, device: held);
        Assert.That(ClientReceived, Is.EqualTo(before + 1), "above 20% it carries like talking");

        // ...and not at 20% or less (whispering range).
        await Pair.Server.WaitPost(() =>
        {
            var comp = Ent.GetComponent<VoiceHandheldRadioComponent>(nearby);
            comp.Volume = 0.15f;
            Ent.Dirty(nearby, comp);
        });
        await Task.Delay(300);
        await RunTicksSync(10);
        before = ClientReceived;
        await Speak(_dummy, device: held);
        Assert.That(ClientReceived, Is.EqualTo(before), "at 20% or less it only carries like a whisper");

        // A radio that isn't yours can't be talked into.
        await Pair.Server.WaitPost(() =>
        {
            var comp = Ent.GetComponent<VoiceHandheldRadioComponent>(nearby);
            comp.Volume = 0.5f;
            Ent.Dirty(nearby, comp);
            Ent.System<Content.Shared.Hands.EntitySystems.SharedHandsSystem>().TryDrop(_speaker, held);
        });
        await Task.Delay(300);
        await RunTicksSync(10);
        before = ClientReceived;
        await Speak(_dummy, device: held);
        Assert.That(ClientReceived, Is.EqualTo(before), "a dropped radio's talk key does nothing");
    }

    [Test]
    public async Task TalkingOnTheRadioIsStillHeardNearby()
    {
        // Both can transmit on Handheld, neither can receive it: the listener only ever hears in person.
        await Setup("VoiceTestHandheldTalker");

        await Speak(_dummy);
        var plain = Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value;
        Assert.That(plain.Mode, Is.EqualTo(VoiceReceiveMode.Local));

        var before = ClientReceived;
        await Speak(_dummy, radio: true);
        Assert.That(ClientReceived, Is.EqualTo(before + 1), "talking on the radio is heard by the people around");
        var onRadio = Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value;
        Assert.That(onRadio.Mode, Is.EqualTo(VoiceReceiveMode.Local));
        Assert.That(onRadio.Gain, Is.EqualTo(plain.Gain), "just as loud as talking normally");

        // And it follows whisper / talk / shout like any speech.
        await Pair.Server.WaitPost(() => Ent.System<VoiceSystem>().SetRange(_dummy, VoiceRangeMode.Whisper));
        await Task.Delay(300);
        await RunTicksSync(5);
        before = ClientReceived;
        await Speak(_dummy, radio: true);
        var whispered = Pair.Client.EntMan.System<VoicePlaybackSystem>().LastPacket!.Value;
        Assert.That(ClientReceived == before || whispered.Gain < plain.Gain, "whispering into the radio is quieter around you");
    }
}

