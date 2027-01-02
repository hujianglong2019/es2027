using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyPlayerCareerValidation
    {
        private const string Running = "ESportsClub.ValidateStandalonePlayerCareer";
        private const string Failed = Running + ".Failed";
        private static IEnumerator validation;

        static LegacyPlayerCareerValidation() => EditorApplication.playModeStateChanged += PlayModeChanged;

        // Captured by calling both UICareerStartMatchBP AutoSelect methods in Steam build 3483620.
        [MenuItem("Tools/ESports Club/Validate Standalone Player Career Draft Parity")]
        public static void RunDraftParity()
        {
            ValidateDraftParity();
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        internal static void ValidateDraftParity()
        {
            const string path = "Assets/Editor/LegacyPlayerCareerOriginalDraft.csv";
            var reference = AssetDatabase.LoadAssetAtPath<TextAsset>(path).text;
            var rules = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerDraftRules", true);
            var play = rules.GetMethod("Play", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var lineup = new[] { 17, 20, 18, 21, 19, 0 };
            int cases = 0;
            foreach (string line in reference.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] fields = line.Split(',');
                int role = int.Parse(fields[0]), slot = int.Parse(fields[1]), seed = int.Parse(fields[2]);
                var members = (int[])lineup.Clone();
                (members[slot], members[5]) = (members[5], members[slot]);
                var moves = (IEnumerable)play.Invoke(null, new object[] { seed, members, role, 16 });
                string[] actual = moves.Cast<object>().Select(move =>
                {
                    const System.Reflection.BindingFlags flags =
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                    var type = move.GetType();
                    int hero = (int)type.GetProperty("HeroId", flags).GetValue(move);
                    if ((bool)type.GetProperty("IsBan", flags).GetValue(move))
                        return hero.ToString();
                    var skill = type.GetProperty("Skill", flags).GetValue(move);
                    int index = skill == null ? 0 : (int)skill.GetType().GetField("index").GetValue(skill);
                    return $"{hero}:{index}";
                }).ToArray();
                if (!actual.SequenceEqual(fields.Skip(3)))
                    throw new InvalidOperationException($"Career draft differs for role {role}, slot {slot}, seed {seed}: " +
                        $"actual {string.Join(",", actual)}; original {string.Join(",", fields.Skip(3))}.");
                cases++;
            }
            if (cases != 150)
                throw new InvalidOperationException($"Expected 150 original draft cases, found {cases}.");
            Debug.Log($"Standalone player career draft matched the original Steam runtime for {cases} cases.");
        }

        [MenuItem("Tools/ESports Club/Validate Standalone Player Career")]
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/LegacyOpeningLeaguePreview.unity");
            SessionState.SetBool(Running, true);
            SessionState.SetBool(Failed, false);
            EditorApplication.isPlaying = true;
        }

        private static void PlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                validation = LegacyOpeningRegularSeasonValidation.ValidateStandalonePlayerCareer();
                EditorApplication.update += Step;
            }
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                bool failed = SessionState.GetBool(Failed, false);
                SessionState.EraseBool(Running);
                SessionState.EraseBool(Failed);
                if (Application.isBatchMode)
                    EditorApplication.Exit(failed ? 1 : 0);
            }
        }

        private static void Step()
        {
            try
            {
                if (validation.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                SessionState.SetBool(Failed, true);
            }
            EditorApplication.update -= Step;
            EditorApplication.isPlaying = false;
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        private static void ValidateTrainingCatalogLanguage(object career)
        {
            var catalog = career.GetType().GetField("TrainingShops", System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic).GetValue(null);
            var shops = RegionalCupItems(ReadRegionalCup(catalog, "Value"));
            var offers = shops.SelectMany(shop => RegionalCupItems(ReadRegionalCup(shop, "goods"))).ToArray();
            string Label(object item, string name) => (string)ReadRegionalCup(item, name);
            bool Translated(string line) => !string.IsNullOrWhiteSpace(line) && !Regex.IsMatch(line, @"[\u4e00-\u9fff{}]");
            const System.Reflection.BindingFlags source = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
            var view = career.GetType().Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerView", true);
            object Catalog(string name) => career.GetType().GetProperty(name, source).GetValue(null);
            var storyNodes = new[] { "Training", "Practice", "CareerCalendar", "OriginalQualifierStory" }
                .SelectMany(name => RegionalCupItems(ReadRegionalCup(Catalog(name), "story")))
                .Concat(RegionalCupItems(Catalog("ThirdNoonNodes"))).Concat(RegionalCupItems(Catalog("ThirdEveningNodes")))
                .Concat(RegionalCupItems(Catalog("InterviewNodes"))).Concat(RegionalCupItems(Catalog("AprilStoryNodes")))
                .Concat(RegionalCupItems(Catalog("MayStoryNodes"))).ToArray();
            var storyLines = storyNodes
                .Where(node => !string.IsNullOrEmpty(Label(node, "text")) && Label(node, "action") != "BedroomRestEffect")
                .ToArray();
            string Story(string id, string original) =>
                (string)view.GetMethod("StoryLine", source).Invoke(null, new object[] { id, original });
            string Choice(string id, int index, string original) =>
                (string)view.GetMethod("StoryChoice", source).Invoke(null, new object[] { id, index, original });
            string[] Tokens(string text) => Regex.Matches(text, @"\{[^{}]+\}").Cast<Match>()
                .Select(match => match.Value).OrderBy(value => value).ToArray();
            var branches = storyNodes.SelectMany(node =>
                    ((string[])ReadRegionalCup(node, "choices") ?? Array.Empty<string>())
                    .Select((raw, index) => (Id: Label(node, "id"), Index: index, Raw: raw))).ToArray();
            foreach (var branch in branches)
            {
                string translated = Choice(branch.Id, branch.Index, branch.Raw);
                Require(!string.IsNullOrWhiteSpace(translated) && !Regex.IsMatch(translated, @"[一-鿿]") &&
                    Tokens(branch.Raw).SequenceEqual(Tokens(translated)),
                    $"Missing choice or substitution at {branch.Id}/{branch.Index}.");
            }
            string Noon() => (string)view.GetMethod("NoonSummary", source).Invoke(null, new object[] { 3.5f, 100f });
            Require(Noon().Contains("Stress 3.5/100") && Noon().Contains("up to 30") && Noon().Contains("up to 10") &&
                branches.Count(branch => branch.Id.StartsWith("interview:", StringComparison.Ordinal)) == 38 &&
                branches.Where(branch => branch.Id == "calendar:digB:12")
                    .Select(branch => Choice(branch.Id, branch.Index, branch.Raw))
                    .SequenceEqual(new[] { "Focus on my own lane", "Help IceSword in mid", "Secure the buff with Anword" }),
                "Keep daily stress, interview answers and training choices in their original branches.");
            var outingNodes = RegionalCupItems(Catalog("OutingStory"));
            void CheckPeriods(string morning, string noon, string evening)
            {
                string Period(string node) => (string)career.GetType().GetMethod("TimeLabel", source)
                    .Invoke(null, new object[] { new DateTime(2017, 4, 17), node });
                Require(Period("calendar:day:transition") == morning && Period("calendar:evening:transition") == evening &&
                    new[] { "calendar:noon:room", "calendar:noon:rest-question", "calendar:noon:rest-stress",
                        "calendar:noon:hotpot:receipt", "calendar:noon:meal:2", "qualifier:win:noon", "qualifier:win:noon:story" }
                        .All(node => Period(node) == noon) &&
                    outingNodes.Select(node => (bool)ReadRegionalCup(node, "Evening")).Distinct().Count() == 2 &&
                    outingNodes.All(node => Period(Label(node, "id")) ==
                        ((bool)ReadRegionalCup(node, "Evening") ? evening : noon)),
                    "Save slots must retain the actual period for meals, dorm visits, qualifier lunch and outings.");
            }
            CheckPeriods("Morning", "Noon", "Evening");
            var titleKeys = new[] { "预选资格", "城市16强", "城市8强", "城市4强", "城市决赛", "城市冠军", "", "Other" };
            string StageTitle(string raw) => (string)view.GetMethod("CompetitionTitle", source).Invoke(null, new object[] { raw });
            Require(titleKeys.Select(StageTitle).SequenceEqual(new[] { "Preliminary berth", "City Top 16", "City Top 8",
                "City Top 4", "City finalist", "City champion", "", "Other" }), "Career titles must follow the displayed stage.");
            void CheckLoadingTips(bool english)
            {
                var loader = view.Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerLoadPanel", true);
                foreach (bool practice in new[] { false, true })
                {
                    var original = Resources.Load<TextAsset>(practice ? "PlayerCareer/Practice/match_loading_tips" :
                        "PlayerCareer/career_loading_tips").text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                    var rows = (string[])loader.GetMethod("LoadingTips", source).Invoke(null, new object[] { practice });
                    Require(rows.Length == original.Length && (english
                        ? rows.Distinct().Count() == rows.Length && rows.All(line => line.StartsWith("Tip: ") && !Regex.IsMatch(line, @"[一-鿿]"))
                        : rows.SequenceEqual(original)), "Career loading tips must keep the source row count and language.");
                }
            }
            CheckLoadingTips(true);
            string SupportLine()
            {
                const string id = "may:training:07:intro:10";
                string raw = Label(storyLines.Single(node => Label(node, "id") == id), "text");
                return (string)InvokeRegionalCup(career, "Substitute", Story(id, raw));
            }
            string EndDrill()
            {
                const string id = "may:training:10:exercise:29";
                return Story(id, Label(storyLines.Single(node => Label(node, "id") == id), "text"));
            }
            Require(SupportLine().Contains(Label(career, "PlayerNickname")) && !SupportLine().Contains("{") &&
                EndDrill() == "Training is over.", "The May drill must display the player's ID and a readable ending.");
            var research = Catalog("ResearchRules");
            var classes = RegionalCupItems(ReadRegionalCup(research, "roles"));
            var attacks = RegionalCupItems(ReadRegionalCup(research, "attacks"));
            var effects = RegionalCupItems(ReadRegionalCup(research, "effects"));
            Require(classes.Length == 6 && attacks.Length == 9 && effects.Length == 38 &&
                classes.Concat(attacks).Concat(effects).All(item => Translated(Label(item, "DisplayName"))) &&
                attacks.Concat(effects).All(item => Translated(Label(item, "DisplayDescription"))),
                "Research targets, attacks and effects must have translated names and descriptions.");
            string AttackLabel(int id) => Label(attacks.Single(item => (int)ReadRegionalCup(item, "id") == id), "DisplayName");
            Require(AttackLabel(301) == "Physical melee" && AttackLabel(302) == "Magic melee",
                "The two melee attacks must not be presented as defensive stats.");
            var describeEffect = view.Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerResearchView", true)
                .GetMethod("EffectDescription", source);
            string Describe(int id, int type) => (string)describeEffect.Invoke(null, new object[] {
                effects.Single(item => (int)ReadRegionalCup(item, "id") == id), type });
            Require(Describe(40401012, 2).Contains("Incompatible. Requires <color=#FF3333>[Melee]") &&
                Describe(40401012, 1).Contains("Compatible with <color=#73D617>[Melee]") &&
                Describe(40409011, 4) == "Target  Self\nIn battle, physical and magic attack +5.",
                "Effect inspection must distinguish matching, disabled and unrestricted techniques.");
            // A shared English modifier can cover both physical and magic stats.
            string[] Numbers(string text) => Regex.Matches(text, @"[+-]?\d+(?:\.\d+)?%?").Cast<Match>()
                .Select(match => match.Value.TrimStart('+')).Distinct().OrderBy(value => value).ToArray();
            foreach (var action in attacks)
            {
                int target = (int)ReadRegionalCup(action, "target");
                int tag = (int)ReadRegionalCup(action, "tag");
                string info = Label(action, "DisplayDescription");
                Require(info.StartsWith(target == 0 ? "Target  One ally or enemy" : "Target  One enemy") &&
                    info.Contains("Range  Hero attack range") && info.Contains(tag switch
                    {
                        0 => "total attack × 4.8",
                        1 => "physical attack × mastery factor",
                        _ => "magic attack × mastery factor"
                    }) && info.Contains("Allies take no damage.") == (target == 0),
                    "Attack details must preserve reach, damage source and friendly targeting.");
            }
            string[] ExpectedNumbers(object effect)
            {
                string expected = Label(effect, "description");
                if ((int)ReadRegionalCup(effect, "condition") == 13)
                    expected += " " + ((float)ReadRegionalCup(effect, "playerCountRange"))
                        .ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                return Numbers(expected);
            }
            foreach (var effect in effects)
            {
                string target = (int)ReadRegionalCup(effect, "target") switch
                {
                    1 => "One enemy",
                    2 => "One ally",
                    3 => "Self",
                    _ => throw new InvalidOperationException("Unknown research target.")
                };
                Require(Label(effect, "Detail").StartsWith("Target  " + target + "\n") &&
                    ExpectedNumbers(effect).SequenceEqual(Numbers(Label(effect, "DisplayDescription"))),
                    $"Research effect {ReadRegionalCup(effect, "id")} lost a target, threshold, modifier or duration.");
            }
            string Description(int id) => Label(effects.Single(item => (int)ReadRegionalCup(item, "id") == id), "DisplayDescription");
            Require(Description(40401012).Contains("-40") && Description(40401014).Contains("gain +25% physical and magic defense") &&
                Description(40409015).Contains("base physical and magic penetration +10%") &&
                Description(40409505).Contains("base physical and magic penetration +15%"),
                "Same-name effects must keep their different targets and signs.");
            var coach = Catalog("OriginalCoach");
            var invitations = RegionalCupItems(ReadRegionalCup(coach, "appointment"));
            var coachLines = new[] { "choices", "chat", "prepare", "ladder", "friendly", "appointmentChoices" }
                .SelectMany(field => (string[])ReadRegionalCup(coach, field)).Append(Label(coach, "greeting"))
                .Concat(invitations.SelectMany(item => ((string[])ReadRegionalCup(item, "messages")).Append(Label(item, "invitation"))))
                .ToArray();
            string Coach(string line) => (string)career.GetType().GetMethod("CoachCopy", source).Invoke(null, new object[] { line });
            // Two authored lines contain fixed or incorrect addressees. Validate the
            // corrected placeholders, including the player addressed by the coach.
            string InvitationTemplate(string line) =>
                line == "喝酒吗，{npc:16:name}？" ? "喝酒吗，{player:nickname}？" : line;
            string CoachTemplate(string line) =>
                line == "下一场比赛的对手是IGG" ? "{nextmatch:team}" : InvitationTemplate(line);
            Require(invitations.Select(item => (int)ReadRegionalCup(item, "level")).SequenceEqual(new[] { 1, 3, 4, 5, 6 }) &&
                coachLines.All(line => !string.IsNullOrWhiteSpace(Coach(line)) && !Regex.IsMatch(Coach(line), @"[\u4e00-\u9fff]") &&
                    Tokens(CoachTemplate(line))
                        .SequenceEqual(Tokens(Coach(line)))) && Coach("Unlisted") == "Unlisted",
                "All coach choices, appointment messages and introductions must preserve actor and base placeholders.");
            foreach (var node in storyLines)
            {
                string id = Label(node, "id"), original = Label(node, "text");
                string translated = Story(id, original);
                Require(!string.IsNullOrWhiteSpace(translated) && !Regex.IsMatch(translated, @"[\u4e00-\u9fff]") &&
                    Tokens(original).SequenceEqual(Tokens(translated)), $"Missing dialogue or lost substitution at {id}.");
                if (id.StartsWith("interview:", StringComparison.Ordinal))
                    Require(Regex.Matches(original, @"</?color[^>]*>").Cast<Match>().Select(tag => tag.Value)
                        .SequenceEqual(Regex.Matches(translated, @"</?color[^>]*>").Cast<Match>().Select(tag => tag.Value)),
                        $"Interview emphasis changed at {id}.");
                if (id.StartsWith("noon3:rest-", StringComparison.Ordinal))
                    Require(Story(id.Replace("noon3:", "calendar:noon:"), original) == translated,
                        "Calendar and tutorial naps share dialogue.");
            }
            foreach (string prompt in new[] { "noon3:rest-question", "calendar:noon:rest-question" })
                Require(Choice(prompt, 0, "休息一下") == "Take a nap" && Choice(prompt, 1, "算了") == "Never mind",
                    "The nap and cancellation choices must retain their branch order.");
            var free = Catalog("FreeTime");
            var venues = RegionalCupItems(ReadRegionalCup(free, "locations"));
            var meals = RegionalCupItems(ReadRegionalCup(free, "meals"));
            var foods = RegionalCupItems(ReadRegionalCup(career, "Foods"));
            var npcSource = ReadRegionalCup(career.GetType().GetField("OriginalNpcCatalog", source).GetValue(null), "Value");
            var actors = RegionalCupItems(ReadRegionalCup(npcSource, "actors"));
            var dialogues = RegionalCupItems(ReadRegionalCup(npcSource, "dialogues")).ToDictionary(item => Label(item, "key"));
            object[] Lines(string key) => RegionalCupItems(ReadRegionalCup(dialogues[key], "nodes"));
            var meetings = new System.Collections.Generic.HashSet<string>();
            var hanVisits = new System.Collections.Generic.HashSet<string>();
            var luoVisits = new System.Collections.Generic.HashSet<string>();
            var luVisits = new System.Collections.Generic.HashSet<string>();
            var chenVisits = new System.Collections.Generic.HashSet<string>();
            var zhouVisits = new System.Collections.Generic.HashSet<string>();
            var yangVisits = new System.Collections.Generic.HashSet<string>();
            var liuVisits = new System.Collections.Generic.HashSet<string>();
            var suVisits = new System.Collections.Generic.HashSet<string>();
            var wangVisits = new System.Collections.Generic.HashSet<string>();
            var forumVisits = new System.Collections.Generic.HashSet<string>();
            var zhaoVisits = new System.Collections.Generic.HashSet<string>();
            void IncludeDialogue(string key, System.Collections.Generic.HashSet<string> group)
            {
                if (key == "0" || !group.Add(key))
                    return;
                foreach (object jump in Lines(key).Where(line => Label(line, "kind") == "Jump"))
                    IncludeDialogue(Label(jump, "target"), group);
            }
            var maxVisits = new System.Collections.Generic.HashSet<string>();
            var rewardCopy = career.GetType().GetMethod("NpcRewardCopy", source);
            int rewardsChecked = 0;
            foreach (var actor in actors)
            {
                int id = (int)ReadRegionalCup(actor, "id");
                Require(Translated((string)InvokeRegionalCup(career, "NpcName", id)), "An NPC name was not translated.");
                int maxLevel = (int)ReadRegionalCup(actor, "maxLevel");
                for (int level = 1; level <= maxLevel; level++)
                {
                    string receipt = (string)rewardCopy.Invoke(null, new object[] { id, level });
                    Require(Translated(receipt) && receipt.StartsWith($"Relationship reached level {level}\nGained ", StringComparison.Ordinal),
                        $"Missing English relationship reward for NPC {id} at level {level}.");
                    rewardsChecked++;
                }
                if (maxLevel == 0)
                    continue;
                foreach (var visit in RegionalCupItems(ReadRegionalCup(actor, "visits")))
                {
                    string key = Label(visit, "dialogue");
                    var nodesById = Lines(key).ToDictionary(line => Label(line, "id"));
                    var entry = nodesById[Label(dialogues[key], "entry")];
                    var condition = RegionalCupItems(ReadRegionalCup(entry, "conditions")).First();
                    Require(Label(condition, "kind") == "RelationLevel" && (bool)ReadRegionalCup(condition, "invert") &&
                        (float)ReadRegionalCup(condition, "amount") == 1f, "Expected the first meeting below relationship level one.");
                    var visitBranches = (string[])ReadRegionalCup(entry, "next");
                    IncludeDialogue(Label(nodesById[visitBranches[0]], "target"), meetings);
                    if (id == 12)
                        IncludeDialogue(key, luoVisits);
                    if (id == 13)
                        IncludeDialogue(key, luVisits);
                    if (id == 15)
                        IncludeDialogue(key, forumVisits);
                    if (id == 17)
                        IncludeDialogue(key, wangVisits);
                    if (id == 18)
                        IncludeDialogue(key, suVisits);
                    if (id == 22)
                        IncludeDialogue(key, liuVisits);
                    if (id == 21)
                        IncludeDialogue(key, yangVisits);
                    if (id == 20)
                        IncludeDialogue(key, zhouVisits);
                    if (id == 19)
                        IncludeDialogue(key, chenVisits);
                    if (id == 16)
                        IncludeDialogue(key, zhaoVisits);
                    if (id == 26)
                        IncludeDialogue(key, hanVisits);
                    if (maxLevel == 10)
                    {
                        var limit = RegionalCupItems(ReadRegionalCup(entry, "conditions"))[1];
                        Require(Label(limit, "kind") == "RelationLevel" && !(bool)ReadRegionalCup(limit, "invert") &&
                            (float)ReadRegionalCup(limit, "amount") == maxLevel, "Expected a maximum relationship visit.");
                        maxVisits.Add(Label(nodesById[visitBranches[1]], "target"));
                    }
                }
            }
            var npcText = career.GetType().GetMethod("NpcDialogueText", source);
            string MeetingText(string raw) => (string)npcText.Invoke(null, new object[] { raw });
            string[] VisitLines(System.Collections.Generic.HashSet<string> group) =>
                group.SelectMany(Lines).SelectMany(line =>
                    ((string[])ReadRegionalCup(line, "choices") ?? Array.Empty<string>()).Append(Label(line, "text")))
                    .Where(raw => !string.IsNullOrEmpty(raw)).Distinct().ToArray();
            var calls = dialogues.Keys.SelectMany(Lines).Where(n => Label(n, "kind") == "OpenPhone").ToArray();
            var messages = calls.SelectMany(n => (string[])ReadRegionalCup(n, "messages")).ToArray();
            Require(calls.Length == 45 && messages.Length == 97 &&
                actors.Count(actor => !string.IsNullOrEmpty(Label(actor, "appointment"))) == 10 &&
                calls.All(n => Translated((string)InvokeRegionalCup(career, "NpcName", ReadRegionalCup(n, "attribute")))),
                "Check every appointment contact and phone transcript, including the one mid-conversation.");
            var catalogLines = VisitLines(new System.Collections.Generic.HashSet<string>(dialogues.Keys))
                .Concat(messages).Distinct().ToArray();
            Require(dialogues.Count == 203 && catalogLines.Length == 4004 &&
                catalogLines.All(raw => !string.IsNullOrWhiteSpace(MeetingText(raw)) &&
                    !Regex.IsMatch(MeetingText(raw), @"[\u4e00-\u9fff]") &&
                    Tokens(InvitationTemplate(raw)).SequenceEqual(Tokens(MeetingText(raw)))),
                "Check the complete NPC catalog, including lines outside the current visit routes.");
            var firstLines = VisitLines(meetings);
            Require(actors.Length == 14 && rewardsChecked == 91 && meetings.Count == 13 && firstLines.Length == 525 &&
                firstLines.All(raw => !string.IsNullOrWhiteSpace(MeetingText(raw)) &&
                    !Regex.IsMatch(MeetingText(raw), @"[\u4e00-\u9fff]") && Tokens(InvitationTemplate(raw)).SequenceEqual(Tokens(MeetingText(raw)))) &&
                MeetingText("Unlisted") == "Unlisted", "First meetings and follow-ups must preserve names and choice placeholders.");
            var maxLines = VisitLines(maxVisits);
            var hanLines = VisitLines(hanVisits);
            var luoLines = VisitLines(luoVisits);
            var luLines = VisitLines(luVisits);
            var rewardTitle = career.GetType().Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerQualifierView", true)
                .GetMethod("RewardTitle", source);
            string TitleFor(bool fans, bool xp) => (string)rewardTitle.Invoke(null, new object[] { fans, xp });
            Require(TitleFor(true, false) == "Fans gained" && TitleFor(false, true) == "XP gained" &&
                TitleFor(false, false) == "Stress increased", "Interview and stream receipts must use the selected language.");
            void CheckStory(System.Collections.Generic.HashSet<string> group, int visits, int count, string actor)
            {
                var lines = VisitLines(group);
                Require(group.Count == visits && lines.Length == count, $"{actor} dialogue coverage changed.");
                foreach (var raw in lines)
                {
                    string translated = MeetingText(raw);
                    Require(!string.IsNullOrWhiteSpace(translated) && !Regex.IsMatch(translated, @"[\u4e00-\u9fff]") &&
                        Tokens(InvitationTemplate(raw)).SequenceEqual(Tokens(translated)) &&
                        !((string)InvokeRegionalCup(career, "NpcLineCopy", raw)).Contains("{"),
                        $"{actor} dialogue must translate and resolve every placeholder.");
                }
            }
            CheckStory(forumVisits, 13, 463, "Forum troll");
            CheckStory(wangVisits, 22, 353, "Wang Haocheng");
            CheckStory(suVisits, 10, 296, "Su Lingyun");
            CheckStory(liuVisits, 8, 354, "Liu Yingying");
            CheckStory(yangVisits, 23, 431, "Yang Xiaoshi");
            CheckStory(zhouVisits, 13, 475, "Zhou Wang");
            CheckStory(chenVisits, 13, 492, "Chen Ran");
            Require((string)InvokeRegionalCup(career, "NpcLineCopy", "{team:9902:name}") == "CrazyPink",
                "Wang Haocheng's visits must name the preliminary opponent even when the next fixture is different.");
            var zhaoLines = VisitLines(zhaoVisits);
            Require(maxVisits.Count == 6 && maxLines.Length == 58 && hanVisits.Count == 6 && hanLines.Length == 223 &&
                luoVisits.Count == 23 && luoLines.Length == 239 &&
                luVisits.Count == 9 && luLines.Length == 277 &&
                zhaoVisits.Count == 9 && zhaoLines.Length == 317 &&
                maxLines.Concat(hanLines).Concat(luoLines).Concat(luLines).Concat(zhaoLines).All(raw =>
                !string.IsNullOrWhiteSpace(MeetingText(raw)) && !Regex.IsMatch(MeetingText(raw), @"[\u4e00-\u9fff]") &&
                Tokens(InvitationTemplate(raw)).SequenceEqual(Tokens(MeetingText(raw))) &&
                !((string)InvokeRegionalCup(career, "NpcLineCopy", raw)).Contains("{")),
                "Maximum relationship visits and all branches for Han Ke, Luo Han, Lu Ming and Zhao Feng must translate choices and resolve placeholders.");
            Require(foods.Length == 3 && foods.Select(food => Label(food, "DisplayName")).Distinct().Count() == 3 &&
                foods.All(food => Translated(Label(food, "DisplayName")) && Translated(Label(food, "DisplayDescription"))),
                "Every restaurant special must have a distinct English name and a translated effect.");
            var sceneText = career.GetType().GetMethod("FreeTimeCopy", source);
            var mealText = career.GetType().GetMethod("MealCopy", source);
            string MealLine(string id, string original) => (string)mealText.Invoke(null, new object[] { id, original });
            Require(venues.Length == 15 && meals.Length == 3 &&
                venues.Concat(meals).All(entry => Translated(Label(entry, "DisplayName"))),
                "Every free-time destination and meal must have an English label.");
            foreach (var meal in meals)
            {
                string id = Label(meal, "ReceiptId");
                string receipt = MealLine(id, "未翻译");
                Require(Translated(receipt) && receipt.Contains("50G") && receipt.Contains("40 stamina") &&
                    ((string[])ReadRegionalCup(meal, "greeting")).All(line => Translated((string)sceneText.Invoke(null, new object[] { line }))) &&
                    ((string[])ReadRegionalCup(meal, "story")).Select((line, i) => MealLine(id + ":" + i, line)).All(Translated),
                    "A meal must retain its cost, recovery and translated dialogue through the receipt.");
            }
            var outings = outingNodes
                .SelectMany(node => ((string[])ReadRegionalCup(node, "choices") ?? Array.Empty<string>())
                    .Concat((bool)ReadRegionalCup(node, "showReceipt") ? Array.Empty<string>() : new[] { Label(node, "text") }))
                .Where(line => !string.IsNullOrEmpty(line)).Distinct().ToArray();
            var outingLine = career.GetType().GetMethod("OutingLine", source);
            string Outing(string raw) => (string)outingLine.Invoke(null, new object[] { raw });
            Require(outings.Length == 390 && outings.All(line => !string.IsNullOrWhiteSpace(Outing(line)) &&
                !Regex.IsMatch(Outing(line), @"[\u4e00-\u9fff]") && Tokens(line).SequenceEqual(Tokens(Outing(line))) &&
                Numbers(line).SequenceEqual(Numbers(Outing(line)))) && Outing("Unlisted") == "Unlisted",
                "Regular, random and evening outings must preserve prices, fan requirements and substitutions.");
            var notices = outingNodes.Select(node => Label(node, "notice"))
                .Where(value => !string.IsNullOrEmpty(value)).Distinct().ToArray();
            var social = career.GetType().GetMethod("SocialPost", source);
            string Post(string raw) => (string)social.Invoke(null, new object[] { raw });
            var rank = career.GetType().GetMethod("SocialTitle", source);
            string Rank(int value) => (string)rank.Invoke(null, new object[] { value });
            Require(notices.Length == 23 && notices.All(raw => Translated(Post(raw))) &&
                Enumerable.Range(1, 8).All(level => Translated(Rank(level))) && Post("Unlisted") == "Unlisted",
                "All outing posts and social ranks must resolve at display time, retaining unknown text.");
            var goals = ReadRegionalCup(career.GetType().GetField("JuneLadderGoals", source).GetValue(null), "Value");
            var teams = career.GetType().GetProperty("AllEveningPracticeTeams", source).GetValue(null);
            var rewards = RegionalCupItems(goals).Concat(RegionalCupItems(teams))
                .SelectMany(entry => RegionalCupItems(ReadRegionalCup(entry, "rewards"))).ToArray();
            Require(rewards.Length > 0 && rewards.All(item => Translated(Label(item, "Description"))) &&
                rewards.Any(item => Label(item, "Description") == "Unlock Mage hero-specific skill Lv. 2") &&
                rewards.Any(item => Label(item, "Description") == "Unlock Mage common skill Lv. 2") &&
                rewards.Any(item => Label(item, "Description") == "Support knowledge +15"),
                "April through June rewards must distinguish hero and common unlocks, even with missing display names.");
            Require(shops.Length == 18 && offers.Length == 36, "Expected three months of six training merchants.");
            foreach (object shop in shops)
            {
                Require(Translated(Label(shop, "DisplayName")) && Translated(Label(shop, "MerchantName")),
                    "A training merchant must have an English location and name.");
                foreach (string field in new[] { "greeting", "approved", "refused" })
                {
                    var lines = (string[])ReadRegionalCup(shop, field);
                    for (int index = 0; index < lines.Length; index++)
                        Require(Translated((string)InvokeRegionalCup(shop, "DialogueLine", lines, index)),
                            "A merchant must resolve the original trait and level before displaying dialogue.");
                }
            }
            foreach (object offer in offers)
            {
                object plan = ReadRegionalCup(offer, "plan");
                string name = Label(plan, "DisplayName");
                string role = (string)InvokeRegionalCup(career, "TrainingPlanClass", plan);
                string cost = (string)InvokeRegionalCup(career, "TrainingPlanTraitCost", plan);
                Require(Translated(name) && Translated(role) && name.StartsWith(role, StringComparison.Ordinal) &&
                    (cost == "" || Translated(cost)), "An English offer must preserve the class and trait cost.");
            }
            PlayerPrefs.SetInt("ESC2027.Language", 0);
            CheckPeriods("上午", "中午", "晚上");
            CheckLoadingTips(false);
            Require(titleKeys.Select(StageTitle).SequenceEqual(titleKeys), "Switching back must restore the original competition titles.");
            Require(catalogLines.All(raw => MeetingText(raw) == raw &&
                    (!raw.Contains("{") || !((string)InvokeRegionalCup(career, "NpcLineCopy", raw)).Contains("{"))) &&
                actors.All(actor =>
                (string)InvokeRegionalCup(career, "NpcName", ReadRegionalCup(actor, "id")) == Label(actor, "name")),
                "Switching back must restore all original visit lines, names and resolved placeholders.");
            Require(foods.All(food => Label(food, "DisplayName") == Label(food, "name") &&
                Label(food, "DisplayDescription") == Label(food, "description")),
                "Switching back must restore each original restaurant name and description.");
            // The Chinese copy also corrects the original AD/AP labels and dynamic
            // opponent. Verify those corrections explicitly instead of restoring typos.
            Require(classes.Concat(effects).All(item => Label(item, "DisplayName") == Label(item, "name")) &&
                attacks.All(item => Label(item, "DisplayName") == ((int)ReadRegionalCup(item, "id") switch
                {
                    301 => "近身物攻",
                    302 => "近身魔攻",
                    _ => Label(item, "name")
                })) && attacks.All(item =>
                {
                    string detail = Label(item, "DisplayDescription");
                    return detail.Contains((int)ReadRegionalCup(item, "target") == 0 ? "任意单体" : "敌方单体") &&
                        detail.Contains("英雄攻击距离") && detail.Contains((int)ReadRegionalCup(item, "tag") switch
                        {
                            0 => "英雄总攻击 × 4.8",
                            1 => "物攻 × 熟练度系数",
                            _ => "魔攻 × 熟练度系数"
                        });
                }) && effects.All(item =>
                {
                    string target = (int)ReadRegionalCup(item, "target") switch
                    {
                        1 => "敌方单体",
                        2 => "友方单体",
                        _ => "自身"
                    };
                    string description = Label(item, "DisplayDescription");
                    return Label(item, "Detail").StartsWith("目标  " + target + "\n") && !Translated(description) &&
                        ExpectedNumbers(item).SequenceEqual(Numbers(description));
                }),
                "Switching back must restore the Chinese research names, melee corrections and all descriptions.");
            Require(Description(40401014).Contains("自身物防和魔防 +25%") &&
                Description(40409015).Contains("基础物穿和法穿 +10%") && Description(40409505).Contains("基础物穿和法穿 +15%"),
                "The Chinese technique text must show the actual recipient and scaling.");
            Require(coachLines.All(line => Coach(line) == (line switch
            {
                "下一场比赛的对手是IGG" => "今天咱们研究一下{nextmatch:team}。",
                "只有赢得这场比赛我们才有资格参加地区赛预选赛" => "这队不好对付，咱们得提前做准备。",
                "大伙过来一下，我们准安排训练赛了。" => "大伙过来一下，咱们准备打训练赛了。",
                "哦?有什么事吗？" => "哦？有什么事吗？",
                "{player:nickname}要吃饭了，一起吗？" => "{player:nickname}，一起去吃饭吗？",
                _ => InvitationTemplate(line)
            })), "Coach dialogue, its addressee and the dynamic opponent must switch back without a reload.");
            Require(SupportLine().Contains(Label(career, "PlayerNickname")) && !SupportLine().Contains("{") &&
                EndDrill() == "训练结束了。" &&
                storyLines.All(node => Story(Label(node, "id"), Label(node, "text")) ==
                    (Label(node, "id") == "may:training:10:exercise:29" ? "训练结束了。" : Label(node, "text"))) &&
                branches.All(branch => Choice(branch.Id, branch.Index, branch.Raw) == branch.Raw) &&
                Noon().Contains("压力 3.5/100") && Noon().Contains("午睡最多减压 30") && Noon().Contains("电脑放松最多减压 10") &&
                Choice("calendar:noon:rest-question", 0, "休息一下") == "休息一下",
                "Switching back must restore all source dialogue without changing the story data.");
            Require(venues.Concat(meals).All(entry => Label(entry, "DisplayName") == Label(entry, "label")) &&
                meals.All(meal => MealLine(Label(meal, "ReceiptId"), "用餐完成") == "用餐完成"),
                "A cached map and meal receipt must use the original Chinese after switching back.");
            Require(outings.All(line => Outing(line) == line) && notices.All(raw => Post(raw) == raw) && Rank(1) == "初级用户" && Rank(8) == "中级达人",
                "Switching back must restore original posts and rank titles.");
            Require(rewards.Any(item => Label(item, "Description") == "解锁 法师·专属技巧 Lv. 2") &&
                rewards.Any(item => Label(item, "Description") == "解锁 法师·通用技巧 Lv. 2") &&
                rewards.Any(item => Label(item, "Description") == "辅助理解 +15"),
                "Cached rewards must use the same role, amount, scope and level after returning to Chinese.");
            Require(shops.All(shop => Label(shop, "DisplayName") == Label(shop, "name")) &&
                offers.Select(offer => ReadRegionalCup(offer, "plan")).All(plan => Label(plan, "DisplayName") == Label(plan, "name")),
                "The cached merchant catalog must retain its Chinese strings.");
        }

        internal static IEnumerator ValidateStandalonePlayerCareer()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            bool wasEnabled = host.enabled;
            MonoBehaviour battleClock = null;
            string directory = Path.Combine(Path.GetTempPath(), "es2027-player-validation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            const string languageKey = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            int originalLanguage = PlayerPrefs.GetInt(languageKey);
            try
            {
                PlayerPrefs.SetInt(languageKey, 0);
                T Control<T>(string name) where T : Component =>
                    host.GetComponentsInChildren<T>().Single(control => control.name == name);
                void Click(string name)
                {
                    var control = Control<Button>(name);
                    Require(control.IsInteractable(), $"Player career action {name} must be available.");
                    if (name == "Advance Player Career Story" && host.GetComponentInChildren<LegacyPlayerCareerDialogueReveal>()?.Printing == true)
                        control.onClick.Invoke();
                    control.onClick.Invoke();
                }
                void ReadGuide(string name)
                {
                    // Exercise the guide through its real panels before editing the lineup.
                    const string readGuide = "Read Career Preparation Guide", dismissGuide = "Dismiss Career Preparation Guide";
                    bool Visible(string id) => host.GetComponentsInChildren<Button>().Any(item => item.name == id);
                    for (int i = 0; i < 5 && Visible(readGuide); i++)
                        Pointer<Button>(readGuide);
                    if (Visible(dismissGuide) && name is not ("Skip Player Career Draft Tutorial" or
                        "Continue Player Career Preparation" or "Start Player Career Practice Match"))
                        Pointer<Button>(dismissGuide);
                }
                void PointerClick(string name)
                {
                    ReadGuide(name);
                    if (name == "Advance Player Career Story" && host.GetComponentInChildren<LegacyPlayerCareerDialogueReveal>()?.Printing == true)
                        Pointer<Button>(name);
                    Pointer<Button>(name);
                }
                void Pointer<T>(string name) where T : Selectable
                {
                    Canvas.ForceUpdateCanvases();
                    var control = Control<T>(name);
                    var rect = (RectTransform)control.transform;
                    var input = new PointerEventData(EventSystem.current)
                    {
                        button = PointerEventData.InputButton.Left,
                        position = RectTransformUtility.WorldToScreenPoint(control.GetComponentInParent<Canvas>().worldCamera,
                            rect.TransformPoint(rect.rect.center))
                    };
                    var hits = new System.Collections.Generic.List<RaycastResult>();
                    EventSystem.current.RaycastAll(input, hits);
                    Require(hits.Count != 0 && hits[0].gameObject.GetComponentInParent<T>() == control,
                        $"The original {name} must receive pointer input. Top hit: {hits.FirstOrDefault().gameObject?.name}.");
                    ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, input, ExecuteEvents.pointerClickHandler);
                }

                InvokeRegionalCup(host, "EnableCareerMenu", directory);
                Control<Button>("Back To Game Modes").onClick.Invoke();
                Control<Button>("Open Career Story Mode").onClick.Invoke();
                InvokeRegionalCup(host, "ShowCareerMenu", "");
                Click("Open Player Career");
                Require(!Control<Button>("Select Player Career Chapter 1").IsInteractable(),
                    "A clean career library must show the original first chapter qualification.");
                Click("Return from Player Career");

                var club = CreateLeague();
                var checkpoint = InvokeRegionalCup(club, "CaptureCheckpoint", club.OpeningDate);
                string clubFile = Path.Combine(directory, "legacy-opening.json");
                string clubData = JsonUtility.ToJson(checkpoint);
                File.WriteAllText(clubFile, clubData);
                PlayerPrefs.SetInt(languageKey, 1);
                Click("Open Player Career");
                Click("Select Player Career Chapter 1");
                IEnumerable ReachOffer()
                {
                    Require((DateTime)ReadRegionalCup(CurrentCareer(), "Date") == new DateTime(2017, 4, 8) &&
                        Control<Text>("Player Career Line").text.Contains("new message"),
                        "Start on April 8 with the original nighttime message.");
                    yield return null;
                    PointerClick("Advance Player Career Story");
                    Require(Control<Text>("Player Career Line").text.Contains("is calling") &&
                        host.GetComponentsInChildren<Text>().Any(t => t.text == "Got a minute to talk?"),
                        "Keep both texts on the phone under the invitation.");
                    yield return null;
                    PointerClick("Advance Player Career Story");
                    Require(Control<Button>("Player Career Dialogue Choice 0").GetComponentInChildren<Text>().text == "Answer",
                        "The English phone branch must keep the original choice index.");
                    Click("Player Career Dialogue Choice 0");
                    for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                    Require(Control<Text>("Player Career Line").text == "Are you in?",
                        "Keep Zhao Feng's question visible while the player chooses.");
                }
                foreach (var frame in ReachOffer()) yield return frame;
                Click("Player Career Dialogue Choice 1");
                for (int i = 0; i < 12; i++) Click("Advance Player Career Story");
                Require(!Control<Button>("Player Career Dialogue Choice 0").IsInteractable() &&
                    Directory.GetFiles(directory, "legacy-player-career.*.json").Length == 0,
                    "Declining must finish the story without inventing a save.");
                Click("Player Career Dialogue Choice 1");
                foreach (var frame in ReachOffer()) yield return frame;
                Click("Player Career Dialogue Choice 0");
                Click("Advance Player Career Story");
                Require(Directory.GetFiles(directory, "legacy-player-career.*.json").Length == 0,
                    "The phone and acceptance branch must reach registration without a partial save.");
                var position = Control<Dropdown>("Player Career Position");
                Require(position.options.Count == 5 && position.options[4].text == "Support" && !host.GetComponentsInChildren<Button>().Any(button => button.name == "Create Player Career Player"),
                    "Original registration must have five MOBA roles and require both names.");
                position.value = 4;
                void CheckRegistrationText(string fieldName, string value)
                {
                    var field = Control<InputField>(fieldName);
                    field.text = value;
                    LegacyCareerPreviewValidation.CheckText(field, value);
                }
                void SubmitRegistration() => InvokeRegionalCup(ReadRegionalCup(host, "playerCareer"), "ConfirmPreparationFromKeyboard");
                CheckRegistrationText("Player Career Name", "林舟");
                SubmitRegistration();
                Require(Directory.GetFiles(directory, "legacy-player-career.*.json").Length == 0,
                    "Return must not submit a registration with a missing ID.");
                CheckRegistrationText("Player Career ID", "Pilot");
                // The form was activated in this editor step. Dropdown.Start creates its fade runner.
                yield return null;
                position.Show();
                SubmitRegistration();
                Require(Directory.GetFiles(directory, "legacy-player-career.*.json").Length == 0,
                    "Return in the position list must not create a player.");
                position.Hide();
                float deadline = Time.realtimeSinceStartup + 3f;
                while (position.transform.Find("Dropdown List") != null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                SubmitRegistration();

                string playerFile = Directory.GetFiles(directory, "legacy-player-career.*.json").Single();
                string slot = File.ReadAllText(playerFile);
                Require(slot.Contains("\"position\":4") && slot.Contains("\"node\":\"invite:40\"") &&
                    (int)ReadRegionalCup(CurrentCareer(), "Money") == 2000 && Stamina() == 90,
                    "Registration must capture the original selected position and starting player resources.");
                Require(Control<Text>("Player Career Line").text.Contains("training room") &&
                    (int)ReadRegionalCup(ReadRegionalCup(CurrentCareer(), "PlayerRole"), "position") == 4,
                    "Registration must retain the English invite and the selected role.");
                InvokeRegionalCup(ReadRegionalCup(host, "playerCareer"), "ExitPracticeMatch");
                Click("Open Player Career Saves");
                Text SlotLabel(int index, string field) => Control<Button>("Player Career Title Save Slot " + index)
                    .transform.Find("Panel/" + field).GetComponent<Text>();
                Require(SlotLabel(0, "Text").text == "04/08" && SlotLabel(0, "Text (2)").text == "Evening",
                    "The chapter list must show the English period of the actual checkpoint.");
                PlayerPrefs.SetInt(languageKey, 0);
                Click("Cancel Player Career Title Load");
                Click("Open Player Career Saves");
                Require(SlotLabel(0, "Text (2)").text == "晚上" && File.ReadAllText(playerFile) == slot,
                    "Reopening the translated chapter list must not rewrite the player's checkpoint.");
                Click("Confirm Player Career Title Load");
                Click("Load Selected Player Career");
                Require(Control<Text>("Player Career Line").text.Contains("\u660e\u5929\u51c6\u65f6") && File.ReadAllText(playerFile) == slot,
                    "Loading the independent slot must resume the exact authored line.");
                for (int i = 0; i < 4; i++) Click("Advance Player Career Story");
                Click("Use Original Player Career Bed");
                Click("Advance Player Career Rest");
                Click("Player Career Rest Choice 1");
                Click("Use Original Player Career Computer");
                Click("Advance Player Career Rest");
                Click("Player Career Computer Choice 0");
                Require(!Control<Button>("Player Career Computer Slot 0").IsInteractable(),
                    "The first-night computer must protect the active slot.");
                Click("Close Player Career Computer Saves");
                Click("Use Original Player Career Bed");
                Click("Advance Player Career Rest");
                Click("Player Career Rest Choice 0");
                Click("Advance Player Career Rest");
                Click("Advance Player Career Rest");
                Require((DateTime)ReadRegionalCup(CurrentCareer(), "Date") == new DateTime(2017, 4, 9) &&
                    Control<Text>("Player Career Line").text.Contains("战队"),
                    "Rest must advance one day to the original morning at the club base.");
                Click("Advance Player Career Story");
                Click("Visit Original Career Training Room");
                for (int i = 0; i < 10; i++) Click("Advance Player Career Story");
                CheckRegistrationText("Player Career Team Name", "New Five");
                Click("Select Player Career Team Logo 3");
                SubmitRegistration();
                for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                yield return null;

                string final = File.ReadAllText(playerFile);
                var founding = RegionalCupItems(InvokeRegionalCup(CurrentCareer(), "TeamMembers")).Cast<int>().ToArray();
                Require(final.Contains("\"node\":\"openingComplete\"") && final.Contains("\"logo\":\"teamlogo_8\"") &&
                    final.Contains("\"openingSchedule\":1") && (string)ReadRegionalCup(CurrentCareer(), "TeamName") == "New Five" &&
                    founding.Length == 6 && founding[4] == 0 && founding[5] != 0 && founding.Distinct().Count() == 6 &&
                    File.ReadAllText(clubFile) == clubData,
                    "Team registration must keep the selected logo and put the displaced player on the bench.");
                ReopenStory();
                Require((bool)ReadRegionalCup(CurrentCareer(), "FirstScrimTransition"), "Resume on the first time card.");
                InvokeRegionalCup(ReadRegionalCup(host, "playerCareer"), "AdvancePracticeMatch", 5f);
                yield return null;
                Require((string)ReadRegionalCup(ReadRegionalCup(CurrentCareer(), "Node"), "id") == "evening:2" &&
                    (DateTime)ReadRegionalCup(CurrentCareer(), "Date") == new DateTime(2017, 4, 9) &&
                    Stamina() == 90 && Experience(0) == 0 && Understanding(28) == 0, "No training before the first scrim.");
                for (int i = 0; i < 4; i++) Click("Advance Player Career Story");
                ReopenStory();
                Require(Control<Button>("Confirm Player Career Practice Opponent").IsInteractable() &&
                    Stamina() == 90 && Experience(0) == 0 && File.ReadAllText(clubFile) == clubData,
                    "The released opening must reload at the Gaint match without tutorial costs or rewards.");
                void ReopenStory()
                {
                    InvokeRegionalCup(ReadRegionalCup(host, "playerCareer"), "Show");
                    Click("Continue Player Career");
                }
                object CurrentCareer() => ReadRegionalCup(ReadRegionalCup(host, "playerCareer"), "career");
                int Experience(int member) => (int)InvokeRegionalCup(CurrentCareer(), "GameExperience", member);
                int Understanding(int hero) => (int)InvokeRegionalCup(CurrentCareer(), "HeroUnderstanding", hero);
                int Stamina() => (int)ReadRegionalCup(CurrentCareer(), "Stamina");

                string oldSlot = Regex.Replace(final.Replace(",\"openingSchedule\":1", ""), ",\"(?:training|morningTraining|practice|practiceResult)\":\\{[^}]+\\}|,\"researchStep\":0", "");
                Require(!oldSlot.Contains("\"training\"") && !oldSlot.Contains("\"practice\""),
                    "The career validation must exercise the old v1 JSON shape.");
                File.WriteAllText(playerFile, oldSlot);
                ReopenStory();
                for (int i = 0; i < 6; i++) Click("Advance Player Career Story");
                Require(Stamina() == 90 && Experience(0) == 0 &&
                    host.GetComponentsInChildren<Text>().Any(text => text.text == "\u57fa\u672c\u8bad\u7ec3\u65b9\u68481"),
                    "An old founding checkpoint must reach the original training plan before changing resources.");
                Click("Confirm Player Career Training Plan");
                Require(host.GetComponentsInChildren<Button>().Count(button =>
                    button.name.StartsWith("Select Player Career Training Hero ", StringComparison.Ordinal)) == 30 &&
                    !host.GetComponentsInChildren<Button>().Any(button => button.name == "Confirm Player Career Training Hero"),
                    "Original plan 10001 must expose the full career hero roster and require a choice.");
                Click("Filter Player Career Training Role 1");
                Click("Filter Player Career Training Role 0");
                Require(host.GetComponentsInChildren<Button>().Count(button =>
                    button.name.StartsWith("Select Player Career Training Hero ", StringComparison.Ordinal)) == 30,
                    "All heroes must be reachable again after filtering by class.");
                PlayerPrefs.SetInt(languageKey, 1);
                Click("Return to Player Career Training Plan");
                Require(host.GetComponentsInChildren<Text>().Any(text => text.text == "Basic training 1") &&
                    host.GetComponentsInChildren<Text>().Any(text => text.text == "Player XP") &&
                    Stamina() == 90 && Experience(0) == 0, "Switching plan language must not spend stamina or grant XP.");
                ValidateTrainingCatalogLanguage(CurrentCareer());
                Click("Confirm Player Career Training Plan");
                ReopenStory();
                yield return null;
                Canvas.ForceUpdateCanvases();
                var tile = Control<Button>("Select Player Career Training Hero 28");
                tile.GetComponentInParent<ScrollRect>().verticalNormalizedPosition = 0f;
                Canvas.ForceUpdateCanvases();
                var tileRect = (RectTransform)tile.transform;
                var canvas = tile.GetComponentInParent<Canvas>();
                var pointer = new PointerEventData(EventSystem.current)
                {
                    position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, tileRect.TransformPoint(tileRect.rect.center))
                };
                var hits = new System.Collections.Generic.List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                Require(hits.Count != 0 && hits[0].gameObject.GetComponentInParent<Button>() == tile,
                    $"Hero pointer {pointer.position}, screen {Screen.width}x{Screen.height}, " +
                    $"tile bounds {tileRect.rect}, card bounds {((RectTransform)tileRect.parent).rect}, " +
                    $"target {tile.targetGraphic?.name}/{tile.targetGraphic?.raycastTarget}, " +
                    $"depth {tile.targetGraphic?.depth}, culled {tile.targetGraphic?.canvasRenderer.cull}, " +
                    $"hits {string.Join(", ", hits.Take(8).Select(hit => hit.gameObject.name))}.");
                Click("Select Player Career Training Hero 28");
                Click("Confirm Player Career Training Hero");
                Require(Stamina() == 90 && Understanding(28) == 0,
                    "Selecting the hero must persist it without pre-awarding training.");
                for (int i = 0; i < 4; i++) Click("Advance Player Career Story");
                Require(Stamina() == 50 && Experience(0) == 0 &&
                    host.GetComponentsInChildren<RectTransform>().Count(row =>
                        row.name.StartsWith("Player Career Training Receipt ", StringComparison.Ordinal)) == 6,
                    "Opening the original result must charge 40 action points and display all six team members.");
                string pendingReceipt = File.ReadAllText(playerFile);
                PlayerPrefs.SetInt(languageKey, 1);
                ReopenStory();
                Require(host.GetComponentsInChildren<Text>().Any(text => text.text == "Training results") &&
                    host.GetComponentsInChildren<Text>().Any(text => text.text == "Hero knowledge") &&
                    Control<Text>("Career Training Costs Paid").text == "Basic training 1\nStamina -40 (50 left)" &&
                    Control<Button>("Confirm Player Career Training Result").GetComponentInChildren<Text>().text == "Claim rewards" &&
                    Stamina() == 50 && File.ReadAllText(playerFile) == pendingReceipt,
                    "Reloading the receipt before confirmation must not charge it twice.");
                using (File.Open(playerFile + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                {
                    Click("Confirm Player Career Training Result");
                    Require(Control<Text>("Career Training Costs Paid").text.EndsWith("Rewards not saved. Try claiming again.") &&
                        Stamina() == 50 && Experience(0) == 0 && Understanding(28) == 0 && File.ReadAllText(playerFile) == pendingReceipt,
                        "A failed claim must keep the paid receipt open without granting XP or hero knowledge.");
                }
                Click("Confirm Player Career Training Result");
                Require(Control<Text>("Player Career Profile").text.Contains("Hero knowledge 5"),
                    "The profile must describe the five spendable knowledge points separately from hero mastery.");
                PlayerPrefs.SetInt(languageKey, 0);
                var members = RegionalCupItems(InvokeRegionalCup(CurrentCareer(), "TeamMembers")).Cast<int>().ToArray();
                Require(Experience(0) == 4 && members.All(member => Experience(member) == 4) &&
                    Understanding(28) == 5 && Understanding(1) == 0 && Stamina() == 50,
                    "Confirmation must award the original experience to all six and five understanding only to the chosen hero.");
                for (int i = 0; i < 4; i++) Click("Advance Player Career Story");
                PlayerPrefs.SetInt(languageKey, 1);
                ReopenStory();
                for (int i = 0; i < 7; i++)
                {
                    CheckResearch(i);
                    AdvanceLesson(i);
                }
                ReopenStory();
                Require(Control<Text>("UnderstandAmount").text == "500" &&
                    Control<Text>("Player Career Research Step").text == "8 / 20" && Understanding(1) == 0,
                    "The original temporary research demonstration must resume without minting 500 understanding.");
                for (int i = 7; i < 20; i++)
                {
                    CheckResearch(i);
                    if (i == 19)
                        PlayerPrefs.SetInt(languageKey, 0);
                    AdvanceLesson(i);
                }
                void AdvanceLesson(int step)
                {
                    const string command = "Advance Player Career Research Tutorial";
                    if (step is 4 or 8 or 13 or 16)
                    {
                        Click(command);
                        Require(Control<Text>("Player Career Research Line").text == "Select Next." &&
                            Understanding(1) == 0, "A lesson choice must preview the item without spending knowledge.");
                    }
                    else if (step is not (2 or 3))
                        Click(command); // finish the typewriter
                    Click(command);
                }

                void CheckResearch(int step)
                {
                    string line = Control<Text>("Player Career Research Line").text;
                    Require(!string.IsNullOrWhiteSpace(line) && !Regex.IsMatch(line, @"[\u4e00-\u9fff]") &&
                        Control<Text>("Player Career Research Step").text == $"{step + 1} / 20" &&
                        (step >= 4 || Control<Text>("location").text == "Training room") &&
                        Understanding(1) == 0, "The English research lesson must retain its step and temporary knowledge.");
                }
                for (int i = 0; i < 3; i++) Click("Advance Player Career Story");
                ReopenStory();
                Require(Control<Text>("Player Career Line").text.Contains("\u665a\u4e0a") &&
                    Stamina() == 50 && Understanding(28) == 5 && Understanding(1) == 0 && Experience(0) == 4 &&
                    File.ReadAllText(clubFile) == clubData,
                    "Finishing the tutorial must retain only earned rewards and land at the real first training-match boundary.");
                string prePractice = Regex.Replace(File.ReadAllText(playerFile), ",\"practice\":\\{[^}]+\\}", "");
                File.WriteAllText(playerFile, prePractice);
                ReopenStory();
                for (int i = 0; i < 5; i++) Click("Advance Player Career Story");
                Require(Control<Text>("Times").text.EndsWith("1/3", StringComparison.Ordinal) &&
                    host.GetComponentsInChildren<Text>().Any(text => text.text == "Gaint") &&
                    host.GetComponentsInChildren<RectTransform>().Count(item =>
                        item.name.StartsWith("Career Practice Opponent ", StringComparison.Ordinal)) == 5,
                    "The evening scene must offer the original single BO1 opponent with five named roles, and show the original practice count.");
                string PracticeCaption(string field, string path)
                {
                    var practicePanel = ReadRegionalCup(ReadRegionalCup(host, "playerCareer"), "practice");
                    return ((Transform)ReadRegionalCup(practicePanel, field)).Find(path).GetComponent<Text>().text;
                }
                var headingMethod = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyPlayerCareerSettlementView", true)
                    .GetMethod("ResultHeading", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                string ResultTitle(bool won, int blueCount, int redCount) =>
                    (string)headingMethod.Invoke(null, new object[] { won, blueCount, redCount, 754 });
                string opponentCheckpoint = File.ReadAllText(playerFile);
                foreach (int language in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt(languageKey, language);
                    ReopenStory();
                    bool english = language == 1;
                    Require(PracticeCaption("opponent", "Bg/Title") == (english ? "Choose a friendly opponent" : "友谊赛对手选择") &&
                        Control<Text>("Times").text.EndsWith("1/3", StringComparison.Ordinal) &&
                        File.ReadAllText(playerFile) == opponentCheckpoint,
                        "Changing the opponent menu language must not spend a practice attempt.");
                    Require(ResultTitle(true, 3, 6) == (english ? "Victory · Kills 3–6 · 12:34" : "胜利 · 击杀 3–6 · 12:34") &&
                        ResultTitle(false, 8, 5) == (english ? "Defeat · Kills 8–5 · 12:34" : "失败 · 击杀 8–5 · 12:34"),
                        "Use the recorded outcome independently of kill totals.");
                }
                yield return null;
                PointerClick("Confirm Player Career Practice Opponent");
                Require(Control<RectTransform>("Career Practice Starter 0").Find("Name").GetComponent<Text>().text == "FFFFire" &&
                    Control<RectTransform>("Career Practice Rival 4").Find("Name").GetComponent<Text>().text == "BigEye" &&
                    Control<Text>("BO").text == "BO1", "The pre-match overview must expose both real five-player lineups.");
                yield return null;
                PointerClick("Swap Player Career Starter 0");
                Click("Choose Player Career Lineup Slot 5");
                ReopenStory();
                Require(Control<RectTransform>("Career Practice Starter 0").Find("Name").GetComponent<Text>().text == "Get" &&
                    Control<Text>("Player Career Practice Reserve").text.EndsWith("FFFFire", StringComparison.Ordinal),
                    "Swapping one starter with reserve must update both positions and persist through reload.");
                Click("Confirm Player Career Practice Lineup");
                Require(!Control<Button>("Edit Player Career Ban Priorities").IsInteractable(),
                    "The original automatic mode must leave manual priorities locked.");
                yield return null;
                PointerClick("Set Player Career Draft CustomAuto");
                Click("Edit Player Career Ban Priorities");
                yield return null;
                PointerClick("Select Player Career Draft Hero 9");
                Click("Select Player Career Draft Hero 5");
                Click("Confirm Player Career Hero Priorities");
                Click("Edit Player Career Pick Priorities 0");
                Click("Select Player Career Draft Hero 17");
                Click("Select Player Career Draft Hero 21");
                Click("Confirm Player Career Hero Priorities");
                ReopenStory();
                var bans = RegionalCupItems(ReadRegionalCup(CurrentCareer(), "PracticeBans")).Cast<int>();
                var picks = RegionalCupItems(InvokeRegionalCup(CurrentCareer(), "PracticePicks", 19)).Cast<int>();
                Require(bans.SequenceEqual(new[] { 9, 5 }) && picks.SequenceEqual(new[] { 17, 21 }),
                    "Confirming custom automatic BP must persist ordered ban and per-member pick preferences.");
                string preferenceCheckpoint = File.ReadAllText(playerFile);
                foreach (int language in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt(languageKey, language);
                    ReopenStory();
                    bool english = language == 1;
                    Button ModeButton(string mode) => Control<Button>("Set Player Career Draft " + mode);
                    string ModeCaption(string mode) => ModeButton(mode).transform.Find("Text").GetComponent<Text>().text;
                    Require(PracticeCaption("preferences", "Top/Text") == (english ? "Pick and ban settings" : "禁用&选用设置") &&
                        PracticeCaption("preferences", "Mid/Ban/Bg/Text") == (english ? "Bans" : "禁用") &&
                        PracticeCaption("preferences", "Mid/Pick/Bg/Text") == (english ? "Picks" : "选用") &&
                        ModeCaption("FullAuto") == (english ? "Full auto" : "全自动") &&
                        ModeCaption("CustomAuto") == (english ? "Custom auto" : "自定义自动") &&
                        ModeCaption("Hand") == (english ? "Manual" : "手动") &&
                        !ModeButton("CustomAuto").interactable && Control<Button>("Edit Player Career Ban Priorities").interactable &&
                        File.ReadAllText(playerFile) == preferenceCheckpoint,
                        "The selected draft mode and saved priorities must survive a language round trip.");
                }
                Click("Proceed to Player Career Draft Tutorial");
                ReopenStory();
                Require(ReadRegionalCup(CurrentCareer(), "EffectivePracticeDraftMode").ToString() == "Hand" &&
                    Control<Text>("Player Career First Draft Phase").text.Contains("Gaint") &&
                    Stamina() == 50 && Experience(0) == 4 && Understanding(28) == 5 &&
                    File.ReadAllText(clubFile) == clubData,
                    "The original first tutorial must open in Hand mode and resume without simulating or awarding a match.");
                string draftCheckpoint = File.ReadAllText(playerFile);
                bool hadTutorial = PlayerPrefs.HasKey("tutorial");
                int originalTutorial = PlayerPrefs.GetInt("tutorial");
                try
                {
                    PlayerPrefs.SetInt("tutorial", 0);
                    ReopenStory();
                    Require(!host.GetComponentsInChildren<Button>().Any(b =>
                            b.name == "Read Career Preparation Guide" || b.name.StartsWith("Coach Suggested Ban ")) &&
                        Control<Button>("Skip Player Career Draft Tutorial").isActiveAndEnabled &&
                        File.ReadAllText(playerFile) == draftCheckpoint,
                        "Disabling the tutorial must hide the demonstration, keeping Skip and the saved turn.");
                }
                finally
                {
                    if (hadTutorial) PlayerPrefs.SetInt("tutorial", originalTutorial);
                    else PlayerPrefs.DeleteKey("tutorial");
                }
                PlayerPrefs.SetInt(languageKey, 1);
                ReopenStory();
                Require(Control<Text>("Player Career First Draft Phase").text.StartsWith("Game 1") &&
                    Control<Text>("Player Career Draft Tutorial Dialogue").text.Contains("draft") &&
                    File.ReadAllText(playerFile) == draftCheckpoint, "Translating the draft must not advance it.");
                PlayerPrefs.SetInt(languageKey, 0);
                ReopenStory();
                yield return null;
                var originalRandom = UnityEngine.Random.state;
                UnityEngine.Random.InitState(20170409);
                PointerClick("Skip Player Career Draft Tutorial");
                UnityEngine.Random.state = originalRandom;
                var draftTimeout = EditorApplication.timeSinceStartup + 20;
                int Turn() => (int)ReadRegionalCup(CurrentCareer(), "PracticeDraftTurn");
                string[] Decisions() => RegionalCupItems(ReadRegionalCup(CurrentCareer(), "PracticeDraftDecisions"))
                    .Select(item => $"{ReadRegionalCup(item, "IsBan")}:{ReadRegionalCup(item, "Side")}:" +
                        $"{ReadRegionalCup(item, "Slot")}:{ReadRegionalCup(item, "HeroId")}").ToArray();
                while (Turn() < 4 && EditorApplication.timeSinceStartup < draftTimeout)
                    yield return null;
                int pausedTurn = Turn();
                var pausedHistory = Decisions();
                string pausedCheckpoint = File.ReadAllText(playerFile);
                Require(pausedTurn is >= 4 and < 16 && pausedHistory.Length == pausedTurn &&
                    !host.GetComponentsInChildren<Button>().Any(b => b.name.StartsWith("Lock Player Career Suggested Hero ")) &&
                    pausedCheckpoint.Contains($"\"draftTurn\":{pausedTurn}"),
                    "The tutorial skip must commit each original draft turn before proceeding.");
                ReopenStory();
                Require(Turn() == pausedTurn && Decisions().SequenceEqual(pausedHistory) &&
                    File.ReadAllText(playerFile) == pausedCheckpoint,
                    "Reloading a partially played BP must retain the exact committed turns.");
                draftTimeout = EditorApplication.timeSinceStartup + 48;
                while (Turn() < 16 && EditorApplication.timeSinceStartup < draftTimeout)
                    yield return null;
                var completed = Decisions();
                var banOrder = new[] { "True:0:0", "True:1:0", "True:0:1", "True:1:1", "True:0:2", "True:1:2" };
                var pickOrder = new[] { "False:0:0", "False:1:0", "False:1:1", "False:0:1", "False:0:2",
                    "False:1:2", "False:1:3", "False:0:3", "False:0:4", "False:1:4" };
                Require(Turn() == 16 && completed.Take(6).Select(WithoutHero).SequenceEqual(banOrder) &&
                    completed.Skip(6).Select(WithoutHero).SequenceEqual(pickOrder) &&
                    completed.Select(item => int.Parse(item.Split(':')[3])).Distinct().Count() == 16,
                    "First practice must produce six legal bans and ten unique picks in original order.");
                string awaiting = File.ReadAllText(playerFile);
                ReopenStory();
                yield return null;
                Require((bool)ReadRegionalCup(CurrentCareer(), "AwaitingDraftConfirmation") &&
                    Decisions().SequenceEqual(completed) && awaiting == File.ReadAllText(playerFile),
                    "Reopening a finished draft must return to the review without rerolling the board.");
                using (File.Open(playerFile + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                {
                    PointerClick("Confirm Player Career Draft");
                    Require((bool)ReadRegionalCup(CurrentCareer(), "AwaitingDraftConfirmation") &&
                        awaiting == File.ReadAllText(playerFile), "A failed confirmation must leave the draft open for retry.");
                }
                yield return null;
                PointerClick("Confirm Player Career Draft");
                Require(!(bool)ReadRegionalCup(CurrentCareer(), "AwaitingDraftConfirmation") &&
                    !(bool)InvokeRegionalCup(CurrentCareer(), "ConfirmPracticeDraft"), "Only confirm the finished draft once.");
                string completedCheckpoint = Regex.Replace(File.ReadAllText(playerFile),
                    ",\"(?:setupUnlocked|talent|talentChanged|draftAwaitingConfirmation|duties|tactics|customLanes)\":(?:null|0|false|\\[\\])", "");
                File.WriteAllText(playerFile, completedCheckpoint);
                ReopenStory();
                Require(completedCheckpoint.Contains("\"node\":\"practice:duty\"") &&
                    Control<Text>("Player Career Practice Duty Assignments").text.Contains("\u804c\u8d23") &&
                    Decisions().SequenceEqual(completed) && File.ReadAllText(playerFile) == completedCheckpoint,
                    "The original duties panel must resume from a checkpoint written before preparation fields existed.");
                PlayerPrefs.SetInt(languageKey, 1);
                ReopenStory();
                string PreparationCaption(string panelName, string path)
                {
                    var preparation = ReadRegionalCup(ReadRegionalCup(host, "playerCareer"), "preparation");
                    return ((Transform)ReadRegionalCup(preparation, panelName)).Find(path).GetComponent<Text>().text;
                }
                string TabCaption(string tab) => Control<Button>("Player Career Preparation Tab " + tab)
                    .transform.Find("Text").GetComponent<Text>().text;
                Require(TabCaption("Duty") == "Duties" && TabCaption("Skill") == "Talents" && TabCaption("Tactic") == "Tactics" &&
                    Control<Text>("Player Career Practice Duty Assignments").text == "Duty assignments" &&
                    Control<Dropdown>("Player Career Duty 0").options.Select(option => option.text)
                        .SequenceEqual(new[] { "Raid the back line", "Disrupt", "Front line", "Back line", "Support" }) &&
                    Decisions().SequenceEqual(completed) && File.ReadAllText(playerFile) == completedCheckpoint,
                    "English duties must preserve the original order and the completed draft.");
                PlayerPrefs.SetInt(languageKey, 0);
                ReopenStory();
                Require(Enumerable.Range(0, 5).Select(position => Control<Dropdown>($"Player Career Duty {position}").value)
                    .SequenceEqual(new[] { 2, 1, 0, 3, 4 }), "The first practice loads the authored default duties.");
                var originalDuty = Control<Text>("Player Career Practice Duty Assignments").transform.parent.parent;
                var assignments = originalDuty.Find("Content").Cast<Transform>()
                    .Select(item => item.Find("Text").GetComponent<Text>().text);
                Require(assignments.SequenceEqual(Control<Dropdown>("Player Career Duty 0").options.Select(option => option.text)),
                    "Each original duty heading must match the available duties.");
                for (int starterIndex = 0; starterIndex < 5; starterIndex++)
                {
                    var row = Control<Dropdown>($"Player Career Duty {starterIndex}").transform.parent;
                    Require(!row.Find("Role/Name").gameObject.activeInHierarchy &&
                        row.Find("Role/Spirit").gameObject.activeInHierarchy && row.Find("Role/Stress").gameObject.activeInHierarchy &&
                        row.Find("Role/Spirit").GetComponent<Text>().text.Contains("/") &&
                        row.Find("Role/Stress").GetComponent<Text>().text.Contains("/") &&
                        row.Find("HeroIcon/TextLevel").GetComponent<Text>().text.Length > 0,
                        "Every duty card must present live spirit, stress and hero proficiency.");
                }
                Control<Dropdown>("Player Career Duty 0").value = 0;
                Control<Dropdown>("Player Career Duty 1").value = 0;
                Require(Control<Dropdown>("Player Career Duty 1").value == 1,
                    "The original rear assault duty must have at most two players.");
                ReopenStory();
                Require(Control<Dropdown>("Player Career Duty 0").value == 0 &&
                    File.ReadAllText(playerFile).Contains("\"duties\":[0,1,0,3,4]"),
                    "The accepted duty changes must survive reopening the slot.");
                yield return null;
                PointerClick("Player Career Preparation Tab BP");
                Require(Control<RectTransform>("Player Career Draft 1 Pick 4").Find("Hero/Hero/Icon").GetComponent<Image>().sprite != null,
                    "A completed draft must be reviewable from the original preparation tabs.");
                CheckDraftPools();
                foreach (var frame in LegacyPlayerCareerDraftModeValidation.CheckFinishedDraft(host, CurrentCareer(), PointerClick, playerFile, false))
                    yield return frame;
                foreach (var frame in LegacyPlayerCareerDraftModeValidation.CheckSynergy(host, CurrentCareer(), PointerClick, playerFile, false))
                    yield return frame;
                var beforeExchange = File.ReadAllText(playerFile);
                var originalPicks = Decisions();
                yield return null;
                PointerClick("Exchange Player Career Hero 0");
                var selectedHero = Control<Button>("Receive Player Career Hero 0").transform;
                Require(selectedHero.Find("Select").gameObject.activeSelf &&
                    selectedHero.parent.parent.name == "HeroExchangePanel" &&
                    selectedHero.parent.parent.parent.Find("Tips").GetComponent<Text>().text.Contains("点击空白处或当前英雄取消") &&
                    selectedHero.Find("Hero/Level").GetComponent<Text>().text.Length > 0,
                    "The original exchange strip must preview mastery and offer cancellation in Chinese.");
                yield return null;
                PointerClick("Receive Player Career Hero 0");
                Require(File.ReadAllText(playerFile) == beforeExchange, "Cancelling a hero exchange must not write the slot.");
                int BlueHero(int slot) => (int)ReadRegionalCup(InvokeRegionalCup(CurrentCareer(), "PracticePick", 0, slot), "HeroId");
                int firstHero = BlueHero(0), lastHero = BlueHero(4);
                yield return null;
                PointerClick("Change Player Career Draft Skill 0");
                string openingSkillHeading = Control<Text>("Draft Skill Heading").text;
                var coach = Control<RectTransform>("Original Player Career Draft Board").Find("Suggestion");
                Require(coach.gameObject.activeInHierarchy && coach.Find("Coach").GetComponent<Image>().sprite != null &&
                    coach.Find("Skill/Scroll View/Viewport/Skills/Item/Button") != null &&
                    Control<RectTransform>("Change Player Career Draft Skill 0").Find("Select").gameObject.activeInHierarchy &&
                    !Control<RectTransform>("Player Career Draft 0 Pick 0").Find("Hero/Select").gameObject.activeSelf &&
                    !string.IsNullOrEmpty(openingSkillHeading) &&
                    (InvokeRegionalCup(CurrentCareer(), "PracticeMatchSkill", 0, 0) == null
                        ? Control<Text>("Draft Skill Empty").text.Contains("交换英雄")
                        : host.GetComponentsInChildren<Button>().Any(button =>
                            button.name.StartsWith("Choose Player Career Draft Skill ", StringComparison.Ordinal) &&
                            !button.IsInteractable() && button.GetComponentInChildren<Text>().text.Contains("已装备"))),
                    "Tutorial skill inspection must show the automatic assignment or the empty state.");
                yield return null;
                PointerClick("Exchange From Draft Skills");
                yield return null;
                PointerClick("Receive Player Career Hero 0");
                Require(Control<Text>("Draft Skill Heading").text == openingSkillHeading &&
                    File.ReadAllText(playerFile) == beforeExchange, "Cancel must restore the same hero without saving.");
                yield return null;
                PointerClick("Exchange From Draft Skills");
                yield return null;
                PointerClick("Receive Player Career Hero 4");
                CheckDraftPools();
                ReopenStory();
                Require(BlueHero(0) == lastHero && BlueHero(4) == firstHero &&
                    (int)ReadRegionalCup(CurrentCareer(), "PracticeRewardHero") == firstHero,
                    "The tutorial must restore both assignments and award knowledge to the support player's new hero.");
                yield return null;
                PointerClick("Player Career Preparation Tab BP");
                foreach (var frame in LegacyPlayerCareerDraftModeValidation.CheckSynergy(host, CurrentCareer(), PointerClick, playerFile, false))
                    yield return frame;
                yield return null;
                PointerClick("Change Player Career Draft Skill 0");
                Require(Control<Text>("Draft Skill Heading").text != openingSkillHeading,
                    "The reopened skill view must follow the exchanged hero.");
                yield return null;
                PointerClick("Close Player Career Draft Skills");
                yield return null;
                PointerClick("Exchange Player Career Hero 4");
                yield return null;
                PointerClick("Receive Player Career Hero 0");
                Require(Decisions().SequenceEqual(originalPicks), "Swapping back must reproduce the tutorial draft.");

                void CheckDraftPools()
                {
                    var state = CurrentCareer();
                    foreach (var pick in RegionalCupItems(ReadRegionalCup(state, "PracticeDraftDecisions")))
                    {
                        if ((bool)ReadRegionalCup(pick, "IsBan"))
                            continue;
                        int side = (int)ReadRegionalCup(pick, "Side");
                        int slot = (int)ReadRegionalCup(pick, "Slot");
                        var pool = (IDictionary)InvokeRegionalCup(state, "PracticeDraftPool", side, slot);
                        var skill = pool[(int)ReadRegionalCup(pick, "HeroId")];
                        int level = skill == null ? 0 : (int)ReadRegionalCup(skill, "level");
                        Require(pool.Count == 30 && ReferenceEquals(skill, ReadRegionalCup(pick, "Skill")) &&
                            level == (int)InvokeRegionalCup(state, "PracticeHeroMastery", side, slot),
                            "Starter pools must reproduce the original tutorial's automatic skill and mastery after reload.");
                    }
                }
                yield return null;
                PointerClick("Return to Player Career Preparation");
                yield return null;
                PointerClick("Continue Player Career Preparation");
                Require(Control<Text>("Player Career Preparation Tutorial Dialogue").text.Contains("\u5929\u8d4b"),
                    "The original talent tutorial must follow the duties tutorial.");
                var offered = Control<Button>("Select Player Career Talent");
                Require(offered.transform.Find("Skill/Icon").GetComponent<Image>().sprite != null &&
                    offered.transform.Find("Skill/Cost").GetComponent<Text>().text.StartsWith("\u7cbe\u795e"),
                    "The authored talent must show its original icon and spirit cost.");
                // New stories use release talent IDs. Version-zero saves keep their four-digit IDs.
                const int supportTalent = 50004;
                bool eligible = offered.IsInteractable();
                Require(File.ReadAllText(playerFile).Contains("\"starterTalentVersion\":1") &&
                    (int)InvokeRegionalCup(CurrentCareer(), "PracticeSelectedTalent", 0, 4) == (eligible ? supportTalent : 0),
                    "The new story must start with the release support talent when the drafted hero is eligible.");
                if (eligible)
                {
                    yield return null;
                    PointerClick("Remove Player Career Talent");
                    ReopenStory();
                    Require((int)InvokeRegionalCup(CurrentCareer(), "PracticeSelectedTalent", 0, 4) == 0,
                        "Removing a talent from the player slot must survive reopening.");
                    yield return null;
                    var available = Control<Button>("Select Player Career Talent");
                    var owned = RegionalCupItems(InvokeRegionalCup(CurrentCareer(), "PracticeOwnedTalents", 0, 4));
                    int firstId = owned.Length == 0 ? 0 : (int)ReadRegionalCup(owned[0], "id");
                    Require(firstId == supportTalent && available.IsInteractable() &&
                        !available.transform.Find("Selected").gameObject.activeSelf,
                        $"Reopened support talent must be available and unselected. First ID {firstId}, count {owned.Length}.");
                    PointerClick("Select Player Career Talent");
                    int reselected = (int)InvokeRegionalCup(CurrentCareer(), "PracticeSelectedTalent", 0, 4);
                    Require(reselected == supportTalent && Control<Button>("Select Player Career Talent")
                        .transform.Find("Selected").gameObject.activeSelf,
                        $"The reselected support talent must match the highlighted item. Expected {supportTalent}, got {reselected}.");
                    ReopenStory();
                    Require((int)InvokeRegionalCup(CurrentCareer(), "PracticeSelectedTalent", 0, 4) == supportTalent,
                        "The reselected release talent must survive reopening.");
                }
                else
                    Require(offered.transform.Find("Disabled").gameObject.activeInHierarchy,
                        "The original hero-class requirement must disable an incompatible talent.");
                string talentCheckpoint = File.ReadAllText(playerFile);
                foreach (int language in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt(languageKey, language);
                    ReopenStory();
                    bool english = language == 1;
                    var option = Control<Button>("Select Player Career Talent");
                    string title = option.transform.Find("Skill/Name").GetComponent<Text>().text;
                    Require(PreparationCaption("talents", "Center/Bg/Title") ==
                            (english ? "Equipped talent" : "当前使用的比赛天赋") &&
                        PreparationCaption("talents", "Right/Title") == (english ? "Available talents" : "可选比赛天赋") &&
                        PreparationCaption("talents", "Center/Slots/Slot/Empty/Name") == (english ? "Empty" : "空") &&
                        title.StartsWith(english ? "Quiet Song" : "默默欢歌") &&
                        (eligible || title.Contains(english ? "Requires Support" : "需要辅助英雄")) &&
                        option.transform.Find("Skill/Cost").GetComponent<Text>().text.StartsWith(english ? "Spirit " : "精神 ") &&
                        option.IsInteractable() == eligible && option.transform.Find("Selected").gameObject.activeSelf == eligible &&
                        (int)InvokeRegionalCup(CurrentCareer(), "PracticeSelectedTalent", 0, 4) == (eligible ? supportTalent : 0) &&
                        File.ReadAllText(playerFile) == talentCheckpoint,
                        "Reopening talent selection in either language must preserve eligibility, selection and the checkpoint.");
                }
                yield return null;
                PointerClick("Player Career Talent Player 0");
                Require(!host.GetComponentsInChildren<Button>().Any(button => button.name == "Select Player Career Talent"),
                    "Career mode permits editing only the personally controlled player's talent.");
                PointerClick("Continue Player Career Preparation");
                Require(Control<Toggle>("Player Career Tactic Control 1").isOn &&
                    Control<Dropdown>("Player Career Tactic MidRoam").value == 2,
                    "The original tutorial defaults to controlling the whole team and choosing roams based on the match.");
                PlayerPrefs.SetInt(languageKey, 1);
                ReopenStory();
                var midRoam = Control<Dropdown>("Player Career Tactic MidRoam");
                string TacticLabel(string path) => PreparationCaption("tactics", "TacticSetting/" + path);
                Require(TacticLabel("Key") == "Match focus" && TacticLabel("Control") == "Control mode" &&
                    TacticLabel("Early/Gank/Title") == "Roaming and ganks" &&
                    TacticLabel("Early/Lane/AdcAndSupport") == "Duo lane" &&
                    TacticLabel("Late/Attack/CommonPanel/Text").Contains("automatically") &&
                    TacticLabel("Late/Attack/CustomPanel/Bot") == "Bottom" &&
                    TacticLabel("Late/Defense/Strategy") == "Defensive approach" &&
                    midRoam.options.Count == 4 && midRoam.value == 2 && midRoam.options[2].text == "Roam freely" &&
                    Control<Toggle>("Player Career Tactic Control 1").isOn,
                    "The English mid lane must keep the original offset and team control setting.");
                PlayerPrefs.SetInt(languageKey, 0);
                ReopenStory();
                yield return null;
                Require(TabCaption("Tactic") == "战术" && TacticLabel("Late/Attack/Title") == "进攻分路" &&
                    TacticLabel("Early/Lane/Title") == "线上态度", "Returning to Chinese must restore the authored strategy headings.");
                ReadGuide("Player Career Tactic Control 0");
                Pointer<Toggle>("Player Career Tactic Control 0");
                Pointer<Toggle>("Player Career Tactic KeyPeriod 1");
                Control<Dropdown>("Player Career Tactic MidRoam").value = 0;
                Control<Dropdown>("Player Career Tactic Defense").value = 2;
                Pointer<Toggle>("Player Career Tactic CustomLane 1");
                yield return null;
                Pointer<Toggle>("Player Career Custom Lane 2 0");
                Pointer<Toggle>("Player Career Custom Lane 1 2");
                ReopenStory();
                Require(Control<Toggle>("Player Career Tactic Control 0").isOn &&
                    Control<Toggle>("Player Career Tactic KeyPeriod 1").isOn &&
                    Control<Toggle>("Player Career Custom Lane 2 0").isOn &&
                    !Control<Toggle>("Player Career Custom Lane 1 2").isOn &&
                    Control<Dropdown>("Player Career Tactic MidRoam").value == 0 &&
                    Control<Dropdown>("Player Career Tactic Defense").value == 2,
                    "The serialized tactics and custom-lane toggles must round-trip on the authentic panel.");
                yield return null;
                originalRandom = UnityEngine.Random.state;
                UnityEngine.Random.InitState(1729);
                PointerClick("Start Player Career Practice Match");
                UnityEngine.Random.state = originalRandom;
                var setup = ReadRegionalCup(CurrentCareer(), "PracticeChessSetup");
                var blue = RegionalCupItems(ReadRegionalCup(setup, "Blue")).ToArray();
                var red = RegionalCupItems(ReadRegionalCup(setup, "Red")).ToArray();
                var plan = RegionalCupItems(ReadRegionalCup(setup, "TeamInstruction")).Cast<int>().ToArray();
                Require((int)ReadRegionalCup(setup, "OpponentId") == 100 && blue.Length == 5 && red.Length == 5 &&
                    (int)ReadRegionalCup(blue[0], "Duty") == 0 && (int)ReadRegionalCup(blue[4], "TalentId") == (eligible ? supportTalent : 0) &&
                    (int)ReadRegionalCup(red[0], "Duty") == 0 &&
                    plan.SequenceEqual(new[] { 0, 1, 0, 0, 0, 1, 25664, 2, 1, 0 }),
                    "Entering the practice must hand off the locked original roles, heroes, talents and raw tactical instruction.");
                var readyCheckpoint = File.ReadAllText(playerFile);
                ReopenStory();
                Require(readyCheckpoint.Contains("\"node\":\"practice:chess\"") &&
                    ReadRegionalCup(CurrentCareer(), "PracticeChessSetup") != null &&
                    File.ReadAllText(playerFile) == readyCheckpoint && Stamina() == 50 && Experience(0) == 4 &&
                    Understanding(28) == 5 && File.ReadAllText(clubFile) == clubData,
                    "The prepared handoff must resume without awarding an unplayed practice match.");
                var careerView = ReadRegionalCup(host, "playerCareer");
                var loading = Control<RectTransform>("Original Player Career Match Loading");
                Require(loading.GetComponent<CanvasGroup>() != null &&
                    loading.Find("GameBoard/txt_hintInfo").GetComponent<Text>().text.StartsWith("技巧与提示"),
                    "Starting a confirmed practice must use the original loading screen and tips.");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", 2f);
                Require(loading.gameObject.activeSelf && loading.GetComponent<CanvasGroup>().alpha == 1f,
                    "The original loading screen must fade in and hold for three seconds.");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", 1.1f);
                var spectator = Control<RectTransform>("Original Player Career Match Spectator");
                var clock = spectator.Find("GameScoreBoard/stat/Time").GetComponent<Text>();
                Require(!loading.gameObject.activeSelf &&
                    spectator.Find("Map Area/Battlefield/Heroes").childCount == 10 && clock.text == "01:00",
                    "The original career HUD must open on the live map with ten starters at the original starting minute.");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", .5f);
                Require(clock.text != "01:00", "The visible clock must advance only with live simulation ticks.");
                var hud = ReadRegionalCup(careerView, "practiceSpectator");
                var activity = spectator.Find("Career Match Log/Simple/SimpleText").GetComponent<Text>();
                var hudNames = (string[])ReadRegionalCup(hud, "names");
                var displayedPlayers = RegionalCupItems(ReadRegionalCup(ReadRegionalCup(hud, "displayed"), "Players"));
                foreach (int hudSlot in new[] { 0, 9, 4 })
                {
                    bool inEnglish = hudSlot == 9;
                    PlayerPrefs.SetInt(languageKey, inEnglish ? 1 : 0);
                    InvokeRegionalCup(hud, "SelectPlayer", hudSlot);
                    var stats = displayedPlayers[hudSlot];
                    int CountStat(string field) => (int)ReadRegionalCup(stats, field);
                    Require(!activity.supportRichText && activity.text.StartsWith(hudNames[hudSlot] + "    K/D/A ") &&
                        activity.text.Contains($"{CountStat("Kills")}/{CountStat("Deaths")}/{CountStat("Assists")}") &&
                        activity.text.Contains((inEnglish ? "CS " : "补刀 ") + CountStat("LastHits")) &&
                        activity.text.Contains((inEnglish ? "Gold " : "经济 ") +
                            ((int)(float)ReadRegionalCup(stats, "Gold")).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)),
                        "Selecting either side must show the same live counters in the chosen language.");
                }
                foreach (bool unsupported in new[] { false, true })
                {
                    PlayerPrefs.SetInt(languageKey, unsupported ? 1 : 0);
                    InvokeRegionalCup(hud, "SetInputEnabled", false);
                    InvokeRegionalCup(hud, "ShowEncounterFailure", unsupported);
                    Require(activity.text.Contains(unsupported ? "Unsupported battle rules" : "战斗数据") &&
                        !((Button)ReadRegionalCup(hud, "pause")).IsInteractable() &&
                        !((Button)ReadRegionalCup(hud, "speedButton")).IsInteractable() &&
                        ((Button)ReadRegionalCup(hud, "back")).IsInteractable(),
                        "A stopped encounter must distinguish bad data from unavailable rules and allow a return.");
                }
                PlayerPrefs.SetInt(languageKey, 0);
                InvokeRegionalCup(hud, "ShowActivity", "Save error");
                InvokeRegionalCup(hud, "SelectPlayer", 2);
                Require(activity.text == "Save error", "Changing selection must preserve the retry notice.");
                InvokeRegionalCup(hud, "ShowActivity", "");
                Require(activity.text.StartsWith(hudNames[2] + "    K/D/A "), "Clearing the notice must restore selection.");
                var replaySeed = (int)InvokeRegionalCup(CurrentCareer(), "PreparePracticeSimulationSeed");
                Require(replaySeed > 0 && readyCheckpoint.Contains($"\"simulationSeed\":{replaySeed}"),
                    "The practice simulation seed must be written independently of the draft seed.");
                var practiceStart = ReadRegionalCup(careerView, "practiceMatch");
                var startTick = (int)ReadRegionalCup(practiceStart, "TickCount");
                InvokeRegionalCup(careerView, "ExitPracticeMatch");
                Require(!spectator.gameObject.activeSelf, "Returning from live practice must release the old spectator.");
                ReopenStory();
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", 3.1f);
                Require((int)InvokeRegionalCup(CurrentCareer(), "PreparePracticeSimulationSeed") == replaySeed &&
                    (int)ReadRegionalCup(ReadRegionalCup(careerView, "practiceMatch"), "TickCount") < startTick &&
                    File.ReadAllText(playerFile) == readyCheckpoint,
                    "Continuing after a stopped match must restart the same prepared match without awarding progress.");
                practiceStart = ReadRegionalCup(careerView, "practiceMatch");
                for (int i = 0; i < 60 && ReadRegionalCup(practiceStart, "PendingEncounter") == null; i++)
                    InvokeRegionalCup(careerView, "AdvancePracticeMatch", 4f);
                Require(ReadRegionalCup(practiceStart, "PendingEncounter") != null,
                    $"The authored starting roster must reach a real combat event in the early map (seed {replaySeed}).");
                int encounterTick = (int)ReadRegionalCup(practiceStart, "TickCount");
                var firstEncounter = (LegacyCareerChessEventInput)ReadRegionalCup(
                    ReadRegionalCup(practiceStart, "PendingEncounter"), "BoardInput");
                bool canWithdraw = firstEncounter.AttackingSide == 0 && firstEncounter.Kind != LegacyCareerChessEventKind.Teamfight;
                PlayerPrefs.SetInt(languageKey, 0);
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", 1.1f);
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", .85f);
                yield return null;
                PointerClick("Compare Career Encounter");
                yield return null;
                PointerClick("Inspect Encounter Hero 0");
                Require(Control<Text>("Career Combatant Identity").text.StartsWith("我方 · ") &&
                    Control<Text>("Career Combatant Progress").text.Contains("金币档位已达") &&
                    Control<Button>("Inspect Career Combatant").GetComponentInChildren<Text>().text == "选手资料" &&
                    Control<Button>("Compare Career Combatant").GetComponentInChildren<Text>().text == "对比选手" &&
                    !host.GetComponentsInChildren<Button>().Any(b => b.name == "Start Career Encounter"),
                    "The champion sheet must cover the comparison and show the actual Chinese combatant.");
                yield return null;
                PointerClick("Switch Career Combatant Team");
                Require(Control<Text>("Career Combatant Identity").text.StartsWith("敌方 · "),
                    "The team command must switch to the defending or attacking opponent.");
                InvokeRegionalCup(careerView, "ExitPracticeMatch");
                Require(Control<Text>("Encounter Stats 0").text.StartsWith("生命 ") &&
                    Control<Text>("Encounter Attack 1").text.StartsWith("普攻 · ") &&
                    firstEncounter.QuickPass && Control<Button>("Start Career Encounter").GetComponentInChildren<Text>().text == "快速结算" &&
                    host.GetComponentsInChildren<Button>().Any(b => b.name == "Withdraw Career Encounter") == canWithdraw,
                    "The Chinese comparison must allow withdrawal only for blue attacks outside teamfights.");
                if (canWithdraw)
                {
                    yield return null;
                    PointerClick("Withdraw Career Encounter");
                    var field = (LegacyMobaBattlefield)ReadRegionalCup(practiceStart, "Battlefield");
                    Require(ReadRegionalCup(practiceStart, "PendingEncounter") == null &&
                        !(bool)InvokeRegionalCup(practiceStart, "TryRetreatPendingEncounter") &&
                        firstEncounter.Blue.Concat(firstEncounter.Red).All(actor =>
                        {
                            var hero = (LegacyMobaHeroActor)field.GetPlayers(actor.MemberId < 0 ? 1 : 0)[actor.Position];
                            return hero.CurrentHealth == actor.Health && hero.Gold == actor.Combat.EntryGold &&
                                hero.Spirit == actor.Spirit && hero.Stress == actor.Stress;
                        }), "Withdrawing before deployment must resume once without combat rewards or retreat penalties.");
                    InvokeRegionalCup(careerView, "AdvancePracticeMatch", 1.1f);
                    Require(field.TickCount > encounterTick, "Withdrawing must release the paused map.");
                }
                else
                {
                    yield return null;
                    PointerClick("Start Career Encounter");
                    Require(ReadRegionalCup(careerView, "practiceBoard") != null, "A defensive comparison must enter battle.");
                }
                Require(File.ReadAllText(playerFile) == readyCheckpoint, "A pre-battle decision must not settle the match.");
                ReopenStory();
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", 3.1f);
                practiceStart = ReadRegionalCup(careerView, "practiceMatch");
                for (int i = 0; i < 60 && ReadRegionalCup(practiceStart, "PendingEncounter") == null; i++)
                    InvokeRegionalCup(careerView, "AdvancePracticeMatch", 4f);
                Require(ReadRegionalCup(practiceStart, "PendingEncounter") != null &&
                    (int)ReadRegionalCup(practiceStart, "TickCount") == encounterTick,
                    "Reloading must replay the prepared match up to the same encounter.");
                PlayerPrefs.SetInt(languageKey, 1);
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", 1.1f);
                var encounter = Control<RectTransform>("Original Player Career Encounter");
                var eventInput = (LegacyCareerChessEventInput)ReadRegionalCup(
                    ReadRegionalCup(practiceStart, "PendingEncounter"), "BoardInput");
                Require(encounter.Find("Blue").Cast<Transform>().Count(item => item.gameObject.activeSelf) == eventInput.Blue.Count &&
                    encounter.Find("Red").Cast<Transform>().Count(item => item.gameObject.activeSelf) == eventInput.Red.Count,
                    "The original battle prompt must use the real event participants instead of the entire draft.");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", .85f);
                yield return null;
                var buttons = encounter.Find("Buttons");
                string heading = encounter.Find("BgTitle/Title").GetComponent<Text>().text;
                Require(heading.StartsWith(eventInput.AttackingSide == 0 ? "Your team starts " : "The enemy starts ") &&
                    heading.EndsWith(" lane") &&
                    eventInput.QuickPass && buttons.Find("BtnConfirm").GetComponentInChildren<Text>(true).text == "Auto-resolve" &&
                    buttons.Find("BtnBack").GetComponentInChildren<Text>(true).text == "Retreat",
                    "The English encounter must keep its attacking side, lane and original controls.");
                Require(eventInput.Kind == firstEncounter.Kind && eventInput.AttackingSide == firstEncounter.AttackingSide &&
                    eventInput.Blue.Concat(eventInput.Red).Select(p => (p.MemberId, p.HeroId, p.Health))
                        .SequenceEqual(firstEncounter.Blue.Concat(firstEncounter.Red).Select(p => (p.MemberId, p.HeroId, p.Health))),
                    "The restarted prompt must retain its original participants and health.");
                var comparison = CheckEncounterComparison();
                while (comparison.MoveNext())
                    yield return comparison.Current;
                // Render the controls between pointer events without also ticking the quick battle.
                // This section drives the real map and battle clocks explicitly.
                host.enabled = false;
                if (canWithdraw)
                {
                    Require(buttons.Find("BtnAttack").GetComponentInChildren<Text>().text == "Attack & auto-resolve",
                        "The attack must announce quick resolution for this early encounter.");
                    yield return null;
                    PointerClick("Compare Career Encounter");
                    yield return null;
                    PointerClick("Start Career Encounter");
                }
                else
                {
                    yield return null;
                    PointerClick("BtnConfirm");
                }
                var board = (LegacyCareerChessBoard)ReadRegionalCup(careerView, "practiceBoard");
                Require(board != null && board.CanFight && eventInput.Blue.All(actor => !actor.IsManual),
                    "This mid-game-focus setup must enter a playable early fight in automatic mode.");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", 4f);
                Require((int)ReadRegionalCup(practiceStart, "TickCount") == encounterTick,
                    "The real map must remain frozen while the event board is open.");
                var chessView = ReadRegionalCup(careerView, "practiceChess");
                var battleResult = Control<RectTransform>("BattleResult");
                Require(battleResult.Find("DeepBlackBg/Content/Warning").gameObject.activeInHierarchy &&
                    battleResult.Find("Top/Text").GetComponent<Text>().text == "Resolving encounter…" &&
                    !battleResult.Find("Content").gameObject.activeSelf &&
                    !host.GetComponentsInChildren<Button>().Any(b => b.name == "Finish Player Career Chess Encounter"),
                    "Quick resolution must explain why the board is automatic and withhold rewards.");
                var beforePause = board.Capture();
                battleClock = Control<RectTransform>("Player Career Chess Viewport").GetComponents<MonoBehaviour>()
                    .Single(component => component.GetType().Name == "LegacyCareerChessViewDriver");
                battleClock.enabled = false;
                yield return null;
                PointerClick("Player Career Chess Roster");
                Require(Control<Text>("Career Combatant Identity").text.StartsWith("Allies · ") &&
                    Control<Button>("Show Career Combatant Base").IsInteractable(),
                    "The original combatants trigger must open battle stats for the first allied hero.");
                yield return null;
                PointerClick("Back from Career Hero Catalog");
                yield return null;
                PointerClick("Player Career Chess Overview");
                battleClock.enabled = true;
                Require(Control<Text>("Player Career Chess Milestones").text.StartsWith("Level milestones") &&
                    Control<Button>("Switch Player Career Chess Team").GetComponentInChildren<Text>().text == "Switch team" &&
                    !host.GetComponentsInChildren<Button>().Any(item => item.name == "Player Career Chess Current Hero"),
                    "Quick play must open the first allied hero without offering a manual actor.");
                foreach (var update in CheckBattleProfile())
                    yield return update;
                yield return null;
                PointerClick("Toggle Chess Hero Pool");
                Require(Control<Text>("Chess Pool Page").text.StartsWith("Top skills by star rating") &&
                    !Control<Button>("Chess Pool Row 0").IsInteractable() &&
                    Control<Button>("Chess Pool Row 0").transform.Find("Skill/Name").GetComponent<Text>().text.Contains("★") &&
                    !host.GetComponentsInChildren<Text>().Any(item => item.name == "Player Career Chess Milestones"),
                    "Live matches show the top skill per hero without opening ladder-only details.");
                var combatants = ReadRegionalCup(chessView, "roster");
                Require((bool)InvokeRegionalCup(combatants, "Shortcut", KeyCode.Space) &&
                    Control<Text>("Chess Pool Page").text.StartsWith("Owned match talents  1/") &&
                    Control<Button>("Toggle Chess Talents").GetComponentInChildren<Text>().text == "Back to details",
                    "Space must switch from the hero pool to owned talents.");
                var firstFighter = beforePause.Pieces[0];
                var prepared = RegionalCupItems(InvokeRegionalCup(CurrentCareer(), "PracticeOwnedTalents",
                    firstFighter.Side, firstFighter.Participant.Position));
                var firstTalent = Control<RectTransform>("Chess Talent Row 0");
                Require(firstTalent.Find("Name").GetComponent<Text>().text.StartsWith((string)ReadRegionalCup(prepared[0], "DisplayName")) &&
                    firstTalent.Find("Desc").GetComponent<Text>().text.Contains(" spirit"),
                    "Match talent names and spirit costs must agree with the pre-match roster.");
                string talentList = Control<Text>("Chess Pool Page").text;
                string talentCost = firstTalent.Find("Desc").GetComponent<Text>().text;
                var talentPointer = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(firstTalent.gameObject, talentPointer, ExecuteEvents.pointerEnterHandler);
                Require(firstTalent.Find("Desc").GetComponent<Text>().text != talentCost,
                    "Hover must reveal the first effect before selection.");
                ExecuteEvents.Execute(firstTalent.gameObject, talentPointer, ExecuteEvents.pointerExitHandler);
                Require(firstTalent.Find("Desc").GetComponent<Text>().text == talentCost,
                    "Leaving the row must restore the spirit cost.");
                yield return null;
                PointerClick("Chess Talent Row 0");
                InvokeRegionalCup(chessView, "Tick", 15f);
                Require(Control<Text>("Chess Pool Page").text.StartsWith((string)ReadRegionalCup(prepared[0], "DisplayName")) &&
                    Control<Button>("Toggle Chess Talents").GetComponentInChildren<Text>().text == "Back to talents" &&
                    firstTalent.Find("Desc").GetComponent<Text>().text != talentCost &&
                    board.Capture().Turn == beforePause.Turn, "Effect inspection must pause quick resolution.");
                yield return null;
                PointerClick("Toggle Chess Talents");
                Require(Control<Text>("Chess Pool Page").text == talentList &&
                    firstTalent.Find("Desc").GetComponent<Text>().text == talentCost &&
                    firstTalent.GetComponent<Button>().interactable, "Back must restore the same selectable talent page.");
                InvokeRegionalCup(chessView, "Tick", 15f);
                Require((bool)InvokeRegionalCup(combatants, "Shortcut", KeyCode.Space) &&
                    Control<Text>("Chess Pool Page").text.StartsWith("Top skills by star rating"),
                    "Space must also restore the hero pool during quick resolution.");
                yield return null;
                PointerClick("Switch Player Career Chess Team");
                Require(Control<Text>("Chess Pool Page").text.StartsWith("Top skills by star rating  1/") &&
                    board.Capture().Turn == beforePause.Turn, "The opponent pool must open on page one while paused.");
                yield return null;
                PointerClick("Switch Player Career Chess Team");
                yield return null;
                PointerClick("Toggle Chess Hero Pool");
                Require(Control<Text>("Player Career Chess Milestones").text.StartsWith("Level milestones"),
                    "Closing the hero pool must restore hero details.");
                Require((bool)InvokeRegionalCup(combatants, "Shortcut", KeyCode.T) &&
                    (bool)InvokeRegionalCup(combatants, "Shortcut", KeyCode.Q),
                    "The displayed T and Q shortcuts must switch tabs and teams.");
                InvokeRegionalCup(chessView, "Tick", 15f);
                Require(Control<Text>("Player Career Chess Attributes").text.StartsWith(
                    battleResult.Find("Top/clubicon2/name").GetComponent<Text>().text + " · "),
                    "The team shortcut must select the first opponent.");
                yield return null;
                PointerClick($"Player Career Chess Participant {eventInput.Blue.Count}");
                Require(Control<Text>("Player Career Chess Paused").text == "Encounter paused" &&
                    Control<Text>("Player Career Chess Totals").text.Contains("Damage dealt") &&
                    board.Capture().Turn == beforePause.Turn &&
                    board.Capture().Pieces.Select(piece => piece.ActionValue).SequenceEqual(
                        beforePause.Pieces.Select(piece => piece.ActionValue)) &&
                    (int)ReadRegionalCup(practiceStart, "TickCount") == encounterTick,
                    "Inspecting the other side must freeze the real automatic board and the map.");
                yield return null;
                PointerClick("Toggle Player Career Chess Hero");
                var inspected = beforePause.Pieces[eventInput.Blue.Count];
                int gold = Mathf.FloorToInt(inspected.Participant.Combat.EntryGold);
                Require(Control<Text>("Player Career Chess Milestones").text.Contains($"Level milestones · Lv. {inspected.HeroLevel}") &&
                    Control<Text>("Player Career Chess Economy").text.StartsWith($"Match gold {gold} · Milestones") &&
                    Control<Button>("Player Career Chess Ally").GetComponentInChildren<Text>().text.StartsWith("Ally · "),
                    "The enemy's hero sheet must show career milestones and map gold, not just encounter gains.");
                yield return null;
                PointerClick("Toggle Player Career Chess Gold");
                Require(Control<Text>("Player Career Chess Milestones").text.StartsWith("Gold bonuses\n") &&
                    Control<Text>("Player Career Chess Economy").text.StartsWith($"Match gold {gold} · Milestones") &&
                    Control<Button>("Toggle Player Career Chess Gold").GetComponentInChildren<Text>().text == "Level bonuses",
                    "Inspecting the opposing economy must keep the same balance and allow a return to levels.");
                yield return null;
                PointerClick("Toggle Player Career Chess Gold");
                yield return null;
                PointerClick("Player Career Chess Participant 0");
                InvokeRegionalCup(chessView, "Tick", 15f);
                Require(Control<Text>("Player Career Chess Milestones").text.Contains("Level milestones") &&
                    board.Capture().Turn == beforePause.Turn && (int)ReadRegionalCup(practiceStart, "TickCount") == encounterTick,
                    "Changing sides must keep the hero sheet open and both clocks paused.");
                yield return null;
                PointerClick("Toggle Player Career Chess Hero");
                Require(Control<Text>("Player Career Chess Totals").text.Contains("Damage dealt"),
                    "Combat stats must return without leaving the paused roster.");
                InvokeRegionalCup(careerView, "ExitPracticeMatch");
                Require(!host.GetComponentsInChildren<Text>().Any(item => item.name == "Player Career Chess Paused") &&
                    ReferenceEquals(ReadRegionalCup(careerView, "practiceBoard"), board),
                    "Escape from details must return to the same encounter.");
                Require(!host.GetComponentsInChildren<Button>().Any(item => item.name == "Player Career Chess Retreat"),
                    "The player cannot concede an automatic encounter.");
                for (int i = 0; i < 2000 && board.Outcome == null; i++)
                    InvokeRegionalCup(chessView, "Tick", .016f);
                Require(!battleResult.Find("DeepBlackBg").gameObject.activeSelf &&
                    battleResult.Find("Content").gameObject.activeInHierarchy &&
                    battleResult.Find("Warning/Warning (1)").GetComponent<Text>().text ==
                        (eventInput.Blue.Any(actor => actor.MemberId == 0)
                            ? "Auto-resolved · Outside your tactical focus period"
                            : "Auto-resolved · Your player was not in this encounter") &&
                    battleResult.Find("Top/clubicon1/logo").GetComponent<Image>().sprite != null &&
                    battleResult.Find("Top/clubicon2/logo").GetComponent<Image>().sprite != null &&
                    (int)ReadRegionalCup(practiceStart, "TickCount") == encounterTick &&
                    File.ReadAllText(playerFile) == readyCheckpoint,
                    "The original result must show the correct reason and teams before the map receives rewards.");
                Require(board.Outcome != null && board.Outcome.Participants.Any(actor => actor.DamageDealt > 0f),
                    "The real event must earn a chess outcome from actual damage.");
                string resultText = Control<Text>("Player Career Chess Turn").text;
                Require((resultText.EndsWith(" wins") || resultText == "Encounter over") &&
                    Control<Button>("Finish Player Career Chess Encounter").GetComponentInChildren<Text>().text == "Back to match",
                    "The completed English encounter must expose a translated result and return action.");
                yield return null;
                foreach (var update in CheckEncounterResults())
                    yield return update;
                yield return null;
                PointerClick("Finish Player Career Chess Encounter");
                Require(ReadRegionalCup(practiceStart, "PendingEncounter") == null &&
                    File.ReadAllText(playerFile) == readyCheckpoint,
                    "Accepting the board result must resume the map without completing the entire practice checkpoint.");
                var mapAfterBattle = (LegacyMobaBattlefield)ReadRegionalCup(practiceStart, "Battlefield");
                foreach (var result in board.Outcome.Participants)
                {
                    var hero = (LegacyMobaHeroActor)mapAfterBattle.GetPlayers(result.Side)[result.Position];
                    Require(hero.Spirit == result.Spirit && hero.Stress == result.Stress,
                        "The map must receive the final values shown in the encounter results.");
                }
                Require(!(bool)InvokeRegionalCup(practiceStart, "TryApplyChessOutcome", board.Outcome),
                    "The displayed encounter must not grant a second award.");
                InvokeRegionalCup(careerView, "AdvancePracticeMatch", .5f);
                Require((int)ReadRegionalCup(practiceStart, "TickCount") > encounterTick,
                    "The same map must advance after writing back the actual board outcome.");
                foreach (var update in CheckManualRetreat())
                    yield return update;
                host.enabled = wasEnabled;
                var manualDraft = CheckManualDraftTurn();
                while (manualDraft.MoveNext())
                    yield return null;
                foreach (var update in CheckLadderMenuResume())
                    yield return update;
                Debug.Log($"Standalone career Play Mode passed: original preparation and loading, live map event at tick {encounterTick}, chess and return to practice.");

                IEnumerator CheckManualDraftTurn()
                {
                    File.WriteAllText(playerFile, LadderEveningFixture());
                    PlayerPrefs.SetInt(languageKey, 1);
                    ReopenStory();
                    Click("Open Player Career Evening Coach");
                    Click("Player Career Coach Choice 3");
                    for (int line = 0; line < 10 && host.GetComponentsInChildren<Button>()
                        .Any(item => item.name == "Advance Player Career Coach Dialogue"); line++)
                        Click("Advance Player Career Coach Dialogue");
                    Click("Select Player Career Evening Opponent 103");
                    Click("Confirm Player Career Evening Opponent");
                    Click("Confirm Player Career Practice Lineup");
                    if (Control<Button>("Set Player Career Draft Hand").IsInteractable())
                        Click("Set Player Career Draft Hand");
                    Click("Proceed to Player Career Draft Tutorial");
                    if (!(bool)ReadRegionalCup(CurrentCareer(), "PracticeDraftStarted"))
                        Click("Skip Player Career Draft Tutorial");
                    yield return null;
                    string before = File.ReadAllText(playerFile);
                    yield return null;
                    PointerClick("Open Player Career Draft Details");
                    var frame = Control<RectTransform>("UICareerBanPickDetail");
                    Require(!frame.Find("Top/BanBlue/BanHero1/Hero/Icon").gameObject.activeInHierarchy &&
                        !frame.Find("Center/Red/Player/CurrentRed/Hero/Hero").gameObject.activeInHierarchy &&
                        !host.GetComponentsInChildren<Button>().Any(item => item.name == "Draft Detail BtnConfirm"),
                        "A new manual draft must not show placeholders as real bans or picks.");
                    var hoverCard = Control<Button>("Draft Detail Red Hero 1");
                    var hoverInput = new PointerEventData(EventSystem.current);
                    ExecuteEvents.Execute(hoverCard.gameObject, hoverInput, ExecuteEvents.pointerEnterHandler);
                    var draftHint = frame.Find("UICareerChampionWindow");
                    Require(draftHint != null && draftHint.gameObject.activeInHierarchy &&
                        !draftHint.GetComponent<CanvasGroup>().blocksRaycasts &&
                        draftHint.Find("Icon").GetComponent<Image>().sprite == hoverCard.transform.Find("Icon").GetComponent<Image>().sprite &&
                        draftHint.Find("bg/Move/Text (1)").GetComponent<Text>().text == "Movement" &&
                        draftHint.Find("bg/OutPut/Text (1)").GetComponent<Text>().text == "Range" &&
                        !host.GetComponentsInChildren<Button>().Any(item => item.name == "Draft Detail BtnConfirm") &&
                        File.ReadAllText(playerFile) == before && Turn() == 0,
                        "Hover shows the red hero without previewing or saving a blue ban.");
                    ExecuteEvents.Execute(hoverCard.gameObject, hoverInput, ExecuteEvents.pointerExitHandler);
                    Require(!draftHint.gameObject.activeSelf, "Leaving the hero must close its hint.");
                    yield return null;
                    PointerClick("Draft Detail Red Hero 1");
                    var ban = frame.Find("Top/Current/Ban/Champion").GetComponent<Image>();
                    Control<Button>("BtnStep").onClick.Invoke();
                    Require(ban.gameObject.activeInHierarchy && ban.sprite != null &&
                        ban.sprite == Control<Button>("Draft Detail Red Hero 1").transform.Find("Icon").GetComponent<Image>().sprite &&
                        File.ReadAllText(playerFile) == before && Turn() == 0, "Red pool selection must only preview the blue ban.");
                    yield return null;
                    PointerClick("Draft Detail BtnDetail");
                    yield return null;
                    PointerClick("Next Career Catalog Hero");
                    yield return null;
                    PointerClick("Back from Career Hero Catalog");
                    using (File.Open(playerFile + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                    {
                        yield return null;
                        PointerClick("Draft Detail BtnConfirm");
                        Require(Control<Text>("Draft Detail Status").text.Contains("Draft not saved") &&
                            Turn() == 0 && File.ReadAllText(playerFile) == before,
                            "Failed confirmation must keep the pending hero and the same turn.");
                    }
                    yield return null;
                    PointerClick("Draft Detail BtnConfirm");
                    Require(Turn() == 1 && Decisions().Single() == "True:0:0:1" && !frame.gameObject.activeInHierarchy,
                        "Retry must lock only the previewed ban once.");
                    PlayerPrefs.SetInt(languageKey, 0);
                    ReopenStory();
                    double deadline = EditorApplication.timeSinceStartup + 10;
                    while (Turn() < 2 && EditorApplication.timeSinceStartup < deadline)
                        yield return null;
                    Require(Turn() == 2 && Decisions()[0] == "True:0:0:1", "Reload must keep the blue ban and resume the AI.");
                    yield return null;
                    PointerClick("Open Player Career Draft Details");
                    var lockedHero = Control<Button>("Draft Detail Blue Hero 1");
                    ExecuteEvents.Execute(lockedHero.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                    Require(Control<RectTransform>("UICareerChampionWindow").Find("Name").GetComponent<Text>().text == "克里夫",
                        "A locked hero remains inspectable in Chinese after reload.");
                    yield return null;
                    PointerClick("Draft Detail Blue Hero 1");
                    Require(Control<Text>("Draft Detail Status").text.Contains("已禁用") &&
                        !host.GetComponentsInChildren<Button>().Any(item => item.name == "Draft Detail BtnConfirm"),
                        "The restored ban remains locked in the other pool.");
                    yield return null;
                    PointerClick("Draft Detail BtnBack");

                    var firstPair = Decisions();
                    var step = Control<Button>("BtnStep").transform;
                    Require(step.Find("Image").GetComponent<Image>().sprite.name == "enter" &&
                        step.Find("Text (1)").GetComponent<Text>().text == "自动完成禁选" &&
                        Control<Toggle>("Hand").isOn, "The live draft must expose the original mode and Return controls.");
                    before = File.ReadAllText(playerFile);
                    using (File.Open(playerFile + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                    {
                        Pointer<Toggle>("FullAuto");
                        Require(Control<Toggle>("Hand").isOn && !Control<Toggle>("FullAuto").isOn &&
                            File.ReadAllText(playerFile) == before && Turn() == 2,
                            "A locked slot must roll back the mode and preserve both bans.");
                    }
                    Pointer<Toggle>("FullAuto");
                    PlayerPrefs.SetInt(languageKey, 1);
                    ReopenStory();
                    Require(Control<Toggle>("FullAuto").isOn && Turn() == 2 && Decisions().SequenceEqual(firstPair) &&
                        Control<Button>("BtnStep").GetComponentInChildren<Text>().text == "Auto-finish draft" &&
                        ReadRegionalCup(CurrentCareer(), "PreferredDraftMode").ToString() == "Hand",
                        "Reload must resume the live mode without replacing preferences or rerolling earlier turns.");
                    deadline = EditorApplication.timeSinceStartup + 20;
                    while (Turn() < 6 && EditorApplication.timeSinceStartup < deadline)
                        yield return null;
                    Pointer<Toggle>("Hand");
                    Require(Turn() == 6 && (bool)ReadRegionalCup(CurrentCareer(), "PracticeDraftNeedsInput"),
                        "Taking control at the first pick must stop automatic play.");
                    int chosen = Enumerable.Range(1, 30).First(id => (bool)InvokeRegionalCup(CurrentCareer(), "CanLockPracticeHero", id));
                    yield return null;
                    PointerClick("Open Player Career Draft Details");
                    Click($"Draft Detail Blue Hero {chosen}");
                    yield return null;
                    PointerClick("Draft Detail BtnConfirm");
                    Require(Turn() == 7 && Decisions()[6] == $"False:0:0:{chosen}", "The first blue pick must be manual.");
                    before = File.ReadAllText(playerFile);
                    using (File.Open(playerFile + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                    {
                        deadline = EditorApplication.timeSinceStartup + 5;
                        while (Control<Button>("BtnStep").GetComponentInChildren<Text>().text != "Retry turn" &&
                            EditorApplication.timeSinceStartup < deadline)
                            yield return null;
                        Require(Turn() == 7 && File.ReadAllText(playerFile) == before &&
                            Control<Button>("BtnStep").GetComponentInChildren<Text>().text == "Retry turn",
                            "A failed automatic red pick must offer a single-turn retry.");
                    }
                    yield return null;
                    PointerClick("BtnStep");
                    Require(Turn() == 8 && Control<Toggle>("Hand").isOn, "Retry must preserve manual control.");
                    deadline = EditorApplication.timeSinceStartup + 5;
                    while (Turn() < 9 && EditorApplication.timeSinceStartup < deadline)
                        yield return null;
                    var partial = Decisions();
                    before = File.ReadAllText(playerFile);
                    using (File.Open(playerFile + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                    {
                        yield return null;
                        PointerClick("BtnStep");
                        Require(Turn() == 9 && Decisions().SequenceEqual(partial) && Control<Toggle>("Hand").isOn &&
                            File.ReadAllText(playerFile) == before, "A failed auto-finish must not commit partial AI choices.");
                    }
                    yield return null;
                    var mixedDraftView = ReadRegionalCup(host, "playerCareer");
                    var draftPlayback = ReadRegionalCup(ReadRegionalCup(mixedDraftView, "draft"), "playback");
                    Require((bool)InvokeRegionalCup(draftPlayback, "CaptureReturn"), "Return must finish the live draft.");
                    InvokeRegionalCup(mixedDraftView, "ConfirmPreparationFromKeyboard");
                    Require((bool)ReadRegionalCup(CurrentCareer(), "AwaitingDraftConfirmation") &&
                        !(bool)InvokeRegionalCup(draftPlayback, "TakeReturn"),
                        "One Return press must finish the picks without also leaving the completed board.");
                    var finished = Decisions();
                    Require(Turn() == 16 && finished.Take(9).SequenceEqual(partial) && finished.Take(2).SequenceEqual(firstPair) &&
                        finished.Select(item => item.Split(':')[3]).Distinct().Count() == 16 &&
                        !(bool)InvokeRegionalCup(CurrentCareer(), "FinishPracticeDraft"),
                        "Auto-finish must only fill unused slots, enter duties once and preserve every committed choice.");
                    LegacyPlayerCareerDraftModeValidation.CheckMixedDraftSave(playerFile);
                    before = File.ReadAllText(playerFile);
                    PlayerPrefs.SetInt(languageKey, 0);
                    ReopenStory();
                    yield return null;
                    Require((bool)ReadRegionalCup(CurrentCareer(), "AwaitingDraftConfirmation") &&
                        File.ReadAllText(playerFile) == before, "Mixed-mode draft review must survive reopening.");
                    PointerClick("Confirm Player Career Draft");
                    yield return null;
                    before = File.ReadAllText(playerFile);
                    PointerClick("Player Career Preparation Tab BP");
                    Require(Decisions().SequenceEqual(finished) && BlueHero(0) == chosen &&
                        !host.GetComponentsInChildren<Button>().Any(button => button.name == "BtnStep") &&
                        File.ReadAllText(playerFile) == before, "Review must restore the mixed draft without exposing live controls.");
                    yield return null;
                    PointerClick("Return to Player Career Preparation");
                }

                IEnumerable CheckLadderMenuResume()
                {
                    // Only this validation's temporary career slot is used. After leaving the board
                    // go through the visible Continue button; calling Show here would mask a blank screen.
                    string Warning() => Control<RectTransform>("Career Ladder Save Dialogue")
                        .Find("SubtitlesGroup/Speech").GetComponent<Text>().text;
                    File.WriteAllText(playerFile, LadderEveningFixture());
                    PlayerPrefs.SetInt(languageKey, 0);
                    ReopenStory();
                    int staminaBefore = Stamina();
                    Click("Open Player Career Evening Coach");
                    Click("Player Career Coach Choice 2");
                    Click("Advance Player Career Coach Dialogue");
                    Click("Start Player Career Ladder");
                    Click("Select Player Career Ladder Hero 1");
                    using (File.Open(playerFile + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                    {
                        Click("Confirm Player Career Ladder Hero");
                        Require(Warning().Contains("所选英雄"),
                            "The save warning must identify the failed hero selection.");
                        yield return null;
                        PointerClick("Cancel Player Career Ladder Save");
                    }
                    Click("Confirm Player Career Ladder Hero");
                    string offer = File.ReadAllText(playerFile);
                    string otherSlot = Path.Combine(directory, "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json");
                    File.WriteAllText(otherSlot, LadderEveningFixture());
                    File.SetLastWriteTimeUtc(otherSlot, File.GetLastWriteTimeUtc(playerFile).AddMinutes(1));
                    yield return null;
                    PointerClick("Return From Saved Ladder");
                    Require(Control<Button>("Continue Player Career").GetComponentInChildren<Text>().text == "继续 · 天梯待选指挥",
                        "Continue must stay on the offer even when another slot is newer.");
                    Click("Open Player Career Saves");
                    Require(!SlotLabel(0, "Mod").gameObject.activeSelf &&
                        SlotLabel(1, "Mod").gameObject.activeSelf && SlotLabel(1, "Mod").text == "天梯待选指挥",
                        "The list must retain chronological order and identify the saved ladder stage.");
                    Click("Cancel Player Career Title Load");
                    Require(Control<Button>("Continue Player Career").GetComponentInChildren<Text>().text == "继续 · 天梯待选指挥" &&
                        File.ReadAllText(playerFile) == offer,
                        "Returning from the list must preserve the pending ladder slot without touching the file.");
                    PlayerPrefs.SetInt(languageKey, 1);
                    Click("Continue Player Career");
                    Require(Control<Button>("Return From Saved Ladder").GetComponentInChildren<Text>().text == "Saved · Career menu" &&
                        File.ReadAllText(playerFile) == offer && Stamina() == staminaBefore,
                        "The saved offer must reopen in English before the battle starts.");
                    using (File.Open(playerFile + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None))
                    {
                        Click("Player Career Ladder Control Automatic");
                        Require(Warning().Contains("control choice") &&
                            File.ReadAllText(playerFile) == offer, "A locked offer must remain unchanged.");
                    }
                    yield return null;
                    PointerClick("Retry Player Career Ladder Save");
                    battleClock = Control<Button>("Save Automatic Ladder Progress").transform.parent
                        .GetComponents<MonoBehaviour>().Single(component => component.GetType().Name == "LegacyCareerChessViewDriver");
                    battleClock.enabled = false;
                    yield return null;
                    PointerClick("Save Automatic Ladder Progress");
                    battleClock.enabled = true;
                    string saved = File.ReadAllText(playerFile);
                    Require(saved != offer && Control<Button>("Continue Player Career").IsInteractable() &&
                        Control<Button>("Continue Player Career").GetComponentInChildren<Text>().text == "Continue · Ladder battle",
                        "Saving an in-progress battle must return to a usable career menu.");
                    Click("Continue Player Career");
                    var quickOverlay = Control<Button>("Save Automatic Ladder Progress").transform.parent.Find("DeepBlackBg");
                    Require(quickOverlay.gameObject.activeInHierarchy &&
                        quickOverlay.Find("Content/Text").GetComponent<Text>().text == "Ladder match in progress…" &&
                        !quickOverlay.Find("Content/Warning").gameObject.activeSelf &&
                        Control<Button>("Save Automatic Ladder Progress").IsInteractable() &&
                        File.ReadAllText(playerFile) == saved && Stamina() == staminaBefore,
                        "Continue must restore autoplay without spending stamina early.");
                    Click("Save Automatic Ladder Progress");
                    InvokeRegionalCup(careerView, "Show");
                    Click("Continue Player Career");
                    Require(!(bool)ReadRegionalCup(CurrentCareer(), "HasPendingLadder"),
                        "A fresh menu must still continue the most recently modified career.");
                }

                string WithoutHero(string item) => item.Substring(0, item.LastIndexOf(':'));

                IEnumerator CheckEncounterComparison()
                {
                    var pending = ReadRegionalCup(practiceStart, "PendingEncounter");
                    foreach (var (side, players) in new[] { (0, eventInput.Blue), (1, eventInput.Red) })
                    {
                        var last = players[players.Count - 1];
                        yield return null;
                        PointerClick($"Participant {side + 1}-{last.Position + 1}");
                        yield return null;
                        var identity = Control<Text>("Career Combatant Identity");
                        string selected = identity.text;
                        Require(selected.StartsWith(side == 0 ? "Allies · " : "Enemies · ") &&
                            selected.EndsWith($"Lv. {last.Combat.HeroLevel} · Match gold {Mathf.FloorToInt(last.Combat.EntryGold)}") &&
                            !host.GetComponentsInChildren<Button>().Any(b => b.name == "Show Career Combatant Battle") &&
                            !host.GetComponentsInChildren<RectTransform>().Any(t => t.name == "DetailPanel" &&
                                t.parent.name == "Champion Battle"), "Before deployment only the base sheet is available.");
                        if (players.Count > 1)
                        {
                            yield return null;
                            PointerClick("Next Career Catalog Hero");
                            Require(identity.text != selected, "Last participant must wrap to the first ally.");
                            yield return null;
                            PointerClick("Previous Career Catalog Hero");
                            Require(identity.text == selected, "Reverse paging must return to the clicked participant.");
                        }
                        else
                            Require(!host.GetComponentsInChildren<Button>().Any(b => b.name == "Next Career Catalog Hero"),
                                "Single-player sides must hide both arrows.");
                        InvokeRegionalCup(careerView, "AdvancePracticeMatch", 12f);
                        Require(ReadRegionalCup(practiceStart, "pendingBoard") == null &&
                            (int)ReadRegionalCup(practiceStart, "TickCount") == encounterTick,
                            "Browsing champions must not create a board or advance the map.");
                        yield return null;
                        PointerClick("Back from Career Hero Catalog");
                        Require(encounter.gameObject.activeInHierarchy, "Back from the card must restore the encounter.");
                        yield return null;
                        PointerClick($"Participant {side + 1}-{last.Position + 1}");
                        yield return null;
                        PointerClick("Compare Career Combatant");
                        string team = Control<Text>($"Encounter Team {side}").text;
                        string other = Control<Text>($"Encounter Member {1 - side}").text;
                        string decision = Control<Text>("Encounter Decision").text;
                        Require(decision.Contains("tower") == eventInput.DefenderHasTower &&
                            (!eventInput.DefenderHasTower || decision.StartsWith(canWithdraw ? "Enemy tower" : "Allied tower")) &&
                            decision.Contains(canWithdraw ? "without combat rewards" : "cannot retreat"),
                            "The prompt must describe the defending tower and the actual pre-battle choice.");
                        Require(team.EndsWith($"{players.Count}/{players.Count}") &&
                            Control<Text>($"Encounter Stats {side}").text.StartsWith(
                                $"HP {Mathf.CeilToInt(last.Health)}/{Mathf.CeilToInt(last.Combat.MaximumHealth)} · Match gold {Mathf.FloorToInt(last.Combat.EntryGold)}") &&
                            Control<Text>($"Encounter Attack {side}").text.StartsWith("Basic attack · ") &&
                            Control<Button>("Start Career Encounter").GetComponentInChildren<Text>().text == "Auto-resolve",
                            "The selected card must open its own live stats and automatic battle action.");
                        if (players.Count > 1)
                        {
                            yield return null;
                            PointerClick($"Next Encounter Member {side}");
                            Require(Control<Text>($"Encounter Team {side}").text.EndsWith($"1/{players.Count}") &&
                                Control<Text>($"Encounter Member {1 - side}").text == other, "Only the selected side may wrap.");
                            yield return null;
                            PointerClick($"Previous Encounter Member {side}");
                            Require(Control<Text>($"Encounter Team {side}").text == team, "Previous must restore the last member.");
                        }
                        InvokeRegionalCup(careerView, "AdvancePracticeMatch", 12f);
                        if (side == 0)
                            InvokeRegionalCup(careerView, "ExitPracticeMatch");
                        else
                        {
                            yield return null;
                            PointerClick("Close Career Encounter Comparison");
                        }
                        Require(encounter.gameObject.activeInHierarchy && ReferenceEquals(pending, ReadRegionalCup(practiceStart, "PendingEncounter")) &&
                            ReadRegionalCup(practiceStart, "pendingBoard") == null &&
                            (int)ReadRegionalCup(practiceStart, "TickCount") == encounterTick &&
                            File.ReadAllText(playerFile) == readyCheckpoint, "Inspection must preserve the prompt, map clock and save.");
                    }
                }

                IEnumerable CheckBattleProfile()
                {
                    var rosterView = ReadRegionalCup(chessView, "roster");
                    bool Key(KeyCode key) => (bool)InvokeRegionalCup(rosterView, "Shortcut", key);
                    var piece = beforePause.Pieces[0];
                    yield return null;
                    PointerClick("Player Career Chess Full Profile");
                    var panel = Control<RectTransform>("Champion Battle").Find("DetailPanel");
                    Require(panel.gameObject.activeInHierarchy &&
                        panel.Find("HPText/HP").GetComponent<Text>().text ==
                            $"{Mathf.CeilToInt(piece.Health)}/{Mathf.CeilToInt(piece.MaximumHealth)}" &&
                        panel.Find("ADPText/ADP").GetComponent<Text>().text.Contains("%") &&
                        panel.Find("Buffs").GetComponent<ScrollRect>().vertical &&
                        Control<Button>("Show Career Combatant Base").GetComponentInChildren<Text>().text == "Base stats",
                        "The original live panel needs actual HP, percentage penetration, effects and the base page.");
                    Require(Key(KeyCode.Space) && !panel.gameObject.activeInHierarchy &&
                        Control<Button>("Show Career Combatant Battle").GetComponentInChildren<Text>().text == "Combat stats" &&
                        Key(KeyCode.Q) && Control<Text>("Career Combatant Identity").text.StartsWith("Enemies · "),
                        "Space and Q must switch pages and sides within the paused sheet.");
                    yield return null;
                    PointerClick("Show Career Combatant Battle");
                    InvokeRegionalCup(chessView, "Tick", 12f);
                    Require(panel.gameObject.activeInHierarchy && board.Capture().Turn == beforePause.Turn &&
                        board.Outcome == null && File.ReadAllText(playerFile) == readyCheckpoint,
                        "Inspecting the opponent must suspend quick resolution without writing the career slot.");
                    Require(Control<Button>("Inspect Career Combatant").GetComponentInChildren<Text>().text == "Player profile" &&
                        Key(KeyCode.T), "The board T action must open the player, not the pre-battle comparison.");
                    var profile = Control<RectTransform>("Chess Player Profile");
                    string ReadLabel(string path) => profile.Find(path).GetComponent<Text>().text;
                    var rival = beforePause.Pieces[eventInput.Blue.Count];
                    Require(ReadLabel("RolePanel/Level") == rival.Participant.Combat.RoleLevel.ToString() &&
                        ReadLabel("RolePanel/Exp").EndsWith(" EXP") &&
                        ReadLabel("AbilityPanel/Ability/txt_abilityName1").StartsWith("Laning(") &&
                        ReadLabel("AbilityPanel/SpiritLimit/SpiritLimit") == $"{rival.Spirit:0.#}/" &&
                        !profile.GetComponentsInChildren<Button>().Any(item => item.name == "Open Career Member Bag") &&
                        profile.Find("HeroPanel/Scroll").GetComponent<ScrollRect>().vertical,
                        "The player sheet needs role XP, ability, live spirit and a scrollable pool without food access.");
                    yield return null;
                    PointerClick("Show Chess Player Talents");
                    Require(profile.Find("TelentPanel").gameObject.activeInHierarchy &&
                        !host.GetComponentsInChildren<Button>().Any(item => item.name == "Aim Chess Player Talent"),
                        "Automatic play must never offer a manual cast.");
                    yield return null;
                    PointerClick("Switch Chess Player Team");
                    Require(ReadLabel("RolePanel/Player Career Coach Scout Club") == (string)ReadRegionalCup(CurrentCareer(), "TeamName") &&
                        profile.Find("TelentPanel").gameObject.activeInHierarchy && Key(KeyCode.Space),
                        "Switch teams on the same tab and restore the hero pool.");
                    if (eventInput.Blue.Count > 1)
                    {
                        yield return null;
                        PointerClick("Previous Chess Player");
                        Require(ReadLabel("BottomBar/BtnChangeMember/Text (1)") == $"Player {eventInput.Blue.Count}/{eventInput.Blue.Count}",
                            "Previous must wrap within the encounter side.");
                        yield return null;
                        PointerClick("Next Chess Player");
                    }
                    yield return null;
                    PointerClick("Show Chess Player Hero");
                    Require(Control<Text>("Career Combatant Identity").text.StartsWith("Allies · ") &&
                        board.Capture().Turn == beforePause.Turn && File.ReadAllText(playerFile) == readyCheckpoint,
                        "Switching back to the hero must keep the selected player, clock and save.");
                    InvokeRegionalCup(careerView, "ExitPracticeMatch");
                    Require(Control<Text>("Player Career Chess Milestones").text.StartsWith("Level milestones"),
                        "Escape must restore the previous roster tab, not resume the board.");
                }

                IEnumerable CheckEncounterResults()
                {
                    var outcome = board.Outcome;
                    var finalFrame = board.Capture();
                    for (int i = 0; i < outcome.Participants.Count; i++)
                    {
                        var card = Control<Button>($"Player Career Chess Result {i}").transform;
                        var summary = card.Find("Summary").GetComponent<Text>().text;
                        var start = finalFrame.Pieces[i].Participant;
                        var end = outcome.Participants[i];
                        var body = card.Find("Content");
                        var face = body.Find("PlayerInfo/Icon").GetComponent<Image>();
                        Require(body.Find("TextExp").GetComponent<Text>().text == "XP" &&
                            body.Find("TextEco").GetComponent<Text>().text == "Gold" &&
                            body.Find("Exp").GetComponent<Text>().text == Mathf.FloorToInt(end.Experience).ToString() &&
                            body.Find("Eco").GetComponent<Text>().text == Mathf.FloorToInt(end.Gold).ToString() &&
                            body.Find("PlayerInfo/lv/lv").GetComponent<Text>().text == finalFrame.Pieces[i].HeroLevel.ToString() &&
                            body.Find("PlayerInfo/champion").GetComponent<Image>().sprite != null && face.sprite != null &&
                            (face.material == Resources.Load<Material>("UI/UIGray")) == !end.IsAlive &&
                            card.Find("Spirit").GetComponent<Text>().text.StartsWith($"Spirit {start.Spirit:0.#} → {end.Spirit:0.#}") &&
                            card.Find("Stress").GetComponent<Text>().text.StartsWith($"Stress {start.Stress:0.#} → {end.Stress:0.#}") &&
                            (end.IsAlive || summary.Contains("Defeated")), "Each result must show the actual participant's capped values.");
                    }
                    yield return null;
                    foreach (var frame in LegacyCareerChessViewValidation.WaitForResultRows(host.transform))
                        yield return frame;
                    PointerClick($"Player Career Chess Result {eventInput.Blue.Count}");
                    Require(Control<Text>("Player Career Chess Paused").text == "Encounter details" &&
                        !Control<Button>("Finish Player Career Chess Encounter").IsInteractable(),
                        "Inspecting a result must block the map return behind it.");
                    Require(Control<Text>("Player Career Chess Totals").text.Contains(
                        $"Gold earned +{Mathf.FloorToInt(outcome.Participants[eventInput.Blue.Count].Gold)}\n"),
                        "Encounter earnings must round down exactly as they do on the result card.");
                    yield return null;
                    PointerClick("Player Career Chess Full Profile");
                    var redPiece = finalFrame.Pieces[eventInput.Blue.Count];
                    int matchGold = Mathf.FloorToInt(redPiece.Participant.Combat.EntryGold + outcome.Participants[eventInput.Blue.Count].Gold);
                    Require(Control<Text>("Career Combatant Identity").text.EndsWith($"Lv. {redPiece.HeroLevel} · Match gold {matchGold}" +
                            (redPiece.IsAlive ? "" : " · Defeated")) &&
                        ReferenceEquals(board.Outcome, outcome), "The sheet must include earned gold exactly once.");
                    yield return null;
                    PointerClick("Inspect Career Combatant");
                    var profile = Control<RectTransform>("Chess Player Profile");
                    var final = outcome.Participants[eventInput.Blue.Count];
                    Require(profile.Find("AbilityPanel/StressLimit/StressLimit").GetComponent<Text>().text == $"{final.Stress:0.#}/" &&
                        profile.Find("AbilityPanel/SpiritLimit/SpiritLimit").GetComponent<Text>().text == $"{final.Spirit:0.#}/",
                        "The result profile must agree with the final capped condition before the map consumes it.");
                    InvokeRegionalCup(careerView, "ExitPracticeMatch");
                    yield return null;
                    PointerClick("Switch Player Career Chess Team");
                    Require(Control<Text>("Player Career Chess Attributes").text.StartsWith(
                        battleResult.Find("Top/clubicon1/name").GetComponent<Text>().text + " · ") &&
                        Control<Button>("Resume Player Career Chess").GetComponentInChildren<Text>().text == "Back to results",
                        "Switching from the red result must select the blue team without losing the return path.");
                    yield return null;
                    PointerClick("Resume Player Career Chess");
                    Require(ReferenceEquals(board.Outcome, outcome) && ReadRegionalCup(practiceStart, "PendingEncounter") != null &&
                        (int)ReadRegionalCup(practiceStart, "TickCount") == encounterTick,
                        "Reviewing either team must keep the same pending outcome until the player returns.");
                }

                IEnumerable CheckManualRetreat()
                {
                    // Reuse the actual HUD after the map has accepted its own board. These isolated
                    // boards exercise the controls without injecting a result into the match.
                    var source = eventInput.Blue.First();
                    var player = new LegacyCareerChessParticipant(source.MemberId, source.HeroId, source.Position,
                        source.DutyValues, source.SkillStars, source.Kills, source.Consciousness, source.Judgement,
                        source.ActionSpeed, source.MoveRange, source.Health, true, source.Combat, 30001, spirit: 50);
                    var rival = eventInput.Red.First();
                    LegacyCareerChessBoard ShowGank(int side)
                    {
                        var battle = new LegacyCareerChessBoard(new LegacyMobaRandom(1729), new LegacyCareerChessEventInput(
                            LegacyCareerChessEventKind.Gank, side, 0, new[] { player }, new[] { rival }));
                        // A single action-clock pass visits blue first. Stop before any AI attack.
                        Require(battle.Advance(1f) && battle.Capture().ActivePiece.Side == 0, "Manual blue action required.");
                        InvokeRegionalCup(chessView, "Show", battle, "Blue", "Red", null, null, null);
                        return battle;
                    }

                    var defense = ShowGank(1);
                    if (host.GetComponentsInChildren<Button>().Any(b => b.name == "Confirm Chess Tutorial"))
                    {
                        // Let the newly enabled overlay enter the canvas raycast order.
                        yield return null;
                        for (int page = 1; page <= 3; page++)
                        {
                            var tutorial = Control<RectTransform>("Original Chess Tutorial");
                            Require(tutorial.Find("UICareerTutorialBattle/Panel" + page).gameObject.activeInHierarchy,
                                $"Expected the original combat guide page {page} before issuing commands.");
                            PointerClick("Confirm Chess Tutorial");
                            yield return null;
                        }
                        Require(!host.GetComponentsInChildren<Button>().Any(b => b.name == "Confirm Chess Tutorial") &&
                            defense.Outcome == null && defense.Capture().ActiveIndex == 0,
                            "The guide must close without spending the opening action.");
                    }
                    const string retreat = "Player Career Chess Retreat";
                    Require(!Control<Button>(retreat).IsInteractable() &&
                        Control<Text>("Player Career Chess Danger Hint").text.Contains("Orange: allied safe zone.") &&
                        Control<Text>(retreat + " Hint").text == "Defenders cannot retreat" && defense.Outcome == null,
                        "The defending side needs a disabled button with a reason.");
                    foreach (var update in CheckManualTargeting(defense))
                        yield return update;
                    foreach (var update in CheckProfileAim())
                        yield return update;
                    foreach (var update in CheckManualTower())
                        yield return update;
                    foreach (var update in CheckManualExit())
                        yield return update;
                    var gank = ShowGank(0);
                    Require(Control<Button>(retreat).GetComponentInChildren<Text>().text == "Retreat" &&
                        Control<Text>("Player Career Chess Danger Hint").text.Contains("Orange: enemy safe zone.") &&
                        Control<Text>(retreat + " Hint").text == "Allies in combat: +20 stress\nEnemies in combat: +20 spirit" &&
                        Control<RectTransform>("Original Chess Actor").Find("spirit").GetComponent<Text>().text == "Spirit",
                        "The manual gank must identify both sides of the retreat cost.");
                    Vector2 target = (Vector2)InvokeRegionalCup(ReadRegionalCup(chessView, "stage"), "Viewport",
                        gank.Capture().Pieces[1].Location, .58f);
                    InvokeRegionalCup(chessView, "OnCellHover", target);
                    var targetCard = Control<RectTransform>("Original Chess Target");
                    var stats = targetCard.Find("Champion/Ability");
                    Require(targetCard.Find("Position").GetComponent<Image>().sprite.name == "bg_7" &&
                        stats.Find("spirit (4)").GetComponent<Text>().text == "Magic resist" &&
                        stats.Find("spirit (5)/value").GetComponent<Text>().text.EndsWith("%") &&
                        stats.Find("spirit (6)/value").GetComponent<Text>().text.EndsWith("%") &&
                        gank.Capture().ActiveIndex == 0,
                        "Inspecting the rival must not change the active player.");
                    yield return null;
                    PointerClick("Player Career Chess Current Hero");
                    Require(Control<Text>("Career Combatant Identity").text.StartsWith("Allies · "),
                        "The current hero trigger must ignore the hovered opponent.");
                    yield return null;
                    PointerClick("Back from Career Hero Catalog");
                    yield return null;
                    PointerClick("Player Career Chess Overview");
                    Require(Control<Text>("Player Career Chess Hero").text.StartsWith("Blue · ") &&
                        Control<Text>("Player Career Chess Milestones").text.StartsWith("Level milestones") &&
                        !host.GetComponentsInChildren<Button>().Any(item => item.name == "Next Player Career Chess Member"),
                        "The active hero shortcut must ignore a hover on the opponent and hide single-member arrows.");
                    Require(!(bool)InvokeRegionalCup(ReadRegionalCup(chessView, "roster"), "Shortcut", KeyCode.LeftArrow),
                        "A hidden single-member arrow must also ignore the key.");
                    yield return null;
                    PointerClick("Switch Player Career Chess Team");
                    Require(Control<Text>("Player Career Chess Hero").text.StartsWith("Red · ") &&
                        Control<Text>("Player Career Chess Milestones").text.StartsWith("Level milestones"),
                        "Switch teams must preserve the hero tab.");
                    yield return null;
                    PointerClick("Resume Player Career Chess");
                    Require(gank.Capture().ActiveIndex == 0 && gank.Outcome == null, "Inspecting a rival must not act.");
                    yield return null;
                    PointerClick(retreat);
                    Require(gank.Outcome is { AttackerEscaped: true, WinnerSide: 1 } &&
                        !battleResult.gameObject.activeInHierarchy && File.ReadAllText(playerFile) == readyCheckpoint,
                        "Retreat resolves immediately, but the result must wait for the pieces to withdraw.");
                    InvokeRegionalCup(chessView, "Tick", 1.6f);
                    Require(gank.Outcome is { AttackerEscaped: true, WinnerSide: 1 } &&
                        battleResult.gameObject.activeInHierarchy &&
                    battleResult.Find("Top/Text").GetComponent<Text>().text.Contains("Blue retreated") &&
                        !battleResult.Find("Warning").gameObject.activeSelf &&
                        Control<Button>("Player Career Chess Result 0").transform.Find("Content/Escape").gameObject.activeInHierarchy &&
                        !Control<Button>("Player Career Chess Result 1").transform.Find("Content/Escape").gameObject.activeInHierarchy &&
                        Control<Button>("Player Career Chess Result 0").transform.Find("Summary").GetComponent<Text>().text.Contains("Retreated") &&
                        !Control<Button>("Player Career Chess Result 1").transform.Find("Summary").GetComponent<Text>().text.Contains("Retreated") &&
                        Control<Button>("Finish Player Career Chess Encounter").IsInteractable() &&
                        File.ReadAllText(playerFile) == readyCheckpoint, "Retreat must end just this encounter.");
                    var stress = Control<Button>("Player Career Chess Result 0").transform.Find("Stress").GetComponent<Text>();
                    Require(stress.text == "Stress 0 → 20 (+20)" && stress.color.r > stress.color.g,
                        "Retreat must display the actual increase in stress as a penalty.");
                    InvokeRegionalCup(chessView, "Hide");

                    IEnumerable CheckProfileAim()
                    {
                        // The top laner's starter talent is 30001 in this release career.
                        foreach (int budget in new[] { 49, 50 })
                        {
                            var caster = new LegacyCareerChessParticipant(17, source.HeroId, source.Position,
                                source.DutyValues, source.SkillStars, source.Kills, source.Consciousness, source.Judgement,
                                source.ActionSpeed, source.MoveRange, source.Health, true, source.Combat, 30001, spirit: budget);
                            var input = new LegacyCareerChessEventInput(LegacyCareerChessEventKind.Gank, 1, 0,
                                new[] { caster }, new[] { rival });
                            LegacyCareerChessBoard Create() => new(new LegacyMobaRandom(1729), input);
                            var battle = Create();
                            Require((bool)InvokeRegionalCup(battle, "BeginRecording", (object)null) && battle.Advance(1f),
                                "The manual profile needs a fresh recorded turn.");
                            InvokeRegionalCup(chessView, "Show", battle, "Blue", "Red", null, null, null);
                            if (budget < 50)
                            {
                                yield return null;
                                PointerClick("Player Career Chess Overview");
                                yield return null;
                                PointerClick("Player Career Chess Full Profile");
                            }
                            else
                            {
                                var portrait = InvokeRegionalCup(ReadRegionalCup(chessView, "stage"), "Viewport",
                                    battle.Capture().ActivePiece.Location, .58f);
                                InvokeRegionalCup(chessView, "InspectParticipant", portrait);
                                Require(Control<Text>("Career Combatant Identity").text.StartsWith("Allies · "),
                                    "A direct inspection must select the acting ally before opening player talents.");
                            }
                            yield return null;
                            PointerClick("Inspect Career Combatant");
                            yield return null;
                            PointerClick("Show Chess Player Talents");
                            var aim = Control<Button>("Aim Chess Player Talent");
                            Require(aim.IsInteractable() == (budget == 50) && aim.GetComponentInChildren<Text>().text ==
                                (budget == 50 ? "Resume and select target" : "Not enough spirit") &&
                                Control<Button>("Chess Player Talent 30001").transform.Find("Name").GetComponent<Text>().text ==
                                    "Loud Cheer · Equipped", "Only an affordable equipped talent may start targeting.");
                            if (budget < 50)
                            {
                                yield return null;
                                PointerClick("Close Chess Player Profile");
                                Require(Control<Text>("Player Career Chess Skills").text.Contains("Loud Cheer · Cost 50 spirit"),
                                    "A profile opened from the roster must return there with the equipped talent cost.");
                                yield return null;
                                PointerClick("Resume Player Career Chess");
                                Require(battle.LastTalent == null && battle.Capture().ActivePiece.Spirit == budget,
                                    "Dismissing a disabled shortcut must leave the turn untouched.");
                                continue;
                            }
                            yield return null;
                            PointerClick("Aim Chess Player Talent");
                            Require(Control<Text>("Player Career Chess Target Hint").text == "Loud Cheer · Self · Click your hero" &&
                                battle.LastTalent == null && ((Array)InvokeRegionalCup(battle, "CaptureCommands")).Length == 1,
                                "Opening the target picker must not spend spirit or record a command.");
                            var cell = battle.Capture().ActivePiece.Location;
                            var point = (Vector2)InvokeRegionalCup(ReadRegionalCup(chessView, "stage"), "Viewport", cell, .58f);
                            InvokeRegionalCup(chessView, "OnCellClick", point);
                            var commands = (Array)InvokeRegionalCup(battle, "CaptureCommands");
                            var replay = Create();
                            Require(commands.Length == 2 && (bool)InvokeRegionalCup(replay, "BeginRecording", commands) &&
                                replay.LastTalent?.TalentId == 30001 && replay.Capture().Pieces[0].Spirit == 0 &&
                                battle.Capture().Pieces[0].Spirit == 0 && File.ReadAllText(playerFile) == readyCheckpoint,
                                "Only the confirmed target should replay as one 50-spirit cast.");
                        }
                    }

                    IEnumerable CheckManualTower()
                    {
                        const string target = "Player Career Chess Tower Target";
                        const string step = "Player Career Chess Exit Move";
                        var duel = LegacyCareerChessTalentValidation.TowerTurn();
                        InvokeRegionalCup(chessView, "Show", duel, "Blue", "Red", null, null, null);
                        var head = Control<RectTransform>("Original Chess Actor").Find("Head").GetComponent<Image>();
                        Require(head.enabled && head.sprite != null &&
                            head.sprite == Resources.Load<Sprite>("PlayerCareer/Training/blackRoleHead"),
                            "An unlisted tournament participant must retain a visible fallback portrait.");
                        Require(Control<Button>(target).GetComponentInChildren<Text>().text.StartsWith("Enemy tower · 0% charged\nView likely target · ") &&
                            Control<Button>(step).GetComponentInChildren<Text>().text == "Leave tower range",
                            "The tower preview must distinguish a combat move from clearing the board or retreating.");
                        yield return null;
                        PointerClick(target);
                        Require(!Control<Button>(step).IsInteractable() &&
                            Control<Text>("Player Career Chess Hero").text.StartsWith("Blue · "),
                            "Target inspection must suspend the move and show the threatened side.");
                        yield return null;
                        PointerClick("Resume Player Career Chess");
                        yield return null;
                        PointerClick(step);
                        Require(duel.TowerTargetIndex < 0 && duel.CanUndoMove && duel.Outcome == null,
                            "Leaving range must still permit an attack or undo.");
                        yield return null;
                        PointerClick("Player Career Chess Undo");
                        Require(Control<Button>(target).IsInteractable() && duel.TowerTargetIndex == 0,
                            "Undo must restore the target preview.");
                    }

                    IEnumerable CheckManualExit()
                    {
                        const string step = "Player Career Chess Exit Move";
                        const string warning = "Player Career Chess Danger Hint";
                        var cleared = LegacyCareerChessTalentValidation.ClearedGank();
                        Require((bool)InvokeRegionalCup(cleared, "BeginRecording", (object)null),
                            "Begin a command journal on the cleared fixture.");
                        InvokeRegionalCup(chessView, "Show", cleared, "Blue", "Red", null, null, null);
                        Require(Control<Text>(warning).text.StartsWith("2 survivors must move out to win") &&
                            Control<Button>(step).GetComponentInChildren<Text>().text == "Move out of danger" &&
                            !host.GetComponentsInChildren<Button>().Any(item => item.name == retreat) &&
                            !cleared.TryRetreat(0),
                            "Moving out to win must be distinct from conceding.");
                        yield return null;
                    PointerClick("Player Career Chess Overview");
                        Require(!Control<Button>(step).IsInteractable() &&
                            Control<Button>("Player Career Chess Participant 1").GetComponentInChildren<Text>().text.Contains("Must move out") &&
                            Control<Text>("Player Career Chess Attributes").text.Contains("Enemy safe zone"),
                            "Inspection must identify exposed survivors and suspend the exit move.");
                        yield return null;
                        PointerClick("Resume Player Career Chess");
                        yield return null;
                        PointerClick(step);
                        Require(cleared.CanUndoMove && Control<Text>(warning).text.StartsWith("1 survivor must move out to win") &&
                            !host.GetComponentsInChildren<Button>().Any(item => item.name == step),
                            "The first move must leave the turn open for undo or wait.");
                        var resumedExit = LegacyCareerChessTalentValidation.ClearedGank();
                        var commands = (Array)InvokeRegionalCup(cleared, "CaptureCommands");
                        Require(commands.Length == 1 && (bool)InvokeRegionalCup(resumedExit, "BeginRecording", commands) &&
                            resumedExit.CanUndoMove && resumedExit.Capture().ActivePiece.Location == cleared.Capture().ActivePiece.Location,
                            "The ordinary move must replay without any preview or roster commands.");
                        InvokeRegionalCup(chessView, "Show", resumedExit, "Blue", "Red", null, null, null);
                        Require(Control<Text>(warning).text.Contains("Wait for allies to move out"),
                            "Resuming the moved survivor should explain the remaining action.");
                        yield return null;
                        PointerClick("Player Career Chess Undo");
                        yield return null;
                        PointerClick(step);
                        yield return null;
                        PointerClick("Player Career Chess Wait");
                        InvokeRegionalCup(chessView, "Tick", 2f);
                        yield return null;
                        PointerClick(step);
                        Require(resumedExit.Outcome is { WinnerSide: 0, AttackerEscaped: false } &&
                            Control<Button>("Player Career Chess Result 0").transform.Find("Content/Eco").GetComponent<Text>().text == "350" &&
                            Control<Button>("Finish Player Career Chess Encounter").IsInteractable() &&
                            !host.GetComponentsInChildren<Text>().Any(item => item.name == warning) &&
                            File.ReadAllText(playerFile) == readyCheckpoint,
                            "Moving the last survivor out must offer the match return without conceding.");
                    }

                    IEnumerable CheckManualTargeting(LegacyCareerChessBoard battle)
                    {
                        const string hint = "Player Career Chess Target Hint";
                        const string talent = "Player Career Chess Talent";
                        var own = battle.Capture().Pieces[0];
                        var enemy = battle.Capture().Pieces[1];
                        Vector2 Icon(LegacyCareerChessPiece piece) => (Vector2)InvokeRegionalCup(
                            ReadRegionalCup(chessView, "stage"), "Viewport", piece.Location, .58f);
                        var pointer = new PointerEventData(EventSystem.current);
                        var button = Control<Button>(talent);
                        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                        var skill = Control<RectTransform>("Original Chess Skill");
                        var cost = skill.Find("ContentDesc/Desc").GetComponent<Text>();
                        var effects = skill.Find("ContentEffectDesc/Desc").GetComponent<Text>();
                        Require(cost.isActiveAndEnabled && cost.text.Contains("Spirit cost 50") &&
                            effects.isActiveAndEnabled &&
                            (effects.text.Contains("Target · ") || effects.text.Contains("Caster · ")),
                            "The talent tooltip must report the live cost and preview the effect before casting.");
                        ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                        yield return null;
                        PointerClick(talent);
                        InvokeRegionalCup(chessView, "OnCellClick", Icon(enemy));
                        InvokeRegionalCup(chessView, "OnCellHover", Icon(own));
                        Require(Control<Text>(hint).text == "Loud Cheer · Self · 1 target" &&
                            battle.LastTalent == null && battle.Capture().Pieces[0].Spirit == 50,
                            "Hovering a valid target and clicking a rejected one must not spend spirit.");
                        var surface = Control<RectTransform>("Player Career Chess Viewport");
                        foreach (var update in CheckCamera())
                            yield return update;
                        pointer.button = PointerEventData.InputButton.Right;
                        pointer.position = RectTransformUtility.WorldToScreenPoint(surface.GetComponentInParent<Canvas>().worldCamera,
                            surface.TransformPoint(Rect.NormalizedToPoint(surface.rect, Icon(enemy))));
                        var hits = new System.Collections.Generic.List<RaycastResult>();
                        EventSystem.current.RaycastAll(pointer, hits);
                        Require(hits.Count > 0 && hits[0].gameObject == surface.gameObject, "The enemy portrait must be reachable.");
                        pointer.pointerPressRaycast = hits[0];
                        ExecuteEvents.Execute(surface.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                        var combatPanel = Control<RectTransform>("Champion Battle").Find("DetailPanel");
                        Require(Control<Text>("Career Combatant Identity").text.StartsWith("Enemies · ") &&
                            combatPanel.gameObject.activeInHierarchy &&
                            combatPanel.Find("HPText/HP").GetComponent<Text>().text ==
                                $"{Mathf.CeilToInt(enemy.Health)}/{Mathf.CeilToInt(enemy.MaximumHealth)}" &&
                            !host.GetComponentsInChildren<Button>().Any(item => item.name == "Resume Player Career Chess"),
                            "Right-click must open the rival's live hero directly, without an intermediate roster.");
                        InvokeRegionalCup(chessView, "Tick", 12f);
                        InvokeRegionalCup(chessView, "OnCellClick", Icon(own));
                        InvokeRegionalCup(careerView, "ExitPracticeMatch");
                        Require(Control<Text>(hint).text == "Loud Cheer · Self · Click your hero" &&
                            Control<Button>(talent).IsInteractable() && battle.LastTalent == null &&
                            battle.Capture().ActiveIndex == 0 && battle.Capture().Pieces[0].Spirit == 50 &&
                            File.ReadAllText(playerFile) == readyCheckpoint,
                            "Escape must resume targeting in one step, with no cast, turn advance or save.");
                        ExecuteEvents.Execute(surface.gameObject, pointer, ExecuteEvents.pointerClickHandler);
                        var manualRoster = ReadRegionalCup(chessView, "roster");
                        Require((bool)InvokeRegionalCup(manualRoster, "Shortcut", KeyCode.Q) &&
                            Control<Text>("Career Combatant Identity").text.StartsWith("Allies · ") &&
                            (bool)InvokeRegionalCup(manualRoster, "Shortcut", KeyCode.T) &&
                            battle.Capture().Pieces[0].Spirit == 50 && battle.LastTalent == null,
                            "Q then T must select the allied combatant without spending the pending self-cast.");
                        yield return null;
                        PointerClick("Close Chess Player Profile");
                        Require(Control<Text>(hint).text == "Loud Cheer · Self · Click your hero" &&
                            Control<Button>(talent).IsInteractable() && battle.LastTalent == null,
                            "Closing the player profile must also resume directly and clear stale hover.");
                        InvokeRegionalCup(chessView, "OnCellClick", Icon(own));
                        Require(battle.LastTalent?.TalentId == 30001 && battle.Capture().Pieces[0].Spirit == 0 &&
                            Control<Text>("Player Career Chess Action").text.Contains("Loud Cheer") &&
                            File.ReadAllText(playerFile) == readyCheckpoint,
                            "The final left click alone must commit the talent and leave the match checkpoint intact.");

                        IEnumerable CheckCamera()
                        {
                            const string rotate = "Player Career Chess Rotate";
                            const string reset = "Player Career Chess Reset View";
                            var stage = ReadRegionalCup(chessView, "stage");
                            var lens = (Camera)ReadRegionalCup(stage, "camera");
                            var initial = lens.transform.rotation;
                            // Full board returns to the board centre, not the opening action close-up.
                            var centre = (Vector3)ReadRegionalCup(stage, "center");
                            float fullDistance = (float)ReadRegionalCup(stage, "overviewDistance");
                            var bars = (RectTransform[])ReadRegionalCup(chessView, "healthBars");
                            var spin = Control<Button>(rotate);
                            ExecuteEvents.Execute(spin.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                            var command = Control<RectTransform>("Original Chess Skill");
                            Require(spin.transform.Find("icon").GetComponent<Image>().sprite != null &&
                                spin.transform.Find("Text").GetComponent<Text>().text == "Rotate 90°" &&
                                command.Find("ContentName/Name").GetComponent<Text>().text == "Battle camera" &&
                                command.Find("ContentDesc/Desc").GetComponent<Text>().text.StartsWith("Right-click a unit to inspect it.\nRight-drag") &&
                                command.Find("ContentEffectDesc/Desc").GetComponent<Text>().text.Contains("Both reset the zoom.") &&
                                Control<Button>(reset).GetComponentInChildren<Text>().text == "Full board",
                                "The controls must distinguish inspection, dragging, rotation and reset.");
                            ExecuteEvents.Execute(spin.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                            for (int step = 1; step <= 4; step++)
                            {
                                yield return null;
                                PointerClick(rotate);
                                Vector2 bar = (Vector2)InvokeRegionalCup(stage, "PortraitViewport", 1, .65f);
                                Require(Quaternion.Angle(lens.transform.rotation, Quaternion.AngleAxis(-90 * step, Vector3.up) * initial) < .1f &&
                                    Vector2.Distance(bars[1].anchorMin, bar) < .001f,
                                    "Each quarter turn must reproject the rival's health bar.");
                            }
                            var drag = new PointerEventData(EventSystem.current)
                            {
                                button = PointerEventData.InputButton.Right, eligibleForClick = true,
                                position = RectTransformUtility.WorldToScreenPoint(surface.GetComponentInParent<Canvas>().worldCamera,
                                    surface.TransformPoint(surface.rect.center)),
                                delta = new Vector2(Screen.width / 8f, 0)
                            };
                            var cameraHits = new System.Collections.Generic.List<RaycastResult>();
                            EventSystem.current.RaycastAll(drag, cameraHits);
                            Require(cameraHits.Count > 0 && cameraHits[0].gameObject == surface.gameObject, "The centre must accept camera input.");
                            drag.pointerCurrentRaycast = cameraHits[0];
                            ExecuteEvents.Execute(surface.gameObject, drag, ExecuteEvents.beginDragHandler);
                            ExecuteEvents.Execute(surface.gameObject, drag, ExecuteEvents.dragHandler);
                            ExecuteEvents.Execute(surface.gameObject, drag, ExecuteEvents.endDragHandler);
                            Require(!drag.eligibleForClick && Quaternion.Angle(initial, lens.transform.rotation) > 40f &&
                                Control<Button>(talent).IsInteractable(), "Dragging must rotate without inspecting or casting.");
                            drag.scrollDelta = Vector2.up * 100;
                            ExecuteEvents.Execute(surface.gameObject, drag, ExecuteEvents.scrollHandler);
                            Require(Mathf.Approximately((float)ReadRegionalCup(stage, "distance"), 15f) &&
                                Vector2.Distance(Icon(own), new Vector2(.5f, .5f)) < .05f, "Zoom in must follow the active unit.");
                            drag.scrollDelta = Vector2.down * 100;
                            ExecuteEvents.Execute(surface.gameObject, drag, ExecuteEvents.scrollHandler);
                            Require(Mathf.Approximately((float)ReadRegionalCup(stage, "distance"), 20f),
                                "Zoom out must stop at the overview limit.");
                            yield return null;
                            PointerClick(reset);
                            // The fitted camera can pull back beyond the logical zoom to keep the corners in frame.
                            var focus = lens.WorldToViewportPoint(centre);
                            Require(Quaternion.Angle(initial, lens.transform.rotation) < .1f &&
                                !(bool)ReadRegionalCup(stage, "frameAction") &&
                                Mathf.Approximately((float)ReadRegionalCup(stage, "distance"), fullDistance) &&
                                focus.z >= fullDistance - .001f && Vector2.Distance(focus, Vector2.one * .5f) < .001f,
                                $"Reset must centre the full board at overview zoom (projection {focus}, zoom {fullDistance}).");
                            Require(Control<Text>(hint).text == "Loud Cheer · Self · Click your hero" &&
                                battle.LastTalent == null && battle.Capture().Pieces[0].Spirit == 50,
                                "Reset must clear hover but preserve the pending talent and its spirit.");
                            yield return null;
                            PointerClick(rotate);
                        }
                    }
                }
            }
            finally
            {
                if (battleClock != null) battleClock.enabled = true;
                if (host != null) host.enabled = wasEnabled;
                if (hadLanguage)
                    PlayerPrefs.SetInt(languageKey, originalLanguage);
                else
                    PlayerPrefs.DeleteKey(languageKey);
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
