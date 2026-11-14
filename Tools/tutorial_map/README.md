# Tutorial Station generator

`Resources/Maps/tutorial.yml` is Box Station with lessons placed in its real rooms, for learning the station and
every job solo. Each lesson is a table of numbered papers (plus a few practice props) beside the job's spawn point
or the room's navigation beacon. It is generated: change the lessons here and regenerate, rather than editing the
map in the mapping editor, or your edits are lost the next time someone regenerates it.

| File | What it holds |
| --- | --- |
| `rooms.py` | Every lesson's papers and practice task, and `PLACEMENTS`: which Box room each lesson goes in, and its props. |
| `generate.py` | Turns `rooms.py` into a layout JSON for the builder. |
| `Content.IntegrationTests/Tests/Tutorial/TutorialMapBuilder.cs` | Loads Box, places each lesson on free floor in its room, adds RTGs and the salvage dock, and saves the map. Explicit: it never runs in CI. |
| `Content.IntegrationTests/Tests/Tutorial/TutorialMapTest.cs` | Regular tests: every lesson is on the station in breathable air, power and gravity hold (no worse than stock Box), and the salvage shuttle docks. |
| `Resources/Prototypes/Maps/tutorial.yml` | The `Tutorial` game map: every job, unlimited slots. Not in any map pool. |
| `Resources/Prototypes/Entities/Stations/nanotrasen.yml` | `TutorialNanotrasenStation`: no arrivals, evacuation, cargo shuttle, expeditions or random events. |
| `Resources/Prototypes/Entities/Structures/Doors/Airlocks/tutorial.yml` | The salvage dock airlock. It replaces Box's dock nearest Salvage, and its `GridFill` docks `/Maps/Shuttles/mining.yml` at round start (when `shuttle.grid_fill` is on, as in normal play). |

Besides the lessons, the builder makes two changes to Box: 20 RTGs on its HV network, so a long solo session never
runs out of stored power, and the salvage dock above.

## Regenerating

```bash
python3 Tools/tutorial_map/generate.py /tmp/tutorial_layout.json
```

```bash
TUTORIAL_LAYOUT=/tmp/tutorial_layout.json TUTORIAL_OUTPUT=$PWD/Resources/Maps/tutorial.yml dotnet test Content.IntegrationTests --filter "FullyQualifiedName~TutorialMapBuilder"
```

```bash
dotnet test Content.IntegrationTests --filter "FullyQualifiedName~TutorialMapTest|FullyQualifiedName~PostMapInitTest&Name~utorial"
```

The builder lists every unknown entity id before it spawns anything, and fails with the lesson's name if it cannot
find a lesson's room or free floor near it.

## Playing it

Start a local server, open the console and run `forcemap Tutorial`, then `restartround`.
Set the job you want as your top priority and ready up. To change job mid-round, run `respawn` and late-join as any
job; late joiners arrive in Arrivals, next to the welcome lessons.

A one-player server never rolls antagonists, so the antagonist lessons (in the Dorms and by Evac) tell you to make
yourself one: right-click your character, **Antag ctrl**, then **Make Traitor** and so on. On a local server you are
host admin.

## Adding a lesson

Write the room's dict (title, papers) in `rooms.py`, add a practice task to `TASKS`, and add it to a `PLACEMENTS`
group with the anchors to try (a job's spawn point is tried automatically, then any beacons you list) and any props.
