"""Verify the chapter-one ending actions and residual calendar rows in Steam Build 3483620."""

import argparse
from datetime import date, timedelta
import json
from pathlib import Path

import UnityPy


SCHEDULE = -2413964765984669845
CITY_FINAL = 7220164566234247917
FINISH = -3095996013789889083
GIVE_UP = -1010238945432068475
DEFEAT = 1311823038205228317
CHOOSE = 4319300694055314376


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("career_data", type=Path)
    args = parser.parse_args()
    objects = {obj.path_id: obj for obj in UnityPy.load(str(args.career_data)).objects}

    def tree(path):
        return objects[path].read_typetree()

    def graph(path):
        dialogue = tree(path)
        return dialogue, json.loads(dialogue["_serializedGraph"])

    schedule = tree(SCHEDULE)
    start = date(schedule["_startYear"], schedule["_startMonth"], schedule["_startDay"])
    end = date(schedule["_endYear"], schedule["_endMonth"], schedule["_endDay"])
    final = date(2017, 6, 24)
    offset = (final - start).days
    assert schedule["_schedules"][offset]["m_PathID"] == CITY_FINAL
    events = [event for slot in tree(CITY_FINAL)["_schedules"] for event in slot.get("_events", [])]
    assert any(event["_dialog"]["m_PathID"] == FINISH for event in events)
    for endpoint in (FINISH, GIVE_UP, DEFEAT):
        dialogue, definition = graph(endpoint)
        actions = [node["_action"] for node in definition["nodes"] if "_action" in node]
        jump, = [action for action in actions if action["$type"].endswith(".DialogStart")]
        assert dialogue["_objectReferences"][jump["_dialog"]]["m_PathID"] == CHOOSE
        assert all(action.get("_effect", {}).get("_type") != "NextTime" for action in actions)
        print(f"{dialogue['m_Name']} -> END_Choose")
    chooser, definition = graph(CHOOSE)
    assert chooser["m_Name"] == "END_Choose"
    actions = [node["_action"]["_effect"]["_type"] for node in definition["nodes"] if "_action" in node]
    assert actions == ["LoadLastSave", "RestartGame", "QuitGame"]
    print("END_Choose actions: " + ", ".join(actions))
    later = []
    for index, row in enumerate(schedule["_schedules"][offset + 1:], offset + 1):
        if row["m_PathID"]:
            later.append(start + timedelta(days=index))
    assert later == [final + timedelta(days=day) for day in range(1, 7)]
    print("Later nonempty schedule rows: " + ", ".join(str(day) for day in later))
    print(f"Configured calendar EndDay: {end}")


if __name__ == "__main__":
    main()
