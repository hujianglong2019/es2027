"""Rebuild the supported club panels from the original project, without scripts or events.

Run with a read-only source Assets directory. Dry run by default. Existing meta files
are never replaced. The runtime supplies fonts, translated text and click handlers.
"""
import argparse
import csv
from hashlib import sha256
from pathlib import Path
import re
import uuid


NEGOTIATION = {
    "UIContractPlayer": "player_contract",
    "UICenterSide": "player_side",
    "UITeamMember": "player_information",
}

PANELS = {
    "UILoadMoive": "cup_intro",
    "UIFinal": "world_final",
    "UISaveLoadProgress": "save_progress",
    "UICommunicationNew": "communication",
    "UICommunicationNewTrade": "communication_trade",
    "UITeamQuickTraining": "communication_training",
    "UICommunicationTrainHeroSelect": "communication_heroes",
    "UITeamRelation": "team_relations",
    "UITransfers": "analyst_tasks",
    "UITeam": "team_home",
    "UITeamEdit": "team_edit",
    "UICalendar": "club_calendar",
    "UIGameAdvise": "game_advice",
    "UIDiningRoom": "facility_dining_room",
    "UIEnterainmentRoom": "facility_entertainment_room",
    "UIFacility": "facility_navigation",
    "UIGym": "facility_gym",
    "UIHealthCenter": "facility_health_center",
    "UIHome": "facility_home",
    "UIMediaRoom": "facility_media_room",
    "UIPeripheralRoom": "facility_peripheral_room",
    "UIRestRoom": "facility_rest_room",
    "UITrainingRoom": "facility_training_room",
    "UITraining": "training_main",
    "UITrainingPlan": "training_plan",
    "UIMapKnowledgeResearchFps": "fps_map_research",
    "UITeamTacticsDevelopFps": "fps_research_home",
    "UIFpsMapSkillResearch": "fps_skill_research",
    "UIFpsSkillForget": "fps_skill_forget",
    "UIHeroSkillResearch": "moba_skill_research",
    "UIHeroSkillForget": "moba_skill_forget",
}
# Unity 5 stored uGUI as file ids in UnityEngine.UI.dll. Unity 6 references each script.
SCRIPTS = {
    -98529514: "1344c3c82d62a2a41a3576d8abb8e3ea",  # RawImage
    -113659843: "67db9e8f0e2ae9c40bc1e2b64352a6b4",  # Slider
    -900027084: "e19747de3f5aca642ab2be37e372fb86",  # Text outline
    -765806418: "fe87c0e1cc204ed48ad3b37840f39efc",  # Image
    708705254: "5f7201a12d95ffc409449d95f23cf332",  # Text
    1392445389: "4e29b1a8efbd4b44bb3f3716e73f07ff",  # Button
    -146154839: "3312d7739989d2b4e91e6319e9a96d76",  # RectMask2D
    575553740: "d199490a83bb2b844b9695cbf13b01ef",  # InputField
    853051423: "0d0b652f32a2cc243917e4028fa0f046",  # Dropdown
    -1200242548: "31a19414c41e5ae4aae2af33fee712f6",  # Mask
    1367256648: "1aa08ab6e0800fa44ae55d278d1423e3",  # ScrollRect
    -2061169968: "2a4db7a114972834c8e4117be1d82ba3",  # Scrollbar
    1679637790: "306cc8c2b49d7114eaa3623786fc2126",  # LayoutElement
    1741964061: "3245ec927659c4140ac4f8d17403cc18",  # ContentSizeFitter
    1297475563: "59f8146938fff824cb5fd77236b75775",  # VerticalLayoutGroup
    -405508275: "30649d3a9faa99c48a7b1166b86bf2a0",  # HorizontalLayoutGroup
    -2095666955: "8a8695521f0d02e499659fee002a26c2",  # GridLayoutGroup
    -1184210157: "2fafe2cfe61f6974895a912c3755e8f1",  # ToggleGroup
    2109663825: "9085046f02f69544eb97fd06b6048fe2",  # Toggle
}
HEADER = "%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n"
SCRIPT = re.compile(r"m_Script: \{fileID: (-?\d+), guid: (\w+), type: 3\}")
COMPONENT = re.compile(r"^  - component: \{fileID: (\d+)\}\n", re.M)
CHILD = re.compile(r"^  - \{fileID: (\d+)\}\n", re.M)


