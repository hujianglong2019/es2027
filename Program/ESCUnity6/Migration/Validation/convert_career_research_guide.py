"""Export the original coach and skill lessons without legacy scripts or event bindings."""
import argparse
from pathlib import Path
import re
import uuid
from convert_club_panels import convert

SCREENS = (("UICareerTutorialSkill", "lesson_room", 3), ("UICareerResearch", "lesson_skill", 14))


def main():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("assets", type=Path, help="Read-only original Assets folder")
    args.add_argument("--write", action="store_true")
    config = args.parse_args()
    target = Path(__file__).resolve().parents[2] / "Assets/Resources/PlayerCareer/Research"
    start = config.assets / "Resources/UIPrefabs/Career"
    for original, name, count in SCREENS:
        source, = start.rglob(original + ".prefab")
        data = convert(source.read_text(encoding="utf-8-sig"), subtree="Tutorial")
        if set(map(int, re.findall(r"(?m)^  m_Name: Step(\d+)$", data))) != set(range(1, count + 1)):
            raise ValueError(f"Unexpected tutorial sequence in {source.name}")
        prefab = target / (name + ".prefab")
        if config.write:
            prefab.write_text(data, encoding="utf8", newline="\n")
            meta = prefab.with_suffix(".prefab.meta")
            if not meta.exists():
                guid = uuid.uuid5(uuid.NAMESPACE_URL, "es2027/PlayerCareer/Research/" + name).hex
                meta.write_text(f"fileFormatVersion: 2\nguid: {guid}\nPrefabImporter:\n"
                                "  externalObjects: {}\n  userData:\n  assetBundleName:\n"
                                "  assetBundleVariant:\n", encoding="utf8", newline="\n")
        elif not prefab.exists() or prefab.read_text(encoding="utf8") != data:
            raise ValueError(f"Regenerate {prefab.name} using --write")
        print(f"{original}: {count} steps -> {prefab.name}")


if __name__ == "__main__":
    main()
