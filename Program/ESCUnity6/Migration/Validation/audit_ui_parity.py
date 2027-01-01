"""Read-only UI triage. Source patterns are leads, never proof of visual parity."""
import argparse
import csv
import re
from collections import Counter
from pathlib import Path

STATES = ("简化", "局部", "待核", "待实屏", "已验")
# Include secondary windows; don't treat every Rect or resource load as a page.
PANEL = re.compile(
    r'\b(?:root|panel|window|dialog|comparison|popup|modal|card|overlay|content|shell)\s*=\s*'
    r'(?:\w+\s*=\s*)?(?:\w+\.)*(?:Rect|Panel|ColorPanel|Pane)\(\s*"([^"\n]+)"')
ROW = re.compile(r'^\|\s*UI\d+\s*\|')

def prefab_paths(path):
    """Index GameObjects via serialized parent IDs, without loading Unity code."""
    objects, parents = {}, {}
    blocks = re.finditer(r"(?ms)^--- !u!(1|224|4) &(-?\d+)\n(.*?)(?=^--- |\Z)",
                         path.read_text(encoding="utf-8-sig"))
    for block in blocks:
        kind, key, body = block.groups()
        if kind == "1":
            name = re.search(r"(?m)^  m_Name: (.*)$", body)
            if name:
                objects[key] = name[1].strip('"')
            continue
        owner = re.search(r"(?m)^  m_GameObject: \{fileID: (-?\d+)\}", body)
        parent = re.search(r"(?m)^  m_Father: \{fileID: (-?\d+)\}", body)
        if owner and parent:
            parents[key] = (owner[1], parent[1])
    found = set()
    for key in parents:
        names, seen = [], set()
        while key in parents and key not in seen:
            seen.add(key)
            owner, key = parents[key]
            if owner not in objects:
                break
            if key == "0":
                found.add("/".join(reversed(names)))
                break
            names.append(objects[owner])
    return found


def review(tree):
    app = tree / "Program/ESCUnity6"
    table = tree / "doc/unity6-ui-restoration.md"
    with (app / "Migration/ArtAssetIndex.csv").open(encoding="utf-8-sig", newline="") as data:
        originals = set()
        for entry in csv.DictReader(data):
            if entry["kind"] != "prefab":
                continue
            if "UIPrefabs/" in entry["source_path"].replace("\\", "/"):
                originals.add(entry["file_name"][:-7])
            key = entry.get("legacy_resources_key")
            if key and "/" in key:
                originals.add(key)
    sources = {}
    panels = set()
    for f in (app / "Assets/Scripts").rglob("*.cs"):
        key = f.relative_to(app / "Assets/Scripts").as_posix()[:-3]
        code = f.read_text(encoding="utf-8-sig")
        sources[key] = code
        panels.update((key, name) for name in PANEL.findall(code))
    items, warnings, known = {}, [], set()
    resources = app / "Assets/Resources"
    prefabs = {}
    # A damaged row prefix used to silently remove a page from the report.
    in_table = False
    expected = 1
    for number, raw in enumerate(table.read_text(encoding="utf-8-sig").splitlines(), 1):
        line = raw.strip()
        if re.match(r"^\|\s*编号\s*\|\s*领域\s*\|", line):
            in_table = True
            continue
        if not line or line.startswith("#"):
            in_table = False
        if not ROW.match(line):
            if in_table and not re.fullmatch(r"\|(?:\s*:?-{3,}:?\s*\|){8}", line):
                warnings.append(f"UI{expected:02d} 附近第 {number} 行格式损坏，需核对清单")
            continue
        cells = [part.strip() for part in line.strip().strip("|").split("|")]
        ident = cells[0]
        if in_table:
            if ident != f"UI{expected:02d}":
                warnings.append(f"UI{expected:02d} 编号不连续，第 {number} 行为 {ident}，需核对清单")
            expected = int(ident[2:]) + 1
        if len(cells) != 8 or ident in items:
            warnings.append(ident + " 列数或编号异常，需手查")
            continue
        _, area, entry, refs, source, marker, status, detail = cells
        if status == "局部还原":
            status = "局部"
        if status not in STATES or not all(cells):
            warnings.append(ident + " 状态或必填项异常，需手查")
            status = "待核"
        keys = [name if "/" in name else "Club/" + name
                for name in re.split(r"\s*[、，,]\s*", source)]
        items[ident] = (area, entry, status, source, marker)
        # Keep slashes inside resource keys intact.
        parts = re.split(r"\s+(?:\+|→|/|或)\s+|\s*[，、]\s*", marker)
        missing = [key for key in keys if key not in sources]
        for part in parts:
            if part.startswith("@"):
                asset, _, child = part[1:].partition("#")
                path = (resources / (asset + ".prefab")).resolve()
                if not path.is_relative_to(resources.resolve()) or not path.is_file():
                    missing.append(part)
                    continue
                if path not in prefabs:
                    prefabs[path] = prefab_paths(path)
                if child not in prefabs[path]:
                    missing.append(part)
                continue
            matches = [(key, part) for key in keys if part and part in sources.get(key, "")]
            if not matches:
                missing.append(part)
            known.update(matches)
        if missing:
            warnings.append(ident + " 定位已变化，需重查 " + "、".join(missing))
        if refs != "新增" and any(name.strip() not in originals for name in re.split("[、，,]", refs)):
            warnings.append(ident + " 原版资源索引未匹配")
        if status == "已验" and not all(x in detail for x in ("原版", "Win64", "720", "1080", "简中", "英文", "](")):
            warnings.append(ident + " 缺少实屏证据说明")
    if not items or not sources or not originals:
        raise ValueError("Missing audit data")
    return items, warnings, sorted(panels - known)

