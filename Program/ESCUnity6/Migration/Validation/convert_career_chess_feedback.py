"""Convert the WarChess participant cards, skill panel, commands, status strip, six particle families and their short audio cues.

Pass the source project's Assets directory. With no --write this verifies all
generated resources byte for byte against the indexed, unmodified sources.
"""
import argparse
import csv
import hashlib
import re
import runpy
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[2]
DEST = PROJECT / 'Assets/Resources/PlayerCareer/Chess/Feedback'
EFFECTS = ('Hit', 'MagicChargeBlue', 'Die_Blue', 'Die_Red', 'BulletBlue', 'BulletRed')
SOUNDS = ('移动', '死亡', '使用技能', '光魔法受击', '冰系魔法受击', '防御塔攻击', '防御塔受击')
UI_SOUNDS = ('战斗结束界面', '战斗胜利欢呼', '战斗失败倒彩', '撤退')


def meta(path):
    return Path(str(path) + '.meta')


def norm(text):
    return ('\n'.join(line.rstrip() for line in text.splitlines()).rstrip() + '\n').encode('utf-8')


def generated_meta(name, folder=False):
    guid = hashlib.sha256(('PlayerCareer/Chess/' + name).encode()).hexdigest()[:32]
    importer = 'folderAsset: yes\nDefaultImporter' if folder else 'PrefabImporter'
    return norm(f'fileFormatVersion: 2\nguid: {guid}\n{importer}:\n  externalObjects: {{}}\n'
                '  userData:\n  assetBundleName:\n  assetBundleVariant:\n')


def modernize(body):
    body = body.replace('  m_PrefabParentObject:', '  m_CorrespondingSourceObject:')
    return re.sub(r'  m_PrefabInternal: .*', '  m_PrefabInstance: {fileID: 0}\n  m_PrefabAsset: {fileID: 0}', body)


def prefab(blocks, name, selector=None):
    # Keep only rendering components, never the old scripts, colliders or pools.
    if selector is None:
        root, = [uid for uid, (kind, data) in blocks.items()
                 if kind == 1 and f'  m_Name: {name}\n' in data]
    else:
        root = re.search(r'm_GameObject: {fileID: (\d+)}', blocks[selector][1])[1]
        if f'  m_Name: {name}\n' not in blocks[root][1]:
            raise ValueError(f'Unexpected role selector {name}')
    parts = {}

    def visit(uid):
        kind, body = blocks[uid]
        if kind == 1:
            body = body.replace('  serializedVersion: 5', '  serializedVersion: 6')
            body = re.sub('  m_Layer: .*', '  m_Layer: 31', body)
            body = body.replace('  m_IsActive: 0', '  m_IsActive: 1')
            for cid in re.findall(r'  - component: {fileID: (\d+)}', body):
                if blocks[cid][0] == 114:
                    body = body.replace('  - component: {fileID: ' + cid + '}\n', '')
                else:
                    visit(cid)
        elif kind == 4:
            if f'  m_GameObject: {{fileID: {root}}}' in body:
                body = re.sub('  m_Father: .*', '  m_Father: {fileID: 0}', body)
                body = re.sub('  m_RootOrder: .*', '  m_RootOrder: 0', body)
                if selector is None:
                    body = re.sub('  m_LocalPosition: .*', '  m_LocalPosition: {x: 0, y: 0, z: 0}', body)
            for child in re.findall(r'  - {fileID: (\d+)}', body):
                visit(re.search(r'm_GameObject: {fileID: (\d+)}', blocks[child][1])[1])
        elif selector is not None:
            if kind not in (23, 33):
                raise ValueError(f'Unexpected selector component {kind}')
        elif kind == 198:
            body = body.replace('  playOnAwake: 1', '  playOnAwake: 0')
        elif kind != 199:
            raise ValueError(f'Unexpected component {kind} in {name}')
        parts[uid] = modernize(body).replace('  m_ObjectHideFlags: 1', '  m_ObjectHideFlags: 0')

    visit(root)
    result = '%YAML 1.1\n%TAG !u! tag:unity3d.com,2011:\n'
    for uid, (kind, _) in blocks.items():
        if uid in parts:
            result += f'--- !u!{kind} &{uid}\n' + parts[uid]
    for ref in re.findall(r'{fileID: (\d+)}', result):
        if ref != '0' and ref not in parts:
            raise ValueError(f'External object {ref} in {name}')
    return norm(result)


