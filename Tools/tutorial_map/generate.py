#!/usr/bin/env python3
"""
Generates the layout JSON for the Tutorial Station: Box Station with lessons placed in its real rooms.

  python3 Tools/tutorial_map/generate.py layout.json

The JSON is turned into Resources/Maps/tutorial.yml by the explicit integration test
Content.IntegrationTests/Tests/Tutorial/TutorialMapBuilder.cs, which loads Box, finds each lesson's room by its
anchor (the job's spawn point or the room's navigation beacon), puts a lesson table with numbered papers and any
practice props on free floor there, and saves the map. See Tools/tutorial_map/README.md.
"""
import json
import sys

from rooms import PLACEMENTS, TASKS, HUB_PAPERS, SALVAGE_DOCK_PAPERS, SALVAGE_DOCK_TITLE

STATION_ID = "Tutorial"
BASE_MAP = "/Maps/box.yml"
BASE_RTGS = 20   # extra RTGs on Box's HV network, so a long solo session never runs out of stored power
SALVAGE_DOCK = "AirlockExternalGlassShuttleTutorialSalvage"

# The Basics lessons sit in Arrivals, except the survival lesson in EVA Storage.
BASICS_NEXT = [
    "Next: lesson 2, on another table here in Arrivals.",
    "Next: lesson 3, in EVA Storage. Your PDA's station map shows the way.",
    "Next: lesson 4, back in Arrivals.",
    "Next: lesson 5, on another table here in Arrivals.",
    "Next: lesson 6, on another table here in Arrivals.",
    "You have finished the Basics. Pick a job and visit its department: every department has lessons in its own rooms.",
]


def lesson(group, title, papers, anchors, props, next_note=None):
    items = [{"p": "Table", "table": True}]
    for i, text in enumerate(papers):
        header = f"[italic]{group} · {title} · lesson {i + 1} of {len(papers)}[/italic]\n\n"
        if i == 0 and title in TASKS:
            text += f"\n\n[bold]Practice task:[/bold] {TASKS[title]}"
        if next_note and i == len(papers) - 1:
            text += f"\n\n{next_note}"
        items.append({"p": "Paper", "paper": header + text, "name": f"lesson {i + 1}: {title}"})
    items += [{"p": p} for p in props]
    return {"title": title, "anchors": anchors, "items": items}


def build():
    overlays = [lesson("Welcome", "Welcome", HUB_PAPERS, ["DefaultStationBeaconArrivals"], [])]
    for group, rooms in PLACEMENTS:
        for n, room in enumerate(rooms):
            note = BASICS_NEXT[n] if group == "Basics" else None
            overlays.append(lesson(group, room["title"], room["papers"], room["anchors"], room["props"], note))
    overlays.append(lesson("Cargo", SALVAGE_DOCK_TITLE, SALVAGE_DOCK_PAPERS, [SALVAGE_DOCK], []))
    return {
        "stationId": STATION_ID,
        "baseMap": BASE_MAP,
        "rtgs": BASE_RTGS,
        # Box's dock nearest Salvage becomes a dock that brings its own mining shuttle at round start.
        "salvageDock": {"proto": SALVAGE_DOCK, "near": "DefaultStationBeaconSalvage"},
        "overlays": overlays,
    }


if __name__ == "__main__":
    layout = build()
    with open(sys.argv[1], "w") as f:
        json.dump(layout, f)
    papers = sum(1 for o in layout["overlays"] for i in o["items"] if i["p"] == "Paper")
    print(f"{len(layout['overlays'])} lessons, {papers} papers")
