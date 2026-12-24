using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using ClientMenu = Content.Client.Voice.VoiceChannelsMenuSystem;
using ServerMenu = Content.Server.Voice.VoiceChannelsMenuSystem;
using Content.IntegrationTests.Fixtures;
using Content.Server.Voice;
using Content.Shared.CartridgeLoader;
using Content.Shared.Containers;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction;
using Content.Shared.Inventory;
using Content.Shared.Mind;
using Content.Shared.Voice;
using Robust.Shared.Containers;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Player;

namespace Content.IntegrationTests.Tests.Voice;

/// <summary>
/// The Headset channels menu: on every PDA, opened by using the headset you wear, and showing how many people listen.
/// </summary>
[TestFixture]
[TestOf(typeof(ServerMenu))]
public sealed class VoiceChannelsMenuTest : GameTest
{
    private const string Program = "HeadsetChannelsCartridge";
    private const string Headset = "ClothingHeadsetGrey";

    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: VoiceMenuTestListener
  parent: MobHuman
  components:
  - type: IntrinsicRadioTransmitter
    channels: [ Handheld ]
  - type: IntrinsicRadioReceiver
  - type: ActiveRadio
    channels: [ Handheld ]
  - type: TelecomExempt
";

    public override PoolSettings PoolSettings => new() { DummyTicker = false, Connected = true, Dirty = true };

    [Test]
    public async Task EveryPdaHasTheProgram()
    {
        var server = Pair.Server;
        var map = await Pair.CreateTestMap();

        var pdas = server.ProtoMan.EnumeratePrototypes<Robust.Shared.Prototypes.EntityPrototype>()
            .Where(p => !p.Abstract
                        && p.HasComp<CartridgeLoaderComponent>(server.EntMan.ComponentFactory)
                        && p.HasComp<EntityTableContainerFillComponent>(server.EntMan.ComponentFactory))
            .Select(p => p.ID)
            .ToList();

        Assert.That(pdas, Is.Not.Empty, "found the PDAs");

        var missing = new List<string>();
        await server.WaitAssertion(() =>
        {
            var containers = server.EntMan.System<SharedContainerSystem>();
            foreach (var proto in pdas)
            {
                var pda = server.EntMan.SpawnAtPosition(proto, map.GridCoords);
                if (!containers.TryGetContainer(pda, "preinstalled-program-container", out var programs)
                    || programs.ContainedEntities.All(e => server.EntMan.GetComponent<MetaDataComponent>(e).EntityPrototype?.ID != Program))
                {
                    missing.Add(proto);
                }

                server.EntMan.DeleteEntity(pda);
            }
        });

        Assert.That(missing, Is.Empty, "PDAs without the Headset channels program");
    }

