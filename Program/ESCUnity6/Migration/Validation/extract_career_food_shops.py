"""Extract restaurant inventory, offers and the shared icon from Steam Build 3483620."""

import argparse
import json
from pathlib import Path

import UnityPy

from extract_career_outings import read_strings


SITES = {
    10: (2994879305746497849, -4571363965646748776),
    11: (-2336896689851994572, 8551321458082669935),
    12: (-4913894384531498752, -8078259782203108855),
}
WEEKDAYS = ["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"]


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("career_data", type=Path)
    parser.add_argument("strings_pot", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    strings = read_strings(args.strings_pot)
    bundle = UnityPy.load(str(args.career_data))
    assets = {obj.path_id: obj for obj in bundle.objects}
    foods = []
    icons = set()
    for scene, (store_id, dialogue_id) in SITES.items():
        store = assets[store_id].read_typetree()
        stock, = store["_goods"]
        good = assets[stock["_good"]["m_PathID"]].read_typetree()
        assert (good["_costType"], good["_useImmediately"], good["_useOnce"], good["_useType"]) == (0, 0, 0, 1)
        # UICareerBagPanel applies the NPC item payload to every target, including the player.
        effects = {}
        for action in good["_effect"]:
            assert action["_type"] == 10
            item = action["_npcItem"]
            effects[{70: "stress", 80: "spirit"}[item["_type"]]] = item["_itemCount"]
        source = assets[dialogue_id].read_typetree()
        graph = json.loads(source["_serializedGraph"])
        options, = [node["availableChoices"] for node in graph["nodes"] if node["$type"].endswith("MultipleChoiceNode")]
        matching, = [option["condition"] for option in options if option.get("condition")]
        assert matching["checkMode"] == "AnyTrueSuffice"
        conditions = [condition["_gameRequirement"] for condition in matching["conditions"]]
        assert all(condition["_type"] == "WeedDayRequire" for condition in conditions)
        assert any(node.get("_action", {}).get("_effect", {}).get("_store") == store["_name"] for node in graph["nodes"])
        foods.append({
            "scene": scene, "id": good["_id"], "name": strings[good["_name"]],
            "description": strings[good["_description"]], "cost": good["_cost"], "stock": stock["_maxCount"],
            "refreshDay": store["_refreshDay"],
            "weekdays": [WEEKDAYS.index(condition.get("_requiredWeekday", "Monday")) for condition in conditions],
            **effects,
        })
        icons.add(good["_icon"]["m_PathID"])
    args.output.mkdir(parents=True, exist_ok=True)
    (args.output / "restaurant-shops.json").write_text(
        json.dumps({"foods": foods}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    icon, = icons
    assets[icon].read().image.save(args.output / "restaurant-item.png")


if __name__ == "__main__":
    main()
