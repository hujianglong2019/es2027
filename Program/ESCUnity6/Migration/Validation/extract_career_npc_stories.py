"""Extract relationship dialogue graphs from Steam Build 3483620."""

import argparse
import json
from pathlib import Path

import UnityPy

from extract_career_outings import TRAITS, read_strings


NPC_TEMPLATE = -4234380163207671190


def read_condition(raw):
    if not raw:
        return {"kind": "Always"}
    result = {"invert": raw.get("_invert", False)}
    if raw["$type"].endswith(".Probability"):
        return result | {"kind": "Probability", "amount": raw.get("probability", {}).get("_value", 50),
                         "maximum": raw.get("maxValue", {}).get("_value", 100)}
    requirement = raw["_gameRequirement"]
    kind = requirement["_type"]
    result.update(kind=kind, amount=requirement.get("_quantity", 0))
    if kind == "RelationLevel":
        result["attribute"] = requirement["_relationNPC"]
    elif kind == "RelationValue":
        result["attribute"] = requirement["_relationValueNPC"]
    elif kind == "CharacterAbilityLevel":
        result["attribute"] = TRAITS.index(requirement.get("_characterAbilityLevel", "Quality"))
    elif kind == "DateRequire":
        result["attribute"] = date_key(requirement["_requiredDate"])
    else:
        raise ValueError(f"Unsupported condition {kind}")
    return result


def date_key(source):
    return source["_year"] * 10000 + source.get("_month", 1) * 100 + source.get("_day", 1)


def compile_action(raw, references):
    task = raw["$type"].rsplit(".", 1)[-1]
    if task == "DialogStart":
        return {"kind": "Jump", "target": references[raw.get("_dialog", 0)]}
    if task == "SetFloat":
        assert raw["valueA"]["_name"] == "sum" and raw["Operation"] == "Add"
        return {"kind": "AddSum", "amount": int(raw["valueB"]["_value"])}
    assert task == "TakeAction"
    effect = raw["_effect"]
    kind = effect.get("_type", "GetItem")
    if kind == "GetItem":
        item = effect["_item"]
        if item.get("_type") == "RelationLevel":
            return {"kind": "RaiseLevel", "attribute": item["_npcRelationLevel"], "amount": int(item.get("_itemCount", 1))}
        assert item.get("_type", "Relation") == "Relation"
        return {"kind": "AddRelation", "attribute": item["_npc"], "amount": int(item.get("_itemCount", 1)),
                "useSum": item.get("_useLocalVariable", False)}
    if kind == "ChangeScene":
        return {"kind": "Scene", "attribute": effect["_scene"]}
    return {"kind": {
        "NextTime": "AdvanceTime", "OpenUIPhone": "OpenPhone", "CloseUIPhone": "ClosePhone",
        "BlackScreenStart": "Blackout",
    }[kind]}


def compile_dialogue(path, source, strings, objects):
    graph = json.loads(source["_serializedGraph"])
    raw_nodes = graph["nodes"]
    ids = {node["$id"]: f"{path}:{node['$id']}" for node in raw_nodes}
    links = {key: [] for key in ids}
    for edge in graph["connections"]:
        links[edge["_sourceNode"]["$ref"]].append(ids[edge["_targetNode"]["$ref"]])
    references = [ref["m_PathID"] for ref in source["_objectReferences"]]
    nodes = []

    def localize(key):
        return strings[key] if key.startswith("STRINGS.") else key

    for raw in raw_nodes:
        kind = raw["$type"].rsplit(".", 1)[-1]
        key = raw["$id"]
        node = {"id": ids[key], "next": links[key]}
        if kind == "StatementNode":
            statement = raw["statement"]
            node.update(kind="Line", text=localize(statement["_text"]), speaker=statement.get("_npc", 0))
        elif kind == "MultipleChoiceNode":
            choices = raw["availableChoices"]
            assert all(not choice.get("condition") for choice in choices)
            node.update(kind="Line", choices=[localize(choice["statement"]["_text"]) for choice in choices])
        elif kind == "ConditionNode":
            node.update(kind="Test", conditions=[read_condition(raw["_condition"])])
        elif kind == "MultipleConditionNode":
            # The release checks only indices with a linked output, including unconditional entries.
            assert len(raw["conditions"]) >= len(links[key])
            node.update(kind="ChooseBranch", conditions=[read_condition(c) for c in raw["conditions"][:len(links[key])]])
        else:
            assert kind == "ActionNode"
            node.update(compile_action(raw["_action"], references))
            if node["kind"] == "OpenPhone":
                # UICareerNPCAppointmentSingle reads the separate conversation in
                # serialized order, without executing it as another dialogue tree.
                effect = raw["_action"]["_effect"]
                words = objects[references[effect["_phoneDialog"]]].read_typetree()
                node["attribute"] = effect["_phoneNpcID"]
                node["messages"] = [localize(line["statement"]["_text"])
                                    for line in json.loads(words["_serializedGraph"])["nodes"]
                                    if line["$type"].endswith(".StatementNode")]
                assert node["messages"]
        nodes.append(node)
    return {"key": str(path), "entry": ids[graph["primeNode"]["$ref"]] if raw_nodes else "", "nodes": nodes}


def formula(tokens):
    values = []
    for token in tokens:
        kind = token["_type"]
        assert kind in (0, 1, 21, 28, 31, 32, 33, 34)
        values.append({"kind": kind, "number": token["_percent"] / 100 if kind == 1 else token["_value"],
                       "argument": token["_character"] if kind == 21 else 0,
                       "opposite": bool(token["_opposite"])})
    return values