    /// <summary>
    /// Only the worn headset opens the menu. Using one in your hand, with either key, swaps it with the worn one.
    /// </summary>
    [Test]
    public async Task OnlyTheWornHeadsetOpensTheMenu()
    {
        var server = Pair.Server;
        var ent = server.EntMan;
        var map = await Pair.CreateTestMap();
        var session = Pair.Client.Session!;
        var hands = ent.System<SharedHandsSystem>();
        var interaction = ent.System<SharedInteractionSystem>();
        var inventory = ent.System<InventorySystem>();

        EntityUid user = default;
        EntityUid first = default;
        EntityUid second = default;
        await server.WaitPost(() =>
        {
            user = ent.SpawnAtPosition("VoiceMenuTestListener", map.GridCoords);
            var minds = ent.System<SharedMindSystem>();
            var mind = minds.CreateMind(session.UserId, "VoiceMenuUser");
            minds.TransferTo(mind, user, mind: mind.Comp);
            server.PlayerMan.SetAttachedEntity(session, user);

            first = ent.SpawnAtPosition(Headset, map.GridCoords);
            second = ent.SpawnAtPosition(Headset, map.GridCoords);
            Assert.That(hands.TryPickupAnyHand(user, first), "picked up the first headset");
        });

        await RunUntilSynced();
        await RunTicksSync(5);

        var menu = Pair.Client.EntMan.System<ClientMenu>();
        Assert.That(menu.WindowOpen, Is.False);

        void AssertWorn(EntityUid worn, string message)
        {
            Assert.That(inventory.TryGetSlotEntity(user, "ears", out var ears), message);
            Assert.That(ears, Is.EqualTo(worn), message);
        }

        // Nothing on the ears: the use in hand key puts it on.
        await server.WaitAssertion(() =>
        {
            interaction.UseInHandInteraction(user, first);
            AssertWorn(first, "the use key puts the headset on");
            Assert.That(hands.TryPickupAnyHand(user, second), "picked up the second headset");
        });
        await RunTicksSync(5);
        Assert.That(menu.WindowOpen, Is.False, "putting a headset on doesn't open the menu");

        // The use in hand key swaps.
        await server.WaitAssertion(() =>
        {
            interaction.UseInHandInteraction(user, second);
            AssertWorn(second, "the use key swaps the headsets");
            Assert.That(hands.IsHolding(user, first), "the old headset is in hand");
        });
        await RunTicksSync(5);
        Assert.That(menu.WindowOpen, Is.False, "swapping with the use key doesn't open the menu");

        // So does the activate key on the hand.
        await server.WaitAssertion(() =>
        {
            interaction.InteractionActivate(user, first);
            AssertWorn(first, "the activate key swaps the headsets");
            Assert.That(hands.IsHolding(user, second), "the old headset is in hand");
        });
        await RunTicksSync(5);
        Assert.That(menu.WindowOpen, Is.False, "swapping with the activate key doesn't open the menu");

        // Worn: activating it in its slot opens the menu.
        await server.WaitAssertion(() =>
            Assert.That(interaction.InteractionActivate(user, first), "activated the worn headset"));
        await RunTicksSync(5);
        Assert.That(menu.WindowOpen, "activating the worn headset opens the menu");
        await server.WaitAssertion(() => AssertWorn(first, "opening the menu leaves the headset on"));

        await Pair.Client.WaitPost(() => menu.CloseWindow());
    }

    [Test]
    public async Task ListenerCountsReachTheMenu()
    {
        var server = Pair.Server;
        var ent = server.EntMan;
        var map = await Pair.CreateTestMap();
        var session = Pair.Client.Session!;

        await server.WaitPost(() =>
        {
            var user = ent.SpawnAtPosition("VoiceMenuTestListener", map.GridCoords);
            var minds = ent.System<SharedMindSystem>();
            var mind = minds.CreateMind(session.UserId, "VoiceMenuCounter");
            minds.TransferTo(mind, user, mind: mind.Comp);
            server.PlayerMan.SetAttachedEntity(session, user);
        });

        await RunUntilSynced();
        await RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var counts = new Dictionary<string, int>();
            ent.System<ServerMenu>().CountListeners(counts);
            Assert.That(counts.GetValueOrDefault("Handheld"), Is.EqualTo(1), "the player with the radio is counted");
        });

        var menu = Pair.Client.EntMan.System<ClientMenu>();
        await Pair.Client.WaitPost(() => menu.WantCounts());
        await RunTicksSync(10);

        Assert.That(menu.Counts, Is.Not.Null, "the client got the counts");
        Assert.That(menu.Counts!.GetValueOrDefault("Handheld"), Is.EqualTo(1));

        // Muting the channel takes you off its count.
        await server.WaitPost(() => ent.System<VoiceSystem>().SetRadioMutedChannels(session.UserId, new[] { "Handheld" }));
        await server.WaitAssertion(() =>
        {
            var counts = new Dictionary<string, int>();
            ent.System<ServerMenu>().CountListeners(counts);
            Assert.That(counts.GetValueOrDefault("Handheld"), Is.Zero);
        });
    }
}
