using Instruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;

namespace ESportsClub.Club
{
    // EMGame_A4 StreamingAssets/Languages/PO/english.po. Career and FPS also use the champion and media keys.
    internal static class LegacyMobaEnglish
    {
        private static readonly string[] Lanes = { "Top", "Jungler", "Mid", "ADC", "Support" };
        private static readonly string[] Levels = { "Amateur", "Pro", "Expert Pro", "Elite Pro", "Master", "Legendary" };

        private static readonly string[] EnglishGanks = { "Gank Mid", "Gank Top", "Gank Bot", "Gank a Random Lane", "Focus on Farming" };
        private static readonly string[] EnglishGankDescriptions = { "Focus on Ganking Mid", "Focus on Ganking Top",
            "Focus on Ganking Bot", "Gank a random eligible lane.", "Focus on farming. Do not gank." };
        private static readonly string[] EnglishAttitudes = { "Play Safe", "Balanced", "Aggressive" };
        private static readonly string[] EnglishDefence = { "Play Safe", "Normal", "Aggressive" };
        private static readonly string[] EnglishLaneDescriptions = { "Keep HP at a safe level",
            "Balance farming and safety", "Focus on farming even if health is low" };
        private static readonly string[] EnglishDefenceDescriptions = { "Fall back and defend. Do not initiate fights.",
            "Clear minion waves. Find opportunities to engage.", "Clear minion waves. Engage whenever possible." };

        internal static string[] InstructionOptions(Instruction instruction) => instruction switch
        {
            Instruction.JungleGank or Instruction.MidGank => EnglishGanks,
            Instruction.DefenceAttitude => EnglishDefence,
            _ => EnglishAttitudes
        };

        internal static string InstructionDescription(Instruction instruction, int value, string[] original)
        {
            // StartEvent chooses a random lane for option 3 and ends the gank for option 4.
            if (!LegacyTitleGameSettings.English)
                return value == 3 && (instruction is Instruction.JungleGank or Instruction.MidGank)
                    ? "随机选择可游走的路线。" : original[value];
            return instruction switch
            {
                Instruction.JungleGank or Instruction.MidGank => EnglishGankDescriptions[value],
                Instruction.DefenceAttitude => EnglishDefenceDescriptions[value],
                _ => EnglishLaneDescriptions[value]
            };
        }

        internal static string[] LaneNames(string[] original) => LegacyTitleGameSettings.English ? Lanes : original;
        internal static string[] LevelNames(string[] original) => LegacyTitleGameSettings.English ? Levels : original;

        // CfgMOBASimChampions.name by champion ID. Standalone career has no manager catalog.
        private static readonly int[] CareerNameKeys =
        {
            0, 17, 23, 14, 28, 5, 8, 13, 26, 15, 22, 27, 3, 18, 25, 7,
            24, 1, 10, 20, 19, 6, 9, 16, 30, 29, 2, 11, 12, 21, 4
        };

        internal static string CareerHero(int id, string original) =>
            id > 0 && id < CareerNameKeys.Length && LegacyTitleGameSettings.English
                ? Resolve($"STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME{CareerNameKeys[id]:000}", original)
                : original;

