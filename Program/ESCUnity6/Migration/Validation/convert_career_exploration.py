"""Rebuild the original offline career HUD, navigation and NPC card templates."""
import argparse
import csv
from hashlib import sha256
from pathlib import Path
import re
import sys
import uuid

sys.path.insert(0, str(Path(__file__).resolve().parent))
from convert_club_panels import convert


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assets", type=Path)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    app = Path(__file__).resolve().parents[2]
    dest = app / "Assets/Resources/PlayerCareer/FreeTime"
    with (app / "Migration/ArtAssetIndex.csv").open(encoding="utf-8-sig", newline="") as handle:
        rows = list(csv.DictReader(handle))
        index = {row["legacy_resources_key"]: row for row in rows if row["legacy_resources_key"]}

    def checked(key):
        row = index[key]
        src = args.assets / "Resources" / (key + Path(row["file_name"]).suffix)
        if sha256(src.read_bytes()).hexdigest() != row["sha256"].lower():
            raise ValueError(f"Unexpected original revision of {key}")
        return src

    def source(name, directory="Career"):
        text = checked(f"UIPrefabs/{directory}/{name}").read_text(encoding="utf-8-sig")
        # These files contain both versions of the original UnityEngine.UI assembly.
        return text.replace("f70555f144d8491a825f0804e09c671c", "f5f67c52d1564df4a8936ccd202a3bd8")

    home = source("UICareerMain")
    # UICareerMainNpcItem.Show always assigns the runtime interaction icon.
    npcs, count = re.subn(r"m_Sprite: \{fileID: 21300000, guid: 43b5cdecf5f067c4aa478c0d7e8fab0d, type: 3\}",
                          "m_Sprite: {fileID: 0}", convert(home, "Npc"))
    if count != 1:
        raise ValueError("Missing NPC portrait placeholder")
    # UICareerHeroPool uses UIDropdownImage, which serialized the standard Dropdown
    # template, labels and toggles. Retain those links without shipping the old script.
    member_heroes = source("Champion/UICareerHeroPool")
    dropdown = "fileID: 11500000, guid: 6b75e6f0b937ab448aa7037d6f221104"
    if member_heroes.count(dropdown) != 2:
        raise ValueError("Expected role mastery and sort dropdowns")
    member_heroes = member_heroes.replace(dropdown, "fileID: 853051423, guid: f5f67c52d1564df4a8936ccd202a3bd8")
    output = {
        "scene_time": convert(home, "Time"),
        "scene_npcs": npcs,
        "scene_actions": convert(home, "Item"),
        "next_match": convert(home, "Match"),
        "scene_navigation": convert(source("Navigation/UICareerNavigationBar")),
        "setting_panel": convert(source("Navigation/UICareerSettingPanel")),
        "member_heroes": convert(member_heroes),
        "scene_bottom": convert(source("UICareerBottomBar")),
        # The item holds both the phone and the shop dialogue. The shop uses the subtitle and choice groups.
        "store_dialogue": convert(source("UICareerDialogueCustom"), "UICareerDialogueCustomItem", ("Appointment",)),
    }
    files = {dest / (name + ".prefab"): data.encode("utf-8") for name, data in output.items()}
    files[dest.parent / "Practice/draft_exchange.prefab"] = convert(
        source("StartMatch/UICareerStartMatchBP"), "HeroExchangePanel").encode("utf-8")
    files[dest.parent / "Practice/live_tactics.prefab"] = convert(
        source("UIMobaDynamicTacticSettingCareer", "Sim")).encode("utf-8")
    practice = dest.parent / "Practice"
    files[practice / "match_log.prefab"] = convert(source("UIMobaSimMainCareer", "Sim"), "GameLogger").encode("utf-8")

    def sprite(key, target):
        image = checked(key)
        meta = Path(str(image) + ".meta").read_bytes()
        if sha256(meta).hexdigest() != index[key]["meta_sha256"].lower():
            raise ValueError(f"Unexpected sprite metadata for {key}")
        files[practice / f"{target}.png"] = image.read_bytes()
        files[practice / f"{target}.png.meta"] = re.sub(rb"[ \t]+(?=\r?$)", b"", meta, flags=re.M)

    sprite("UI/Career/map", "map")
    # MapImg file numbers do not match hero IDs. Follow CfgChampionNew._simImage, not the portrait.
    icons_by_guid = {row["guid"]: key for key, row in index.items() if key.startswith("Career/Champion/ChampionImage/MapImg/")}
    assigned = set()
    for hero in range(1, 31):
        authoring = args.assets / f"Resources/Career/Champion/ChampionData/{hero}.asset"
        yaml = authoring.read_text(encoding="utf-8-sig")
        link = re.search(r"_simImage: \{fileID: 21300000, guid: (\w+)", yaml)
        if not link or link[1] in assigned or not re.search(rf"^  ID: {hero}$", yaml, re.M):
            raise ValueError(f"Invalid or duplicate map image for champion {hero}")
        assigned.add(link[1])
        sprite(icons_by_guid[link[1]], f"map_hero_{hero}")

    # The names below are the role IDs, not the on-disk head numbers.
    icons = {10: 13, 12: 12, 13: 11, 14: 14, 15: 15, 16: 10, 17: 3, 18: 2, 19: 5, 20: 6, 21: 4, 22: 9, 25: 7, 26: 8}
    for actor, icon in icons.items():
        key = f"Career/CityScenes/Icon/head_{icon}"
        image = checked(key)
        meta = Path(str(image) + ".meta").read_bytes()
        if sha256(meta).hexdigest() != index[key]["meta_sha256"].lower():
            raise ValueError(f"Unexpected sprite metadata for {key}")
        files[dest / f"visit_{actor}.png"] = image.read_bytes()
        files[dest / f"visit_{actor}.png.meta"] = re.sub(rb"[ \t]+(?=\r?$)", b"", meta, flags=re.M)

    # NPC appointment bubbles use Role._imageHead. The coach and five
    # teammates already have their originals in Coach and Practice.
    heads = {12: "电竞主办方", 13: "网吧老板", 22: "LOLI外企女白领-", 26: "女主播"}
    for actor, role in heads.items():
        key = f"Career/Roles/Image/head_{role}"
        image = checked(key)
        meta = Path(str(image) + ".meta").read_bytes()
        if sha256(meta).hexdigest() != index[key]["meta_sha256"].lower():
            raise ValueError(f"Unexpected portrait metadata for {key}")
        files[dest / f"contact_{actor}.png"] = image.read_bytes()
        files[dest / f"contact_{actor}.png.meta"] = re.sub(rb"[ \t]+(?=\r?$)", b"", meta, flags=re.M)

    # SceneElement cards follow the released CityScenes icon references,
    # including a separate restaurant keeper and the random-event silhouette.
    # head_15 and icon_computer already live in FreeTime and Room.
    portraits = [f"head_{i}" for i in (*range(16, 25), 26)] + ["icon_bed"]
    for name in portraits:
        key = "Career/CityScenes/Icon/" + name
        image = checked(key)
        meta = Path(str(image) + ".meta").read_bytes()
        if sha256(meta).hexdigest() != index[key]["meta_sha256"].lower():
            raise ValueError(f"Unexpected scene icon metadata for {key}")
        files[dest / f"{name}.png"] = image.read_bytes()
        files[dest / f"{name}.png.meta"] = re.sub(rb"[ \t]+(?=\r?$)", b"", meta, flags=re.M)

    # UICareerDialogueCustomItem plays one subtitle cue before revealing the text.
    subtitle = source("UICareerDialogueCustom")
    cue = re.search(r"typingSounds:\s+- \{fileID: 8300000, guid: (\w+),", subtitle)
    if not cue:
        raise ValueError("Missing the original subtitle cue")
    audio, = [row for row in rows if row["guid"] == cue[1] and row["kind"] == "audio"]
    if audio["file_name"] != "UI_字幕出现.wav":
        raise ValueError("Unexpected subtitle sound")
    sound = args.assets / "Assets/Sound/Career" / audio["file_name"]
    for original, field in ((sound, "sha256"), (Path(str(sound) + ".meta"), "meta_sha256")):
        data = original.read_bytes()
        if sha256(data).hexdigest() != audio[field].lower():
            raise ValueError(f"Unexpected subtitle sound revision at {original.name}")
        if field == "meta_sha256":
            data = re.sub(rb"[ \t]+(?=\r?$)", b"", data, flags=re.M)
        files[dest / original.name] = data

    for target, data in files.items():
        if target.is_file() and target.read_bytes() == data:
            continue
        if not args.write:
            raise ValueError(f"Missing or stale output {target.name}")
        target.write_bytes(data)
        meta = target.with_suffix(".prefab.meta")
        if target.suffix == ".prefab" and not meta.exists():
            meta.write_text(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\nPrefabImporter:\n"
                            "  externalObjects: {}\n  userData:\n  assetBundleName:\n  assetBundleVariant:\n",
                            encoding="utf-8", newline="\n")
    print(f"Verified {len(output) + 3} panels, one battlefield, {len(assigned)} map heroes, {len(icons)} visitor and {len(heads)} phone portraits, {len(portraits)} scene icons and the subtitle cue.")


if __name__ == "__main__":
    main()
