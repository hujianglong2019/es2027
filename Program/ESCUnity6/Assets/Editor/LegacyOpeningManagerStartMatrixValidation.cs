using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEditor;
using UnityEngine;
using Game = ESportsClub.Club.LegacyOpeningConfig.Game;
using Finance = ESportsClub.Club.LegacyOpeningConfig.Finance;
using Position = ESportsClub.Club.LegacyOpeningMobaMatchInput.Position;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningManagerStartMatrixValidation
    {
        [MenuItem("Tools/ESports Club/Validate Manager Start Matrix")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateManagerStartMatrix();

        public static void RunFpsAdvancedOpening() => LegacyOpeningRegularSeasonValidation.ValidateFpsAdvancedOpening();

        public static void RunMobaDivisions() => LegacyOpeningRegularSeasonValidation.ValidateMobaDivisionSeasons();

        public static void RunMobaAdvancedOpening() => LegacyOpeningRegularSeasonValidation.ValidateMobaAdvancedOpening();

        public static void RunMobaAdvancedWorldCup() => LegacyOpeningRegularSeasonValidation.ValidateMobaAdvancedWorldCup();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        private static void ValidatePlayerConcernLanguages()
        {
            const string key = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            try
            {
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningAppearanceDialogueView", true);
                object Script(string method, params object[] values) => type.GetMethod(method,
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, values);
                string[] Texts(object script) => RegionalCupItems(ReadRegionalCup(script, "nodes"))
                    .SelectMany(node => ((string[])ReadRegionalCup(node, "options")).Append((string)ReadRegionalCup(node, "text")))
                    .Append((string)ReadRegionalCup(script, "title")).Append((string)ReadRegionalCup(script, "description"))
                    .Where(line => !string.IsNullOrEmpty(line)).ToArray();
                string[] Routes(object script) => RegionalCupItems(ReadRegionalCup(script, "nodes")).Select(node =>
                    $"{ReadRegionalCup(node, "id")}/{ReadRegionalCup(node, "speaker")}/" +
                    $"{((string[])ReadRegionalCup(node, "options")).Length}/{string.Join(",", (int[])ReadRegionalCup(node, "next"))}").ToArray();
                bool HasChinese(string line) => line.Any(c => c >= '一' && c <= '鿿');
                foreach (bool salary in new[] { true, false })
                {
                    PlayerPrefs.SetInt(key, 0);
                    var original = Script("ConcernScript", salary);
                    var source = Texts(original);
                    PlayerPrefs.SetInt(key, 1);
                    var translated = Script("ConcernScript", salary);
                    var lines = Texts(translated);
                    Require(source.Length == (salary ? 12 : 9) && lines.Length == source.Length && source.All(HasChinese) &&
                        lines.All(line => !HasChinese(line)) && Routes(original).SequenceEqual(Routes(translated)) &&
                        (!salary || string.Format(lines[0], "OLD", "NEW").Contains("OLD") &&
                            string.Format(lines[0], "OLD", "NEW").Contains("NEW")),
                        "Salary and appearance replies must retain all routes and both salary values.");
                    PlayerPrefs.SetInt(key, 0);
                    Require(Texts(Script("ConcernScript", salary)).SequenceEqual(source), "The Chinese dialogue was overwritten.");
                }
                PlayerPrefs.SetInt(key, 1);
                foreach (string sold in new[] { "", "Sample" })
                    foreach (int level in Enumerable.Range(1, 4))
                    {
                        PlayerPrefs.SetInt(key, 0);
                        var original = Script("RosterScript", sold, "Requirement", level);
                        PlayerPrefs.SetInt(key, 1);
                        var translated = Script("RosterScript", sold, "Requirement", level);
                        var lines = Texts(translated);
                        Require(Routes(original).SequenceEqual(Routes(translated)) &&
                            lines.Length == 12 && lines.All(line => !HasChinese(line)) &&
                            lines.Count(line => line.Contains("Requirement")) == 2 && lines[0].Contains(sold) &&
                            lines.Count(line => line.Contains("60 days")) == 2,
                            "Both roster promises must retain their deadline, requirement and departing player.");
                    }
                var transitionType = type.Assembly.GetType("ESportsClub.Club.LegacyOpeningTeamRelations+MoodTransition", true);
                var change = transitionType.GetField("change");
                var cause = transitionType.GetField("cause");
                foreach (string reason in new[] { "Salary", "Appearance", "Teammate" })
                    foreach (object outcome in Enum.GetValues(change.FieldType))
                    {
                        var transition = Activator.CreateInstance(transitionType, true);
                        cause.SetValue(transition, Enum.Parse(cause.FieldType, reason));
                        change.SetValue(transition, outcome);
                        string[] lines = Texts(Script("MoodScript", transition, "Sample"));
                        Require(lines.Length == 4 && lines.All(line => !HasChinese(line)) && lines[1].Contains("Sample"),
                            "All concern outcomes must identify the player and use the selected language.");
                    }
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, previous);
                else PlayerPrefs.DeleteKey(key);
            }
        }

        private static void ValidateLiveTacticsLanguages()
        {
            const string key = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            var parent = new GameObject("Live tactics language QA", typeof(RectTransform));
            try
            {
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningMobaLiveTacticsView", true);
                var view = type.GetConstructors(Internal).Single().Invoke(new object[] { parent.transform, null, false });
                var plan = ReadRegionalCup(view, "plan");
                var dropdowns = (UnityEngine.UI.Dropdown[])ReadRegionalCup(view, "dropdowns");
                var descriptions = (UnityEngine.UI.Text[])ReadRegionalCup(view, "descriptions");
                var warning = (UnityEngine.UI.Text)ReadRegionalCup(view, "warning");
                var status = new GameObject("Match status QA", typeof(RectTransform), typeof(UnityEngine.UI.Text));
                status.transform.SetParent(parent.transform, false);
                var label = status.GetComponent<UnityEngine.UI.Text>();
                var show = type.Assembly.GetType("ESportsClub.Club.LegacyOpeningMobaMatchStatus", true)
                    .GetMethod("Show", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                int[] instructions = { 4, 1, 0, 1, 2, 2 };
                foreach (int language in new[] { 0, 1, 0 })
                {
                    PlayerPrefs.SetInt(key, language);
                    InvokeRegionalCup(view, "Open", instructions, plan, new[] { "Top", "Jungle", "Mid", "Carry", "Support" });
                    bool english = language == 1;
                    show.Invoke(null, new object[] { label, 605, new LegacyOpeningMobaResult.TeamTotals(10, 3, 2),
                        new LegacyOpeningMobaResult.TeamTotals(4, 1, 0) });
                    Require(label.text == (english ? "10:05   Kills 10-4   Towers 3-1   Dragons 2-0" :
                        "10:05   击杀 10-4   塔 3-1   龙 2-0"), "Match clock and both sides' totals must survive language changes.");
                    Require(dropdowns.Select(d => d.options.Count).SequenceEqual(new[] { 5, 4, 3, 3, 3, 3 }) &&
                        dropdowns.Select(d => d.value).SequenceEqual(new[] { 4, 0, 0, 1, 2, 2 }) &&
                        dropdowns[1].options[0].text == (english ? "Gank Top" : "游走上路") &&
                        dropdowns[3].options[1].text == (english ? "Balanced" : "普通") &&
                        dropdowns[5].options[1].text == (english ? "Normal" : "普通") &&
                        descriptions[5].text.Contains(english ? "Engage" : "攻击") &&
                        warning.text.Contains(english ? "Jungler" : "打野"),
                        "Live tactics must preserve mid's offset, defence stance and unassigned lanes on reopen.");
                    dropdowns[5].value = 0;
                    Require(descriptions[5].text == (english ? "Fall back and defend. Do not initiate fights." :
                        "收缩防线，不主动参与进攻。"), "Conservative defense must not tell the team to initiate fights.");
                    dropdowns[1].value = 2;
                    Require(descriptions[1].text == (english ? "Gank a random eligible lane." : "随机选择可游走的路线。") &&
                        dropdowns[1].options[2].text == (english ? "Gank a Random Lane" : "全面游走"),
                        "A random mid gank must not be described as a situational choice.");
                    dropdowns[1].value = 3;
                    Require(((int[])ReadRegionalCup(view, "selected"))[1] == 4 && instructions[1] == 1 &&
                        descriptions[1].text.Contains(english ? "Do not gank" : "不游走"),
                        "Changing a translated option must update just the pending instruction.");
                }
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, previous);
                else PlayerPrefs.DeleteKey(key);
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        private static void ValidateSetupStaffLanguages(LegacyOpeningLeague league, Game game)
        {
            const string key = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            var parent = new GameObject("Opening staff language QA", typeof(RectTransform));
            try
            {
                var original = league.CaptureStaffEdits();
                var players = league.CapturePlayerEdits();
                var playerEditor = UnityEngine.Object.Instantiate(Resources.Load<LegacyOpeningPlayerEditView>("UI/Club/team_member_edit"),
                    parent.transform, false);
                var editor = UnityEngine.Object.Instantiate(Resources.Load<LegacyOpeningStaffEditView>("UI/Club/staff_member_edit"),
                    parent.transform, false);
                var team = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/team_init"), parent.transform, false);
                var detail = team.GetComponentInChildren<LegacyOpeningStaffDetail>(true);
                var area = team.GetComponentInChildren<LegacyOpeningObserverArea>(true);
                var name = (TMPro.TMP_InputField)ReadRegionalCup(editor, "staffName");
                var labels = (UnityEngine.UI.Text[])ReadRegionalCup(detail, "coachAbilityLabels");
                var config = ReadRegionalCup(league, "IdentityEditConfig");
                var home = RegionalCupItems(ReadRegionalCup(config, "Nations"))
                    .Single(nation => (string)ReadRegionalCup(nation, "Code") == players[0].Nation);
                var coach = league.Coach.Value;
                var observer = league.Observer.Value;
                var centerType = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningStaffCenterView", true);
                var center = centerType.GetConstructors(Internal).Single().Invoke(new object[] { parent.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), null, null });
                var flag = new GameObject("Reusable staff flag", typeof(RectTransform), typeof(UnityEngine.UI.Image))
                    .GetComponent<UnityEngine.UI.Image>();
                flag.transform.SetParent(parent.transform, false);
                var nationLabel = new GameObject("Country label", typeof(RectTransform), typeof(UnityEngine.UI.Text));
                nationLabel.transform.SetParent(flag.transform, false);
                var updateFlag = typeof(LegacyRosterPortraits).GetMethod("ShowNationFlag",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                foreach (string code in new[] { "CHN", "UNKNOWN", "CHN" })
                {
                    updateFlag.Invoke(null, new object[] { flag, code });
                    Require(flag.gameObject.activeSelf && nationLabel.activeInHierarchy &&
                        flag.enabled == (code == "CHN") && (flag.sprite != null) == flag.enabled,
                        "A reused staff card must clear a missing flag while preserving the country label.");
                }
                string[] chinese = game == Game.MOBA ? labels.Select(t => t.text).ToArray() :
                    new[] { "突击手训练能力", "辅助训练能力", "自由人训练能力", "指挥训练能力", "狙击手训练能力" };
                foreach (int language in new[] { 1, 0, 1 })
                {
                    PlayerPrefs.SetInt(key, language);
                    bool english = language == 1;
                    string Mail(string method, object value) => (string)typeof(LegacyOpeningMailbox)
                        .GetMethod(method, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
                        .Invoke(null, new[] { value });
                    Require(Mail("ReminderSubject", 1) == (english ? "Player contract expires tomorrow" : "选手合同明天结束") &&
                        Mail("ReminderSubject", 90) == (english ? "Player contract expiring soon" : "选手合同即将结束") &&
                        Mail("RetirementMessage", "A-7").Contains(english ? "A-7 has decided to retire" : "A-7已经决定结束"),
                        "Renewal urgency and retirement names must follow the current mailbox language.");
                    InvokeRegionalCup(playerEditor, "Show", league, 0);
                    var captions = playerEditor.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(label => label.text).ToArray();
                    var country = (UnityEngine.UI.Dropdown)ReadRegionalCup(playerEditor, "nation");
                    var nickname = (TMPro.TMP_InputField)ReadRegionalCup(playerEditor, "nickname");
                    Require(captions.Contains(english ? "Edit player" : "选手编辑") &&
                        captions.Contains(english ? "First name" : "名") && captions.Contains(english ? "Last name" : "姓") &&
                        captions.Contains(english ? "Continent" : "洲") && nickname.text == players[0].Nickname &&
                        country.options[country.value].text == (english ? (string)ReadRegionalCup(home, "Name") : "中国"),
                        "Player labels and country must refresh without replacing the original player ID.");
                    nickname.SetTextWithoutNotify("Draft");
                    InvokeRegionalCup(playerEditor, "StoreSelected");
                    InvokeRegionalCup(playerEditor, "Close");
                    Require(players.SequenceEqual(league.CapturePlayerEdits()), "Cancelling a player draft must preserve all identities.");
                    InvokeRegionalCup(editor, "Show", league, LegacyOpeningStaff.Role.Secretary);
                    Require(name.text == (english ? "Club Secretary" : "俱乐部秘书-幻月"),
                        "The default secretary name must follow the current language.");
                    InvokeRegionalCup(editor, "SelectPortrait", "secretary_5.png");
                    var edits = (LegacyOpeningStaff.IdentityEdit[])ReadRegionalCup(editor, "edits");
                    Require(edits[0].Name == original[0].Name && edits[0].Nation == original[0].Nation &&
                        edits[0].Portrait == "secretary_5.png", "A new portrait must preserve the secretary localization key.");
                    name.SetTextWithoutNotify("CustomSecretary");
                    InvokeRegionalCup(editor, "StoreSelected");
                    Require(edits[0].Name == "CustomSecretary", "A custom name must replace the localization key.");
                    InvokeRegionalCup(editor, "Close");
                    InvokeRegionalCup(detail, "Show", coach, league.OpeningDate, true, game == Game.FPS, null, config);
                    Require(labels.Length == 5 && (english ? labels.All(t => t.text.EndsWith(" Training Ability")) &&
                        labels[0].text.StartsWith(game == Game.FPS ? "Entryfragger" : "Top") :
                        labels.Select(t => t.text).SequenceEqual(chinese)), "Coach training labels must match the active game.");
                    InvokeRegionalCup(detail, "Show", observer, league.OpeningDate, false, game == Game.FPS, null, config);
                    var rows = RegionalCupItems(ReadRegionalCup(area, "rows"));
                    Require(rows.Length == observer.Staff.ScoutingAreas.Count && rows.All(row =>
                        ((UnityEngine.UI.Text)ReadRegionalCup(row, "competition")).text.Contains(english ? "Challenger League" : "乙级联赛") &&
                        ((UnityEngine.UI.Text)ReadRegionalCup(row, "expertise")).text.EndsWith(english ? " Type" : "型")),
                        "Scouting leagues and expertise must refresh together.");
                    // The contract panel now hosts the original team-setup staff detail.
                    // Exercise the real entry so both role tabs and their captions refresh.
                    InvokeRegionalCup(center, "OpenProfile", league, league.OpeningDate, observer.Staff.Id, false, null);
                    var contractDetail = (LegacyOpeningStaffDetail)ReadRegionalCup(center, "staffDetail");
                    var contractArea = (LegacyOpeningObserverArea)ReadRegionalCup(contractDetail, "observerArea");
                    var observerView = ReadRegionalCup(contractDetail, "observer");
                    var scroll = (UnityEngine.UI.ScrollRect)ReadRegionalCup(observerView, "scroll");
                    var values = (UnityEngine.UI.Text[])ReadRegionalCup(observerView, "abilityValues");
                    var contractRows = RegionalCupItems(ReadRegionalCup(contractArea, "rows"));
                    Require(contractArea.gameObject.activeInHierarchy && scroll.content.Find("area") == contractArea.transform &&
                        scroll.content.GetComponentsInChildren<UnityEngine.UI.Text>(true)
                            .Any(t => t.text == (english ? "Scout potential" : "考察未来潜力")) &&
                        values.Length == observer.Staff.Abilities.Count && values.Select((label, index) =>
                            label.text == observer.Staff.Abilities[index].ToString("G7", System.Globalization.CultureInfo.InvariantCulture)).All(match => match) &&
                        contractRows.Length == rows.Length && contractRows.Select((row, index) =>
                        {
                            var source = observer.Staff.ScoutingAreas[index];
                            string competition = ((UnityEngine.UI.Text)ReadRegionalCup(row, "competition")).text;
                            return competition == ((UnityEngine.UI.Text)ReadRegionalCup(rows[index], "competition")).text &&
                                competition.EndsWith(game.ToString(), StringComparison.Ordinal) &&
                                (english || competition == source.NameChinese) &&
                                ((UnityEngine.UI.Image)ReadRegionalCup(row, "icon")).sprite.name == source.Icon &&
                                ((UnityEngine.UI.Text)ReadRegionalCup(row, "expertise")).text ==
                                ((UnityEngine.UI.Text)ReadRegionalCup(rows[index], "expertise")).text;
                        }).All(matches => matches), "Analyst contract areas must match the opening roster for both games.");
                    InvokeRegionalCup(center, "OpenProfile", league, league.OpeningDate, coach.Staff.Id, false, null);
                    var coachScroll = (UnityEngine.UI.ScrollRect)ReadRegionalCup(ReadRegionalCup(contractDetail, "coach"), "scroll");
                    Require(!contractArea.gameObject.activeInHierarchy && !scroll.gameObject.activeInHierarchy &&
                        coachScroll.content.Find("Original Coach Specialties").gameObject.activeInHierarchy,
                        "Switching back to a coach must restore the activity list without stale scouting rows.");
                }
                Require(original.SequenceEqual(league.CaptureStaffEdits()), "Cancelled staff edits must leave the team untouched.");
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, previous);
                else PlayerPrefs.DeleteKey(key);
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        private static void ValidateStaffPanelLanguages(Transform parent)
        {
            var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningStaffCenterView", true);
            var view = type.GetConstructors(Internal).Single().Invoke(new object[] { parent, null, null, null });
            var panels = new[]
            {
                ("CreateCenter", "职员中心", "Staff", "招聘分析师", "Recruit Analyst"),
                ("CreateRecruitment", "招聘方式", "Recruit channel", "费用", "Cost"),
                ("CreateOffer", "协商耐心", "Patience", "合同时长", "Contract Length")
            };
            foreach (var (create, title, translated, action, translatedAction) in panels)
            {
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                var panel = (GameObject)InvokeRegionalCup(view, create);
                foreach (int language in new[] { 1, 0, 1 })
                {
                    PlayerPrefs.SetInt("ESC2027.Language", language);
                    InvokeRegionalCup(view, "RefreshPanelCaptions", panel);
                    var labels = panel.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t => t.text).ToArray();
                    Require(labels.Contains(language == 1 ? translated : title) &&
                        labels.Contains(language == 1 ? translatedAction : action),
                        $"Reopening {create} must refresh the original staff captions.");
                }
            }
        }

        private static void ValidateStaffExpenseLanguages(Transform parent, LegacyOpeningLeague league)
        {
            var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningStaffCenterView", true);
            var view = type.GetConstructors(Internal).Single().Invoke(new object[] { parent, null, null, null });
            long before = league.Balance;
            var analyst = league.Observer.Value;
            var root = (RectTransform)ReadRegionalCup(view, "root");
            void ClickExpense(string name) => root.GetComponentsInChildren<UnityEngine.UI.Button>()
                .Single(button => button.name == name && button.interactable).onClick.Invoke();
            string Caption(string field, string path) => ((GameObject)ReadRegionalCup(view, field)).transform
                .Find("Panel/" + path).GetComponent<UnityEngine.UI.Text>().text;
            const string row = "detailMultiple/Scroll View/Viewport/Content/detailDouble/";
            foreach (int language in new[] { 1, 0, 1 })
            {
                PlayerPrefs.SetInt("ESC2027.Language", language);
                bool english = language == 1;
                // These labels are populated when the contract is bound to a staff member.
                InvokeRegionalCup(view, "OpenProfile", league, league.OpeningDate, analyst.Staff.Id, false, null);
                string ActionLabel(string buttonName) => root.GetComponentsInChildren<UnityEngine.UI.Button>()
                    .Single(button => button.name == buttonName).GetComponentInChildren<UnityEngine.UI.Text>().text;
                Require(ActionLabel("Open Staff Renewal Offer") == (english ? "Renew" : "续约") &&
                    ActionLabel("Open Staff Dismissal Expense") == (english ? "Dismiss" : "解约"),
                    "Reopening the active analyst profile must translate renewal and dismissal.");
                ClickExpense("Open Staff Dismissal Expense");
                Require(Caption("dismissal", "title") == (english ? "Dismiss staff" : "职员解约") &&
                    Caption("dismissal", row + "name") == analyst.Staff.Name + (english ? " · Termination fee" : " 终止合同赔偿违约金") &&
                    Caption("dismissal", row + "cost") == Caption("dismissal", "total/cost"),
                    "Dismissal review must name the current analyst and match the total.");
                ClickExpense("Cancel Staff Dismissal");
                foreach (bool coach in new[] { true, false })
                {
                    InvokeRegionalCup(view, "OpenRecruitment", coach ? LegacyOpeningStaff.Role.Coach : LegacyOpeningStaff.Role.Observer, null);
                    ClickExpense(coach ? "Select City Coach Recruitment" : "Select City Observer Recruitment");
                    ClickExpense(coach ? "Post Coach Recruitment" : "Post City Observer Recruitment");
                    var method = ReadRegionalCup(view, "selectedMethod");
                    int days = (int)ReadRegionalCup(method, "Days");
                    Require(Caption("expense", "title") == (english ? coach ? "Recruit Coach" : "Recruit Analyst" :
                            coach ? "招聘教练" : "招聘分析师") &&
                        Caption("expense", row + "name") == (english ? $"City · {days} " + (days == 1 ? "day" : "days") : $"城市招聘 · {days} 天") &&
                        Caption("expense", row + "cost") == Caption("expense", "total/cost"),
                        "The expense must match the selected recruitment method and duration.");
                    var dialog = (GameObject)ReadRegionalCup(view, "expense");
                    var confirm = (UnityEngine.UI.Button)ReadRegionalCup(view, "confirmCost");
                    Require(confirm.interactable, "An affordable city campaign must be available after cancellation.");
                    InvokeRegionalCup(view, "ShowStaffExpense", dialog, confirm, "Review", "Fee", before + 1L, false);
                    Require(!confirm.interactable && Caption("expense", "title") == (english ? "Insufficient funds" : "资金不足"),
                        "The disabled confirmation must identify an unaffordable fee.");
                    ClickExpense("Cancel Staff Recruitment Expense");
                }
                Require(league.Balance == before, "Reviewing and cancelling fees must leave the ledger unchanged.");
            }
            InvokeRegionalCup(view, "Close");
        }

        private static void ValidatePregameLanguages(Transform parent, LegacyOpeningLeague league)
        {
            T Panel<T>(string name) where T : Component =>
                UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/" + name), parent, false).GetComponent<T>();
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            var overview = Panel<LegacyOpeningMobaOverview>("moba_pregame");
            if (ReadRegionalCup(overview, "sponsorButton") == null)
                InvokeRegionalCup(overview, "Awake");
            var sponsor = (UnityEngine.UI.Button)ReadRegionalCup(overview, "sponsorButton");
            foreach (int language in new[] { 1, 0, 1 })
            {
                PlayerPrefs.SetInt("ESC2027.Language", language);
                InvokeRegionalCup(overview, "RefreshOverviewCaptions");
                Require(sponsor.GetComponentInChildren<UnityEngine.UI.Text>(true).text ==
                    (language == 1 ? "Cup sponsors" : "杯赛赞助") && !sponsor.gameObject.activeSelf,
                    "The hidden sponsor button must switch languages even when created in English.");
            }
            var tactics = Panel<LegacyOpeningMobaTacticsPanel>("moba_tactics");
            var bp = Panel<LegacyOpeningMobaBpPanel>("moba_bp_settings");
            var ban = Panel<LegacyOpeningMobaBanSelector>("moba_ban_preferences");
            var pick = Panel<LegacyOpeningMobaPickSelector>("moba_pick_preferences");
            if (ReadRegionalCup(ban, "drag") == null)
                InvokeRegionalCup(ban, "Awake");
            if (ReadRegionalCup(pick, "drag") == null)
                InvokeRegionalCup(pick, "Awake");
            if (((LegacyOpeningMobaTacticsRow[])ReadRegionalCup(tactics, "rows"))[0] == null)
                InvokeRegionalCup(tactics, "Awake");
            if (ReadRegionalCup(bp, "panelInput") == null)
                InvokeRegionalCup(bp, "Awake");
            var model = ((LegacyOpeningLeague.LeagueTeam)ReadRegionalCup(league, "PlayerTeam")).MobaTactics;
            var team = RetirementLineup(league).Select(m => m.Id).ToArray();
            var bans = model.BanPreferences.ToArray();
            var picks = model.GetPickPreferences(0).ToArray();
            var mode = league.MobaBanPickMode;
            var mid = LegacyOpeningMobaTactics.Instruction.MidGank;
            int previous = model.GetInstructionOption(mid);
            try
            {
                model.SetInstructionOption(mid, 3);
                foreach (int language in new[] { 0, 1, 0 })
                {
                    PlayerPrefs.SetInt("ESC2027.Language", language);
                    bool english = language == 1;
                    InvokeRegionalCup(tactics, "Show", league);
                    var options = (UnityEngine.UI.Dropdown[])ReadRegionalCup(tactics, "instructions");
                    var descriptions = (UnityEngine.UI.Text[])ReadRegionalCup(tactics, "descriptions");
                    Require(options.Length == 5 && options[1].options.Count == 4 && options[1].value == 3 &&
                        options[1].options[0].text == (english ? "Gank Top" : "游走上路") &&
                        descriptions[1].text == (english ? "Focus on farming. Do not gank." : "将更多关注自身，不游走") &&
                        model.GetInstructionOption(mid) == 3,
                        "Pregame mid must omit self-ganks and keep the original instruction index.");
                    options[1].value = 2;
                    Require(model.GetInstruction(mid) == 3 && descriptions[1].text ==
                        (english ? "Gank a random eligible lane." : "随机选择可游走的路线。"),
                        "The random lane description must reflect the actual roaming rule.");
                    options[1].value = 3;
                    foreach (LegacyOpeningMobaTactics.BanPickMode next in Enum.GetValues(typeof(LegacyOpeningMobaTactics.BanPickMode)))
                    {
                        league.SetMobaBanPickMode(next);
                        bp.Show(league);
                        if (league.CanEditMobaPreferences)
                        {
                            ban.Show(league);
                            pick.Show(league, 0);
                            foreach (Component selector in new Component[] { ban, pick })
                            {
                                var labels = selector.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t => t.text).ToArray();
                                string priority = selector == ban ? (english ? "Ban Priority" : "禁用优先级") :
                                    (english ? "Pick Priority" : "选用优先级");
                                Require(labels.Contains(priority) && labels.Contains(english ? "Difficulty" : "难度") &&
                                    labels.Contains(english ? "All heroes" : "所有英雄") &&
                                    labels.Contains(english ? "Mage" : "法师"),
                                    "Hero filters, priority and difficulty must use the selected language.");
                            }
                            ban.Cancel();
                            pick.Close();
                        }
                        var hint = ((UnityEngine.UI.Text)ReadRegionalCup(bp, "hint")).text;
                        object first = RegionalCupItems(ReadRegionalCup(bp, "rows"))[0];
                        Require(league.MobaBanPickMode == next && !string.IsNullOrWhiteSpace(hint) &&
                            hint.Any(c => c >= '一' && c <= '鿿') == !english &&
                            ((UnityEngine.UI.Text)ReadRegionalCup(first, "lineupPosition")).text == (english ? "Top" : "上单") &&
                            ((GameObject)ReadRegionalCup(bp, "mask")).activeSelf == !league.CanEditMobaPreferences &&
                            team.SequenceEqual(RetirementLineup(league).Select(m => m.Id)) &&
                            bans.SequenceEqual(model.BanPreferences) && picks.SequenceEqual(model.GetPickPreferences(0)),
                            "BP mode, roster and preferences must survive language changes.");
                    }
                }
            }
            finally
            {
                league.SetMobaBanPickMode(mode);
                model.SetInstructionOption(mid, previous);
            }
        }

        private static void ValidateTrainingLanguages(LegacyOpeningLeague league, Game game)
        {
            const string key = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            var parent = new GameObject("Training language QA", typeof(RectTransform));
            try
            {
                var assembly = typeof(LegacyOpeningLeague).Assembly;
                ValidateStaffPanelLanguages(parent.transform);
                ValidateStaffExpenseLanguages(parent.transform, league);
                if (game == Game.MOBA)
                    ValidatePregameLanguages(parent.transform, league);
                var type = assembly.GetType("ESportsClub.Club.LegacyOpeningTrainingView", true);
                var model = ReadRegionalCup(league, "Training");
                var plans = RegionalCupItems(ReadRegionalCup(model, "Plans"));
                var name = typeof(LegacyOpeningCoachView).GetMethod("TrainingPlanName",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                string[] PlanNames() => plans.Select(plan => (string)name.Invoke(null, new[] { plan })).ToArray();
                var finish = assembly.GetType("ESportsClub.Club.LegacyOpeningMobaFinishView", true);
                var tips = (string[])finish.GetField(game == Game.FPS ? "FpsTips" : "MobaTips",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
                var original = Resources.Load<TextAsset>(game == Game.FPS ? "UI/Club/fps_finish_match_tips" :
                    "UI/Club/moba_finish_match_tips").text.Split('\n');
                Require(tips.Length == original.Length && tips.Distinct().Count() == original.Length &&
                    tips.All(tip => tip.StartsWith("Tip: ") && tip.Length > 5), "Every loading tip must retain its own row.");
                PlayerPrefs.SetInt(key, 0);
                var draftAssets = Resources.Load<GameObject>("UI/Club/moba_active_draft")
                    .GetComponentInChildren<LegacyOpeningMobaDraftBoard>(true);
                var view = type.GetConstructors(Internal).Single().Invoke(new object[]
                    { parent.transform, null, null, null, null, null, draftAssets, null, null });
                var scoutType = assembly.GetType("ESportsClub.Club.LegacyOpeningScoutingView", true);
                var scouting = scoutType.GetConstructors(Internal).Single()
                    .Invoke(new object[] { parent.transform, null, null, null, null });
                var investigation = scoutType.GetMethod("InvestigationStatus",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                string ScoutStatus(int left, int done) => (string)investigation.Invoke(null, new object[] { left, done, 7 });
                string ScoutLabel(string field) => ((UnityEngine.UI.Text)ReadRegionalCup(scouting, field)).text;
                string candidate = null;
                string[] chinese = PlanNames();
                string Label(string field) => ((UnityEngine.UI.Text)ReadRegionalCup(view, field)).text;
                string ButtonText(string field) => ((UnityEngine.UI.Button)ReadRegionalCup(view, field))
                    .GetComponentInChildren<UnityEngine.UI.Text>(true).text;
                foreach (int language in new[] { 0, 1, 0 })
                {
                    PlayerPrefs.SetInt(key, language);
                    InvokeRegionalCup(view, "Show", league, league.OpeningDate);
                    bool english = language == 1;
                    InvokeRegionalCup(scouting, "Show", league, league.OpeningDate);
                    candidate ??= ScoutLabel("candidate");
                    Require(ScoutLabel("candidate") == candidate &&
                        ScoutLabel("knowledge").StartsWith(english ? "Ability known " : "当前能力了解 ", StringComparison.Ordinal) &&
                        ScoutLabel("capacity").StartsWith(english ? "Active " : "进行中 ", StringComparison.Ordinal) &&
                        ScoutLabel("searchState").StartsWith(english ? "Search time: " : "搜寻用时 ", StringComparison.Ordinal) &&
                        ((UnityEngine.UI.Button)ReadRegionalCup(scouting, "assign")).GetComponentInChildren<UnityEngine.UI.Text>(true)
                            .text == (english ? "Assign scout" : "安排考察") &&
                        ScoutStatus(1, 2) == (english ? "Scouting · 1 day left" : "考察中 · 剩余 1 天") &&
                        ScoutStatus(0, 2) == (english ? "Reports completed: 2" : "已完成 2 次考察") &&
                        ScoutStatus(0, 0) == (english ? "Scouting time: 7 days" : "考察耗时 7 天"),
                        "Scouting must preserve the selected candidate and refresh reports and actions in both projects.");
                    InvokeRegionalCup(scouting, "Close");

                    // The original training home now opens first. The quoted-plan and coach
                    // controls belong to the comparison page reached from its action bar.
                    var trainingHome = (RectTransform)ReadRegionalCup(view, "nativeBase");
                    var comparison = trainingHome.GetComponentsInChildren<UnityEngine.UI.Button>()
                        .Single(button => button.name == "Compare Training Plans");
                    Require(comparison.IsInteractable() &&
                        comparison.GetComponentInChildren<UnityEngine.UI.Text>().text == (english ? "Compare" : "计划对比"),
                        "Native training did not offer plan comparison in the selected language.");
                    comparison.onClick.Invoke();
                    Require(!trainingHome.gameObject.activeInHierarchy &&
                        ((UnityEngine.UI.Button)ReadRegionalCup(view, "start")).gameObject.activeInHierarchy,
                        "The comparison action did not open the plan controls.");
                    string[] labels = PlanNames();
                    var rows = (UnityEngine.UI.Button[])ReadRegionalCup(view, "planRows");
                    var numbers = (UnityEngine.UI.Button[])ReadRegionalCup(view, "pageNumbers");
                    var arrow = (UnityEngine.UI.Button)ReadRegionalCup(view, "nextPlan");
                    Require(!((UnityEngine.UI.Button)ReadRegionalCup(view, "start")).interactable &&
                        Label("planTitle") == (english ? "Select a training plan" : "请选择训练计划") &&
                        Label("planDetails").Contains(english ? "stamina and XP" : "体力和经验") &&
                        !numbers[0].interactable && arrow.transform.Find("Image (1)").GetComponent<UnityEngine.UI.Image>()
                            .sprite?.name == "btn_arrow6", "Training must reopen without a default purchase in either language.");
                    string FirstRow() => rows[0].GetComponentInChildren<UnityEngine.UI.Text>().text;
                    Require(FirstRow().Contains(english ? "stamina" : "体力") && FirstRow().Contains(english ? "XP" : "经验"),
                        "The plan list must disclose both costs before selection.");
                    rows[0].onClick.Invoke();
                    string originalPlayer = Label("memberTitle");
                    var inspect = (UnityEngine.UI.Button)ReadRegionalCup(view, "inspectPlayer");
                    inspect.onClick.Invoke();
                    var playerWindow = (RectTransform)ReadRegionalCup(view, "playerPicker");
                    UnityEngine.UI.Button PlayerButton(string id) =>
                        playerWindow.GetComponentsInChildren<UnityEngine.UI.Button>().Single(button => button.name == id);
                    Require(ButtonText("inspectPlayer") == (english ? "Profiles" : "选手资料") &&
                        PlayerButton("Select Training Player").GetComponentInChildren<UnityEngine.UI.Text>().text ==
                            (english ? "Select and return" : "选定并返回") && !inspect.IsInteractable(),
                        "The player picker must refresh its language and isolate the training controls.");
                    PlayerButton("Next Training Player").onClick.Invoke();
                    var quote = playerWindow.GetComponentsInChildren<UnityEngine.UI.Text>().Single(label => label.name == "Training Profile Quote");
                    Require(quote.text.Contains(labels[0]) && quote.text.Contains(english ? "Stamina" : "体力") &&
                        quote.text.Contains(english ? "XP" : "经验"), "The selected plan must follow the preview.");
                    playerWindow.Find("Training Player Profile/Btn_Close").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                    Require(!playerWindow.gameObject.activeSelf && inspect.IsInteractable() &&
                        Label("memberTitle") == originalPlayer && Label("planTitle") == labels[0],
                        "Closing the original side frame must cancel the preview without clearing the plan.");
                    if (labels.Length > rows.Length)
                    {
                        numbers[1].onClick.Invoke();
                        var locate = (UnityEngine.UI.Button)ReadRegionalCup(view, "locatePlan");
                        Require(!numbers[1].interactable && locate.gameObject.activeSelf &&
                            locate.GetComponentInChildren<UnityEngine.UI.Text>().text == (english ? "Find plan · 1" : "定位计划 · 1") &&
                            FirstRow().StartsWith(labels[rows.Length]) && Label("planTitle") == labels[0],
                            "Jumping pages must keep the selected quote.");
                        locate.onClick.Invoke();
                        Require(!numbers[0].interactable && !locate.gameObject.activeSelf && FirstRow().StartsWith(labels[0]),
                            "Locating the selection must restore its page.");
                    }
                    Require(labels.Length > 0 && Label("planTitle") == labels[0] &&
                        (english ? labels.All(label => label.Contains("Lv. ") && label.All(c => c < '\u4e00')) :
                            labels.SequenceEqual(chinese)) &&
                        Label("memberStats").Contains(english ? "Stamina" : "体力") &&
                        Label("planDetails").Contains(english ? "XP" : "经验") &&
                        ButtonText("guide") == (RegionalCupItems(InvokeRegionalCup(league, "CoachesOn", league.OpeningDate)).Length > 0
                            ? (english ? "Solo training · Choose coach" : "自主训练 · 选择教练")
                            : (english ? "Solo training · No coaches available" : "自主训练 · 暂无教练")) &&
                        ButtonText("start") == (english ? "Start training" : "开始训练") &&
                        ButtonText("research") == (game == Game.FPS ? (english ? "Map research" : "地图理解研发") :
                            (english ? "Skill research" : "技巧研发")), "Reopening training must refresh costs, names and actions.");
                    var compare = (UnityEngine.UI.Button)ReadRegionalCup(view, "compareCoaches");
                    Require(ButtonText("compareCoaches") == (english ? "Compare coaches" : "比较教练") &&
                        compare.interactable == (RegionalCupItems(InvokeRegionalCup(league, "CoachesOn", league.OpeningDate)).Length > 0),
                        "Both projects must expose comparison only with a coach on duty.");
                    if (compare.interactable)
                    {
                        compare.onClick.Invoke();
                        var picker = (RectTransform)ReadRegionalCup(view, "coachPicker");
                        string Caption(string id) => picker.GetComponentsInChildren<UnityEngine.UI.Text>(true)
                            .Single(text => text.name == id).text;
                        Require(Caption("Training Coach Impact") == (english ? "No teammates affected" : "不影响其他选手") &&
                            Caption("Training Coach Projection") == (english ? "Solo training · No coach bonus" : "自主训练 · 无教练加成"),
                            "Coach comparison must reopen in the selected language without a stale assignment.");
                        picker.GetComponentsInChildren<UnityEngine.UI.Button>().Single(button => button.name == "Training Coach 0")
                            .onClick.Invoke();
                        Require(Caption("Training Coach Projection").Contains(english ? "Teammate bonuses" : "队友指导加成"),
                            "Coach selection must explain the bonus comparison in both languages.");
                        InvokeRegionalCup(view, "CloseCoachPicker");
                    }
                    Require((string)InvokeRegionalCup(model, "StartBlockWithCoach", -1, -1, 0, league.OpeningDate) ==
                        (english ? "The player has left the club." : "选手已离开俱乐部"),
                        "A missing player must block training in the current language.");
                    InvokeRegionalCup(view, "Close");
                }
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, previous);
                else PlayerPrefs.DeleteKey(key);
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        internal static void ValidateManagerStartMatrix()
        {
            var formNations = RegionalCupItems(ReadRegionalCup(ReadRegionalCup(CreateLeague(), "IdentityEditConfig"), "Nations"));
            var fpsLeagueIds = new Dictionary<string, int> { ["AS"] = 31, ["EU"] = 32, ["NASA"] = 33, ["AFME"] = 34 };
            var mobaLeagueIds = new Dictionary<string, int> { ["CN"] = 231, ["KR"] = 232, ["EU"] = 233, ["NA"] = 234, ["WC"] = 235 };
            var allFinance = (Finance[])Enum.GetValues(typeof(Finance));
            int validated = 0;
            foreach (var game in new[] { Game.MOBA, Game.FPS })
            {
                var (leagueIds, field) = game == Game.MOBA ? (mobaLeagueIds, "MobaDivision") : (fpsLeagueIds, "FpsDivision");
                var openings = formNations.Select(nation => ((string)ReadRegionalCup(nation, "Code"),
                        ((string[])ReadRegionalCup(nation, "Regions"))[0], (string)ReadRegionalCup(nation, field)))
                    .OrderBy(item => item.Item1, StringComparer.Ordinal).ToArray();
                Require(openings.Length == 58 && openings.Select(item => item.Item3).ToHashSet().SetEquals(leagueIds.Keys),
                    $"The authored country list must map all 58 countries to the original {game} divisions.");
                foreach (var (nation, region, division) in openings)
                {
                    bool testAllFinance = game == Game.MOBA ? nation is "CHN" or "KOR" or "GER" or "USA" or "AUS" :
                        division == "AS" || nation is "GER" or "USA" or "KSA";
                    foreach (var finance in testAllFinance ? allFinance : new[] { Finance.Normal })
                    {
                        ValidateManagerStart(nation, region, game, division, leagueIds[division], finance);
                        validated++;
                    }
                }
            }
            LegacyOpeningMobaSeriesValidation.ValidateDeciders();
            LegacyOpeningCommunicationValidation.Run();
            LegacyOpeningStaffRecruitmentValidation.RunUnlocks();
            ValidatePlayerConcernLanguages();
            ValidateLiveTacticsLanguages();
            Debug.Log("MOBA BO3 and BO5 deciders validated with revised drafts, result reload and duplicate rejection.");
            Debug.Log($"Manager start matrix validated: {validated} original country, mode and finance combinations, native first match and reload.");
        }

        internal static void ValidateMobaDivisionSeasons()
        {
            var formNations = RegionalCupItems(ReadRegionalCup(ReadRegionalCup(CreateLeague(), "IdentityEditConfig"), "Nations"));
            var cases = new[] { ("CHN", 231, 221, 211), ("KOR", 232, 222, 212), ("GER", 233, 223, 213),
                ("USA", 234, 224, 214), ("AUS", 235, 225, 215) };
            foreach (var (nation, lowerId, middleId, topId) in cases)
            {
                var formNation = formNations.Single(entry => (string)ReadRegionalCup(entry, "Code") == nation);
                string region = ((string[])ReadRegionalCup(formNation, "Regions"))[0];
                var config = LegacyOpeningConfig.Load(nation, Game.MOBA, 2, Finance.Normal);
                var identity = new LegacyOpeningLeague.ClubIdentity("Division Test", "Manager", "1_1_1_1_1_1", nation, region);
                var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
                league.SelectLeague(lowerId);
                league.ConfirmTeam();
                var world = league.GetWorldMobaTeams();
                int playerId = league.Teams[config.PlayerSlotIndex].Id;
                Require(world.Count == 240 && world.Count(team => team.Id == playerId) == 1 &&
                    league.GetWorldTopDivisionFixtures(topId, league.OpeningDate).Count == 132,
                    $"{nation} must inherit its own slot in the full MOBA world pool and use its own top division schedule.");

                var signup = new DateTime(league.OpeningDate.Year, 2, 1);
                var (cupLeague, _) = Reload(league, signup);
                var cup = InvokeRegionalCup(cupLeague, "GetOpeningCupEdition", 501, signup.Year);
                Require((bool)InvokeRegionalCup(cup, "Register", signup), $"{nation} must be able to register for the original February cup.");
                var entrants = RegionalCupEntrants(cupLeague, signup.Year, 501);
                var (cupReload, _) = Reload(cupLeague, signup);
                Require(entrants.SequenceEqual(RegionalCupEntrants(cupReload, signup.Year, 501)) &&
                    entrants.Distinct().Count() == 7 && !entrants.Contains(playerId) &&
                    entrants.All(id => world.Any(team => team.Id == id)),
                    $"{nation} must restore the cup draw against distinct clubs from the original world pool.");

                SettleControlledRegularSeason(league, runnerUp: false);
                var summer = league.NextSeasonStartDate;
                Require(league.GetNextSeasonMembership(league.RegularSeasonEndDate)?.LeagueId == middleId &&
                    league.GetEnrolledLeagueId(summer) == middleId,
                    $"{nation} must promote into its own second tier.");
                var (restored, _) = Reload(league, summer);
                var middle = restored.GetSummerStandings(middleId, summer);
                var cupPool = RegionalCupItems(InvokeRegionalCup(restored, "GetRegisteredCupTeams", config.Division + "3", summer))
                    .Cast<LegacyOpeningLeague.LeagueTeam>();
                Require(restored.GetEnrolledLeagueId(summer) == middleId && cupPool.Any(team => team.Id == playerId) &&
                    middle.Rows.Count == 12 && middle.Rows.Count(row => row.IsPlayer) == 1,
                    $"{nation} must restore its promotion and draw cup entrants from the updated domestic registration.");
                Debug.Log($"MOBA division season validated: {nation}/{config.Division}, {lowerId} to {middleId}, top division {topId}, cup and reload.");
            }
        }

        internal static void ValidateMobaAdvancedOpening()
        {
            var formNations = RegionalCupItems(ReadRegionalCup(ReadRegionalCup(CreateLeague(), "IdentityEditConfig"), "Nations"));
            var cases = new[] { ("CHN", 231, 221, 211), ("KOR", 232, 222, 212), ("GER", 233, 223, 213),
                ("USA", 234, 224, 214), ("AUS", 235, 225, 215) };
            foreach (var (nation, bottomId, middleId, topId) in cases)
            {
                var formNation = formNations.Single(entry => (string)ReadRegionalCup(entry, "Code") == nation);
                string region = ((string[])ReadRegionalCup(formNation, "Regions"))[0];
                foreach (int startId in new[] { middleId, topId })
                {
                    var config = LegacyOpeningConfig.Load(nation, Game.MOBA, 2, Finance.Normal);
                    var opening = LegacyOpeningConfig.Load(nation, Game.MOBA, startId == middleId ? 3 : 4, Finance.Normal);
                    var identity = new LegacyOpeningLeague.ClubIdentity("MOBA Advanced", "Manager", "1_1_1_1_1_1", nation, region);
                    var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
                    league.SelectLeague(bottomId);
                    var edits = league.CapturePlayerEdits();
                    edits[0] = new LegacyOpeningLeague.PlayerEdit("MobaPilot", "Alex", "Morgan", nation, "");
                    Require(league.ApplyPlayerEdits(edits) == LegacyOpeningLeague.PlayerEditRejection.None,
                        "The original roster must accept the identity before changing its league.");
                    league.BackToLeagueSelection();
                    Require(league.GetLeagueSkillChart(startId, 100f).TotalWidth > 0,
                        "The selected higher tier must have a specialization chart.");
                    league.SelectLeague(startId);
                    Require(league.CapturePlayerEdits()[0].Nickname == "MobaPilot",
                        "Changing tiers must keep the original roster's edited identity.");
                    league.ConfirmTeam();

                    int playerId = league.Teams[opening.PlayerSlotIndex].Id;
                    var world = league.GetWorldMobaTeams();
                    Require(world.Count == 240 && world.Count(team => team.Id == playerId && team.ClubId == int.MaxValue) == 1 &&
                        league.Teams[opening.PlayerSlotIndex].OriginalSlotClubId == opening.PlayerSlot.ClubId &&
                        league.GetEnrolledLeagueId(league.OpeningDate) == startId &&
                        league.RegularFixtures.Count == 132 && league.RegularFixtures.All(fixture => fixture.SeasonId % 1000 == startId),
                        $"{nation}/{startId} must inherit the original club slot and regular schedule.");

                    var signup = new DateTime(league.OpeningDate.Year, 2, 1);
                    var (cupLeague, _) = Reload(league, signup);
                    var cup = InvokeRegionalCup(cupLeague, "GetOpeningCupEdition", 501, signup.Year);
                    Require((bool)InvokeRegionalCup(cup, "Register", signup), "The higher tier must be able to register for the February cup.");
                    var entrants = RegionalCupEntrants(cupLeague, signup.Year, 501);
                    var (cupReload, _) = Reload(cupLeague, signup);
                    Require(entrants.Length == 7 && !entrants.Contains(playerId) &&
                        entrants.SequenceEqual(RegionalCupEntrants(cupReload, signup.Year, 501)),
                        "The original February draw must survive reloading the higher tier.");

                    var (season, _) = Reload(league, league.OpeningDate);
                    var firstDay = league.RegularFixtures[0].Date.Date;
                    league.AdvanceAiMatchesThrough(firstDay);
                    var fixture = league.GetDuePlayerFixture(firstDay, _ => false);
                    Require(fixture?.CompetitionId == startId && !fixture.IsFriendly, "The fixture must use the selected league.");
                    PlayRegionalGame(league, firstDay, native: true, win: true);
                    var (firstReload, _) = Reload(league, firstDay);
                    var restoredFixture = RegionalCupItems(InvokeRegionalCup(firstReload, "GetScheduledPlayerFixtures", firstDay))
                        .Cast<LegacyOpeningLeague.PlayerFixture>().Single(item => item.CompetitionId == startId);
                    Require(firstReload.GetStandings(firstDay).SettledMatches == 6 && restoredFixture != null &&
                        firstReload.GetMobaResult(restoredFixture)?.WinnerTeamId ==
                            league.GetMobaResult(fixture).WinnerTeamId &&
                        RetirementLineup(firstReload).Select(member => member.Draft.PlayerIdentity.Name)
                            .SequenceEqual(RetirementLineup(league).Select(member => member.Draft.PlayerIdentity.Name)),
                        "The original first match results and roster names must survive reloading.");

                    SettleControlledSeason(season, season.RegularFixtures, startId == topId ? 11 : 1);
                    var close = season.RegularSeasonEndDate;
                    var summer = season.NextSeasonStartDate;
                    if (startId == topId)
                    {
                        (season, _) = Reload(season, close);
                        var playoff = season.GetNextPlayerFixture(close, _ => false);
                        Require(playoff is { IsRelegationPlayoff: true, BestOf: 1 } && playoff.CompetitionId == topId &&
                            season.GetNextSeasonMembership(playoff.Date) == null,
                            "The recalled eleventh-place top-tier team must play the original relegation fixture.");
                        PlayRegionalGame(season, playoff.Date.Date, native: false, win: false);
                    }
                    int expected = startId == middleId ? topId : middleId;
                    InvokeRegionalCup(season, "AdvancePromotionThrough", summer.AddDays(-1));
                    Require(season.GetNextSeasonMembership(summer)?.LeagueId == expected &&
                        InvokeRegionalCup(season, "CaptureHigherOpeningPlayoffs", summer) is Array aiPlayoffs &&
                        aiPlayoffs.Length == (startId == topId ? 1 : 2),
                        "The initial tier must advance both ranking exchanges and capture the settled AI playoffs.");
                    var (restored, _) = Reload(season, summer);
                    Require(restored.StartingLeagueId == startId && restored.GetEnrolledLeagueId(summer) == expected &&
                        restored.GetNextSeasonFixtures(summer).Count == 132 &&
                        restored.GetNextSeasonFixtures(summer).All(match => match.SeasonId % 1000 == expected) &&
                        restored.GetWorldMobaTeams().Count == 240,
                        "The July checkpoint must rebuild the active league and complete world pool.");
                    Debug.Log($"MOBA advanced opening validated: {nation}/{startId} to {expected}, first match, February cup and July reload.");
                }
            }
        }

        internal static void ValidateMobaAdvancedWorldCup()
        {
            const int topId = 213;
            const int cupId = LegacyOpeningWorldCup.MidSeason;
            var config = LegacyOpeningConfig.Load("GER", Game.MOBA, 2, Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("World Qualifier", "Manager", "1_1_1_1_1_1", "GER", "Berlin");
            var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
            league.SelectLeague(topId);
            league.ConfirmTeam();
            var qualifier = LegacyOpeningWorldCup.Load(cupId, league.OpeningDate.Year);
            Require(league.GetWorldCupStatus(cupId, qualifier.QualificationDate).Entry == LegacyOpeningLeague.WorldCupEntry.AwaitingStandings,
                "The midsplit competition must wait for the player to complete the top-tier schedule.");
            SettleControlledRegularSeason(league, runnerUp: false);
            var status = league.GetWorldCupStatus(cupId, qualifier.QualificationDate);
            int playerId = league.Teams.Single(team => team.ClubId == int.MaxValue).Id;
            Require(status.Entry == LegacyOpeningLeague.WorldCupEntry.PlayerQualified &&
                status.QualificationStandings[topId].Rows[0].TeamId == playerId &&
                status.Groups.SelectMany(group => group).Count(team => team.Id == playerId) == 1,
                "The European champion must qualify in the actual registered top-tier slot.");
            var (restored, _) = Reload(league, qualifier.QualificationDate);
            var match = restored.GetNextPlayerFixture(qualifier.QualificationDate, _ => false);
            Require(match is { IsWorldCup: true } && match.CompetitionId == cupId,
                "Loading the qualified team must offer the original world cup fixture.");
            for (int game = 0; game < match.BestOf && restored.GetMobaResult(match) == null; game++)
                PlayRegionalGame(restored, match.Date.Date, native: false, win: true);
            var result = restored.GetMobaResult(match);
            Require(result?.WinnerTeamId == playerId, "The qualified club must settle its first cup series.");
            var (completed, _) = Reload(restored, match.Date.Date);
            var after = completed.GetWorldCupStatus(cupId, match.Date.Date);
            Require(after.Entry == LegacyOpeningLeague.WorldCupEntry.PlayerQualified &&
                after.QualificationStandings[topId].Rows[0].TeamId == playerId &&
                after.SettledPlayerMatches.Any(item => item.Fixture.Date == match.Date &&
                    item.Fixture.Team2Id == match.Team2Id && item.WinnerTeamId == playerId),
                "The completed cup fixture and the earned qualification must survive another load.");
            Debug.Log("MOBA advanced world cup validated: European top-tier qualification, first cup series and reload.");
        }

        private static void ValidateManagerStart(string nation, string region, Game game, string division, int leagueId, Finance finance)
        {
            var config = LegacyOpeningConfig.Load(nation, game, 2, finance);
            var identity = new LegacyOpeningLeague.ClubIdentity($"{nation} {game} {finance}", "Manager", "1_1_1_1_1_1", nation, region);
            var league = new LegacyOpeningLeague(config, identity, 17729, 38467);
            league.SelectLeague(config.LeagueId);
            if (nation == "CHN" && finance == Finance.Normal)
                ValidateSetupStaffLanguages(league, game);
            league.ConfirmTeam();
            var starters = RetirementLineup(league);
            Require(league.SupportedLeagueId == leagueId && config.Division == division && league.Balance == config.InitialFunds &&
                league.InitialCredit == config.InitialCredit && starters.Length == 5 &&
                starters.All(member => member.Draft.PlayerIdentity.Nation == nation) && league.PlayerClub.Region == region,
                $"Opening setup must register {nation}/{game}/{finance} with the original league, funds and five local starters.");

            var first = league.FriendlyFixtures[0].Date.Date;
            if (nation == "CHN" && finance == Finance.Normal)
            {
                ValidateTrainingLanguages(league, game);
                // Keep future notices and their acknowledgement out of the opening fixture.
                var reminders = new LegacyOpeningLeague(config, identity, 17729, 38467);
                reminders.SelectLeague(config.LeagueId);
                reminders.ConfirmTeam();
                reminders.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.PlayerRenewal, true);
                reminders.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.PlayerRenewal, false);
                var member = RetirementLineup(reminders)[0];
                var before = member.Contract.EndDate.Date.AddDays(-90);
                InvokeRetirement(reminders, "ProcessContractReminders", before);
                ConfirmReminderInMailbox(reminders, member, before);
            }
            var fixture = league.GetDuePlayerFixture(first, _ => false);
            Require(fixture != null && fixture.IsFriendly, $"{game} {finance} must start with the original first friendly.");
            int winner;
            if (game == Game.MOBA)
            {
                var match = PlayRegionalGame(league, first, native: true, win: true);
                if (nation == "CHN" && finance == Finance.Normal)
                    ValidateMatrixRecording(league, match);
                winner = league.GetMobaResult(fixture).WinnerTeamId;
            }
            else
            {
                var input = MatrixFpsInput(league, fixture, 17729);
                var simulation = new LegacyFpsMatchSimulation(input);
                var frame = simulation.Capture();
                for (int tick = 0; !frame.WinnerSide.HasValue && tick < 25000; tick++)
                {
                    simulation.AdvanceTick();
                    if (simulation.Rounds.Count > (frame.LastRound?.Round ?? 0))
                        frame = simulation.Capture();
                }
                Require(frame.WinnerSide.HasValue, "The native FPS match must finish before recording.");
                LegacyOpeningLeague.LeagueTeam Team(int id) =>
                    (LegacyOpeningLeague.LeagueTeam)InvokeRegionalCup(league, "GetMatchTeam", id);
                var replay = LegacyOpeningFpsReplay.Capture(input, Team(fixture.Team1Id), Team(fixture.Team2Id),
                    simulation.TacticCommands, simulation.ElapsedTicks);
                Require(league.TryRecordFpsMatch(fixture, input.Seed, frame.FirstScore, frame.SecondScore, input.MapId, replay),
                    "Manager opening must record the native FPS match.");
                winner = league.GetFpsMatchResult(fixture).WinnerTeamId;
            }

            var (loaded, _) = Reload(league, first);
            var completed = RegionalCupItems(InvokeRegionalCup(loaded, "GetScheduledPlayerFixtures", first))
                .Cast<LegacyOpeningLeague.PlayerFixture>().Single(item => item.IsFriendly);
            int restoredWinner = game == Game.MOBA ? loaded.GetMobaResult(completed).WinnerTeamId :
                loaded.GetFpsMatchResult(completed).WinnerTeamId;
            Require(winner == restoredWinner && completed.Team2Id == fixture.Team2Id &&
                (Finance)ReadRegionalCup(loaded, "FinanceLevel") == finance && league.InitialCredit == loaded.InitialCredit &&
                league.Balance == loaded.Balance && loaded.GetDuePlayerFixture(first, _ => false) == null &&
                loaded.PlayerClub.Nation == nation && loaded.PlayerClub.Region == region && loaded.SupportedLeagueId == leagueId &&
                RetirementLineup(loaded).Select(member => (member.Id, member.Draft.PlayerIdentity.Nation)).SequenceEqual(
                    starters.Select(member => (member.Id, member.Draft.PlayerIdentity.Nation))),
                $"Result, location, funds and roster must survive reloading {nation}/{game}/{finance}.");
            if (game == Game.FPS)
            {
                var saved = loaded.GetFpsMatchResult(completed).Replay;
                var original = league.GetFpsMatchResult(fixture).Replay;
                Require(saved != null && saved.FinishedTick == original.FinishedTick && saved.Input.Rules == original.Input.Rules &&
                    saved.Input.FirstForceBuyTendency == original.Input.FirstForceBuyTendency &&
                    saved.Input.SecondForceBuyTendency == original.Input.SecondForceBuyTendency &&
                    saved.Input.First.Concat(saved.Input.Second).Select(p => (p.MemberId, p.OverallRating, p.Ak47CriticalBonus))
                        .SequenceEqual(original.Input.First.Concat(original.Input.Second)
                            .Select(p => (p.MemberId, p.OverallRating, p.Ak47CriticalBonus))),
                    "Opening replay inputs must survive the first manager checkpoint.");
            }
            if (nation == "CHN" && finance == Finance.Normal)
                ValidateBilingualMatchReport(loaded, completed, game);
            Debug.Log($"Manager matrix {nation}/{game}/{finance}: {first:yyyy-MM-dd}, winner {winner}, balance {loaded.Balance}.");
        }

        private static void ValidateRecordedTactics(object recording, LegacyOpeningMobaMatchInput input)
        {
            var type = recording.GetType();
            var copy = JsonUtility.FromJson(JsonUtility.ToJson(recording), type);
            var playbackType = type.GetMethod("RecordOrders", Internal).GetParameters()[1].ParameterType;
            var playback = playbackType.GetConstructors(Internal).Single().Invoke(new object[] { input.Player });
            var original = (int[])InvokeRegionalCup(input.Player, "CopyLiveInstructions");
            var lanes = ReadRegionalCup(input.Player, "CustomLanes");
            int tick = LegacyMobaMatchClock.StartingTick;
            var liveChanges = new List<object>();
            void Record(int[] instructions, object routing, bool changed)
            {
                Require((bool)InvokeRegionalCup(playback, "TryOpenTactics", tick * LegacyMobaMatchClock.SecondsPerTick) &&
                    (bool)InvokeRegionalCup(playback, "CloseTactics", instructions, routing) == changed &&
                    (bool)InvokeRegionalCup(playback, "ConsumeTacticsRefresh"),
                    "Both confirmation and cancellation must refresh live strategy.");
                liveChanges.Add(ReadRegionalCup(playback, "LastChange"));
                InvokeRegionalCup(copy, "RecordOrders", tick, playback);
                tick += 300 / LegacyMobaMatchClock.SecondsPerTick;
            }
            // A rejected edit still closes the paused dialog, refreshes strategy
            // and consumes the same five-minute window as an explicit cancellation.
            var rejected = playbackType.GetConstructors(Internal).Single().Invoke(new object[] { input.Player });
            var otherLane = InvokeRegionalCup(lanes, "WithAssignment", 0, ((int)InvokeRegionalCup(lanes, "GetAssignment", 0) + 1) % 3);
            int seconds = tick * LegacyMobaMatchClock.SecondsPerTick;
            var invalidOrders = new List<int[]> { Array.Empty<int>(), original.Take(original.Length - 1).ToArray(),
                original.Append(0).ToArray() };
            for (int i = 0; i < original.Length; i++)
            {
                var invalid = (int[])original.Clone();
                invalid[i] = i == 1 ? 0 : i == 0 ? 5 : 3;
                invalidOrders.Add(invalid);
            }
            foreach (var invalid in invalidOrders)
            {
                Require((bool)InvokeRegionalCup(rejected, "TryOpenTactics", seconds) &&
                    !(bool)InvokeRegionalCup(rejected, "CloseTactics", invalid, otherLane) &&
                    !(bool)ReadRegionalCup(rejected, "Paused") && !(bool)ReadRegionalCup(rejected, "TacticsChanged") &&
                    ReadRegionalCup(rejected, "LastChange") == null &&
                    ((IEnumerable<int>)ReadRegionalCup(rejected, "Instructions")).SequenceEqual(original) &&
                    ReadRegionalCup(rejected, "CustomLanes").Equals(lanes) &&
                    (bool)InvokeRegionalCup(rejected, "ConsumeTacticsRefresh") &&
                    !(bool)InvokeRegionalCup(rejected, "ConsumeTacticsRefresh") &&
                    !(bool)InvokeRegionalCup(rejected, "TryOpenTactics", seconds + 299),
                    "Invalid live orders must leave both strategy and routing intact and refresh once.");
                seconds += 300;
            }
            Record(null, lanes, false);
            int[] changedOrders = (int[])original.Clone();
            changedOrders[0] = (original[0] + 1) % 5;
            Record(changedOrders, lanes, true);
            Record(null, lanes, false);
            int lane = (int)InvokeRegionalCup(lanes, "GetAssignment", 0);
            var routed = InvokeRegionalCup(lanes, "WithAssignment", 0, (lane + 1) % 3);
            Record(changedOrders, routed, true);
            Record(original, lanes, true);
            var restored = JsonUtility.FromJson(JsonUtility.ToJson(copy), type);
            Require((bool)InvokeRegionalCup(restored, "CanPlay", tick) &&
                Enumerable.Range(0, 5).Select(index => (bool)InvokeRegionalCup(restored, "ChangedOrdersAt", index))
                    .SequenceEqual(new[] { false, true, false, true, true }) &&
                ((int[])InvokeRegionalCup(input.Player, "CopyLiveInstructions")).SequenceEqual(original),
                "A replay must distinguish canceled edits, instruction changes, lane changes and reversions after reload.");
            var describe = type.Assembly.GetType("ESportsClub.Club.LegacyOpeningMobaLiveTacticsView", true)
                .GetMethod("DescribeChange", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            string Caption(object change) => (string)describe.Invoke(null, new object[] { change });
            // Exercise all six rows, including the mid-gank offset and the separate
            // defence wording. These buffers are independent from the recorded game.
            var allOrders = playbackType.GetConstructors(Internal).Single().Invoke(new object[] { input.Player });
            int[] firstOrders = { 0, 4, 1, 2, 0, 2 };
            int[] finalOrders = { 4, 1, 0, 1, 2, 1 };
            Require((bool)InvokeRegionalCup(allOrders, "TryOpenTactics", seconds), "Open the first tactics preset.");
            InvokeRegionalCup(allOrders, "CloseTactics", firstOrders, lanes);
            InvokeRegionalCup(allOrders, "ConsumeTacticsRefresh");
            Require((bool)InvokeRegionalCup(allOrders, "TryOpenTactics", seconds + 300) &&
                (bool)InvokeRegionalCup(allOrders, "CloseTactics", finalOrders, lanes),
                "A full instruction change must be recorded at the end of the cooldown.");
            var fullChange = ReadRegionalCup(allOrders, "LastChange");
            const string language = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(language);
            int previousLanguage = PlayerPrefs.GetInt(language);
            try
            {
                // Editing the same UI buffer must not rewrite a past feed entry.
                changedOrders[0] = original[0];
                foreach (bool english in new[] { false, true, false })
                {
                    PlayerPrefs.SetInt(language, english ? 1 : 0);
                    var captions = Enumerable.Range(0, 5)
                        .Select(index => Caption(InvokeRegionalCup(restored, "ChangeAt", index))).ToArray();
                    string[] summary = english
                        ? new[] { "Jungler: Focus on Farming", "Mid roam: Gank Top", "Top: Play Safe",
                            "Mid: Balanced", "Bot: Aggressive", "Defense: Normal" }
                        : new[] { "打野：关注自身", "中路游走：游走上路", "上路：保守", "中路：普通", "下路：激进", "防守：普通" };
                    Require(Caption(fullChange).EndsWith(string.Join(" / ", summary), StringComparison.Ordinal),
                        "The event feed must use each tactics dropdown's actual label and index.");
                    string role = english ? "Jungler: " : "打野：";
                    string route = (bool)ReadRegionalCup(lanes, "Enabled")
                        ? (english ? "Custom lanes" : "自定义分路") : (english ? "Standard lanes" : "常规分路");
                    Require(captions.SequenceEqual(liveChanges.Select(Caption)) && captions[0] == "" && captions[2] == "" &&
                        captions[1].Contains(role) && !captions[1].Contains(route) &&
                        !captions[3].Contains(role) && captions[3].Contains(route) &&
                        captions[3].Contains(english ? "Top → " : "上单 → ") &&
                        ((bool)ReadRegionalCup(lanes, "Enabled") || captions[3].Contains(english ? "(inactive)" : "备用自定义分路")) &&
                        captions[4].Contains(role) && captions[4].Contains(route) && captions[4] != captions[3],
                        "Live and reloaded orders must describe only changed settings and ignore cancellations in both languages.");
                }
            }
            finally
            {
                if (hadLanguage)
                    PlayerPrefs.SetInt(language, previousLanguage);
                else
                    PlayerPrefs.DeleteKey(language);
            }
            int first = LegacyMobaMatchClock.StartingTick;
            int interval = 300 / LegacyMobaMatchClock.SecondsPerTick;
            Require(!(bool)InvokeRegionalCup(recording, "CanPlay", first) &&
                !(bool)InvokeRegionalCup(restored, "CanPlay", tick - interval),
                "Neither a zero-duration game nor an edit at the terminal tick can be replayed.");
            void CheckInterval(int start, int next, int finish, bool valid)
            {
                var sample = JsonUtility.FromJson(JsonUtility.ToJson(recording), type);
                InvokeRegionalCup(sample, "RecordOrders", start, playback);
                InvokeRegionalCup(sample, "RecordOrders", next, playback);
                var roundTrip = JsonUtility.FromJson(JsonUtility.ToJson(sample), type);
                Require((bool)InvokeRegionalCup(roundTrip, "CanPlay", finish) == valid,
                    $"Invalid replay cooldown decision at ticks {start} and {next}.");
            }
            CheckInterval(first - 1, first + interval, tick, false);
            CheckInterval(first, first, tick, false);
            CheckInterval(first, first + interval - 1, tick, false);
            CheckInterval(first, first + interval, tick, true);
            CheckInterval(first + 1, first + interval + 2, tick, true);
            CheckInterval(first, int.MinValue, tick, false);
        }

        private static void ValidateScorecardLanguages(LegacyOpeningLeague league, LegacyOpeningMobaResult result)
        {
            const string key = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            var parent = new GameObject("Scorecard language QA", typeof(RectTransform));
            try
            {
                PlayerPrefs.SetInt(key, 1);
                var combat = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningMobaSpectatorView", true)
                    .GetMethod("CombatSummary", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                var objectiveSummary = combat.DeclaringType.GetMethod("ObjectiveSummary",
                    System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                string Objectives(int towers, int dragons) => (string)objectiveSummary.Invoke(null, new object[] { towers, dragons });
                string Summary(int kills, int deaths, int assists) =>
                    (string)combat.Invoke(null, new object[] { kills, deaths, assists });
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningMobaResultView", true);
                var view = type.GetConstructors(Internal).Single().Invoke(new object[] { parent.transform, null, null, null });
                string Label(string field) => ((UnityEngine.UI.Text)ReadRegionalCup(view, field)).text;
                string Caption(string field) => ((UnityEngine.UI.Button)ReadRegionalCup(view, field))
                    .GetComponentInChildren<UnityEngine.UI.Text>(true).text;
                string score = null;
                foreach (int language in new[] { 1, 0, 1 })
                {
                    PlayerPrefs.SetInt(key, language);
                    bool english = language == 1;
                    Require(Objectives(0, 0) == "" &&
                        Objectives(1, 0) == (english ? "destroyed 1 tower" : "摧毁 1 座防御塔") &&
                        Objectives(0, 1) == (english ? "defeated 1 dragon" : "击杀 1 条巨龙") &&
                        Objectives(3, 2) == (english ? "destroyed 3 towers · defeated 2 dragons" : "摧毁 3 座防御塔 · 击杀 2 条巨龙"),
                        "A single frame must report every tower and dragon credited to the team.");
                    Require(Summary(0, 0, 0) == "" && Summary(0, 1, 0) == (english ? "1 death" : "阵亡 1 次") &&
                        Summary(1, 0, 1) == (english ? "+1 kill · +1 assist" : "获得 1 次击杀 · 获得 1 次助攻") &&
                        Summary(2, 2, 3) == (english ? "+2 kills · 2 deaths · +3 assists" : "获得 2 次击杀 · 阵亡 2 次 · 获得 3 次助攻"),
                        "Combined spectator events must preserve every positive counter in the current language.");
                    InvokeRegionalCup(view, "Show", league, result, null, null);
                    score ??= Label("score");
                    var panel = parent.transform.Find("MOBA Result/Result Panel");
                    var scoreboard = panel.Find("MOBA Scoreboard/Common/Statistics");
                    Require(Label("score") == score && (bool)InvokeRegionalCup(view, "Displays", result) &&
                        Caption("previousGame") == (english ? "Previous report" : "上一局战报") &&
                        Caption("nextGame") == (english ? "Next report" : "下一局战报") &&
                        Caption("replay") == (english ? "Watch replay" : "观看录像") &&
                        Caption("economy") == (english ? "Gold" : "经济") &&
                        Caption("damage") == (english ? "Damage" : "伤害") &&
                        Caption("reportTab") == (english ? "Game result" : "比赛结果") &&
                        Label("oldSave").Contains(english ? "team totals" : "队伍统计") &&
                        Enumerable.Range(1, 2).All(side =>
                        {
                            var title = scoreboard.Find($"team{side}/title");
                            var hits = title.Find("LastHit").GetComponent<UnityEngine.UI.Text>();
                            return hits.isActiveAndEnabled && hits.text == (english ? "CS" : "补刀") &&
                                title.Find("Kill").GetComponent<UnityEngine.UI.Text>().text == (english ? "Kills" : "击杀");
                        }), "Both original scorecard tables and navigation must follow the language without changing the result.");
                    var toggle = panel.Find("Show Game Performance").GetComponent<UnityEngine.UI.Button>();
                    Require(Caption("performanceToggle") == (english ? "Detailed stats" : "详细数据"),
                        "The detailed report entry must follow the current language.");
                    toggle.onClick.Invoke();
                    if (result.Statistics.Player[0].HasDamage)
                        LegacyMobaSpectatorValidation.ValidatePerformance(panel, result, english);
                    else
                    {
                        var details = panel.Find("Game Performance");
                        Require(details.Find("team1/player1/OutPut").GetComponent<UnityEngine.UI.Text>().text == "—" &&
                            details.Find("team2/player5/Suffer").GetComponent<UnityEngine.UI.Text>().text == "—" &&
                            details.Find("Legend").GetComponent<UnityEngine.UI.Text>().text.Contains(
                                english ? "not recorded" : "未记录伤害"),
                            "Unknown damage in an older game must not be shown as zero or highlighted.");
                    }
                    toggle.onClick.Invoke();
                    InvokeRegionalCup(view, "ReportReplayFailure", result);
                    Require(Label("replayError").Contains(english ? "Replay unavailable" : "保留战报") &&
                        (bool)ReadRegionalCup(result, "CanReplay"), "A display error must preserve the saved recording.");
                    InvokeRegionalCup(view, "Close");
                }
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, previous);
                else PlayerPrefs.DeleteKey(key);
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        private static void ValidateMatrixRecording(LegacyOpeningLeague league, LegacyOpeningMobaMatchInput input)
        {
            var result = league.GetMobaResult(input.Fixture);
            var property = typeof(LegacyOpeningMobaResult).GetProperty("Replay", Internal);
            object recording = property.PropertyType.GetConstructor(Internal, null, new[] { typeof(LegacyOpeningMobaMatchInput) }, null)
                .Invoke(new object[] { input });
            property.SetValue(result, recording);
            ValidateScorecardLanguages(league, result);
            var day = input.Fixture.Date.Date;
            LegacyOpeningMobaResult ReloadResult()
            {
                var (loaded, _) = Reload(league, day);
                var fixture = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(loaded, "GetScheduledPlayerFixture", day);
                return loaded.GetMobaResult(fixture);
            }
            var intact = ReloadResult();
            ValidateOlderMobaPerformance(league, day);
            var restored = property.GetValue(intact);
            Require(restored != null && (bool)ReadRegionalCup(intact, "CanReplay"),
                "A native MOBA scorecard must accept its own saved draft.");
            var legacy = (LegacyOpeningMobaResult)typeof(LegacyOpeningMobaResult).GetConstructors(Internal).Single()
                .Invoke(new object[] { result.Fixture, result.Seed, result.WinnerSide, result.FinishedTick,
                    result.Reason, result.Player, result.Opponent, null, result.GameNumber });
            object oldRecording = JsonUtility.FromJson(JsonUtility.ToJson(recording), property.PropertyType);
            property.PropertyType.GetField("schema", Internal).SetValue(oldRecording, 1);
            foreach (string field in new[] { "gameNumber", "seed", "seasonId", "matchId", "team1", "team2" })
                property.PropertyType.GetField(field, Internal).SetValue(oldRecording, 0);
            property.PropertyType.GetField("fixtureTicks", Internal).SetValue(oldRecording, 0L);
            property.SetValue(result, oldRecording);
            var oldResult = ReloadResult();
            oldRecording = property.GetValue(oldResult);
            Require(oldRecording != null && (int)ReadRegionalCup(oldRecording, "schema") == 1 &&
                (bool)ReadRegionalCup(oldResult, "CanReplay"), "Reload must preserve schema 1 without inventing game identity.");
            property.SetValue(result, recording);
            property.SetValue(legacy, oldRecording);
            Require((bool)ReadRegionalCup(legacy, "CanReplay"),
                "Older results without individual statistics must still accept a valid recording.");
            foreach (string field in new[] { "seed", "gameNumber", "seasonId", "matchId", "team1", "team2", "fixtureTicks" })
            {
                object detached = JsonUtility.FromJson(JsonUtility.ToJson(restored), property.PropertyType);
                var member = property.PropertyType.GetField(field, Internal);
                if (member.FieldType == typeof(long))
                    member.SetValue(detached, (long)member.GetValue(detached) ^ 1L);
                else
                    member.SetValue(detached, (int)member.GetValue(detached) ^ 1);
                property.SetValue(legacy, detached);
                Require(!(bool)ReadRegionalCup(legacy, "CanReplay"),
                    $"A recording with a different {field} must not attach even without lane statistics.");
            }
            property.SetValue(legacy, oldRecording);
            var replayInput = (LegacyOpeningMobaMatchInput)InvokeRegionalCup(restored, "CreateInput", intact);
            foreach (object source in new[] { restored, oldRecording })
            {
                object copy = JsonUtility.FromJson(JsonUtility.ToJson(source), property.PropertyType);
                var starters = (Array)ReadRegionalCup(ReadRegionalCup(copy, "blue"), "starters");
                object starter = starters.GetValue(0);
                var mastery = starter.GetType().GetField("mastery");
                var effect = starter.GetType().GetField("activeEffect");
                int selected = (int)ReadRegionalCup(starter, "selectedEffect");
                void CheckStarter(int level, int active, bool valid)
                {
                    mastery.SetValue(starter, level);
                    effect.SetValue(starter, active);
                    starters.SetValue(starter, 0);
                    Require((bool)InvokeRegionalCup(copy, "CanPlay", result.FinishedTick) == valid,
                        "Replay must preserve zero mastery and suppressed effects but reject impossible starter data.");
                }
                CheckStarter(0, 0, true);
                CheckStarter(1, selected, true);
                CheckStarter(-1, 0, false);
                CheckStarter(1, selected == 1 ? 2 : 1, false);
                var skill = starter.GetType().GetField("skill");
                var selectedEffect = starter.GetType().GetField("selectedEffect");
                skill.SetValue(starter, -1);
                CheckStarter(1, 0, false);
                skill.SetValue(starter, 0);
                selectedEffect.SetValue(starter, 0);
                CheckStarter(0, 0, true);
                selectedEffect.SetValue(starter, 1);
                CheckStarter(1, 0, false);
                CheckStarter(1, 1, false);
                foreach (var (side, field) in new[] { ("blue", "hero"), ("red", "hero"), ("blue", "id"), ("red", "id") })
                {
                    object duplicate = JsonUtility.FromJson(JsonUtility.ToJson(source), property.PropertyType);
                    Array Team(string key) => (Array)ReadRegionalCup(ReadRegionalCup(duplicate, key), "starters");
                    var lanes = Team(side);
                    var other = field == "hero" ? Team("blue") : lanes;
                    object lane = lanes.GetValue(1);
                    lane.GetType().GetField(field).SetValue(lane, ReadRegionalCup(other.GetValue(0), field));
                    lanes.SetValue(lane, 1);
                    property.SetValue(legacy, duplicate);
                    Require(!(bool)InvokeRegionalCup(duplicate, "CanPlay", result.FinishedTick) &&
                        !(bool)ReadRegionalCup(legacy, "CanReplay"),
                        "Even without a scorecard, reject a repeated draft hero or a player occupying two lanes.");
                }
                property.SetValue(legacy, oldRecording);
            }
            ValidateRecordedTactics(restored, replayInput);
            ValidateRecordedTactics(oldRecording, replayInput);
            ValidateRebuiltMobaStatistics(restored, replayInput, intact, legacy);
            Require(replayInput.Player.Starters.Concat(replayInput.Opponent.Starters)
                .Select(p => (p.MemberId, p.HeroId, p.SkillIndex, p.ActiveSkillEffectId, p.HeroSkillLevel))
                .SequenceEqual(input.Player.Starters.Concat(input.Opponent.Starters)
                    .Select(p => (p.MemberId, p.HeroId, p.SkillIndex, p.ActiveSkillEffectId, p.HeroSkillLevel))),
                "All ten recorded picks, skills and mastery levels must survive a manager reload.");
            foreach (var (side, field) in new[] { ("blue", "id"), ("red", "hero") })
            {
                // Mutate a detached recording, never the match input or the original recording.
                object copy = JsonUtility.FromJson(JsonUtility.ToJson(recording), property.PropertyType);
                var starters = (Array)ReadRegionalCup(ReadRegionalCup(copy, side), "starters");
                object first = starters.GetValue(0);
                first.GetType().GetField(field).SetValue(first, (int)ReadRegionalCup(first, field) + 1);
                starters.SetValue(first, 0);
                property.SetValue(result, copy);
                var row = RegionalCupItems(InvokeRegionalCup(league, "GetMatchArchive", day)).Single();
                Require(!(bool)ReadRegionalCup(result, "CanReplay") && !(bool)ReadRegionalCup(row, "HasReplay"),
                    "Mail, result and history links must reject a mismatched recording before the next save.");
                var recovered = ReloadResult();
                Require(property.GetValue(recovered) == null && recovered.WinnerTeamId == result.WinnerTeamId &&
                    recovered.Statistics.Player.Select(p => p.MemberId).SequenceEqual(result.Statistics.Player.Select(p => p.MemberId)) &&
                    recovered.Statistics.Opponent.Select(p => p.HeroId).SequenceEqual(result.Statistics.Opponent.Select(p => p.HeroId)),
                    "A mismatched recording must be unavailable without losing the native game or its scorecard.");
            }
            property.SetValue(result, recording);
        }

        // Use the already rebuilt manager recording, with distinct labels even when two
        // players share a nickname. This exercises multi-event jumps as well as no-op seeks.
        private static void ValidateTimelineAttribution(System.Collections.IList frames, LegacyOpeningMobaResult result)
        {
            const string key = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            var view = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningMobaSpectatorView", true);
            object Call(string name, params object[] args) => view.GetMethod(name,
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, args);
            var first = frames[0];
            var last = frames[frames.Count - 1];
            var events = RegionalCupItems(ReadRegionalCup(ReadRegionalCup(last, "Economy"), "Events"));
            var stats = result.Statistics.Player.Concat(result.Statistics.Opponent).ToArray();
            var labels = Enumerable.Range(0, stats.Length).Select(i => $"P{i}").ToArray();
            int EventSide(object entry) => (int)ReadRegionalCup(entry, "Side");
            int Role(object entry, string field) => (int)(LegacyOpeningMobaMatchInput.Position)ReadRegionalCup(entry, field);
            var kills = events.Where(entry => ReadRegionalCup(entry, "Victim") != null).ToArray();
            Require(kills.Length == stats.Sum(player => player.Kills), "Timeline must retain every player kill.");
            var assists = new int[stats.Length];
            foreach (var kill in kills)
            {
                var helpers = (IReadOnlyList<Position>)ReadRegionalCup(kill, "Assistants");
                Require(!helpers.Contains((Position)ReadRegionalCup(kill, "Actor")) && helpers.Distinct().Count() == helpers.Count,
                    "A kill must credit each assistant once and exclude its killer.");
                foreach (var helper in helpers)
                    assists[EventSide(kill) * 5 + (int)helper]++;
            }
            Require(assists.SequenceEqual(stats.Select(player => player.Assists)),
                "Timeline assists must match every player's final score.");
            if (kills.Length > 0)
            {
                // Compare independent lists and a reversed pair without modifying the recorded event.
                var sample = kills[0];
                var constructor = sample.GetType().GetConstructors(Internal).Single(c => c.GetParameters().Length == 6);
                object WithHelpers(params Position[] roles) => constructor.Invoke(new object[] {
                    ReadRegionalCup(sample, "Minute"), EventSide(sample), ReadRegionalCup(sample, "Actor"),
                    ReadRegionalCup(sample, "Victim"), ReadRegionalCup(sample, "Kills"), Array.AsReadOnly(roles) });
                var a = (Position)((Role(sample, "Actor") + 1) % 5);
                var b = (Position)((Role(sample, "Actor") + 2) % 5);
                var pair = WithHelpers(a, b);
                var copy = WithHelpers(a, b);
                var empty = Activator.CreateInstance(sample.GetType());
                Require(pair.Equals(copy) && pair.GetHashCode() == copy.GetHashCode() &&
                    !pair.Equals(WithHelpers(b, a)) && !pair.Equals(WithHelpers(a)) &&
                    empty.Equals(Activator.CreateInstance(sample.GetType())) && !empty.Equals(pair),
                    "Match events must preserve ordered assists across builds, including empty and default values.");
            }
            try
            {
                foreach (int language in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt(key, language);
                    for (int actor = 0; actor < stats.Length; actor++)
                    {
                        var victims = kills.Where(entry => EventSide(entry) * 5 + Role(entry, "Actor") == actor)
                            .Select(entry => labels[(1 - EventSide(entry)) * 5 + Role(entry, "Victim")]).ToArray();
                        string expected = victims.Length == 0 ? "" : (language == 1 ? " · Defeated " : " · 击杀对象 ") +
                            string.Join(" / ", victims);
                        Require(victims.Length == stats[actor].Kills &&
                            (string)Call("KillTargets", first, last, actor, labels) == expected &&
                            (string)Call("KillTargets", last, last, actor, labels) == "",
                            "Replay targets must follow recorded opponents in order without repeating events.");
                    }
                    string Location(LegacyMobaTowerType tower) => (string)Call("TowerName", tower);
                    var names = Enum.GetValues(typeof(LegacyMobaTowerType)).Cast<LegacyMobaTowerType>()
                        .Where(tower => tower != LegacyMobaTowerType.Any).Select(Location).ToArray();
                    Require(names.Distinct().Count() == names.Length && names.All(name => name.Any(c => c >= 0x4e00) == (language == 0)),
                        "Each tower and nexus must have a distinct localized location.");
                    for (int side = 0; side < 2; side++)
                    {
                        int total = (side == 0 ? result.Player : result.Opponent).Towers;
                        var towers = events.Where(entry => EventSide(entry) == side).Select(entry => ReadRegionalCup(entry, "Tower"))
                            .OfType<LegacyMobaTowerType>().Select(Location).ToArray();
                        string expected = total > 0 && towers.Length == total ? " · " + string.Join(" / ", towers) : "";
                        Require((string)Call("TowerLocations", first, last, side) == expected &&
                            (string)Call("TowerLocations", last, last, side) == "",
                            "Show locations only when the timeline accounts for every credited tower.");
                    }
                }
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(key, previous);
                else PlayerPrefs.DeleteKey(key);
            }
        }

        private static void ValidateOlderMobaPerformance(LegacyOpeningLeague league, DateTime day)
        {
            var checkpoint = InvokeRegionalCup(league, "CaptureCheckpoint", day);
            var saved = ((Array)ReadRegionalCup(checkpoint, "matchResults")).Cast<object>().Single();
            foreach (string field in new[] { "playerStats", "opponentStats" })
            {
                var rows = (Array)ReadRegionalCup(saved, field);
                for (int i = 0; i < rows.Length; i++)
                {
                    var row = rows.GetValue(i);
                    row.GetType().GetField("hasDamage").SetValue(row, false);
                    row.GetType().GetField("damageDealt").SetValue(row, 0f);
                    row.GetType().GetField("damageTaken").SetValue(row, 0f);
                    rows.SetValue(row, i);
                }
                if (field == "playerStats")
                {
                    bool rejected = false;
                    try
                    {
                        var mixed = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
                        InvokeRegionalCup(mixed, "Restore");
                    }
                    catch (System.Reflection.TargetInvocationException error) when (error.InnerException is ArgumentException)
                    {
                        rejected = true;
                    }
                    Require(rejected, "A report with damage for only one side must be rejected.");
                }
            }
            var copy = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            var (loaded, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(copy, "Restore");
            var fixture = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(loaded, "GetScheduledPlayerFixture", day);
            var result = loaded.GetMobaResult(fixture);
            Require(!result.Statistics.Player[0].HasDamage && (bool)ReadRegionalCup(result, "CanReplay"),
                "A pre-damage scorecard retains its replay and lane data.");
            ValidateScorecardLanguages(loaded, result);
        }

        private static void ValidateRebuiltMobaStatistics(object replay, LegacyOpeningMobaMatchInput input,
            LegacyOpeningMobaResult saved, LegacyOpeningMobaResult legacy)
        {
            var method = replay.GetType().GetMethod("Rebuild", Internal);
            var finalMethod = replay.GetType().GetMethod("RebuildFinal", Internal);
            var frames = (System.Collections.IList)Activator.CreateInstance(method.GetParameters()[2].ParameterType);
            void Build(LegacyOpeningMobaResult result, bool finalOnly = false)
            {
                var source = result == legacy ? ReadRegionalCup(legacy, "Replay") : replay;
                var recordedInput = result == legacy
                    ? (LegacyOpeningMobaMatchInput)InvokeRegionalCup(source, "CreateInput", legacy) : input;
                var iterator = (System.Collections.IEnumerator)(finalOnly ? finalMethod : method)
                    .Invoke(source, new object[] { recordedInput, result, frames });
                while (iterator.MoveNext()) { }
            }
            Build(saved);
            int count = frames.Count;
            Require(count > 1 && (int)ReadRegionalCup(frames[count - 1], "GameSeconds") ==
                saved.FinishedTick * LegacyMobaMatchClock.SecondsPerTick, "A restored recording must reproduce the complete native game.");
            ValidateTimelineAttribution(frames, saved);
            var fullTimeline = ReadRegionalCup(frames[count - 1], "Economy");
            Build(saved, finalOnly: true);
            Require(frames.Count == 1 && (int)ReadRegionalCup(frames[0], "GameSeconds") ==
                saved.FinishedTick * LegacyMobaMatchClock.SecondsPerTick, "Charts must retain only the verified final frame.");
            var chartTimeline = ReadRegionalCup(frames[0], "Economy");
            foreach (string field in new[] { "Points", "Events" })
                Require(RegionalCupItems(ReadRegionalCup(fullTimeline, field)).SequenceEqual(
                    RegionalCupItems(ReadRegionalCup(chartTimeline, field))),
                    "The final chart must preserve every economy point, kill and structure event in replay order.");
            Build(legacy);
            Require(frames.Count == count, "A totals-only recording must still rebuild without duplicating frames.");

            // Keep the draft, winner, team totals and end tick intact. Change one opponent stat at a time.
            var opponents = saved.Statistics.Opponent.ToArray();
            var last = opponents[^1];
            Require(last.HasDamage, "The restored native game must include damage.");
            var constructor = typeof(LegacyOpeningMobaResult.PlayerStatistics).GetConstructors(Internal)
                .Single(item => item.GetParameters().Length == 11);
            void Reject(int assists, float damage)
            {
                opponents[^1] = (LegacyOpeningMobaResult.PlayerStatistics)constructor.Invoke(new object[] {
                    last.MemberId, last.Nickname, last.HeroId, last.Kills, last.Deaths, assists, last.LastHits,
                    last.Gold, true, damage, last.DamageTaken });
                var card = typeof(LegacyOpeningMobaResult.Scorecard).GetConstructors(Internal).Single()
                    .Invoke(new object[] { saved.Statistics.Player, opponents });
                var mismatch = (LegacyOpeningMobaResult)typeof(LegacyOpeningMobaResult).GetConstructors(Internal).Single()
                    .Invoke(new object[] { saved.Fixture, saved.Seed, saved.WinnerSide, saved.FinishedTick,
                        saved.Reason, saved.Player, saved.Opponent, card, saved.GameNumber });
                Require((bool)InvokeRegionalCup(replay, "MatchesResult", mismatch),
                    "A statistics-only mismatch must reach end-of-replay validation.");
                Build(mismatch);
                Require(frames.Count == 0 && saved.Statistics.Opponent[^1].Equals(last),
                    "A different per-lane result must discard the replay frames and leave the original statistics intact.");
                Build(mismatch, finalOnly: true);
                Require(frames.Count == 0, "A scorecard mismatch must also suppress the final charts.");
            }
            Reject(last.Assists + 1, last.DamageDealt);
            Reject(last.Assists, last.DamageDealt + 1);
        }

        private static void ValidateBilingualMatchReport(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture, Game game)
        {
            var mail = ReadRegionalCup(league, "MatchMail");
            InvokeRegionalCup(mail, "RecordResult", fixture);
            var notice = RegionalCupItems(InvokeRegionalCup(mail, "Capture")).Single(row =>
                (LegacyOpeningSettings.EmailType)ReadRegionalCup(row, "type") == LegacyOpeningSettings.EmailType.MatchResult &&
                (long)ReadRegionalCup(row, "fixtureTicks") == fixture.Date.Ticks);
            var score = ((int Blue, int Red))InvokeRegionalCup(mail, "SeriesScore", fixture);
            string before = JsonUtility.ToJson(notice);
            long balance = league.Balance;
            var settings = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings", true);
            var position = settings.GetMethod("Position", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            const string key = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(key);
            int previous = PlayerPrefs.GetInt(key);
            try
            {
                string Title() => (string)InvokeRegionalCup(mail, "Title", notice);
                PlayerPrefs.SetInt(key, 0);
                string chinese = Title();
                var archive = RegionalCupItems(InvokeRegionalCup(league, "GetMatchArchive", fixture.Date)).Single();
                string History() => (string)InvokeRegionalCup(archive, "Describe", league);
                string chineseRow = History();
                var research = game == Game.FPS ? ReadRegionalCup(league, "FpsResearch") : null;
                string[] ResearchLabels()
                {
                    const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic;
                    var skill = research.GetType().GetMethod("SkillName", flags);
                    var technique = research.GetType().GetMethod("TechniqueName", flags);
                    return Enumerable.Range(1, 55).Select(id => (string)skill.Invoke(null, new object[] { id }))
                        .Concat(Enumerable.Range(2, 9).Select(id => (string)technique.Invoke(null, new object[] { id }))).ToArray();
                }
                var originalResearch = research == null ? null : ResearchLabels();
                var identities = ReadRegionalCup(league, "IdentityEditConfig");
                var nations = RegionalCupItems(ReadRegionalCup(identities, "Nations"));
                string[] continents = (string[])ReadRegionalCup(identities, "Continents");
                var continentLabel = identities.GetType().GetMethod("ContinentLabel");
                string[] ContinentNames() => continents.Select(id => (string)continentLabel.Invoke(identities, new object[] { id })).ToArray();
                var originalContinents = ContinentNames();
                string Nation(object nation) => (string)InvokeRegionalCup(identities, "NationLabel", ReadRegionalCup(nation, "Code"), "中文标签");
                string Country(string code) => (string)InvokeRegionalCup(identities, "DisplayNation", code, "fallback");
                string[] CountryNames() => nations.Select(entry => Country((string)ReadRegionalCup(entry, "Code"))).ToArray();
                var chineseCountries = CountryNames();
                Require(chineseCountries.Length == 58 && chineseCountries.All(label => !string.IsNullOrEmpty(label) && label != "fallback") &&
                    Country("CHN") == "中国" && Country("GER") == "德国" && Country("USA") == "美国" &&
                    Country("unknown") == "fallback", "Market and staff profiles must use the original nation labels.");
                Require(nations.All(nation => Nation(nation) == "中文标签"), "Chinese profiles must retain prefab labels.");
                object recruitment = ReadRegionalCup(league, "StaffRecruitment");
                object[] methods = RegionalCupItems(ReadRegionalCup(recruitment, "Methods"));
                string StaffCopy(object method, string field) => (string)ReadRegionalCup(method, field);
                string Requirement(object method) => (string)InvokeRegionalCup(recruitment, "MethodRequirement", method);
                var chineseMethods = methods.Select(method => (StaffCopy(method, "Description"), Requirement(method))).ToArray();
                Require(methods.Length == 6 && methods.All(method =>
                    StaffCopy(method, "DisplayTier") == StaffCopy(method, "Tier") &&
                    StaffCopy(method, "DisplayRole") == StaffCopy(method, "RoleName") &&
                    StaffCopy(method, "Description").Contains(StaffCopy(method, "RoleName"))),
                    "Both staff roles must have three Chinese recruitment descriptions.");
                PlayerPrefs.SetInt(key, 1);
                string english = Title();
                if (research != null)
                {
                    var translated = ResearchLabels();
                    Require(translated.All(label => !string.IsNullOrWhiteSpace(label) && label.All(ch => ch < '\u4e00')) &&
                        translated.Take(55).Distinct().Count() == 11 && translated.Skip(55).Distinct().Count() == 9 &&
                        Enumerable.Range(0, 55).All(i => translated[i] == translated[i / 5 * 5]) &&
                        translated[55 + 4 - 2] == "M4 knowledge" && translated[55 + 8 - 2] == "Peeking",
                        "All five tiers must retain the same family. The recipe must reference the original knowledge IDs.");
                    int player = RetirementLineup(league).First().Id;
                    int map = LegacyFpsBattlefield.DefaultMapId;
                    Require(((string)InvokeRegionalCup(research, "StartBlocker", player, map, 2)).Contains("previous tier") &&
                        ((string)InvokeRegionalCup(research, "SkillStartBlocker", player, map, 2, 0, fixture.Date)).Contains("same tier") &&
                        InvokeRegionalCup(research, "Capture") == null,
                        "Fresh FPS clubs must show different material requirements and never award knowledge on inspection.");
                }
                Require(chineseRow.Contains("友谊赛") && History().Contains("Friendly") &&
                    (bool)ReadRegionalCup(archive, "HasReplay") && (int)ReadRegionalCup(archive, "Number") == 1,
                    "Both manager projects must retain their first recording and localize the archive row.");
                Require(ContinentNames().ToHashSet().SetEquals(new[] { "Africa", "Asia", "Europe", "North America", "Oceania", "South America" }) &&
                    CountryNames().SequenceEqual(nations.Select(entry => (string)ReadRegionalCup(entry, "Name"))) &&
                    Country("unknown") == "fallback" && nations.Length == 58 && nations.All(nation => Nation(nation) == (string)ReadRegionalCup(nation, "Name")),
                    "Editing in English must use the original country names without changing country keys.");
                Require(methods.Select(method => (StaffCopy(method, "DisplayTier"), StaffCopy(method, "DisplayRole")))
                    .Distinct().Count() == 6 && methods.All(method =>
                        (StaffCopy(method, "DisplayTier") is "City" or "Regional" or "Global") &&
                        StaffCopy(method, "Description").Contains(StaffCopy(method, "DisplayRole") == "Coach" ? "coaches" : "analysts") &&
                        Requirement(method).StartsWith("Reach ", StringComparison.Ordinal) &&
                        (StaffCopy(method, "RoleName") is "教练" or "分析师")),
                    "English recruitment must preserve the ledger labels for all six original methods.");
                bool won = score.Blue > score.Red;
                string prefix = $"{score.Blue}-{score.Red} ";
                string chinesePrefix = prefix + (won ? "战胜了 " : "输给了 ");
                string englishPrefix = prefix + (won ? "win over " : "loss to ");
                Require(chinese.StartsWith(chinesePrefix, StringComparison.Ordinal) &&
                    english.StartsWith(englishPrefix, StringComparison.Ordinal) && english.Length > englishPrefix.Length &&
                    chinese == chinesePrefix + english.Substring(englishPrefix.Length) + " 战队",
                    $"{game} result mail must preserve the series score, outcome and opponent in both languages.");
                if (game == Game.MOBA)
                {
                    var mobaResearch = ReadRegionalCup(league, "MobaResearch");
                    int player = RetirementLineup(league).First().Id;
                    foreach (int role in Enumerable.Range(1, 6))
                    {
                        var types = (System.Collections.Generic.IEnumerable<string>)InvokeRegionalCup(mobaResearch, "SkillTypes", -role);
                        Require(types.Any() && ((string)InvokeRegionalCup(mobaResearch, "StartBlocker", player, -role, types.First(), 4))
                            .Contains("unavailable"), "Role research must reject hero-only tiers in English.");
                    }
                    Require(((string)InvokeRegionalCup(mobaResearch, "LearnBlocker", -1)).Contains("unavailable") &&
                        !RegionalCupItems(ReadRegionalCup(mobaResearch, "Projects")).Any(),
                        "An invalid project must never create a learnable skill.");
                    var board = Resources.Load<GameObject>("UI/Club/moba_active_draft").GetComponentInChildren<LegacyOpeningMobaDraftBoard>(true);
                    string Copy(string id) => (string)InvokeRegionalCup(board, "Localize", id);
                    var levels = (string[])ReadRegionalCup(board, "levelLabels");
                    var translatedLevels = (string[])settings.Assembly.GetType("ESportsClub.Club.LegacyMobaEnglish", true)
                        .GetMethod("LevelNames", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
                        .Invoke(null, new object[] { levels });
                    Require(levels.SequenceEqual(new[] { "路人", "普通职业", "职业高手", "职业顶级", "王者级", "传奇级" }) &&
                        translatedLevels.SequenceEqual(new[] { "Amateur", "Pro", "Expert Pro", "Elite Pro", "Master", "Legendary" }),
                        "Draft mastery must retain the original order from zero to five stars.");
                    var catalog = ReadRegionalCup(league, "DevelopmentRules");
                    var careerType = settings.Assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
                    var training = careerType.GetProperty("Training", System.Reflection.BindingFlags.Static |
                        System.Reflection.BindingFlags.NonPublic).GetValue(null);
                    var heroes = RegionalCupItems(ReadRegionalCup(training, "heroes"));
                    Require(heroes.Length == 30, "The career must expose all original MOBA champions.");
                    foreach (object hero in heroes)
                    {
                        int id = (int)ReadRegionalCup(hero, "id");
                        var champion = InvokeRegionalCup(catalog, "GetChampion", id);
                        string expected = Copy((string)ReadRegionalCup(champion, "NameKey"));
                        Require((string)ReadRegionalCup(hero, "DisplayName") == expected &&
                            expected != (string)ReadRegionalCup(hero, "name"),
                            $"Career hero {id} must use the manager draft's English name key.");
                    }
                    Require(Copy("STRINGS.CONFIG.MOBA_CHAMPION_NAME.MCI_NAME001") == "Darkness" &&
                        Copy("STRINGS.UI.MOBA_BP.STARTMATCH") == "Start Game" &&
                        Copy("STRINGS.UI.MOBA_BP.PASS") == "Finish BP automatically" &&
                        Copy("STRINGS.UI.MOBA_BP.BPDIALOG5").Contains("no skill for this hero") &&
                        string.Format(Copy("STRINGS.UI.MOBA_BP.BLUEPICK_0S"), "Top") == "Blue team · Top, pick a hero" &&
                        string.Format(Copy("STRINGS.UI.MOBA_BP.REDPICK_0S"), "Support") == "Red team · Support, pick a hero",
                        "The original English hero and draft prompt must resolve with the lane placeholder.");
                    var overview = Resources.Load<GameObject>("UI/Club/moba_pregame").GetComponentInChildren<LegacyOpeningMobaOverview>(true);
                    for (int i = 1; i <= 9; i++)
                    {
                        string template = (string)InvokeRegionalCup(overview, "Localize",
                            "STRINGS.UI.PREGAME.MEDIAPREDICTION.MEDIAPREDICTION" + i);
                        string text = string.Format(template, "Blue", "Red");
                        Require(text.Contains("Blue") && !text.Contains("{") && !text.Contains("}"),
                            "Every prediction must include the favored team and resolve all placeholders.");
                    }
                }
                foreach (var member in RetirementLineup(league))
                    foreach (string role in member.Draft.Positions)
                        Require((string)position.Invoke(null, new object[] { role, "?" }) != "?",
                            $"Missing English {game} starter position {role}.");
                PlayerPrefs.SetInt(key, 0);
                Require(research == null || ResearchLabels().SequenceEqual(originalResearch),
                    "Switching back must restore the Chinese FPS skill and knowledge catalog.");
                Require(CountryNames().SequenceEqual(chineseCountries), "Country labels must switch back without changing the option order.");
                Require(ContinentNames().SequenceEqual(originalContinents) && nations.All(nation => Nation(nation) == "中文标签"),
                    "Switching back must restore all Chinese profile captions.");
                Require(methods.Select(method => (StaffCopy(method, "Description"), Requirement(method))).SequenceEqual(chineseMethods),
                    "Returning to Chinese must restore the staff descriptions without starting a campaign.");
                Require(History() == chineseRow && Title() == chinese && JsonUtility.ToJson(notice) == before && balance == league.Balance,
                    "Rendering the same result in another language must not acknowledge or settle it.");
            }
            finally
            {
                if (existed)
                    PlayerPrefs.SetInt(key, previous);
                else
                    PlayerPrefs.DeleteKey(key);
            }
        }

        private static LegacyFpsMatchInput MatrixFpsInput(LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, int seed)
        {
            var lineup = league.GetFpsLineups(fixture);
            var input = (LegacyFpsMatchInput)InvokeRegionalCup(league, "CreateFpsMatchInput", fixture,
                lineup.Player, lineup.Opponent, seed, LegacyFpsBattlefield.DefaultMapId, null);
            Require(input.Rules == LegacyFpsRulesVersion.V19 && !input.IncludesKnifeRound && input.FirstOnDefense &&
                input.First.Select(player => player.MemberId).SequenceEqual(lineup.Player.Select(member => member.Id)) &&
                input.Second.Select(player => player.MemberId).SequenceEqual(lineup.Opponent.Select(member => member.Id)) &&
                input.FirstForceBuyTendency == (int)InvokeRegionalCup(league, "FpsForceBuyTendency", fixture.Team1Id) &&
                input.SecondForceBuyTendency == (int)InvokeRegionalCup(league, "FpsForceBuyTendency", fixture.Team2Id),
                "The native manager fixture must use the live spectator rules, lineups and both teams' purchase tendencies.");
            return input;
        }
    }
}