        internal static string Resolve(string key, string original) => !LegacyTitleGameSettings.English ? key switch
        {
            "STRINGS.UI.MOBA_BP.PASS" => "自动完成选禁",
            "STRINGS.UI.MOBA_BP.BPDIALOG3" => "我的英雄熟练度比对面高，这局我有优势！",
            "STRINGS.UI.MOBA_BP.BPDIALOG5" => "咱俩熟练度差不多，可我没适合这个英雄的技巧。看看能不能跟队友换个英雄吧。",
            "STRINGS.UI.MOBA_BP.BPDIALOG6" => "我的技巧能克制对面，这条线我有信心！",
            "STRINGS.UI.MOBA_BP.BPDIALOG8" => "咱俩熟练度一样，技巧也互不克制，就看各自的本事了。",
            "STRINGS.UI.MOBA_BP.MORALEEFFECT_BAD" => "我现在士气较差，装备的技巧这局不会生效。",
            _ => original
        } : key switch
        {
            "STRINGS.UI.LEAGUESELECT.LEVEL_HARD" => "Difficult",
            "STRINGS.UI.LEAGUESELECT.LEVEL_NORMAL" => "Normal",
            "STRINGS.UI.LEAGUESELECT.LEVEL_SIMPLE" => "Easy",
            "STRINGS.UI.LEAGUESELECT.TIP_HARD" => "For the player who understands the game in depth",
            "STRINGS.UI.LEAGUESELECT.TIP_NORMAL" => "For players who have a certain understanding of the game",
            "STRINGS.UI.LEAGUESELECT.TIP_SIMPLE" => "For novice Players",
            "STRINGS.CONFIG.LEAGUE.RULE_LEAGUE1" =>
                "Each year has a spring and a summer split. Each split has a regular season followed by promotion and relegation. " +
                "First place moves up and last place moves down where possible. The runner-up plays the second-to-last team in the league above for a place in that league.",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME1" => "Asia Super League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME2" => "Europe Super League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME3" => "North and South America Super League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME4" => "Africa and Middle East Super League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME5" => "Asia Major League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME6" => "Europe Major League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME7" => "North and South America Major League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME8" => "Africa and Middle East Major League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME9" => "Asia Challenger League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME10" => "Europe Challenger League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME11" => "North and South America Challenger League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME12" => "Africa and Middle East Challenger League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME13" => "Asia Amateur League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME14" => "Europe Amateur League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME15" => "North and South America Amateur League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME16" => "Africa and Middle East Amateur League FPS",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME17" => "China Super League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME18" => "Korea Super League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME19" => "Europe Super League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME20" => "North America Super League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME21" => "Wild Card Super League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME22" => "China Major League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME23" => "Korea Major League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME24" => "Europe Major League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME25" => "North America Major League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME26" => "Wild Card Major League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME27" => "China Challenger League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME28" => "Korea Challenger League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME29" => "Europe Challenger League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME30" => "North America Challenger League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME31" => "Wild Card Challenger League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME32" => "China Amateur League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME33" => "Korea Amateur League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME34" => "Europe Amateur League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME35" => "North America Amateur League MOBA",
            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME36" => "Wild Card Amateur League MOBA",
            "STRINGS.CONFIG.MEDIAPUBLICITY.MEDIA1" => "Defense of the Esports",
            "STRINGS.CONFIG.MEDIAPUBLICITY.MEDIA2" => "E-League",
            "STRINGS.CONFIG.MEDIAPUBLICITY.MEDIA3" => "Esports Clubs",
            "STRINGS.CONFIG.MEDIAPUBLICITY.MEDIA4" => "Esports Daily Column",
            "STRINGS.CONFIG.MEDIAPUBLICITY.MEDIA5" => "Esports Fantasy",
            "STRINGS.CONFIG.MEDIAPUBLICITY.MEDIA6" => "Esports World",
            "STRINGS.CONFIG.MEDIAPUBLICITY.MEDIA7" => "Gaming Hero",
            "STRINGS.CONFIG.MEDIAPUBLICITY.MEDIA8" => "Gaming Star",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME001" => "Darkness",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME002" => "Barthes Sion",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME003" => "Pockhill",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME004" => "Porter",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME005" => "Gary Givis",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME006" => "Fool",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME007" => "Fitz",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME008" => "Fernell",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME009" => "Storm 7",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME010" => "Gamma",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME011" => "Glor Herim",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME012" => "Kilson",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME013" => "King Gale",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME014" => "Kagil",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME015" => "Gagas",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME016" => "Kofala",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME017" => "Kliffe",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME018" => "Payne",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME019" => "Qian Mo",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME020" => "Seljes",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME021" => "El Vickers",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME022" => "Svibel",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME023" => "Wickinson",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME024" => "Shin Moon",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME025" => "Singh Dorone",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME026" => "Xin",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME027" => "Xiu",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME028" => "Yang",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME029" => "Ilvina",
            "STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME030" => "Zhuo Yi",
            "STRINGS.CONFIG.MOBA_HEROINFO.EARLYGAME" => "Early Game",
            "STRINGS.CONFIG.MOBA_HEROINFO.HIGH" => "High",
            "STRINGS.CONFIG.MOBA_HEROINFO.LATEGAME" => "Late Game",
            "STRINGS.CONFIG.MOBA_HEROINFO.LOW" => "Low",
            "STRINGS.CONFIG.MOBA_HEROINFO.MEDIUM" => "Medium",
            "STRINGS.CONFIG.MOBA_HEROINFO.MIDGAME" => "Midgame",
            "STRINGS.CONFIG.MOBA_SKILL.COMMON_MOBASKILL_1" => "Normal I",
            "STRINGS.CONFIG.MOBA_SKILL.COMMON_MOBASKILL_2" => "Normal II",
            "STRINGS.CONFIG.MOBA_SKILL.COMMON_MOBASKILL_3" => "Normal III",
            "STRINGS.CONFIG.MOBA_SKILL.COMMON_MOBASKILL_4" => "Normal IV",
            "STRINGS.CONFIG.MOBA_SKILL.COMMON_MOBASKILL_5" => "Normal V",
            "STRINGS.CONFIG.MOBA_SKILL.DART_MOBASKILL_101" => "Burst I",
            "STRINGS.CONFIG.MOBA_SKILL.DART_MOBASKILL_102" => "Burst II",
            "STRINGS.CONFIG.MOBA_SKILL.DART_MOBASKILL_103" => "Burst III",
            "STRINGS.CONFIG.MOBA_SKILL.DART_MOBASKILL_104" => "Burst IV",
            "STRINGS.CONFIG.MOBA_SKILL.MELEEATTACK_MOBASKILL_301" => "Melee I",
            "STRINGS.CONFIG.MOBA_SKILL.MELEEATTACK_MOBASKILL_302" => "Melee II",
            "STRINGS.CONFIG.MOBA_SKILL.MELEEATTACK_MOBASKILL_303" => "Melee III",
            "STRINGS.CONFIG.MOBA_SKILL.MELEEATTACK_MOBASKILL_304" => "Melee IV",
            "STRINGS.CONFIG.MOBA_SKILL.PROTECT_MOBASKILL_401" => "Support I",
            "STRINGS.CONFIG.MOBA_SKILL.PROTECT_MOBASKILL_402" => "Support II",
            "STRINGS.CONFIG.MOBA_SKILL.PROTECT_MOBASKILL_403" => "Support III",
            "STRINGS.CONFIG.MOBA_SKILL.PROTECT_MOBASKILL_404" => "Support IV",
            "STRINGS.CONFIG.MOBA_SKILL.REMOTEPOKE_MOBASKILL_201" => "Ranged I",
            "STRINGS.CONFIG.MOBA_SKILL.REMOTEPOKE_MOBASKILL_202" => "Ranged II",
            "STRINGS.CONFIG.MOBA_SKILL.REMOTEPOKE_MOBASKILL_203" => "Ranged III",
            "STRINGS.CONFIG.MOBA_SKILL.REMOTEPOKE_MOBASKILL_204" => "Ranged IV",
            "STRINGS.CONFIG.MOBA_SKILL.REMOTEPOKE_MOBASKILL_205" => "Ranged V",
            "STRINGS.UI.MOBA_BP.BLUEBAN" => "Blue team, ban a hero",
            "STRINGS.UI.MOBA_BP.BLUEPICK_0S" => "Blue team · {0:S}, pick a hero",
            "STRINGS.UI.MOBA_BP.BPDIALOG1" => "Let's ban their best heroes first.",
            "STRINGS.UI.MOBA_BP.BPDIALOG2" => "I'll pick whatever I'm best at.",
            "STRINGS.UI.MOBA_BP.BPDIALOG3" => "My hero mastery is higher. I've got the edge this game!",
            "STRINGS.UI.MOBA_BP.BPDIALOG4" => "Their hero mastery is higher. Let's see if I can swap heroes with a teammate.",
            "STRINGS.UI.MOBA_BP.BPDIALOG5" => "We're evenly matched, but I have no skill for this hero. Maybe I can swap with a teammate.",
            "STRINGS.UI.MOBA_BP.BPDIALOG6" => "My skill counters theirs. I like my chances in lane!",
            "STRINGS.UI.MOBA_BP.BPDIALOG7" => "Their skill counters mine. I'll have a tough time in lane.",
            "STRINGS.UI.MOBA_BP.BPDIALOG8" => "Our mastery is even and neither skill counters the other. It'll come down to how we play.",
            "STRINGS.UI.MOBA_BP.MCM_ASSASSIN" => "Assassin",
            "STRINGS.UI.MOBA_BP.MCM_ATKTITLE" => "Damage",
            "STRINGS.UI.MOBA_BP.MCM_BEDEBUFFCHAMPIONTITLE" => "Struggles against",
            "STRINGS.UI.MOBA_BP.MCM_BUFFCHAMPIONTITLE" => "Works well with",
            "STRINGS.UI.MOBA_BP.MCM_DEBUFFCHAMPIONTITLE" => "Strong against",
            "STRINGS.UI.MOBA_BP.MCM_DEFTITLE" => "Defense",
            "STRINGS.UI.MOBA_BP.MCM_FIGHTERS" => "Fighter",
            "STRINGS.UI.MOBA_BP.MCM_MASTER" => "Mage",
            "STRINGS.UI.MOBA_BP.MCM_SHOOTER" => "ADC",
            "STRINGS.UI.MOBA_BP.MCM_SUPPORT" => "Support",
            "STRINGS.UI.MOBA_BP.MCM_TANK" => "Tank",
            "STRINGS.UI.MOBA_BP.MORALEEFFECT_BAD" => "My morale is bad. My equipped skill won't work this game.",
            "STRINGS.UI.MOBA_BP.MORALEEFFECT_POOR" => "My low morale is hurting my hero mastery.",
            "STRINGS.UI.MOBA_BP.PASS" => "Finish BP automatically",
            "STRINGS.UI.MOBA_BP.REDBAN" => "Red team, ban a hero",
            "STRINGS.UI.MOBA_BP.REDPICK_0S" => "Red team · {0:S}, pick a hero",
            "STRINGS.UI.MOBA_BP.STARTMATCH" => "Start Game",
            "STRINGS.UI.MOBA_BP.SUGGESTION_BAN" => "Ban Advice",
            "STRINGS.UI.MOBA_BP.SUGGESTION_PICK" => "Pick Advice",
            "STRINGS.UI.MOBA_BP.SUGGESTION_SKILL" => "Available skills",
            "STRINGS.UI.PREGAME.MEDIAPREDICTION.MEDIAPREDICTION1" => "{0:S} is far better than {1:S}, and will win easily today.",
            "STRINGS.UI.PREGAME.MEDIAPREDICTION.MEDIAPREDICTION2" => "{0:S} has performed very well recently while {1:S} has been inconsistent. Apparently {0:S} is the favored side today.",
            "STRINGS.UI.PREGAME.MEDIAPREDICTION.MEDIAPREDICTION3" => "{0:S} will probably still win even if they don't play well today. {1:S} may have to accept a devastating loss.",
            "STRINGS.UI.PREGAME.MEDIAPREDICTION.MEDIAPREDICTION4" => "{0:S} definitely does not want to stop their winning streak today. While {1:S} might create some obstacles, but probably not enough to stop {0:S}.",
            "STRINGS.UI.PREGAME.MEDIAPREDICTION.MEDIAPREDICTION5" => "{0:S} is the favored team tonight. They are more likely to win this game.",
            "STRINGS.UI.PREGAME.MEDIAPREDICTION.MEDIAPREDICTION6" => "Compared to {1:S}, {0:S} is more likely to claim victory.",
            "STRINGS.UI.PREGAME.MEDIAPREDICTION.MEDIAPREDICTION7" => "Both teams have nearly equal chance to win today. {0:S} might have a slight advantage but it won't be easy for them.",
            "STRINGS.UI.PREGAME.MEDIAPREDICTION.MEDIAPREDICTION8" => "{0:S} will probably be victorious today but {1:S} will make sure that it is not a easy one.",
            "STRINGS.UI.PREGAME.MEDIAPREDICTION.MEDIAPREDICTION9" => "I bet that {0:S} will win but since the teams are very close in terms of how good they are, I won't be surprised if the game goes either way.",
            _ => original
        };
    }
}
