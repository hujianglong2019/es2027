'''Extract bilingual cup notices and media replies from the original competition tables.'''

import argparse
import ast
import json
import re
from pathlib import Path


# Apply corrections by resource identifier, never by row order. Keep the original authoring files intact.
ENGLISH = {
    "CUPOFFICIALBEGIN_SENTENCE1_3":
        "{4} teams from around the world will compete in the {1}. Play begins on {2}.",
    "CUPOFFICIALBEGIN_SENTENCE1_4":
        "The {1} takes place {5}. This year's tournament runs from {2} to {3} and brings together the best teams from every region.",
    "CUPOFFICIALBEGIN_SENTENCE2_1": "Media coverage",
    "CUPOFFICIALEND_SENTENCE1_3": "{6} won the {0} {1} against a field of international challengers.",
    "CUPOFFICIALEND_SENTENCE1_4": "{6} beat {7} in the final on {3} to win the {0} {1}.",
    "CUPOFFICIALEND_SENTENCE3_1": "Media reactions",
    "CUPSECRETARYBEGIN_SENTENCE1_ISWORLDCUP_2": "The {0} is about to start. It's our biggest priority this season!",
    "CUPSECRETARYBEGIN_SENTENCE1_ISFIRSTINCUP_1": "We're making our debut at the {0}.",
    "CUPSECRETARYBEGIN_SENTENCE1_ISFIRSTINCUP_2": "It's our first time at the {0}. I'm a little nervous!",
    "CUPSECRETARYBEGIN_SENTENCE1_ISNOTFIRSTINCUP_2": "We're heading back to the {0}. Are we ready?",
    "CUPSECRETARYBEGIN_SENTENCE1_ISNOTFIRSTINCUP_3": "We're back at the {0}. Let's beat our last result.",
    "CUPSECRETARYBEGIN_SENTENCE2_NOHIGHLEAGUEPOSITIONENEMYTEAM_2":
        "I like our chances against this field. Let's show them what we can do!",
    "CUPSECRETARYBEGIN_SENTENCE2_NOHIGHLEAGUEPOSITIONENEMYTEAM_3":
        "Looking at the draw, I think we have a shot at the title.",
    "CUPOFFICIALBEGIN_MEDIACONTENT_4": "{2}? Sorry, I don't think they stand a chance.",
    "CUPOFFICIALBEGIN_MEDIACONTENT_10": "I wish I could watch the {0} every day!",
    "CUPOFFICIALBEGIN_MEDIACONTENT_12": "It's been a quiet spell. Can the {0} bring the fans back?",
    "CUPOFFICIALBEGIN_MEDIACONTENT_15": "I hear the coach at {3} is demanding a strong result this time.",
    "CUPOFFICIALBEGIN_MEDIACONTENT_16": "It's my first time covering the {0}. My pick is {2}.",
    "CUPOFFICIALBEGIN_MEDIACONTENT_20": "I hope {3} can sort things out. Otherwise, they might struggle.",
    "CUPOFFICIALEND_MEDIACONTENT_3": "{2} dominated the competition. The result comes as no surprise.",
    "CUPOFFICIALEND_MEDIACONTENT_5": "{2}? I don't think they deserved the title.",
    "CUPOFFICIALEND_MEDIACONTENT_7": "{6} could be a star before long.",
    "CUPOFFICIALEND_MEDIACONTENT_8": "{4} came so close. A few small changes could have won them the title.",
    "CUPOFFICIALEND_MEDIACONTENT_9": "What a final between {2} and {3}! I'll never forget it.",
    "CUPOFFICIALEND_MEDIACONTENT_10": "That was vintage {8}!",
    "CUPOFFICIALEND_MEDIACONTENT_11": "{9} absolutely dominated the game!",
    "CUPOFFICIALEND_MEDIACONTENT_12": "{3} came so close. One mistake cost them the match.",
    "CUPOFFICIALEND_MEDIACONTENT_14": "I didn't expect much from {2}, but they proved me wrong.",
    "CUPOFFICIALEND_MEDIACONTENT_16": "A tough result for {3}. That's the price of playing at this level.",
    "CUPOFFICIALEND_MEDIACONTENT_19": "Another heartbreaking finish at the {0} for {4}. Hang in there!",
}

