"""Extract repeatable free-time dialogue from a Steam Build 3483620 career_data bundle."""

import argparse
import ast
import json
from pathlib import Path

import UnityPy


SITES = {
    6: (2610336324879180101, -989126570209372274),
    7: (6435913172943225468, 3207918194162329707),
    14: (-1452079480903472274, 7483816171789344520),
    15: (-4620934260629397794, 4116893072222535225),
    16: (8714357474918723803, -4133138519942492949),
}
TRAITS = ["Quality", "Intelligence", "Stamina", "Aesthetic", "Labour"]
ABILITIES = ["solo", "teamfight", "farm", "consciousness", "judgement"]
CONDITIONS = {
    "MoneyCheck": "Money",
    "Fans": "FanCount",
    "CharacterAbilityValue": "TraitProgress",
    "GameAbility": "GameAbility",
}
# These orders match LegacyPlayerCareer.OutingEffect and OutingRequirement.
OPERATIONS = [
    "None", "Cash", "Trait", "BattleAbility", "Fans", "OpenPhone", "ClosePhone", "Blackout", "Light", "AdvanceTime", "TeamStress"
]
REQUIREMENTS = ["None", "Money", "FanCount", "TraitProgress", "GameAbility"]


def read_strings(path):
    strings = {}
    context = None
    msgid = None
    for line in path.read_text(encoding="utf-8-sig").splitlines():
        if line.startswith("msgctxt "):
            context = ast.literal_eval(line.removeprefix("msgctxt "))
        elif line.startswith("msgid "):
            msgid = ast.literal_eval(line.removeprefix("msgid "))
        elif line.startswith('"') and context and msgid is not None:
            msgid += ast.literal_eval(line)
        elif line.startswith("msgstr ") and context:
            strings[context] = msgid
            context = msgid = None
    return strings


def extract_graph(data, prefix, strings):
    graph = json.loads(data["_serializedGraph"])
    nodes = []

    def show(text):
        return strings[text] if text.startswith("STRINGS.") else text

    for raw in graph["nodes"]:
        kind = raw["$type"].rsplit(".", 1)[-1]
        local = raw["$id"]
        targets = [prefix + connection["_targetNode"]["$ref"]
                   for connection in graph["connections"] if connection["_sourceNode"]["$ref"] == local]
        node = {"id": prefix + local, "next": targets}
        if kind == "StatementNode":
            node["text"] = show(raw["statement"]["_text"])
        elif kind == "MultipleChoiceNode":
            assert all(not choice.get("condition") for choice in raw["availableChoices"])
            node["choices"] = [show(choice["statement"]["_text"]) for choice in raw["availableChoices"]]
            # NodeCanvas finishes the dialogue when a choice has no outgoing connection.
            targets.extend([""] * (len(node["choices"]) - len(targets)))
        elif kind == "ConditionNode":
            requirement = raw["_condition"]["_gameRequirement"]
            node["requirement"] = CONDITIONS[requirement["_type"]]
            node["amount"] = int(requirement["_quantity"])
            if node["requirement"] == "TraitProgress":
                node["attribute"] = TRAITS.index(requirement.get("_characterAbilityValue", TRAITS[0]))
            if node["requirement"] == "GameAbility":
                node["attribute"] = ABILITIES.index(requirement.get("_gameAbility", "farm"))
        elif kind == "ActionNode":
            effect = raw["_action"]["_effect"]
            operation = effect.get("_type", "GetItem")
            if operation == "GetItem":
                item = effect["_item"]
                item_type = item["_type"]
                node["operation"] = {
                    "Money": "Cash", "Ability_Character": "Trait", "Ability_Battle": "BattleAbility", "Fans": "Fans"
                }[item_type]
                node["amount"] = int(item["_itemCount"])
                node["showReceipt"] = effect.get("_showDialog", False)
                if item_type == "Ability_Character":
                    node["attribute"] = TRAITS.index(item.get("_characterAbility", TRAITS[0]))
                if item_type == "Ability_Battle":
                    node["attribute"] = ABILITIES.index(item["_battleAbility"])
                if item_type == "Fans":
                    node["randomAmount"] = item.get("_fansRandom", False)
                    if item.get("_addSNSNotice"):
                        node["notice"] = show(item["_SNSNoticeText"])
            elif operation == "TeamGetItem":
                item = effect["_teamItem"]
                assert item["_type"] == "Stress"
                node.update(operation="TeamStress", amount=int(item["_itemCount"]), showReceipt=effect["_showTeamDialog"])
            else:
                node["operation"] = {
                    "NextTime": "AdvanceTime", "BlackScreenStart": "Blackout", "BlackScreenEnd": "Light",
                    "OpenSNSPhone": "OpenPhone", "CloseSNSPhone": "ClosePhone"
                }[operation]
        else:
            raise ValueError(f"Unsupported node {kind} in {data['m_Name']} {local}")
        if "operation" in node:
            node["operation"] = OPERATIONS.index(node["operation"])
        if "requirement" in node:
            node["requirement"] = REQUIREMENTS.index(node["requirement"])
        nodes.append(node)
    return {"entry": prefix + graph["primeNode"]["$ref"], "nodes": nodes}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("career_data", type=Path)
    parser.add_argument("strings_pot", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    strings = read_strings(args.strings_pot)
    bundle = UnityPy.load(str(args.career_data))
    objects = {item.path_id: item for item in bundle.objects}
    wrappers = [objects[pid].read_typetree() for pid in RANDOM_COMPONENTS]
    slots = []
    for site, (basic, random) in SITES.items():
        random_root = objects[random].read_typetree()
        wrapper = next(item for item in wrappers if item["_dTree"]["m_PathID"] == random)
        weekdays = next(condition["_requiredWeekdayList"] for condition in wrapper["_conditions"]
                        if condition["_type"] == 1000)
        candidates = [reference["m_PathID"] for reference in random_root["_objectReferences"] if reference["m_PathID"]]
        assert len(candidates) == 4
        entries = [extract_graph(objects[pid].read_typetree(), f"calendar:outing:{site}:{number}:", strings)
                   for number, pid in enumerate([basic, *candidates])]
        slot = {"site": site, "weekdays": weekdays, "graphs": entries}
        if site == 7:
            slot["evening"] = extract_graph(objects[-7509647065355877306].read_typetree(),
                                            "calendar:outing:7:evening:", strings)
        slots.append(slot)
    args.output.write_text(json.dumps({"outings": slots}, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")


RANDOM_COMPONENTS = {
    -7275052594268681463, -845133883929695639, 4373039329284090374,
    1278550111675948355, 550965505763585234,
}

if __name__ == "__main__":
    main()
