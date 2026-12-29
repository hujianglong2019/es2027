"""Build the bilingual first-chapter quiz from the shipped Languages/PO/english.po."""

import argparse
import ast
import json
from pathlib import Path
import re


KEY = "STRINGS.UI.CAREERUI.QUESTION.QUESTION_"
ANSWER = re.compile(r"\{right:(yes|no)\}")

# Keep the quiz consistent with the terms on the English training, combat and food screens.
ENGLISH = """Does a training day have three phases?
Are there two free-time periods in a day?
Do weekends have two daily phases?
Does registration for the city fan vote open on the 1st?
Is the 28th the last day to register for the city fan vote?
Is the 27th the last day to register for the city fan vote?
Are city fan vote results announced on the 1st?
Are city fan vote results announced on the 28th?
Does every player always earn 4 EXP from daily training?
Can you normally attack through an ally to hit an enemy behind them?
Can you move through an enemy in combat?
Does a champion synergy stay in effect after the champion providing it leaves the fight?
Does Farming affect your income during a match?
Does Judgment determine whether you escape a gank safely?
Does Awareness determine your action speed in a match?
Does Spirit affect a player's abilities during a match?
Can you get the Fighter XP training plan at Leisure Books?
Can you get the Assassin XP training plan at the cinema?
Can you get the Tank XP training plan at the gym?
Can you get the Support XP training plan at Leisure Books?
Can you get the Mage XP training plan at the barbecue stall?
Can you get the Marksman XP training plan at the gym?
Can you get fan training plans at the bar?
Does resting in bed restore stamina?
Do you regain stamina at the start of each day?
Does eating on Food Street restore stamina?
Does watching a movie restore stamina?
Do the calming beef noodles relieve stress?
Do the spicy chicken wings relieve stress?
Does the deluxe lunch box relieve stress?
Do the calming beef noodles restore stamina?
Do the spicy chicken wings restore stamina?
Does the deluxe lunch box restore stamina?
Do the calming beef noodles increase Spirit?
Do the spicy chicken wings increase Spirit?
Does the deluxe lunch box increase Spirit?
Does eating at the beef noodle shop relieve stress?
Does having a drink at the bar relieve stress?
Does going to the movies relieve stress?
Does resting in bed relieve stress?
Does browsing the forum on the dorm PC relieve stress?
Does relaxing at the dorm PC relieve stress?
Does a higher social rank give you a salary bonus?
Do ladder goals change each month?
Do Melee skills counter Ranged skills?
Do Ranged skills counter Melee skills?
Do Melee skills counter Burst skills?
Do Burst skills counter Melee skills?
Do Ranged skills counter Burst skills?
Do Burst skills counter Ranged skills?
Do Normal skills counter Ranged skills?
Do Normal skills counter Melee skills?
Do Normal skills counter Burst skills?
Do Normal skills counter Support skills?
Do Support skills counter Normal skills?
Do Support skills counter Burst skills?
Do Support skills counter Ranged skills?
Do Support skills counter Melee skills?
Can you call a tactical timeout at any time?
Is 4× the highest match speed?
Can a higher ladder score unlock new training plans?
Can a higher ladder score improve champion knowledge?
Can the team that starts a gank choose to disengage?
Does a first practice win unlock new champion skill levels?
Does a first practice win grant champion knowledge?
Are physical and magic the two types of champion attacks?
Is one tile the shortest champion attack range?
Does a tactical timeout have a five-minute cooldown on the match clock?
Can you normally attack through one enemy to hit another behind them?
Can a champion's power spike be in the early, mid or late game?
Do you get three attribute points each time you level up?
Does Spirit gradually recover over the course of a match?
Can you gain Spirit by securing a kill on your own gank?
Can you gain Spirit by getting a kill when the enemy ganks you?
Can you gain Spirit by escaping an enemy gank?
Can a solo kill give you Spirit?
Does winning a team fight affect Spirit?
Does it increase stress when the target of your gank escapes?
Does it increase stress if the enemy kills you during your gank?
Does losing a duel increase stress?
Does losing a team fight increase stress?
Do combat attributes affect your position in a team fight?
Does stress affect your position in a team fight?
Does entering the safe zone guarantee safety during an enemy gank?
If you initiate a gank or duel, can you disengage after two rounds without taking damage?
If you initiate a gank or duel, can you disengage after one round without taking damage?
Does Judgment determine the initial turn order in a fight?
Does skipping an attack let you act sooner next round?
Do social traits directly affect combat in a match?
Can improving your traits unlock other types of training plans around town?
Can stronger relationships unlock new champion skills?
Can stronger relationships unlock new talents?
Can stronger relationships increase your maximum stamina?
Can stronger relationships raise your stress and Spirit limits?
Can chance events around town earn you fans?
Can chance events around town improve combat attributes?
Can chance events around town improve social traits?
Can you substitute players during pre-match preparations?
Can different champion pairings give bonuses or penalties as allies or opponents?
Can a tower help you turn the tables and get a kill during an enemy gank?""".splitlines()
CHINESE_FIXES = {
    5: "每月 28 日是本市最受欢迎电竞选手票选的最后报名日吗？",
    6: "每月 27 日是本市最受欢迎电竞选手票选的最后报名日吗？",
    9: "无论选择哪种日常训练方案，每位选手都固定获得 4 点经验吗？",
    14: "被 GANK 时，决定能否安全撤退的属性是判断吗？",
    60: "比赛最高可以加速到四倍速吗？",
    85: "主动发起 GANK 或单杀后，连续两回合未受伤害就能主动退出吗？",
    86: "主动发起 GANK 或单杀后，一回合未受伤害就能主动退出吗？",
}


def extract(path):
    records = {}
    for paragraph in path.read_text(encoding="utf-8-sig").split("\n\n"):
        if 'msgctxt "' + KEY not in paragraph:
            continue
        entry = {}
        for line in paragraph.splitlines():
            if line.startswith("msg"):
                field, value = line.split(" ", 1)
                entry[field] = ast.literal_eval(value)
            elif line.startswith('"'):
                entry[field] += ast.literal_eval(line)
        suffix = entry["msgctxt"].removeprefix(KEY)
        if not suffix.isdigit():
            continue
        index = int(suffix)
        answers = ANSWER.findall(entry["msgid"])
        if len(answers) != 1 or answers != ANSWER.findall(entry["msgstr"]) or index in records:
            raise ValueError(f"Inconsistent question {index}")
        text = ANSWER.sub("", entry["msgid"]).strip()
        if 34 <= index <= 36:
            text = text.replace("精力", "精神")
        if 45 <= index <= 58:
            text = text.replace("支援系", "辅助系")
        records[index] = dict(id=index, yes=answers[0] == "yes",
                              zh=CHINESE_FIXES.get(index, text), en=ENGLISH[index - 1])
    if sorted(records) != list(range(1, 101)) or len(ENGLISH) != 100:
        raise ValueError("Expected the 100 original questions")
    return dict(questions=[records[i] for i in sorted(records)])


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("po", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    args.output.write_text(json.dumps(extract(args.po), indent=2, ensure_ascii=False) + "\n",
                           encoding="utf-8", newline="\n")
