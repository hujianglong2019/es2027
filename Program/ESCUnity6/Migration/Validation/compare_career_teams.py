"""Compare career team references in a local release bundle with Unity 6, read-only."""
import argparse
import json
import math
from pathlib import Path

import UnityPy


ROOT = Path(__file__).resolve().parents[2] / "Assets" / "Resources" / "PlayerCareer"
TEAM_IDS = set(range(101, 110)) | set(range(9901, 9907))


def project_teams():
    teams = {}
    for relative in (
        "Training/third_evening.json", "Training/may_schedule.json",
        "Training/june_schedule.json", "Training/june_final.json",
        "Qualifier/team.json", "Qualifier/preliminary_team.json",
        "Qualifier/may_knockout.json", "CoachScout/team_9904.json",
    ):
        data = json.loads((ROOT / relative).read_text(encoding="utf-8-sig"))
        sources = data.get("practiceTeams", []) + [data.get("opponent", data)]
        for team in sources:
            key = team.get("id")
            if key not in TEAM_IDS:
                continue
            if key in teams:
                raise ValueError(f"Duplicate project team {key}")
            players = []
            for row in team.get("members", team.get("opponents")):
                level = row["level"]
                if "role" in row:
                    players.append((row["role"], level, row["spirit"], row["stressLimit"]))
                else:
                    players.append((row["id"], level,
                                    row["spiritBase"] + row["spiritPerLevel"] * (level - 1),
                                    row["stressBase"] + row["stressPerLevel"] * (level - 1)))
            teams[key] = (team["name"], players)
    return teams


def release_teams(bundle):
    teams = {}
    env = UnityPy.load(str(bundle))
    for obj in env.objects:
        if obj.type.name != "MonoBehaviour":
            continue
        team = obj.read_typetree()
        key = team.get("ID")
        if key not in TEAM_IDS or not team.get("m_Name", "").startswith("Team_"):
            continue
        if key in teams:
            raise ValueError(f"Duplicate release team {key}")
        players = []
        for entry in team["_members"]:
            if entry["m_FileID"]:
                raise ValueError(f"External role reference in team {key}")
            row = obj.assets_file.objects[entry["m_PathID"]].read_typetree()
            level = row["_level"]
            spirit, stress = row["_spirit"], row["_stress"]
            players.append((row["ID"], level, spirit["_base"] + spirit["_add"] * (level - 1),
                            stress["_base"] + stress["_add"] * (level - 1)))
        teams[key] = players
    return teams


def check_receipts(path, project, release):
    # Mirror the pool and divisor in ValidReceiptExperience. This is not a save validator.
    save = json.loads(path.read_text(encoding="utf-8-sig"))
    receipts = save["eveningPractice"]["receipts"] or []
    changed = 0
    for receipt in receipts:
        awards = [xp for xp in receipt["experience"] if xp > 0]
        if not awards:
            continue
        key = receipt["opponent"]
        factor = 5 if receipt["result"]["winnerSide"] == 0 else 2

        def matches(team):
            amount = sum(factor * 1.1 ** (row[1] - 1) for row in team) / len(awards)
            return all(math.isclose(amount, value, rel_tol=1e-6) for value in awards)

        if not matches(project[key][1]):
            raise ValueError(f"Existing receipt for team {key} differs from the project experience pool")
        if not matches(release[key]):
            changed += 1
    print(f"Friendly receipts that would differ after replacing levels: {changed}/{len(receipts)}.")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("career_data", type=Path)
    parser.add_argument("--save", type=Path, help="Read a Unity 6 career checkpoint and compare friendly XP pools.")
    parser.add_argument("--strict", action="store_true", help="Exit 1 on differences in level, spirit or stress.")
    args = parser.parse_args()
    release = release_teams(args.career_data.resolve(strict=True))
    project = project_teams()
    if set(project) != TEAM_IDS or set(release) != TEAM_IDS:
        raise ValueError(f"Missing teams in project {TEAM_IDS - project.keys()} or bundle {TEAM_IDS - release.keys()}")
    mismatches = 0
    print("team / name / level / spirit / stress (project -> release)")
    for key in sorted(TEAM_IDS):
        name, local = project[key]
        source = release[key]
        if len(source) != 5 or [p[0] for p in local] != [p[0] for p in source]:
            raise ValueError(f"Roster or seat order differs in team {key}: {local} vs {source}")
        changes = []
        for index in (1, 2, 3):
            pairs = dict.fromkeys((a[index], b[index]) for a, b in zip(local, source))
            changes.append(", ".join(f"{a:g} -> {b:g}" if a != b else f"{a:g}" for a, b in pairs))
        print(key, name, *changes, sep=" / ")
        mismatches += local != source
    print(f"Matched 75 roster seats. Teams with attribute differences: {mismatches}/{len(TEAM_IDS)}.")
    if args.save:
        check_receipts(args.save, project, release)
    return int(args.strict and mismatches != 0)


if __name__ == "__main__":
    raise SystemExit(main())
