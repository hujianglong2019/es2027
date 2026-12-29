"""Verify or refresh UI/Club/moba_battle_motion from the original battle clips."""

import argparse
from pathlib import Path


CLIPS = (
    ("Self/attack", "attack_home"),
    ("Op/attack", "attack_away"),
    ("Self/hit", "hit_home"),
    ("Op/hit", "hit_away"),
    ("HitEffect/Hit", "impact"),
    ("HPShine/Shine", "hp_shine"),
)


def convert(path):
    raw = path.read_text(encoding="utf-8-sig")
    body, separator, events = raw.partition("  m_Events:")
    if not separator or (events.strip() != "[]" and
                         (events.count("functionName:") != 1 or "functionName: OnAnimEnd" not in events)):
        raise ValueError(f"Unexpected events in {path.name}")
    # SampleAnimation without an Animator needs a Legacy clip in a standalone Player.
    # Motion owns the stop/reset time, including when skipping, pinning or replaying.
    body = body.replace("m_Legacy: 0", "m_Legacy: 1")
    body = body.replace("-765806418, guid: f5f67c52d1564df4a8936ccd202a3bd8",
                        "11500000, guid: fe87c0e1cc204ed48ad3b37840f39efc")
    return "\n".join(line.rstrip() for line in body.splitlines()) + "\n  m_Events: []\n"


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("assets", type=Path)
    parser.add_argument("--write", action="store_true")
    args = parser.parse_args()
    original = args.assets / "Assets/Moba/anim/battle"
    target = Path(__file__).resolve().parents[2] / "Assets/Resources/UI/Club/moba_battle_motion"
    converted = {target / f"{name}.anim": convert(original / f"{source}.anim") for source, name in CLIPS}
    for path, text in converted.items():
        if not path.with_suffix(".anim.meta").is_file():
            raise ValueError(f"Missing GUID for {path.name}")
        if not path.is_file() or path.read_text(encoding="utf-8-sig") != text:
            if not args.write:
                raise ValueError(f"Clip changed: {path.name}")
            path.write_text(text, encoding="utf-8", newline="\n")
    print(f"Verified {len(converted)} battle clips")


if __name__ == "__main__":
    main()
