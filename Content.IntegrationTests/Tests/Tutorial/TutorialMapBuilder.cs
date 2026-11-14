#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Content.IntegrationTests.Fixtures;
using Content.IntegrationTests.Fixtures.Attributes;
using Content.Server.Atmos.Components;
using Content.Server.Shuttles.Components;
using Content.Shared.CCVar;
using Content.Shared.Doors.Components;
using Content.Shared.Paper;
using Content.Shared.Station.Components;
using Robust.Shared.EntitySerialization;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Maths;
using Robust.Shared.Physics.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.IntegrationTests.Tests.Tutorial;

/// <summary>
/// Builds Resources/Maps/tutorial.yml from the layout JSON written by Tools/tutorial_map/generate.py:
/// it loads Box Station and puts each lesson (a table of numbered papers, plus any practice props) on free floor
/// in its real room, found by the room's anchor: the job's spawn point or the room's navigation beacon.
/// This is a tool, not a regular test: it only runs when asked for by name, e.g.
/// <c>dotnet test Content.IntegrationTests --filter "FullyQualifiedName~TutorialMapBuilder"</c>
/// with TUTORIAL_LAYOUT and TUTORIAL_OUTPUT set to file paths.
/// </summary>
[TestFixture]
[Explicit("Map generation tool; run on demand only.")]
public sealed class TutorialMapBuilder : GameTest
{
    public override PoolSettings PoolSettings => new() { Dirty = true };

    private sealed record LessonItem(string P, string? Paper, string? Name, bool? Table);

    private sealed record Lesson(string Title, List<string> Anchors, List<LessonItem> Items);

    private sealed record DockSwap(string Proto, string Near);

    private sealed record Layout(string StationId, string BaseMap, int Rtgs, DockSwap? SalvageDock, List<Lesson> Overlays);