def isolate(blocks, child_name):
    """Copy an authored subtree, including its local components, as a standalone prefab."""
    transforms = {key: body for key, (kind, body) in blocks.items() if kind in ("4", "224")}

    def field(body, name):
        return re.search(r"(?m)^  " + name + r": \{fileID: (\d+)\}", body)[1]

    roots = [key for key, body in transforms.items() if field(body, "m_Father") == "0"]
    if len(roots) != 1:
        raise ValueError("Expected a single source root")
    matches = [key for key, body in transforms.items() if field(body, "m_Father") == roots[0] and
               f"  m_Name: {child_name}\n" in blocks[field(body, "m_GameObject")][1]]
    if len(matches) != 1:
        raise ValueError(f"Expected a single {child_name} subtree")
    pending, keep = list(matches), set()
    while pending:
        key = pending.pop()
        body = transforms[key]
        obj = field(body, "m_GameObject")
        keep.add(obj)
        keep.update(COMPONENT.findall(blocks[obj][1]))
        pending.extend(CHILD.findall(body))
    root = matches[0]
    body = transforms[root].replace(f"m_Father: {{fileID: {roots[0]}}}", "m_Father: {fileID: 0}")
    blocks[root] = ("224", body)
    return {key: value for key, value in blocks.items() if key in keep}


def convert(text, subtree=None, omit=(), ui_library="f5f67c52d1564df4a8936ccd202a3bd8"):
    blocks = {ident: (typ, body) for typ, ident, body in
              re.findall(r"(?ms)^--- !u!(\d+) &(\d+)\n(.*?)(?=^--- |\Z)", text)}
    if subtree:
        for child in subtree.split("/"):
            blocks = isolate(blocks, child)
    for child in omit:
        for key in isolate(dict(blocks), child):
            del blocks[key]
    skip = set()
    for ident, (typ, body) in blocks.items():
        if typ == "1" and "m_Name: TMP SubMeshUI" in body:
            skip.add(ident)
            skip.update(COMPONENT.findall(body))
    result = {}
    for ident, (typ, body) in blocks.items():
        if ident in skip or typ not in ("1", "224", "222", "114"):
            continue
        if typ == "114":
            script = SCRIPT.search(body)
            file_id, guid = script.groups()
            if guid == "cd596fd7492cb2247b4c07d765b116f4":  # Original ScrollRect subclass
                file_id = 1367256648
            elif guid == "496f2e385b0c62542b5c739ccfafd8da":  # TMP club name
                file_id = 708705254
                body = body.split("  m_text:")[0] + (
                    "  m_FontData:\n    m_Font: {fileID: 0}\n    m_FontSize: 20\n"
                    "    m_FontStyle: 0\n    m_BestFit: 1\n    m_MinSize: 12\n"
                    "    m_MaxSize: 20\n    m_Alignment: 4\n    m_LineSpacing: 1\n"
                    "  m_Text: \"\"\n")
            elif guid != ui_library:
                continue
            body = SCRIPT.sub(f"m_Script: {{fileID: 11500000, guid: {SCRIPTS[int(file_id)]}, type: 3}}", body)
            body = re.sub(r"(?ms)^      m_Calls:.*?(?=^    m_TypeName:|^  \w|\Z)", "      m_Calls: []\n", body)
            body = re.sub(r"m_Material: \{.*?\}", "m_Material: {fileID: 0}", body)
            if int(file_id) == 708705254:
                body = re.sub(r"m_Font: \{.*?\}", "m_Font: {fileID: 0}", body)
                body = re.sub(r"(?s)  m_Text:.*", '  m_Text: ""\n', body)
                body = body.replace("m_RaycastTarget: 1", "m_RaycastTarget: 0")
        if typ == "1":
            body = body.replace("serializedVersion: 5", "serializedVersion: 6")
        body = body.replace("m_ObjectHideFlags: 1", "m_ObjectHideFlags: 0")
        body = body.replace("m_PrefabParentObject:", "m_CorrespondingSourceObject:")
        body = body.replace("m_PrefabInternal: {fileID: 100100000}",
                            "m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}")
        result[ident] = (typ, body)
    parts = [HEADER]
    for ident, (typ, body) in result.items():
        if typ in ("1", "224"):
            field = COMPONENT if typ == "1" else CHILD
            body = field.sub(lambda m: m[0] if m[1] in result else "", body)
            body = body.replace("m_Children:\n  m_Father", "m_Children: []\n  m_Father")
        parts.append(f"--- !u!{typ} &{ident}\n")
        parts.extend(line.rstrip() + "\n" for line in body.splitlines())
    data = "".join(parts)
    dangling = set(re.findall(r"\{fileID: (-?\d+)\}", data)) - set(result) - {"0"}
    if dangling or "m_MethodName:" in data:
        raise ValueError(f"Unmapped dependencies {sorted(dangling)}")
    return data


