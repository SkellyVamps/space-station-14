#nullable enable
using System.Collections.Generic;
using System.Linq;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.Atmos.EntitySystems;
using Content.Server.GameTicking;
using Content.Server.Power.Components;
using Content.Server.Shuttles.Components;
using Content.Shared.APC;
using Content.Shared.CCVar;
using Content.Shared.Gravity;
using Content.Shared.Maps;
using Content.Shared.Paper;
using Content.Shared.Shuttles.Components;
using Robust.Shared.EntitySerialization;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests.Tutorial;

/// <summary>
/// Runs the Tutorial Station (Box Station with lessons in its rooms) and checks that a solo player can use it:
/// every lesson is on the station in breathable air, the power holds and gravity is on, and the salvage shuttle docks.
/// </summary>
[TestFixture]
public sealed class TutorialMapTest : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true };

    private Task<MapId> LoadTutorial() => LoadGameMap("Tutorial");

    private async Task<MapId> LoadGameMap(string id)
    {
        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var mapId = MapId.Nullspace;
        await server.WaitPost(() =>
        {
            var opts = DeserializationOptions.Default with { InitializeMaps = true };
            entMan.System<ServerGameTicker>().LoadGameMap(protoMan.Index<GameMapPrototype>(id), out mapId, opts);
        });
        return mapId;
    }

    [Test]
    [EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.GridFill), false)]
    public async Task TutorialStationWorks()
    {
        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var atmos = entMan.System<AtmosphereSystem>();

        // Stock Box has a few APCs of its own with no feed. The tutorial must not add any.
        var boxMap = await LoadGameMap("Box");
        var mapId = await LoadTutorial();

        // Let the RTGs ramp up, APCs charge and atmos settle.
        await Pair.RunSeconds(20);

        await server.WaitAssertion(() =>
        {
            EntityUid MainGrid(MapId id) => entMan.System<SharedMapSystem>().GetAllGrids(id)
                .OrderByDescending(g => g.Comp.LocalAABB.Width * g.Comp.LocalAABB.Height).First().Owner;
            var station = MainGrid(mapId);
            var stockBox = MainGrid(boxMap);
            var unfedOnBox = entMan.EntityQuery<ApcComponent, TransformComponent>()
                .Where(a => a.Item2.GridUid == stockBox && a.Item1.LastExternalState == ApcExternalPowerState.None)
                .Select(a => a.Item2.LocalPosition)
                .ToHashSet();

            Assert.That(entMan.GetComponent<GravityComponent>(station).Enabled, "Gravity is off.");

            // Every APC is fed by the grid (not running down its battery, unless stock Box's is too) and under its trip limit.
            var badApcs = new List<string>();
            var apcs = entMan.EntityQueryEnumerator<ApcComponent, PowerNetworkBatteryComponent, TransformComponent>();
            while (apcs.MoveNext(out _, out var apc, out var battery, out var xform))
            {
                if (xform.GridUid != station)
                    continue;
                // "None" means no feed. ("Low" only means it is still recharging after the generators ramp up.)
                var unfed = apc.LastExternalState == ApcExternalPowerState.None && !unfedOnBox.Contains(xform.LocalPosition);
                if (unfed || battery.CurrentSupply > apc.MaxLoad || apc.TripFlag)
                    badApcs.Add($"APC at {xform.Coordinates.Position}: external {apc.LastExternalState}, load {battery.CurrentSupply:F0} W");
            }

            Assert.That(badApcs, Is.Empty, $"APCs not fed properly:\n{string.Join("\n", badApcs.Take(30))}");

            // Every lesson made it onto the station, and each sits in breathable air.
            var lessons = 0;
            var stale = new List<string>();
            var papers = entMan.EntityQueryEnumerator<PaperComponent, TransformComponent, MetaDataComponent>();
            while (papers.MoveNext(out var uid, out _, out var xform, out var meta))
            {
                if (xform.GridUid != station || !meta.EntityName.StartsWith("lesson "))
                    continue;
                lessons++;
                var mix = atmos.GetTileMixture((uid, xform));
                if (mix == null || mix.Pressure < 85 || mix.Pressure > 120)
                    stale.Add($"{meta.EntityName}: {mix?.Pressure ?? 0:F0} kPa");
            }

            Assert.That(lessons, Is.GreaterThanOrEqualTo(170), "Some lesson papers are missing from the station.");
            Assert.That(stale, Is.Empty, $"Bad air pressure at lessons:\n{string.Join("\n", stale.Take(30))}");
        });
    }

    /// <summary>
    /// The salvage dock's GridFill docks the mining shuttle at round start, so salvage players have a ship to fly.
    /// </summary>
    [Test]
    [EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.GridFill), true)]
    public async Task SalvageShuttleDocks()
    {
        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();

        await LoadTutorial();
        await Pair.RunTicksSync(10);

        await server.WaitAssertion(() =>
        {
            var docks = entMan.EntityQuery<DockingComponent, MetaDataComponent>()
                .Where(d => d.Item2.EntityPrototype?.ID == "AirlockExternalGlassShuttleTutorialSalvage").ToList();
            Assert.That(docks, Has.Count.EqualTo(1), "The salvage dock is missing.");
            var dock = docks[0].Item1;
            Assert.That(dock.Docked, "The salvage shuttle did not dock at round start.");

            var shuttle = entMan.GetComponent<TransformComponent>(dock.DockedWith!.Value).GridUid!.Value;
            Assert.That(entMan.HasComponent<ShuttleComponent>(shuttle), "The docked grid is not a shuttle.");
            Assert.That(entMan.EntityQuery<ShuttleConsoleComponent, TransformComponent>().Any(c => c.Item2.GridUid == shuttle),
                "The salvage shuttle has no pilot console.");
        });
    }
}
