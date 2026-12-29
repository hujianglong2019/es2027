"""Extract training plan shops and merchant dialogue from Steam Build 3483620."""

import argparse
import json
from pathlib import Path

import UnityPy

from extract_career_outings import read_strings


STORE_MANAGER = 8838999116427426215
MERCHANTS = (
    (1, 3057883797388578260),
    (6, 8344494646193779136),
    (14, 764285120237072740),
    (15, 7126215006427012049),
    (16, 6899969075318064854),
    (7, 3277532418502129677),
)
TRAITS = ("Quality", "Intelligence", "Stamina", "Aesthetic", "Labour")


def graph(asset):
    return json.loads(asset["_serializedGraph"])["nodes"]


def requirement(node):
    return node.get("_condition", {}).get("_gameRequirement", {})


def offers(store, resolve, strings):
    for stock in store["_goods"]:
        assert stock["_maxCount"] == 1
        good = resolve(stock["_good"])
        assert good["_useImmediately"] == 1 and good["_useOnce"] == 1
        action, = good["_effect"]
        assert action["_type"] == 0 and action["_item"]["_type"] == 110
        item = resolve(action["_item"]["_trainPlan"])
        assert item["_heroCount"] == 1 and not item["_isAll"] and not item["_isCommon"]
        assert not item["_stress"]
        yield {
            "id": good["_id"],
            "price": good["_cost"],
            "plan": {
                "id": item["ID"], "name": strings[item["_name"]],
                "level": item["_level"], "exp": item["_exp"], "heroCount": item["_heroCount"],
                "character": item["_character"], "understand": item["_understand"],
                "stamina": item["_stamina"], "fans": item["_fans"],
                "roleCharacter": item["_roleCharacter"], "roleCharacterAbility": item["_roleCharacterAbility"],
                "icon": "PlayerCareer/FreeTime/training-shop-plan",
            },
        }, (item["_icon"]["m_PathID"], good["_icon"]["m_PathID"]), good["_costType"]


def read_stores(scene, root, stores, resolve, strings):
    dialogue_assets = [resolve(ref) for ref in root["_objectReferences"] if ref["m_PathID"]]
    assert len(dialogue_assets) == (1 if scene == 1 else 3)
    for dialogue in dialogue_assets:
        nodes = graph(dialogue)
        lines = {node["statement"]["_text"][-4:]: strings[node["statement"]["_text"]]
                 for node in nodes if "statement" in node}
        choices, = [node["availableChoices"] for node in nodes if "availableChoices" in node]
        store_ids = [node["_action"]["_effect"]["_store"] for node in nodes
                     if "_store" in node.get("_action", {}).get("_effect", {})]
        gates = [condition for node in nodes if (condition := requirement(node))]
        required_trait = -1
        if scene == 1:
            assert len(store_ids) == 3 and all(condition["_type"] == "DateRequire" for condition in gates)
            assert [condition["_requiredDate"]["_month"] for condition in gates] == [6, 5]
            months = (6, 5, 4)
        else:
            gate, = gates
            assert gate["_type"] == "CharacterAbilityLevel"
            required_trait = TRAITS.index(gate.get("_characterAbilityLevel", "Quality"))
            months = (int(gate["_quantity"]) + 3,)
        for month, key in zip(months, store_ids, strict=True):
            assert int(key.split(".")[-2][-2:]) == month - 3
            store = stores[key]
            assert store["_refreshDay"] == 0
            goods, icons, currencies = zip(*offers(store, resolve, strings), strict=True)
            assert currencies == ((1,) if scene == 1 else (0,)) * len(goods)
            yield {
                "scene": scene, "month": month, "requiredTrait": required_trait,
                "requiredLevel": month - 3 if required_trait >= 0 else 0,
                "name": strings[key], "merchant": strings[
                    "STRINGS.CAREER.FUNC_CONTENT.SOCIAL_STORE_01.DIG_01.NPC_NAME"],
                "greeting": [lines["1001"], lines["1002"]],
                "choices": [strings[node["statement"]["_text"]] for node in choices],
                "decline": lines["1005"], "approved": [lines["1008"]] if required_trait >= 0 else [],
                "refused": [lines["1006"], lines["1007"]] if required_trait >= 0 else [],
                "goods": goods,
            }, icons


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("career_data", type=Path)
    parser.add_argument("strings_pot", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    strings = read_strings(args.strings_pot)
    bundle = UnityPy.load(str(args.career_data))
    assets = {asset.path_id: asset for asset in bundle.objects}

    def resolve(reference):
        return assets[reference["m_PathID"]].read_typetree()

    manager = assets[STORE_MANAGER].read_typetree()
    stores = {store["_name"]: store for store in map(resolve, manager["_stores"])}
    catalog = []
    icon_ids = set()
    for scene, root in MERCHANTS:
        for store, icons in read_stores(scene, assets[root].read_typetree(), stores, resolve, strings):
            catalog.append(store)
            icon_ids.update(icons)
    assert len(catalog) == 18 and sum(len(store["goods"]) for store in catalog) == 36
    args.output.mkdir(parents=True, exist_ok=True)
    (args.output / "training-shops.json").write_text(
        json.dumps({"shops": sorted(catalog, key=lambda store: (store["scene"], store["month"]))},
                   ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    (icon, goods_icon), = icon_ids
    assets[goods_icon].read().image.save(args.output / "training-shop-good.png")
    assets[icon].read().image.save(args.output / "training-shop-plan.png")


if __name__ == "__main__":
    main()