CUP_MAIL = ("Content_CupOfiicialStart", "Content_CupSecretaryStart", "Content_CupOfiicialEnd", "Content_CupSignUp")


def email_content(source, index):
    # UIEmailContent instantiates Email_Content, whose live children differ from the loose prefabs.
    row = index["Email_Content.prefab"]
    path = source / "Resources" / (row["legacy_resources_key"] + ".prefab")
    data = path.read_bytes()
    if sha256(data).hexdigest() != row["sha256"].lower():
        raise ValueError("Unexpected original revision of Email_Content")
    return data.decode("utf-8-sig").replace("\r\n", "\n")


def cup_mail(source, index, destination):
    text = email_content(source, index)
    return {destination / "SponsorMail" / (name + ".prefab"): convert(text, name) for name in CUP_MAIL}


def communication_mail(source, index, destination):
    text = email_content(source, index)
    return {destination / ("mail_content_" + name + ".prefab"): convert(text, child)
            for name, child in (("quick_training", "Content_QuickTrainingEndResult"),
                                ("trade_request", "Content_TradeRequest"),
                                ("train_request", "Content_TrainRequest"))}


def activity_mail(source, index, destination):
    text = email_content(source, index)
    return {destination / ("mail_content_" + name + ".prefab"): convert(text, child)
            for name, child in (("team_relations", "Content_TeamBuildResult_Character"),
                                ("team_morale", "Content_TeamBuildResult_Morale"),
                                ("team_mood", "Content_TeamBuildResult_Mood"))}