def talent_effect(source):
    kind = source["_type"]
    assert kind in (0, 11, 12, 14, 19, 21, 31, 32, 40, 50, 51, 52, 70)
    ability_fields = {11: "_targetChampionAbilityTemp", 12: "_championAbilityTemp",
                      31: "_selfChampionAbilityPercentTemp", 32: "_targetChampionAbilityPercentTemp"}
    return {"kind": kind, "timed": bool(source["_entry"]), "damageType": source["_damageType"],
            "ability": source[ability_fields[kind]] if kind in ability_fields else 0,
            "duration": formula(source["_entryTime"]), "value": formula(source["_value"])}


def compile_talent(source, icon, strings):
    assert not source["_cross"]
    assert source["_target"] in (0, 1, 2, 3) and source["_targetCount"] in (0, 1, 2)
    special = source["_specialEffects"] if source["_haveSpecialEffect"] else []
    assert all(effect["_condition"] == 0 for effect in special)
    return {"id": source["ID"], "name": strings[source["_name"]],
            "icon": "PlayerCareer/Practice/TalentIcons/" + icon, "characters": source["_heroRequire"],
            "cost": source["_cost"], "range": source["_range"], "area": source["_area"],
            "target": source["_target"], "count": source["_targetCount"],
            "chance": formula(source["_successRate"]),
            "effects": [talent_effect(effect) for effect in source["_effects"]],
            "onDeath": [talent_effect(effect) for item in special for effect in item["_effects"]]}


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("career_data", type=Path)
    parser.add_argument("strings_pot", type=Path)
    parser.add_argument("output", type=Path)
    parser.add_argument("--talents", type=Path)
    args = parser.parse_args()
    strings = read_strings(args.strings_pot)
    objects = {obj.path_id: obj for obj in UnityPy.load(str(args.career_data)).objects}
    sample = objects[NPC_TEMPLATE]
    script = sample.read_typetree()["m_Script"]
    actors, dialogues, talents = [], {}, {}

    def resolve(ref):
        return objects[ref["m_PathID"]].read_typetree()

    def add_dialogue(path):
        if path == 0 or path in dialogues:
            return
        dialogue = compile_dialogue(path, objects[path].read_typetree(), strings, objects)
        dialogues[path] = dialogue
        for node in dialogue["nodes"]:
            if node["kind"] == "Jump":
                add_dialogue(node["target"])
                node["target"] = str(node["target"])

    for asset in objects.values():
        if asset.type_id != sample.type_id:
            continue
        npc = asset.read_typetree()
        if npc["m_Script"] != script:
            continue
        role = resolve(npc["_roleData"])
        actor = {"id": npc["ID"], "name": strings.get(role.get("_name"), role.get("_name", "")),
                 "nickname": strings.get(role.get("_nickName"), role.get("_nickName", "")),
                 "maxLevel": npc["_relationMax"], "visits": [], "rewards": []}
        actors.append(actor)
        invitation = npc["_appointmentDialog"]["m_PathID"]
        if invitation:
            actor["appointment"] = str(invitation)
            add_dialogue(invitation)
        for reward in npc["_relationTalent"]:
            talent = resolve(reward["_talent"]) if reward["_talent"]["m_PathID"] else {}
            item = reward["_item"]["_item"]
            actor["rewards"].append({"level": reward["_level"], "talent": talent.get("ID", 0),
                                     "item": item["_type"], "amount": item["_itemCount"]})
            if args.talents and talent and 0 < talent["ID"] < 100_000 and reward["_level"] <= actor["maxLevel"]:
                icon = objects[talent["_imageIcon"]["m_PathID"]].read().m_Name
                talents[talent["ID"]] = compile_talent(talent, icon, strings)
        for activity in npc["_activities"]:
            if not activity["_summery"].startswith("npc story"):
                continue
            condition, = activity["_conditions"]
            assert condition["_type"] == 102
            start = date_key(condition["_requiredDate"])
            path = activity["_dialog"]["m_PathID"]
            add_dialogue(path)
            for day, entry in enumerate(activity["_repeatList"]):
                for slot, place in enumerate(entry["_details"]):
                    if place["_scene"]:
                        actor["visits"].append({"earliest": start, "weekday": day, "slot": slot,
                                                "scene": place["_scene"], "dialogue": str(path)})
    assert len(actors) == 14 and sum(bool(actor["visits"]) for actor in actors) == 11
    # Keep generated dialogue diffs at one line per authored node.
    def render(value):
        return json.dumps(value, ensure_ascii=False, separators=(",", ":"))

    ordered_actors = ",\n".join("    " + render(actor) for actor in sorted(actors, key=lambda actor: actor["id"]))
    ordered_dialogues = []
    for path in sorted(dialogues):
        dialogue = dialogues[path]
        header = render({"key": dialogue["key"], "entry": dialogue["entry"]})
        nodes = ",\n".join("      " + render(node) for node in dialogue["nodes"])
        ordered_dialogues.append(header[:-1] + ',"nodes":[\n' + nodes + "\n    ]}")
    body = ",\n    ".join(ordered_dialogues)
    args.output.write_text(
        '{\n  "actors": [\n' + ordered_actors + '\n  ],\n  "dialogues": [\n    ' + body + "\n  ]\n}\n",
        encoding="utf8")
    if args.talents:
        assert len(talents) == 26
        body = ",\n    ".join(render(talents[key]) for key in sorted(talents))
        args.talents.write_text('{\n  "talents": [\n    ' + body + "\n  ]\n}\n", encoding="utf8")


if __name__ == "__main__":
    main()