    [Test]
    [EnsureCVar(Side.Server, typeof(CCVars), nameof(CCVars.GridFill), false)]
    public async Task BuildTutorialMap()
    {
        var layoutPath = Environment.GetEnvironmentVariable("TUTORIAL_LAYOUT");
        var outputPath = Environment.GetEnvironmentVariable("TUTORIAL_OUTPUT");
        Assert.That(layoutPath, Is.Not.Null.And.Not.Empty, "Set TUTORIAL_LAYOUT to the layout JSON path.");
        Assert.That(outputPath, Is.Not.Null.And.Not.Empty, "Set TUTORIAL_OUTPUT to the map YAML path to write.");

        var layout = JsonSerializer.Deserialize<Layout>(
            File.ReadAllText(layoutPath!),
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;

        var server = Pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var protoMan = server.ResolveDependency<IPrototypeManager>();
        var mapSys = entMan.System<SharedMapSystem>();
        var xformSys = entMan.System<SharedTransformSystem>();
        var paperSys = entMan.System<PaperSystem>();
        var metaSys = entMan.System<MetaDataSystem>();
        var loader = entMan.System<MapLoaderSystem>();

        // Fail early, with every bad id at once, instead of on the first spawn.
        var unknown = layout.Overlays.SelectMany(o => o.Items.Select(i => i.P).Concat(o.Anchors))
            .Append(layout.SalvageDock?.Proto ?? "Table")
            .Distinct().Where(p => !protoMan.HasIndex<EntityPrototype>(p)).ToList();
        Assert.That(unknown, Is.Empty, $"Unknown entity prototypes: {string.Join(", ", unknown)}");

        await server.WaitAssertion(() =>
        {
            var opts = DeserializationOptions.Default with { InitializeMaps = false };
            Assert.That(loader.TryLoadMap(new ResPath(layout.BaseMap), out var map, out var grids, opts),
                $"Could not load the base map {layout.BaseMap}.");
            var grid = grids!.OrderByDescending(g => g.Comp.LocalAABB.Width * g.Comp.LocalAABB.Height).First();
            var placer = new RoomPlacer(entMan, mapSys, grid);

            // Box's dock nearest Salvage becomes one that docks a mining shuttle at round start.
            if (layout.SalvageDock is { } dockSwap)
            {
                var near = placer.FindAnchor(new[] { dockSwap.Near });
                Assert.That(near, Is.Not.Null, $"No {dockSwap.Near} on the base map.");
                var docks = entMan.EntityQuery<DockingComponent, TransformComponent>(true)
                    .Where(d => d.Item2.GridUid == grid.Owner && d.Item2.Anchored && !entMan.HasComponent<GridFillComponent>(d.Item1.Owner))
                    .OrderBy(d => (mapSys.TileIndicesFor(grid, grid, d.Item2.Coordinates) - near!.Value).LengthSquared)
                    .ToList();
                Assert.That(docks, Is.Not.Empty, "The base map has no free docking airlock.");
                var (_, dockXform) = docks[0];
                var coords = dockXform.Coordinates;
                var rotation = dockXform.LocalRotation;
                entMan.DeleteEntity(docks[0].Item1.Owner);
                var swapped = entMan.SpawnEntity(dockSwap.Proto, coords);
                xformSys.SetLocalRotation(swapped, rotation);
            }

            foreach (var lesson in layout.Overlays)
            {
                var anchor = placer.FindAnchor(lesson.Anchors);
                Assert.That(anchor, Is.Not.Null, $"No anchor for {lesson.Title}: none of {string.Join(", ", lesson.Anchors)} is on the base map.");
                var spots = new Queue<Vector2i>(placer.FreeTiles(anchor!.Value, placer.FloodRoom(anchor.Value)));
                Vector2i? tableSpot = null;

                foreach (var item in lesson.Items)
                {
                    Vector2i spot;
                    if (item.Paper != null && tableSpot != null)
                    {
                        spot = tableSpot.Value;   // papers share the lesson table
                    }
                    else
                    {
                        do
                        {
                            if (spots.Count == 0)
                            {
                                // A full room: spill over to the nearest free floor, through its door if need be.
                                foreach (var t in placer.FreeTilesNear(anchor.Value))
                                    spots.Enqueue(t);
                            }

                            Assert.That(spots.Count, Is.GreaterThan(0), $"No free floor near {lesson.Title} for {item.P}.");
                            spot = spots.Dequeue();
                        } while (!placer.Take(spot));
                    }

                    var uid = entMan.SpawnEntity(item.P, mapSys.GridTileToLocal(grid, grid, spot));
                    if (item.Table == true)
                        tableSpot = spot;
                    if (item.Name != null)
                        metaSys.SetEntityName(uid, item.Name);
                    if (item.Paper != null && entMan.TryGetComponent(uid, out PaperComponent? paper))
                        paperSys.SetContent((uid, paper), item.Paper);
                }
            }

            // Box starts on stored power. RTGs on its HV network keep it running for a long solo session.
            var placed = placer.PlaceOnCable("CableHV", "GeneratorRTG", layout.Rtgs);
            Assert.That(placed, Is.EqualTo(layout.Rtgs), $"Only found room for {placed} of {layout.Rtgs} RTGs on the base map's HV network.");

            // BecomesStation is "mapping only"; this tool is a mapper, so it sets the id directly.
#pragma warning disable RA0002
            entMan.EnsureComponent<BecomesStationComponent>(grid).Id = layout.StationId;
#pragma warning restore RA0002

            using var writer = new StreamWriter(outputPath!);
            Assert.That(loader.TrySaveMap(map!.Value.Owner, writer), "Saving the tutorial map failed.");
        });
    }

    /// <summary>
    /// Finds room on an existing map: the room around an anchor entity (bounded by walls, windows and doors) and
    /// free floor in and near it.
    /// </summary>
    private sealed class RoomPlacer
    {
        private const int MaxRoomTiles = 400;

        private static readonly Vector2i[] Cardinals = { Vector2i.Up, Vector2i.Down, Vector2i.Left, Vector2i.Right };

        private readonly IEntityManager _entMan;
        private readonly SharedMapSystem _map;
        private readonly Entity<MapGridComponent> _grid;
        private readonly HashSet<Vector2i> _taken = new();

        public RoomPlacer(IEntityManager entMan, SharedMapSystem map, Entity<MapGridComponent> grid)
        {
            _entMan = entMan;
            _map = map;
            _grid = grid;
        }

        /// <summary>Marks a tile as used so later lessons nearby do not stack on it.</summary>
        public bool Take(Vector2i tile) => _taken.Add(tile);

        /// <summary>The tile of the first entity of the first prototype in the list that the map has.</summary>
        public Vector2i? FindAnchor(IEnumerable<string> protos)
        {
            foreach (var proto in protos)
            {
                // The map is not initialized yet, so its entities are paused: include them.
                var found = _entMan.EntityQuery<MetaDataComponent, TransformComponent>(true)
                    .Where(x => x.Item1.EntityPrototype?.ID == proto && x.Item2.GridUid == _grid.Owner)
                    .OrderBy(x => x.Item1.Owner.Id)
                    .Select(x => (Vector2i?) _map.TileIndicesFor(_grid, _grid, x.Item2.Coordinates))
                    .FirstOrDefault();
                if (found != null)
                    return found;
            }

            return null;
        }

        /// <summary>Tiles reachable from the anchor without crossing a wall, window or door.</summary>
        public List<Vector2i> FloodRoom(Vector2i start)
        {
            var room = new List<Vector2i>();
            var seen = new HashSet<Vector2i> { start };
            var queue = new Queue<Vector2i>();
            queue.Enqueue(start);
            while (queue.Count > 0 && room.Count < MaxRoomTiles)
            {
                var tile = queue.Dequeue();
                room.Add(tile);
                foreach (var dir in Cardinals)
                {
                    var next = tile + dir;
                    if (seen.Add(next) && IsFloor(next) && !Blocks(next))
                        queue.Enqueue(next);
                }
            }

            return room;
        }

        /// <summary>Open floor in the room, nearest the anchor first, never next to a door.</summary>
        public List<Vector2i> FreeTiles(Vector2i anchor, List<Vector2i> room) => room
            .Where(t => !_taken.Contains(t) && !HasSolid(t) && !NextToDoor(t))
            .OrderBy(t => (t - anchor).LengthSquared)
            .ToList();

        /// <summary>Free floor within a short walk of the anchor, passing through doors but not walls.</summary>
        public List<Vector2i> FreeTilesNear(Vector2i start)
        {
            var found = new List<Vector2i>();
            var seen = new HashSet<Vector2i> { start };
            var queue = new Queue<(Vector2i Tile, int Steps)>();
            queue.Enqueue((start, 0));
            while (queue.Count > 0)
            {
                var (tile, steps) = queue.Dequeue();
                if (!_taken.Contains(tile) && !HasSolid(tile) && !NextToDoor(tile))
                    found.Add(tile);
                if (steps >= 20)
                    continue;
                foreach (var dir in Cardinals)
                {
                    var next = tile + dir;
                    if (seen.Add(next) && IsFloor(next) && !IsWall(next))
                        queue.Enqueue((next, steps + 1));
                }
            }

            return found;
        }

        /// <summary>Spawns up to <paramref name="count"/> machines on free tiles that have the given cable.</summary>
        public int PlaceOnCable(string cable, string proto, int count)
        {
            var spots = _entMan.EntityQuery<MetaDataComponent, TransformComponent>(true)
                .Where(x => x.Item1.EntityPrototype?.ID == cable && x.Item2.GridUid == _grid.Owner)
                .Select(x => _map.TileIndicesFor(_grid, _grid, x.Item2.Coordinates))
                .Where(t => !_taken.Contains(t) && !HasSolid(t) && !NextToDoor(t) && IsFloor(t))
                .OrderBy(t => t.X).ThenBy(t => t.Y)
                .ToList();
            var placed = 0;
            foreach (var tile in spots)
            {
                if (placed == count)
                    break;
                // Keep RTGs apart so they never wall off a corridor.
                if (Neighbours(tile).Any(n => _taken.Contains(n)))
                    continue;
                _taken.Add(tile);
                _entMan.SpawnEntity(proto, _map.GridTileToLocal(_grid, _grid, tile));
                placed++;
            }

            return placed;
        }

        private static IEnumerable<Vector2i> Neighbours(Vector2i t)
        {
            for (var dx = -1; dx <= 1; dx++)
            for (var dy = -1; dy <= 1; dy++)
                if (dx != 0 || dy != 0)
                    yield return t + new Vector2i(dx, dy);
        }

        private bool IsFloor(Vector2i tile) => !_map.GetTileRef(_grid, _grid, tile).Tile.IsEmpty;

        private IEnumerable<EntityUid> Anchored(Vector2i tile)
        {
            var e = _map.GetAnchoredEntitiesEnumerator(_grid, _grid, tile);
            while (e.MoveNext(out var uid))
                yield return uid.Value;
        }

        private bool Blocks(Vector2i tile) => Anchored(tile).Any(u => _entMan.HasComponent<AirtightComponent>(u));

        private bool IsWall(Vector2i tile) =>
            Anchored(tile).Any(u => _entMan.HasComponent<AirtightComponent>(u)) &&
            !Anchored(tile).Any(u => _entMan.HasComponent<DoorComponent>(u));

        private bool HasSolid(Vector2i tile) => Anchored(tile).Any(u =>
            _entMan.TryGetComponent(u, out PhysicsComponent? body) && body.CanCollide && body.Hard ||
            _entMan.HasComponent<AirtightComponent>(u));

        private bool NextToDoor(Vector2i tile) =>
            Cardinals.Append(Vector2i.Zero).Any(d => Anchored(tile + d).Any(u => _entMan.HasComponent<DoorComponent>(u)));
    }
}