def research_mail(source, index, destination):
    text = email_content(source, index)
    return {destination / ("mail_content_research_" + game + ".prefab"):
            convert(text, "Content_PlayerResearchFinished" + suffix)
            for game, suffix in (("moba", ""), ("fps", "FPS"))}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assets", type=Path)
    parser.add_argument("--write", action="store_true")
    group = parser.add_mutually_exclusive_group()
    group.add_argument("--investigation-slots", action="store_true", help="Extract the three staff investigation slots")
    group.add_argument("--moba-pregame-history", action="store_true", help="Extract the original MOBA pregame meeting row")
    group.add_argument("--calendar-meeting", action="store_true", help="Extract the original calendar head-to-head row")
    group.add_argument("--calendar-advance", action="store_true", help="Extract the original calendar pause and event strip")
    group.add_argument("--club-tips", action="store_true", help="Extract the original help card used by club controls")
    group.add_argument("--team-hints", action="store_true", help="Extract the original team mood and morale details")
    group.add_argument("--manager-draft-detail", action="store_true", help="Extract UIBanPickDetail for the manager MOBA draft")
    group.add_argument("--match-loading", action="store_true", help="Extract the manager match intro and progress bar")
    group.add_argument("--match-records", action="store_true", help="Extract the original match recording list and details")
    group.add_argument("--career-prematch", action="store_true", help="Restore the first friendly frame and player selector")
    group.add_argument("--hero-pool", action="store_true", help="Extract the original member portrait, title and knowledge row")
    group.add_argument("--markets", action="store_true", help="Only extract the two original transfer market views")
    group.add_argument("--negotiation", action="store_true", help="Extract player negotiation and the side profile")
    group.add_argument("--cup-schedule", action="store_true", help="Extract the original group and knockout pages")
    group.add_argument("--league", action="store_true", help="Extract the league overview, schedule, statistics and about tabs")
    group.add_argument("--moba-score", action="store_true", help="Extract the original MOBA score and MVP board")
    group.add_argument("--moba-battle-stars", action="store_true", help="Extract the original battle rating strip")
    group.add_argument("--cup-mail", action="store_true", help="Only extract original cup mail screens")
    group.add_argument("--champion-mail", action="store_true", help="Extract the five player award choices from the cup champion letter")
    group.add_argument("--training-mail", action="store_true", help="Extract the team training report from Email_Content")
    group.add_argument("--facility-mail", action="store_true", help="Extract the facility completion report")
    group.add_argument("--staff-unlock-mail", action="store_true", help="Extract staff position and recruitment notifications")
    group.add_argument("--match-mail", action="store_true", help="Extract the live match result letter and its player rows")
    group.add_argument("--research-mail", action="store_true", help="Extract both skill and map research result letters")
    group.add_argument("--activity-mail", action="store_true", help="Extract relationship, morale and mediation results")
    group.add_argument("--communication-mail", action="store_true", help="Extract club requests and joint training results")
    group.add_argument("--scout-mail", action="store_true", help="Extract the player market search results letter")
    args = parser.parse_args()
    app = Path(__file__).resolve().parents[2]
    dest = app / ("Assets/Resources/PlayerCareer/Practice" if args.career_prematch else "Assets/Resources/UI/Club")
    with (app / "Migration/ArtAssetIndex.csv").open(encoding="utf-8-sig", newline="") as fp:
        index = {row["file_name"]: row for row in csv.DictReader(fp) if row["kind"] == "prefab"}
    converted = ({dest / "mail_content_player_market.prefab":
                  convert(email_content(args.assets, index), "Content_PlayerMarketView")} if args.scout_mail else
                 {dest / "mail_content_facility.prefab":
                  convert(email_content(args.assets, index), "Content_ClubFacilityRoomLevelUp")} if args.facility_mail else
                 {dest / ("mail_content_staff_" + kind.lower() + ".prefab"):
                  convert(email_content(args.assets, index), "Content_Staff" + kind + "Unlock")
                  for kind in ("Position", "Recruit")} if args.staff_unlock_mail else
                 {dest / "mail_content_training.prefab":
                  convert(email_content(args.assets, index), "Content_PlayerAttribute")} if args.training_mail else
                 {dest / "mail_content_champion.prefab":
                  convert(email_content(args.assets, index), "Content_ExtraPotential")} if args.champion_mail else
                 {dest / "MatchMail/Content_GameEndResult.prefab":
                  convert(email_content(args.assets, index), "Content_GameEndResult", ("des", "des (1)"))}
                 if args.match_mail else
                 activity_mail(args.assets, index, dest) if args.activity_mail else
                 communication_mail(args.assets, index, dest) if args.communication_mail else
                 cup_mail(args.assets, index, dest) if args.cup_mail else
                 research_mail(args.assets, index, dest) if args.research_mail else {})
    panels = ({"UICareerPreMatch": "pre_match", "UICareerPlayerSelect": "player_select"} if args.career_prematch else
              {"UIMemberHeroPool": "moba_pool_header"} if args.hero_pool else
              {"UIStaffDetail": "investigation_slots"} if args.investigation_slots else
              {"UIPerGameOverviewMoba": "moba_pregame_history"} if args.moba_pregame_history else
              {"UICalendar": "calendar_meeting"} if args.calendar_meeting else
              {"UINextDay": "calendar_advance"} if args.calendar_advance else
              {"UITips": "club_tips"} if args.club_tips else
              {"UIEmotionDetail": "team_emotion_hint", "UIMoraleDetail": "team_morale_hint"} if args.team_hints else
              {"UIBanPickDetail": "manager_draft_detail"} if args.manager_draft_detail else
              {"UILoadingMatch": "match_loading"} if args.match_loading else
              {"UIMobaRecords": "match_records"} if args.match_records else
              {"UICompetitionDetail": "league_competition"} if args.league else
              {"UIMobaSimBattle": "moba_battle_overall"} if args.moba_battle_stars else
              {"UIMobaGameEndResult": "moba_scoreboard"} if args.moba_score else
              {"UICup": "cup_schedule"} if args.cup_schedule else {} if converted else {"UITransfers": ""} if args.markets
              else NEGOTIATION if args.negotiation else PANELS)
    for name, target in panels.items():
        row = index[name + ".prefab"]
        source = args.assets / "Resources" / (row["legacy_resources_key"] + ".prefab")
        data = source.read_bytes()
        if sha256(data).hexdigest() != row["sha256"].lower():
            raise ValueError(f"Unexpected original revision of {name}")
        source_text = data.decode("utf-8-sig").replace("\r\n", "\n")
        if name == "UIFinal" or args.career_prematch or args.match_loading or args.manager_draft_detail or args.investigation_slots:
            # These player rows mix Unity UI assemblies, including their layout groups.
            source_text = source_text.replace("f70555f144d8491a825f0804e09c671c", "f5f67c52d1564df4a8936ccd202a3bd8")
        if args.hero_pool:
            # The common picker already supplies the filter, grid and skill components.
            converted[dest / "moba_pool_header.prefab"] = convert(source_text, omit=(
                "BPPanel", "HeroMember", "ToggleLevel", "TouggleType", "CharacterDetail", "Heros", "btnOK", "btnOK (1)"))
            icon = "Heros/Scroll View/Viewport/Content/BigItem/HeroIcon/"
            converted[dest / "moba_pool_exp.prefab"] = convert(source_text, icon + "Exp")
            converted[dest / "moba_pool_book.prefab"] = convert(source_text, icon + "Image")
            continue
        if args.moba_pregame_history:
            converted[dest / (target + ".prefab")] = convert(source_text, "PastRecord/PastRecord/Item")
            continue
        if args.moba_battle_stars:
            converted[dest / (target + ".prefab")] = convert(source_text, "Default/Detail/Player/overall")
            continue
        if args.cup_schedule:
            # The offline cup catalogue uses group and single-elimination rounds.
            converted[dest / "cup_ratings.prefab"] = convert(source_text, "OverView/CupDetail/Mid")
            converted[dest / "cup_schedule.prefab"] = convert(source_text, "Schedule", ("DET",))
            continue
        if args.investigation_slots:
            converted[dest / "investigation_slots.prefab"] = convert(source_text, "Observer/Viewport/Content/investigate/content")
            continue
        if args.calendar_meeting:
            root = "detail/bg/fighthistory/Scroll View"
            converted[dest / "calendar_meeting.prefab"] = convert(source_text, root + "/Item")
            converted[dest / "calendar_history.prefab"] = convert(source_text, root, ("Item",))
            continue
        if args.markets:
            for tree, output in (("PlayerMarket", "player_market"), ("FreeMarket", "free_market")):
                converted[dest / (output + ".prefab")] = convert(source_text, tree)
            continue
        data = convert(source_text,
                       {"UITransfers": "Task", "UITeam": "Home"}.get(name),
                       # The detail card has its own converted prefab and the guide uses live targets.
                       {"UICalendar": ("detail", "Tutorial"), "UITeamMember": ("Tutorial",),
                        # The original competition chooser is visible only in debug mode.
                        "UICompetitionDetail": ("CompetitionSelect",),
                        "UIMobaGameEndResult": ("Record",)}.get(name, ()))
        if name == "UICompetitionDetail":
            # The schedule rebinds the template logo for every known club. Preserve the
            # original UI/common question sprite here for undecided playoff places.
            source_logo = r"(^--- !u!114 &11428996\n(?:(?!^--- ).)*?m_Sprite: )\{fileID: [^}]+\}"
            data, count = re.subn(source_logo, r"\g<1>{fileID: 21300108, guid: 5d99c83fc9d14064d88177273bbeb0cd, type: 3}",
                                  data, flags=re.M | re.S)
            if count != 1:
                raise ValueError("Missing league schedule Team/clubicon/logo image")
        if target.startswith("facility_") and name != "UIFacility":
            # UIFacilityInfoBase replaces HomeImage on every refresh. Its preview GUID
            # points at a generated file outside the original source checkout.
            preview = "ab93414d0ea649a4695ba1920a1526d9"
            data, count = re.subn(r"m_Sprite: \{fileID: 21300000, guid: " + preview + r", type: 3\}",
                                  "m_Sprite: {fileID: 0}", data)
            if count != 1:
                raise ValueError(f"Unexpected HomeImage placeholder on {name}")
        if name == "UITeamEdit":
            # BigItem/Item/productIcon is only a placeholder. The selected club badge
            # is supplied by the profile or the local badge collection at runtime.
            sample = "ba66c2c5a62b9894d8d927dedf1411ce"
            data, count = re.subn(r"m_Sprite: \{fileID: -?\d+, guid: " + sample + r", type: 3\}",
                                  "m_Sprite: {fileID: 0}", data)
            if count != 1:
                raise ValueError("Unexpected team badge placeholder")
        if name in ("UITeam", "UITeamMember"):
            # The designer preview uses an emoji from the TMP demo atlas. The game supplies
            # the real player mood icon when binding each row.
            placeholder = "5b32c2d36abe44540bed74c1f787033b"
            data, count = re.subn(r"m_Sprite: \{fileID: -?\d+, guid: " + placeholder + r", type: 3\}",
                                  "m_Sprite: {fileID: 0}", data)
            if count != 1:
                raise ValueError("Unexpected team mood placeholder")
        if name == "UITeam":
            # UITeamMemberItemBaseinfo swaps the designer placeholder for UI/common/morale.
            arrow = "m_Sprite: {fileID: 21300046, guid: c4c4b768cebae8a45ac20a8a5cce0a23, type: 3}"
            if data.count(arrow) != 1:
                raise ValueError("Unexpected team morale placeholder")
            data = data.replace(arrow, "m_Sprite: {fileID: 21300304, guid: 5d99c83fc9d14064d88177273bbeb0cd, type: 3}")
        if name == "UITransfers":
            # The authored task backgrounds have a dangling sprite in the source project
            # itself. Preserve each Image's flat tint, alpha and raycast behavior explicitly.
            orphan = "588ae7d0057db114abd7ab509462c723"
            data, count = re.subn(r"m_Sprite: \{fileID: 21300000, guid: " + orphan + r", type: 3\}",
                                  "m_Sprite: {fileID: 0}", data)
            if count != 4:
                raise ValueError("Unexpected transfer background references")
        converted[dest / (target + ".prefab")] = data
    if args.facility_mail:
        # UIEmailContentFacilityComplete replaces this sample image with the room and level in the letter.
        panel = dest / "mail_content_facility.prefab"
        sample = "m_Sprite: {fileID: 21300000, guid: ab93414d0ea649a4695ba1920a1526d9, type: 3}"
        if converted[panel].count(sample) != 1:
            raise ValueError("Unexpected facility preview sprite")
        converted[panel] = converted[panel].replace(sample, "m_Sprite: {fileID: 0}")
    # Resolve every external image dependency before changing any files.
    pending = {guid for data in converted.values()
               for guid in re.findall(r"m_Sprite: \{fileID: -?\d+, guid: (\w+), type: 3\}", data)}
    pending.discard("0000000000000000f000000000000000")  # Unity built-in UI sprite
    for meta in (app / "Assets").rglob("*.meta"):
        if not pending:
            break
        with meta.open(encoding="utf-8-sig") as fp:
            for line in fp:
                if line.startswith("guid: "):
                    if meta.with_suffix("").is_file():
                        pending.discard(line.split()[1])
                    break
    if pending:
        raise ValueError(f"Missing sprite assets {sorted(pending)}")
    for output, data in converted.items():
        print(output.name, data.count("--- !u!1 &"), "objects")
        if not args.write:
            continue
        if not output.exists() or output.read_bytes() != data.encode("utf-8"):
            output.write_text(data, encoding="utf-8", newline="\n")
        meta = output.with_suffix(".prefab.meta")
        if not meta.exists():
            meta.write_text("fileFormatVersion: 2\nguid: " + uuid.uuid4().hex +
                            "\nPrefabImporter:\n  externalObjects: {}\n  userData:\n"
                            "  assetBundleName:\n  assetBundleVariant:\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()