def convert(assets):
    with (PROJECT / 'Migration/ArtAssetIndex.csv').open(encoding='utf-8-sig') as index:
        rows = {row['source_path'].replace('\\', '/'): row for row in csv.DictReader(index)}
    by_guid = {entry['guid']: path for path, entry in rows.items() if entry['guid']}

    def verified(path):
        source = assets / Path(path).relative_to('Assets')
        for item, field in ((source, 'sha256'), (meta(source), 'meta_sha256')):
            if hashlib.sha256(item.read_bytes()).hexdigest() != rows[path][field].lower():
                raise ValueError(f'Changed source {item}')
        return source

    generated = {meta(DEST): generated_meta('Feedback', True)}
    dependencies = set()

    def collect(data):
        dependencies.update(g for g in re.findall(r'guid: (\w+)', data.decode('utf-8'))
                            if not g.startswith('0000000000000000'))

    source = verified('Assets/Resources/Sim/MobaWarChess.prefab').read_text(encoding='utf-8-sig')
    blocks = {uid: (int(kind), text) for kind, uid, text in re.findall(
        r'(?ms)^--- !u!(\d+) &(\d+)\n(.*?)(?=^--- |\Z)', source)}
    # The WarChess scene comes from an earlier uGUI assembly than the club panels.
    panel = runpy.run_path(str(Path(__file__).with_name("convert_club_panels.py")))["convert"]
    status = panel(source, "Canvas/WarChessUI/HeroHud/Item/buffers",
                   ui_library="f70555f144d8491a825f0804e09c671c")
    if status.count("  m_Name: buffer") != 5 or status.count("  m_Name: IconBg\n") != 4:
        raise ValueError("Expected four original overhead status slots")
    strip = DEST.parent / "hero_effects.prefab"
    generated[strip] = norm(status.replace("m_RaycastTarget: 1", "m_RaycastTarget: 0"))
    generated[meta(strip)] = generated_meta(strip.name)

    # WarChess mixes two UnityEngine.UI library revisions on the same cards.
    # Normalize those script references only. The sample champion is runtime data.
    panels = source.replace("guid: f70555f144d8491a825f0804e09c671c", "guid: f5f67c52d1564df4a8936ccd202a3bd8")
    panels = panels.replace("m_Sprite: {fileID: 21300002, guid: c4c4b768cebae8a45ac20a8a5cce0a23, type: 3}",
                            "m_Sprite: {fileID: 0}")
    # BattleResult's inactive Notice used a separate win banner, commented out
    # by the original controller. Keep the real, asymmetrical team templates.
    result = panel(panels, "Canvas_Top/BattleResult", omit=("Notice",))
    for name in ("PlayerInfo", "PlayerInfo (1)", "Kuang", "Statuts", "TextExp", "TextEco", "champion", "Escape"):
        count = 1 if name in ("PlayerInfo", "PlayerInfo (1)", "Kuang") else 2
        if result.count("  m_Name: " + name + "\n") != count:
            raise ValueError(f"Unexpected number of {name} controls on BattleResult")
    # Hidden dead timers, selection highlights and the unused versus banner
    # reference the old live HUD. Death on this screen uses UIGray instead.
    result, removed = re.subn(
        r"m_Sprite: \{fileID: \d+, guid: (?:5d99c83fc9d14064d88177273bbeb0cd|523c060fac60568408d4a6aa5893f5c5), type: 3\}",
        "m_Sprite: {fileID: 0}", result)
    if removed != 5:
        raise ValueError("Unexpected live HUD references on BattleResult")
    # Preserve battle_result.prefab.meta and its existing references.
    generated[DEST.parent / "battle_result.prefab"] = norm(result)

    for name, node in (
        ("player", "Player"), ("detail_window", "DetailWindow"),
        ("skill_window", "SkillWindow"), ("retreat", "Operate/Buttons/BtnEscape"),
        ("change_view", "BtnChangeView"),
    ):
        result = panel(panels, "Canvas/WarChessUI/" + node)
        if name in ("player", "detail_window"):
            for child in ("HPText", "spiritCurrent", "stressCurrent", "HeroIcon", "Level"):
                if result.count("  m_Name: " + child + "\n") != 1:
                    raise ValueError(f"Missing {child} on {node}")
            if result.count("  m_Text:") != 25:
                raise ValueError(f"Wrong label count on {node}")
        path = DEST.parent / (name + ".prefab")
        generated[path] = norm(result)
        generated[meta(path)] = generated_meta(path.name)
    for name in ("bg_1.png", "bg_1red.png"):
        source_bg = verified("Assets/Resources/UI/Career/" + name)
        path = DEST.parent / name
        generated[path] = source_bg.read_bytes()
        generated[meta(path)] = norm(meta(source_bg).read_text(encoding="utf-8-sig"))

    lesson = verified("Assets/Resources/UIPrefabs/Career/Tutorial/UICareerTutorialBattle.prefab")
    tutorial = panel(lesson.read_text(encoding="utf-8-sig"), ui_library="f70555f144d8491a825f0804e09c671c")
    if tutorial.count("  m_Text:") != 8 or tutorial.count("  m_Name: Panel") != 4:
        raise ValueError("Expected three tutorial pages and the original confirm button")
    path = DEST.parent / "tutorial.prefab"
    generated[path] = norm(tutorial)
    generated[meta(path)] = generated_meta(path.name)
    for index in range(1, 5):
        slide = verified(f"Assets/Resources/UI/Career/{index}.png")
        path = DEST.parent / f"tutorial_{index}.png"
        generated[path] = slide.read_bytes()
        generated[meta(path)] = norm(meta(slide).read_text(encoding="utf-8-sig"))

    tip = verified("Assets/Assets/Facility/Scene/SceneResource/FBX/tip.FBX")
    path = DEST.parent / "turn_tip.FBX"
    generated[path] = tip.read_bytes()
    generated[meta(path)] = norm(meta(tip).read_text(encoding="utf-8-sig"))

    # Several objects are named Select. Follow the chess role's serialized transform reference.
    role, = [body for kind, body in blocks.values() if kind == 114 and '  _heroSprite:' in body
             and '  _attack:' in body and '  _select:' in body]
    selector = re.search(r'_select: {fileID: (\d+)}', role)[1]
    path = DEST / 'Select.prefab'
    generated[path] = prefab(blocks, 'Select', selector)
    if generated[path].count(b'MeshRenderer:') != 4:
        raise ValueError('Expected four original arrows around the target')
    generated[meta(path)] = generated_meta('Feedback/' + path.name)
    collect(generated[path])

    for name in EFFECTS:
        path = DEST / (name + '.prefab')
        generated[path] = prefab(blocks, name)
        generated[meta(path)] = generated_meta('Feedback/' + path.name)
        collect(generated[path])

    def include(source, subdir):
        folder = DEST / subdir
        generated[meta(folder)] = generated_meta('Feedback/' + subdir, True)
        path = folder / source.name
        if path in generated:
            raise ValueError(f'Conflicting resource {path}')
        generated[meta(path)] = norm(meta(source).read_text(encoding='utf-8-sig'))
        if source.suffix == '.mat':
            generated[path] = norm(modernize(source.read_text(encoding='utf-8-sig')))
            collect(generated[path])
        else:
            generated[path] = source.read_bytes()

    visited = set()
    while dependencies - visited:
        guid = sorted(dependencies - visited)[0]
        source = verified(by_guid[guid])
        visited.add(guid)
        include(source, {'.mat': 'Materials', '.png': 'Textures'}[source.suffix])
    include(verified('Assets/Resources/UI/Career/IconDamage.png'), 'Icons')
    for name in SOUNDS:
        include(verified(f'Assets/Assets/Sound/Career/SFX_{name}.wav'), 'Audio')
    for name in UI_SOUNDS:
        include(verified(f'Assets/Assets/Sound/Career/UI_{name}.wav'), 'Audio')
    return generated


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('assets', type=Path)
    parser.add_argument('--write', action='store_true')
    options = parser.parse_args()
    files = convert(options.assets)
    for target, expected in files.items():
        if options.write:
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(expected)
        if target.read_bytes() != expected:
            raise ValueError(f'Stale resource {target}')
    print(f'Verified hero effects, {len(EFFECTS)} particle systems, {len(SOUNDS) + len(UI_SOUNDS)} cues, {len(files)} files.')