def summary(result):
    items, warnings, unknown = result
    counts = Counter(row[2] for row in items.values())
    lines = ["原版 UI 静态复查，仅列线索，实屏需单独核对。",
             "、".join(f"{s} {counts[s]}" for s in STATES) +
             f"。定位或证据异常 {len(warnings)}，另有 {len(unknown)} 个候选控件。"]
    lines.extend(warnings)
    lines.extend(f"待分诊 {k} / {name}" for k, name in unknown)
    return "\n".join(lines)

def review_screens(inputs):
    """Flag the flat fills seen in the legacy placeholder dialogs. Never a pass/fail test."""
    from PIL import Image
    from PIL.Image import Resampling

    screens = set()
    for path in inputs:
        if path.is_dir():
            found = {p for p in path.rglob("*") if p.is_file() and p.suffix.lower() == ".png"}
        elif path.is_file() and path.suffix.lower() == ".png":
            found = {path}
        else:
            found = set()
        if not found:
            raise ValueError(f"没有可检查的 PNG 图片 {path}")
        screens.update(found)

    suspects = []
    for path in sorted(screens):
        with Image.open(path) as image:
            sample = image.resize((160, 90), Resampling.NEAREST).convert("RGB")
        pixels = sample.width * sample.height
        colors = {rgb: count / pixels for count, rgb in sample.getcolors(pixels)}
        panel = colors.get((26, 38, 59), 0)
        button = colors.get((54, 82, 112), 0)
        rows = colors.get((41, 59, 87), 0)
        if (panel and button and panel + button >= .04) or rows >= .04:
            suspects.append(f"{path}  背景 {panel:.1%}  按钮 {button:.1%}  选项行 {rows:.1%}")
    print(f"抽查 {len(screens)} 张 PNG，疑似旧蓝色占位页 {len(suspects)} 张。颜色仅用于筛查，仍需逐页对照原版。")
    for line in suspects:
        print(line)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--tree", type=Path, default=Path(__file__).resolve().parents[4])
    parser.add_argument("--strict", action="store_true", help="Report incomplete reviews as nonzero")
    parser.add_argument("--screens", type=Path, nargs="+", metavar="PNG_OR_DIR",
                        help="Check selected PNGs or screenshot folders for placeholder colors (Pillow >= 9.1)")
    args = parser.parse_args()
    result = review(args.tree)
    print(summary(result))
    if args.screens:
        try:
            review_screens(args.screens)
        except ImportError:
            parser.error("--screens 需要 Pillow 9.1 或以上版本")
        except (OSError, ValueError) as exc:
            parser.error(str(exc))
    items, warnings, unknown = result
    if warnings or (args.strict and (unknown or any(x[2] != "已验" for x in items.values()))):
        raise SystemExit(1)