CHINESE = {
    "CUPOFFICIALBEGIN_SENTENCE1_4": "{1}{5}举办一次。本届赛事将于{2}至{3}举行，各赛区的顶尖战队将争夺冠军。",
    "CUPOFFICIALEND_MEDIACONTENT_11": "{9}选手在赛场上展现了绝对的统治力！",
}


def translations(po):
    for block in re.split(r'\n\s*\n', po):
        hit = re.search(r'^#\. (STRINGS\.UI\.EMAIL\.CUP[^\n]+)', block, re.M)
        if not hit:
            continue

        def value(key):
            match = re.search(r'^' + key + r' ((?:"(?:[^"\\]|\\.)*"\s*)+)', block, re.M)
            return ''.join(ast.literal_eval(row) for row in match[1].strip().splitlines()).strip()

        yield hit[1], (value('msgid'), value('msgstr'))


def extract(assets, po):
    def table(name):
        return (assets / (name + '.lua.txt')).read_text(encoding='utf-8-sig')

    terms = dict(translations(po.read_text(encoding='utf-8-sig')))
    src = table('CfgCompetition')
    src = src[src.index('CfgEmailContent={'):src.index('CfgCupScore={')]
    rows = []
    for kind, index, condition, keys in re.findall(
            r'emailType="(CupOfficialBegin|CupOfficialEnd|CupSecretaryBegin)",\s*'
            r'contentID=(\d+),\s*condition="(\w+)",\s*dialog=\{([^}]*)}', src):
        rows.append((kind, int(index), condition, keys))
    for kind, keys in re.findall(r'emailType="(CupOfficialBegin|CupOfficialEnd)",\s*contents=\{([^}]*)}', src):
        rows.append((kind, 0, 'Media', keys))

    lines = []
    seen = set()
    for kind, index, condition, keys in rows:
        for key in re.findall(r'"([^"]+)"', keys):
            zh, en = terms[key]
            # The original area-cup summary prints the closing date in place of the cup name.
            if key.endswith('.CUPOFFICIALEND_SENTENCE1_2'):
                zh = '{0:S}年{1:S}的全部比赛已经结束，{6:S}战队击败了所有对手，夺得冠军！'
                en = '{6:S} won the {0:S} {1:S}, defeating every opponent along the way.'
            if key.endswith('.CUPOFFICIALEND_SENTENCE2_1'):
                en = 'These five players earned a place on the team of the tournament.'
            label = key.rsplit('.', 1)[-1]
            seen.add(label)
            zh = CHINESE.get(label, zh)
            en = ENGLISH.get(label, en)
            slots = lambda text: sorted(set(re.findall(r'\{(\d+)(?::S)?}', text)))
            if not zh or not en or slots(zh) != slots(en):
                raise ValueError('Missing translation or format mismatch: ' + key)
            lines.append(dict(kind=kind, index=index, condition=condition,
                              zh=zh.replace(':S}', '}'), en=en.replace(':S}', '}')))

    unused = (CHINESE.keys() | ENGLISH.keys()) - seen
    if unused:
        raise ValueError('Missing original language key: ' + str(sorted(unused)))
    levels = []
    for level, count, lo, hi, down, up in re.findall(
            r'cupLevel="(\w+)",[^}]+?mediacount=(\d+),\s*likearray=\{(\d+),(\d+)},\s*'
            r'hatearray=\{(\d+),(\d+)}', table('CfgSponsor')):
        levels.append(dict(level=level, count=int(count), minLike=int(lo), maxLike=int(hi),
                           minDislike=int(down), maxDislike=int(up)))
    icons = re.findall(r'icon="([^"]+)"', table('CfgMediaPublicity'))
    if len(rows) != 20 or len(levels) != 4 or max(t['count'] for t in levels) > len(icons):
        raise ValueError('Incomplete cup media catalogue')
    return dict(lines=lines, levels=levels, icons=icons)


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('english_po', type=Path)
    args = parser.parse_args()
    folder = Path(__file__).resolve().parents[2] / 'Assets/Resources/Configuration/LegacyOpening'
    catalog = extract(folder, args.english_po)
    with (folder / 'CupMail.json').open('w', encoding='utf-8', newline='\n') as output:
        json.dump(catalog, output, ensure_ascii=False, indent=2)
        output.write('\n')
    print(len(catalog['lines']), 'cup announcement lines')
