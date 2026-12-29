"""Convert the original FPS log sprites to the project's TMP format without copying pixels."""
import argparse
import json
import re
from pathlib import Path

PROJECT = Path(__file__).resolve().parents[2]
RES = PROJECT / 'Assets/Resources'
CLUB = RES / 'UI/Club'


def convert(assets):
    source = (assets / 'Resources/Sprites/fps.asset').read_text(encoding='utf-8-sig')
    atlas = (RES / 'UI/fps.png.meta').read_text(encoding='utf-8-sig')
    guid = re.search(r'^guid: (\w+)', atlas, re.M)[1]
    reference = dict(re.findall(r'^    (\d+): (.+)$', atlas, re.M))
    shop = json.loads((RES / 'Configuration/LegacyFps/weapon_store.json').read_text(encoding='utf-8-sig'))
    names = {item['name'] for item in shop['items']} | {'dagger-CT', 'dagger-T', 'HeadBoom', 'c4'}
    # Match the existing TMP sprite material, font metrics and script version.
    prefix = (CLUB / 'fps_knife_icons.asset').read_text(encoding='utf-8-sig').split('  m_SpriteCharacterTable:')[0]
    if f'spriteSheet: {{fileID: 2800000, guid: {guid},' not in prefix:
        raise ValueError('The FPS atlas changed')
    chars, glyphs, found = [], [], set()
    for block in source.split('  - id: ')[1:]:
        values = dict(re.findall(r'^    (\w+): (.+)$', block, re.M))
        name = values['name']
        if name not in names:
            continue
        match = re.fullmatch(r'\{fileID: (\d+), guid: (\w+), type: 3\}', values['sprite'])
        if not match or match[2] != guid or reference.get(match[1]) != name or name in found:
            raise ValueError(f'Unexpected sprite reference for {name}')
        found.add(name)
        index = len(chars)
        x, y, w, h = (int(values[key]) for key in ('x', 'y', 'width', 'height'))
        chars.append(f'''  - m_ElementType: 2
    m_Unicode: 65534
    m_GlyphIndex: {index}
    m_Scale: 1
    m_Name: {name}
''')
        glyphs.append(f'''  - m_Index: {index}
    m_Metrics:
      m_Width: {w}
      m_Height: {h}
      m_HorizontalBearingX: 0
      m_HorizontalBearingY: {h * .83:.2f}
      m_HorizontalAdvance: {w}
    m_GlyphRect:
      m_X: {x}
      m_Y: {y}
      m_Width: {w}
      m_Height: {h}
    m_Scale: 1
    m_AtlasIndex: 0
    sprite: {values['sprite']}
''')
    if found != names:
        raise ValueError(f'Missing log art: {sorted(names - found)}')
    content = (prefix.replace('m_Name: fps_knife_icons', 'm_Name: fps_log_icons') +
               '  m_SpriteCharacterTable:\n' + ''.join(chars) + '  m_GlyphTable:\n' +
               ''.join(glyphs) + '  spriteInfoList: []\n  fallbackSpriteAssets: []\n')
    return content, len(found)


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('assets', type=Path)
    parser.add_argument('--write', action='store_true')
    options = parser.parse_args()
    result, count = convert(options.assets)
    path = CLUB / 'fps_log_icons.asset'
    if options.write:
        path.write_bytes(result.encode('utf-8'))
    if path.read_text(encoding='utf-8-sig') != result:
        raise ValueError(f'Stale resource {path}')
    print(f'Verified {count} original FPS log sprites.')
