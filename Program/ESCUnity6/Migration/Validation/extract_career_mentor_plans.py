"""Read the three months of coach lesson requirements and awards in Build 3483620."""
import argparse
import json
from pathlib import Path

import UnityPy

from extract_career_outings import TRAITS, read_strings

# Career scene, dialogue root. The training room's second choice calls DT_NTP_Root.
ROOTS = {2: -7197507645990476580, 6: -1893580202219561153, 14: -2492546347178471585,
         15: 5873294017735913982, 16: -5192118743460133777, 7: -235397618848511151}
ROLES = ["", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support"]


def extract(objects, strings):
    def graph(key):
        data = objects[key].read_typetree()
        return (json.loads(data["_serializedGraph"])["nodes"],
                [ref["m_PathID"] for ref in data["_objectReferences"]])

    def plan(key):
        data = objects[key].read_typetree()
        assert data["_heroCount"] == 1 and data["_icon"]["m_PathID"] == -7321198636502718004
        assert not data["_isCommon"] and not data["_fans"]
        return {
            "id": data["ID"], "name": strings[data["_name"]], "icon": "PlayerCareer/FreeTime/training-shop-plan",
            "isAll": bool(data["_isAll"]),
            **{name: data["_" + name] for name in ("level", "exp", "heroCount", "character", "understand",
                                                    "stamina", "stress", "roleCharacter", "roleCharacterAbility")},
        }

    def lesson(key, scene, month, stage):
        nodes, refs = graph(key)
        rewards = [node["_action"]["_effect"]["_item"] for node in nodes if "_action" in node
                   and node["_action"].get("_effect", {}).get("_item", {}).get("_type") == "TrainPlan"]
        plans = [plan(refs[item["_trainPlan"]]) for item in rewards]
        assert len(plans) == (2 if scene == 14 else 1)
        requirements = []
        any_role = False
        for node in nodes:
            if "_condition" in node:
                c = node["_condition"]
                if "conditions" in c:
                    # ConditionList's omitted mode is AllTrueRequired.
                    assert c.get("checkMode", "AllTrueRequired") in ("AnyTrueSuffice", "AllTrueRequired")
                    any_role = c.get("checkMode") == "AnyTrueSuffice"
                requirements.extend(entry["_gameRequirement"] for entry in c.get("conditions", [c]))
        checks = [item for item in requirements if item["_type"] == "SkillCheck"]
        ability = [item for item in requirements if item["_type"] == "CharacterAbilityLevel"]
        assert len(checks) == len(plans) and len(ability) == (0 if scene == 2 else 1)
        rules = set()
        for idx, condition in enumerate(checks):
            spec = condition["_skillCheck"]
            assert bool(spec.get("_allType")) == plans[idx]["isAll"]
            # CfgCareerConditionSkill defaults to one star and Assassin.
            if not plans[idx]["isAll"]:
                assert ROLES[plans[idx]["character"]] == spec.get("_character", "Assassin")
            rules.add((int(condition["_quantity"]), spec.get("_level", 1), bool(spec.get("_common"))))
        (count, level, common), = rules
        return {
            "scene": scene, "month": month, "stage": stage, "count": count, "stars": level, "common": common,
            "trait": TRAITS.index(ability[0].get("_characterAbilityLevel", "Quality")) if ability else -1,
            "rank": int(ability[0]["_quantity"]) if ability else 0, "anyRole": any_role, "plans": plans,
        }

    result = []
    for scene, root in ROOTS.items():
        nodes, branches = graph(root)
        assert [n["_condition"]["_gameRequirement"]["_requiredDate"]["_month"]
                for n in nodes if "_condition" in n] == [6, 5]
        for month, branch in enumerate(reversed(branches[1:]), 4):
            if scene == 2:
                result.append(lesson(branch, scene, month, 1))
                continue
            nodes, refs = graph(branch)
            targets = [refs[n["_action"]["_effect"]["_dialog"]] for n in nodes if "_action" in n]
            assert [objects[t].read_typetree()["m_Name"] for t in targets] == ["DT_Plan_02", "DT_Plan_01"]
            for stage, key in enumerate(reversed(targets), 1):
                result.append(lesson(key, scene, month, stage))
    assert len(result) == 33 and len({p["id"] for item in result for p in item["plans"]}) == 39
    return {"lessons": result}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("career_data", type=Path)
    parser.add_argument("strings_pot", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    data = extract({item.path_id: item for item in UnityPy.load(str(args.career_data)).objects},
                   read_strings(args.strings_pot))
    args.output.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
