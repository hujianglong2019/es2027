using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static class LegacyOpeningCupRegistrationValidation
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly DateTime FebruaryMail = new(2017, 2, 1);
        private static readonly DateTime FebruaryQualifier = new(2017, 2, 14);

        internal static IEnumerator RunCupMail()
        {
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            var canvas = new GameObject("Original cup mail validation", typeof(Canvas)).GetComponent<Canvas>();
            try
            {
                PlayerPrefs.SetInt(language, 0);
                Run(canvas);
                ValidateFullWorldDraw(canvas, LegacyOpeningConfig.Game.MOBA);
                PlayerPrefs.SetInt(language, 1);
                ValidateFullWorldDraw(canvas, LegacyOpeningConfig.Game.FPS);
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(language, previous);
                else PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(canvas.gameObject);
            }
            yield break;
        }

        private static void CaptureCupPreview(Canvas canvas, string page)
        {
            string folder = Environment.GetEnvironmentVariable("ES2027_CUP_EVIDENCE");
            if (string.IsNullOrWhiteSpace(folder))
                return;
            System.IO.Directory.CreateDirectory(folder);
            string filename = System.IO.Path.Combine(folder, page + ".png");
            float scale = canvas.scaleFactor;
            var previousMode = canvas.renderMode;
            var previousCamera = canvas.worldCamera;
            var previousPlane = canvas.planeDistance;
            var previousActive = RenderTexture.active;
            var camera = new GameObject("Cup mail preview").AddComponent<Camera>();
            var target = RenderTexture.GetTemporary(1280, 720, 24, RenderTextureFormat.ARGB32);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            try
            {
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.black;
                camera.cullingMask = ~0;
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 1f;
                canvas.scaleFactor = target.width / 1920f;
                Canvas.ForceUpdateCanvases();
                camera.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                pixels.Apply();
                System.IO.File.WriteAllBytes(filename, pixels.EncodeToPNG());
            }
            finally
            {
                canvas.scaleFactor = scale;
                canvas.renderMode = previousMode;
                canvas.worldCamera = previousCamera;
                canvas.planeDistance = previousPlane;
                RenderTexture.active = previousActive;
                Object.DestroyImmediate(pixels);
                Object.DestroyImmediate(camera.gameObject);
                RenderTexture.ReleaseTemporary(target);
            }
        }

        internal static IEnumerator RunCityCups()
        {
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            var canvas = new GameObject("City cup validation canvas", typeof(Canvas)).GetComponent<Canvas>();
            try
            {
                ValidateCupLanguages(canvas);
                PlayerPrefs.SetInt(language, 0);
                LegacyOpeningCupRewardValidation.ValidateRewardSequence(canvas);
                Run(canvas);
                ValidateFps(canvas);
                ValidateFpsBo3(canvas);
                ValidateFullFpsBench(canvas);
                ValidateFpsCupSponsors(canvas);
                ValidateMatchSponsorReport(canvas, LegacyOpeningConfig.Game.MOBA, false);
                ValidateMatchSponsorReport(canvas, LegacyOpeningConfig.Game.FPS, true);
                ValidateFpsCupCalendar(canvas);
                ValidateFpsWorldCups(canvas);
                PlayerPrefs.SetInt(language, 0);
                var shanghai = LegacyOpeningShanghaiCareerValidation.Run(CreateHome(canvas));
                while (shanghai.MoveNext())
                    yield return shanghai.Current;
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(language, previous);
                else PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(canvas.gameObject);
            }
            yield break;
        }

        private static void ValidateCupLanguages(Canvas canvas)
        {
            var assembly = typeof(LegacyOpeningLeague).Assembly;
            var definition = assembly.GetType("ESportsClub.Club.LegacyOpeningCupDefinition", true);
            const BindingFlags lookup = BindingFlags.Static | BindingFlags.NonPublic;
            string Translate(string method, string source) => (string)definition.GetMethod(method, lookup)
                .Invoke(null, new object[] { source });
            foreach (var game in new[] { LegacyOpeningConfig.Game.MOBA, LegacyOpeningConfig.Game.FPS })
            {
                var league = CreateClub(LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal));
                var host = new GameObject("Cup language QA", typeof(RectTransform));
                host.transform.SetParent(canvas.transform, false);
                try
                {
                    var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                    object Panel(string type, params object[] args) =>
                        Activator.CreateInstance(assembly.GetType("ESportsClub.Club." + type, true), Members, null, args, null);
                    var calendar = Panel("LegacyOpeningCupView", host.transform, font, (Action)(() => { }));
                    var schedule = Panel("LegacyOpeningScheduleView", host.transform, font, null, null, null, null);
                    var ai = Panel("LegacyOpeningAiResultsView", host.transform, font);
                    var daily = Panel("LegacyOpeningMatchDayView", host.transform, font, (Action<LegacyOpeningLeague.PlayerFixture>)(_ => { }));
                    var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date.Date, _ => false);
                    var cups = ((IEnumerable)Invoke(league, "GetOpeningCups", 2017)).Cast<object>().ToArray();
                    var names = cups.Select(cup => (string)Read(cup, "Name")).ToArray();
                    var rounds = cups.SelectMany(cup => Enumerable.Range(0, (int)Read(cup, "RoundCount"))
                        .Select(i => (string)Invoke(cup, "RoundName", i))).Append("小组赛 B 组").Distinct().ToArray();
                    string Label(string name) => host.GetComponentsInChildren<Text>(true).Single(text => text.name == name).text;
                    foreach (int value in new[] { 0, 1, 0 })
                    {
                        PlayerPrefs.SetInt("ESC2027.Language", value);
                        bool english = value == 1;
                        Invoke(schedule, "Show", league, league.OpeningDate);
                        Check(Label("Schedule Title") == (english ? "Club schedule" : "俱乐部赛程") &&
                            host.GetComponentsInChildren<Text>(true).Any(text => text.name == "Weekday" &&
                                text.text == (english ? "Sunday" : "星期日")),
                            "Reused calendar headings must follow the selected language.");
                        Invoke(schedule, "ToggleStandings");
                        Check(Label("Season Standings Heading") == (english ? "Standings" : "联赛积分榜") &&
                            Label("Standings Coverage").StartsWith(english ? "Through " : "截至 ") &&
                            host.GetComponentsInChildren<Text>(true).Single(text => text.name == "Points" &&
                                text.transform.parent.name == "Standings Header").text == (english ? "Pts" : "积分"),
                            "The standings tab must update its columns and completion counts.");
                        Button RoundControl(string name) => host.GetComponentsInChildren<Button>(true).Single(b => b.name == name);
                        var back = RoundControl("Previous League Round");
                        var forward = RoundControl("Next League Round");
                        Check(Label("League Round") == (english ? "Round 1" : "第 1 轮") &&
                            !back.interactable && forward.interactable && forward.image.sprite.name == "btn_arrow2" &&
                            host.GetComponentsInChildren<Text>(true).Single(t => t.name == "Win Rate" &&
                                t.transform.parent.name == "Standings Header").text == (english ? "Win %" : "胜率"),
                            "The standings must start at the first round with the original arrow and localized win rate.");
                        forward.onClick.Invoke();
                        Check(Label("League Round") == (english ? "Round 2" : "第 2 轮") && back.interactable &&
                            !RoundControl("Round Pregame").gameObject.activeSelf && !RoundControl("Round Report").gameObject.activeSelf,
                            "Browsing a future round must not offer entry or reports.");
                        back.onClick.Invoke();
                        Check(!back.interactable && league.GetStandings(league.OpeningDate).SettledMatches == 0,
                            "Round navigation must not settle future matches.");
                        Invoke(schedule, "Close");
                        Invoke(ai, "Show", league, league.RegularFixtures[0].Date.Date);
                        Invoke(daily, "Show", league, (object)new[] { fixture });
                        var labels = host.GetComponentsInChildren<Text>();
                        var dayRow = host.GetComponentsInChildren<Button>().Single(b => b.name == "Match Day Row 1");
                        string Field(string path) => dayRow.transform.Find(path).GetComponent<Text>().text;
                        Check(labels.Any(text => text.transform.parent.name == "AI Match Header" &&
                                text.text == (english ? "Result" : "赛果")) &&
                            Field("bg/competition/leagueIcon/name") == (english ? "Friendly" : "友谊赛") &&
                            Field("bg/competition/leagueIcon/phase") == $"BO{fixture.BestOf}" &&
                            Field("bg/team/clubicon/name") == ((LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team1Id)).Name &&
                            Field("bg/team/clubicon (1)/name") == ((LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team2Id)).Name &&
                            Field("bg/team/vs") == "VS" && !dayRow.IsInteractable() &&
                            Field("Score") == (english ? "Upcoming" : "待赛"),
                            "Daily fixtures and AI results must localize pending scores without settling a match.");
                        Invoke(ai, "Close");
                        Invoke(daily, "Close");
                        Invoke(calendar, "Show", league, league.OpeningDate);
                        // The calendar supplies the month arrows reused by the world event and group selectors.
                        Invoke(schedule, "Show", league, league.OpeningDate);
                        var worldButton = RoundControl("Open World Cups");
                        Check(worldButton.isActiveAndEnabled && worldButton.IsInteractable(),
                            "Open world competitions from the calendar after closing standings.");
                        worldButton.onClick.Invoke();
                        var yearArrow = RoundControl("Previous World Cup Year");
                        var groupArrow = RoundControl("Next World Cup Group");
                        Check(yearArrow.image.sprite == RoundControl("Previous Month").image.sprite &&
                            groupArrow.image.sprite == RoundControl("Next Month").image.sprite &&
                            Label("Schedule Title") == (english ? "World cups" : "世界赛"),
                            "Use the calendar arrow pair and show the localized world heading.");
                        bool Matches(string raw, string copy) => english
                            ? !string.IsNullOrWhiteSpace(copy) && !copy.Any(c => c >= '一' && c <= '鿿')
                            : raw == copy;
                        Check(names.Length == 37 && names.All(name => Matches(name, Translate("DisplayName", name))) &&
                            rounds.All(round => Matches(round, Translate("DisplayRound", round))) &&
                            Translate("DisplayRound", "小组赛 B 组") == (english ? "Group B" : "小组赛 B 组") &&
                            names.Any(name => Translate("DisplayName", name) == Label("Cup Title")) &&
                            Label("Cup Dates").Contains(english ? "Registration" : "报名") &&
                            Label("World Cup Knockout").StartsWith(english ? "Knockout BO" : "淘汰赛 BO") &&
                            Label("World Cup Dates").Contains(english ? "Qualification" : "确定资格") &&
                            host.GetComponentsInChildren<Text>(true).Any(text => text.text ==
                                (english ? "World Championship" : "全球总冠军赛")),
                            "Cup schedules, rounds and world qualification labels must follow the selected language.");
                        Invoke(schedule, "Close");
                    }
                }
                finally
                {
                    Object.DestroyImmediate(host);
                }
            }
        }

        internal static void Run(Canvas canvas)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var legacy = CreateClub(config);
            Check(!HasPending(Restore(legacy, legacy.OpeningDate, omitRegistration: true)),
                "A previous v1 save introduces no fictional January registration.");

            var home = CreateHome(canvas);
            try
            {
                ValidateRegistration(home, CreateClub(config));
                ValidateSkipAndCalendar(home, CreateClub(config));

                var disabled = CreateClub(config);
                disabled.Settings.SetEmailEnabled(Email.CupRegister, false);
                Invoke(Read(disabled, "CupRegistration"), "ProcessDay", FebruaryMail);
                Check(!HasPending(disabled), "The original disabled mail option does not issue a registration letter.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
            ValidateCupNews(canvas, config);
            ValidateMonthlyInvitations(config);
            ValidateMonthlyInvitations(LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal));
            ValidateIntercontinentalNews(LegacyOpeningConfig.Game.MOBA);
            ValidateIntercontinentalNews(LegacyOpeningConfig.Game.FPS);
            Debug.Log("Original first-of-month cup registration, mandatory mailbox, calendar return and v1 persistence validated.");
        }

        private static int[] InitialInvitations(object cup) =>
            (((List<LegacyOpeningLeague.LeagueTeam> Teams, int PlayerSlot))Invoke(cup, "DrawInitialInvitations"))
                .Teams.Select(team => team.Id).ToArray();

        private static int PlayerTeamId(LegacyOpeningLeague league) =>
            ((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")).Id;

        private static int[] EntrantsOn(object cup, DateTime day)
        {
            var saved = Invoke(cup, "Capture", day);
            return (int[])saved.GetType().GetField("entrants", Members).GetValue(saved);
        }

        internal static int[] ValidateInvitationOrder(LegacyOpeningLeague league, object cup)
        {
            var day = (DateTime)Read(cup, "RegistrationOpen");
            int[] initial = InitialInvitations(cup), actual = EntrantsOn(cup, (DateTime)Read(cup, "FirstDay"));
            int first = (int)Read(cup, "GroupCount") > 1 ? GroupTeams(cup, 0).Length : initial.Length;
            var active = ((IEnumerable)Invoke(league, "GetCupDomesticTeams",
                league.LeagueOptions.Single(row => row.Id == league.GetEnrolledLeagueId(day)).Level, day))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Where(team => team.Id != PlayerTeamId(league))
                .Select(team => team.Id).ToArray();
            Check(actual.Length == initial.Length && actual.Distinct().Count() == initial.Length &&
                actual.Skip(first).SequenceEqual(initial.Skip(first)) &&
                Enumerable.Range(0, first + 1).Any(count =>
                    actual.Take(first - count).SequenceEqual(initial.Skip(count).Take(first - count)) &&
                    actual.Skip(first - count).Take(count).All(active.Contains)),
                "Only the first group can shift, with new slots filled by clubs in the current domestic league.");
            return initial;
        }

        private static void ValidateMonthlyInvitations(LegacyOpeningConfig config)
        {
            var league = CreateClub(config);
            var day = FebruaryMail;
            int id = league.GameType == LegacyOpeningConfig.Game.FPS ? 1005 : 5;
            var cups = ((IEnumerable)Invoke(league, "GetOpeningCups", day.Year)).Cast<object>()
                .Where(cup => (DateTime)Read(cup, "RegistrationOpen") == day).ToArray();
            var initial = cups.ToDictionary(cup => (int)Read(cup, "Id"), InitialInvitations);
            var available = ((IEnumerable)Invoke(league, "GetCupDomesticTeams", 2, day))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Where(team => team.Id != PlayerTeamId(league) &&
                    !initial.Values.Any(ids => ids.Contains(team.Id))).Select(team => team.Id).ToArray();
            int[] expected = initial[id].Skip(1).Append(available[2]).ToArray();
            object Letter(object registration) => ((IEnumerable)Invoke(registration, "Visible", day)).Cast<object>().Single();
            var registration = Read(league, "CupRegistration");
            Invoke(registration, "ProcessDay", day);
            Invoke(registration, "ProcessDay", day);
            Check(cups.All(cup => !(bool)Read(cup, "HasDraw")) && initial.Count == 4 &&
                initial.Keys.All(key => (bool)Invoke(registration, "Toggle", Letter(registration), key, day)),
                "Monthly invitations must not register the player or issue a second letter.");
            league = Restore(league, day);
            registration = Read(league, "CupRegistration");
            var mail = Letter(registration);
            Check((string)Invoke(registration, "Confirm", mail, day) == "" &&
                (string)Invoke(registration, "Confirm", mail, day) != "" &&
                EntrantsOn(Invoke(league, "GetOpeningCup", id), day).SequenceEqual(expected),
                "Seed 1729 must move the third eligible club into the last invitation exactly once after a pending reload.");
            var resumed = Restore(league, day);
            Invoke(Read(resumed, "CupRegistration"), "ProcessDay", day);
            Check(!HasPending(resumed), "A second monthly tick cannot reopen the letter.");
            Invoke(Read(resumed, "CupRegistration"), "ProcessDay", day.AddMonths(1));
            var locked = initial.Keys.ToDictionary(key => key, key => EntrantsOn(Invoke(resumed, "GetOpeningCup", key), day));
            Check(locked.Values.SelectMany(ids => ids).Count(team => team == available[2]) == 1 &&
                locked.All(pair => pair.Value.SequenceEqual(pair.Key == id ? expected : initial[pair.Key])),
                "An uninvited club replaces one team across four cups, with no reshuffle on the next month.");
            LegacyOpeningLeague WithEntrants(int[] ids) => Restore(league, day, editCheckpoint: checkpoint =>
            {
                var records = (IEnumerable)checkpoint.GetType().GetField("openingCups", Members).GetValue(checkpoint);
                var record = records.Cast<object>().Single(row => (int)row.GetType().GetField("cupId", Members).GetValue(row) == id);
                record.GetType().GetField("entrants", Members).SetValue(record, ids);
            });
            var older = WithEntrants(initial[id]);
            Invoke(Read(older, "CupRegistration"), "ProcessDay", day);
            Check(EntrantsOn(Invoke(older, "GetOpeningCup", id), day).SequenceEqual(initial[id]),
                "A previously signed invitation list stays locked even when the monthly roll would change it.");
            bool rejected = false;
            try { WithEntrants(expected.Prepend(available[0]).Take(expected.Length).ToArray()); }
            catch (TargetInvocationException ex) when (ex.GetBaseException() is System.IO.InvalidDataException) { rejected = true; }
            Check(rejected, "An arbitrary club outside the invitation pool must not pass as a valid monthly replacement.");
        }

        private static void ValidateCupNews(Canvas canvas, LegacyOpeningConfig config)
        {
            const string language = "ESC2027.Language";
            int previous = PlayerPrefs.GetInt(language);
            var home = CreateHome(canvas);
            try
            {
                var before = new DateTime(2017, 2, 8);
                var first = before.AddDays(1);
                var after = first.AddDays(1);
                var league = CreateClub(config);
                league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
                var cup = Invoke(league, "GetOpeningCup", 5);
                Check((bool)Invoke(cup, "Register", FebruaryMail), "Register for the one-day Plank Cup.");

                object[] Letters(DateTime date) =>
                    ((IEnumerable)Invoke(league, "VisibleCupNotices", date)).Cast<object>().ToArray();
                bool Blocked() => (bool)Read(league, "HasPendingCupNotices");
                void Send(DateTime date) => Invoke(league, "AdvanceCupNotices", date);
                void Open(string title)
                {
                    var row = home.GetComponentsInChildren<Button>().Single(button =>
                        button.name == "emailItem" && button.transform.Find("title").GetComponent<Text>().text == title);
                    row.onClick.Invoke();
                }
                Transform Page(string name) => home.GetComponentsInChildren<RectTransform>()
                    .Single(node => node.name == "Content_Cup" + name);

                Send(before.AddDays(-1));
                Check(!Blocked() && Letters(before).Length == 0, "Never disclose future draws early.");
                league.Settings.SetEmailEnabled(Email.CupOfficialBegin, false);
                Send(before);
                Check(!Blocked() && Letters(before).Length == 1, "Secretary-only news cannot block the calendar.");
                league.Settings.SetEmailEnabled(Email.CupOfficialBegin, true);
                Send(before);
                Send(before);
                Check(Blocked() && Letters(before).Length == 2 && (int)Read(league, "CupNoticeUnread") == 2,
                    "The eve of a registered cup sends exactly two distinct notices.");
                league = Restore(league, before);
                foreach (int value in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt(language, value);
                    Invoke(home, "Show", league, before);
                    bool en = value == 1;
                    string name = en ? "Plank Cup" : "独木桥杯";
                    Open(name + (en ? " is about to begin" : "即将开始"));
                    var start = Page("OfiicialStart");
                    Check(start.Find("CupInformation").GetComponent<Text>().text.Contains(name) &&
                        start.Find("Medias/mediaItem/icon").GetComponent<Image>().sprite != null &&
                        ButtonByName(home, "Confirm Cup Notice").IsInteractable() && Blocked(),
                        "Official mail uses the original copy, media logo and mandatory receipt.");
                    CaptureCupPreview(canvas, en ? "begin-en" : "begin-zh");
                    start.Find("CupInformation/Detail").GetComponent<Button>().onClick.Invoke();
                    Check(home.GetComponentsInChildren<Text>().Any(label =>
                        label.name == "Name" && label.transform.parent.name == "Top" && label.text == name), "Open this edition from official news.");
                    Click(home, "Close Club Cup");
                    Open(name + (en ? " reminder" : "通知"));
                    var reminder = Page("SecretaryStart");
                    Check(reminder.Find("CupInformation").GetComponent<Text>().text.Contains(name) &&
                        reminder.Find("CupInfo/Icon").GetComponent<Image>().sprite != null && Blocked() &&
                        !home.GetComponentsInChildren<Button>().Any(button => button.name == "Confirm Cup Notice"),
                        "Reading a personal reminder never accepts the official letter.");
                    CaptureCupPreview(canvas, en ? "reminder-en" : "reminder-zh");
                    reminder.Find("CupInfo/Detail").GetComponent<Button>().onClick.Invoke();
                    Click(home, "Close Club Cup");
                }
                Open("独木桥杯即将开始");
                Click(home, "Confirm Cup Notice");
                Check(!Blocked() && (int)Read(league, "CupNoticeUnread") == 0 &&
                    !ButtonByName(home, "Confirm Cup Notice").IsInteractable(),
                    "Acknowledgement clears exactly one gate and cannot be repeated.");
                league = Restore(league, before);
                Send(before);
                Check(!Blocked() && Letters(before).Length == 2, "No duplicate announcement on reloading the cup eve.");

                league.AdvanceAiMatchesThrough(first);
                Invoke(league, "AdvanceOpeningCupThrough", first);
                int games = 0;
                void CheckPlankTable()
                {
                    // All three BO1s start on the same day. The announcement must still lead
                    // back to this table after opening a report, without playing the next fixture.
                    var pending = league.GetDuePlayerFixture(first, _ => false);
                    foreach (bool en in new[] { true, false })
                    {
                        PlayerPrefs.SetInt(language, en ? 1 : 0);
                        Invoke(home, "Show", league, first);
                        if (home.GetComponentInChildren<LegacyOpeningMailbox>() == null)
                            home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(nav => nav.name == "email")
                                .GetComponentInChildren<Button>().onClick.Invoke();
                        Open(en ? "Plank Cup is about to begin" : "独木桥杯即将开始");
                        Page("OfiicialStart").Find("CupInformation/Detail").GetComponent<Button>().onClick.Invoke();
                        Click(home, "Cup Schedule Tab");
                        var rows = home.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith("Cup Standing ")).ToArray();
                        var reports = home.GetComponentsInChildren<Button>().Where(b =>
                            b.name.StartsWith("Cup Pool Match ") && b.IsInteractable()).ToArray();
                        var places = rows.Select(row => row.Find("Result").GetComponent<Text>().text).ToArray();
                        Check(reports.Length == games && places.SequenceEqual(games == 3
                            ? new[] { "1st", "2nd", "", "" } : new[] { "", "", "", "" }),
                            "Only a finished Plank Cup shows the two prize places. Each played BO1 has a report.");
                        string suffix = en ? "-en" : "-zh";
                        CaptureCupPreview(canvas, (games == 3 ? "plank-final" : "plank-live") + suffix);
                        if (games == 1)
                        {
                            reports.Single().onClick.Invoke();
                            Check(!home.GetComponentsInChildren<Button>().Any(b => b.name == "Leave MOBA Result"),
                                "A report from the table must not advance the series.");
                            Click(home, "Close MOBA Result");
                            Check(reports[0].isActiveAndEnabled && league.GetDuePlayerFixture(first, _ => false) == pending,
                                "Return to the same report and keep the second game pending.");
                        }
                        Click(home, "Close Club Cup");
                    }
                }
                while (league.GetDuePlayerFixture(first, _ => false) is { CompetitionId: 5 } && games < 8)
                {
                    LegacyOpeningCupValidation.Play(league, first);
                    games++;
                    Invoke(league, "AdvanceOpeningCupThrough", first);
                    if (games is 1 or 3) CheckPlankTable();
                }
                Invoke(league, "AdvanceOpeningCupThrough", after);
                Send(after);
                Check(games == 3 && Blocked() && Letters(after).Length == 3,
                    "A settled cup produces just one results letter in addition to its prize.");
                long balance = league.Balance;
                int points = league.CupPoints;
                string snapshot = JsonUtility.ToJson(Letters(after)[0]);
                league = Restore(league, after);
                Send(after);
                Check(JsonUtility.ToJson(Letters(after)[0]) == snapshot && Blocked(),
                    "The podium, five player portraits and receipt survive a manager save.");
                foreach (int value in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt(language, value);
                    bool en = value == 1;
                    Invoke(home, "Show", league, after);
                    Open(en ? "Plank Cup final standings" : "独木桥杯赛果公告");
                    var end = Page("OfiicialEnd");
                    Check(end.Find("players").GetComponentsInChildren<Text>().Count(label =>
                        label.name == "name" && label.text.Length > 0) == 5 &&
                        end.Find("CupItems").GetComponentsInChildren<Text>().Count(label =>
                            label.name == "text" && label.text.Length > 0) == 3 &&
                        !end.GetComponentsInChildren<Text>().Any(label => label.text.Contains("{")),
                        "The finished cup must bind every podium place and best-five slot.");
                    CaptureCupPreview(canvas, en ? "end-en" : "end-zh");
                    var scroll = end.GetComponentInParent<ScrollRect>();
                    scroll.verticalNormalizedPosition = 0;
                    CaptureCupPreview(canvas, en ? "stars-en" : "stars-zh");
                }
                league.Settings.SetEmailAutoConfirmed(Email.CupOfficialEnd, true);
                Open("独木桥杯赛果公告");
                Check(!Blocked() && league.Balance == balance && league.CupPoints == points &&
                    (bool)Read(league, "HasPendingCupRewards") && Letters(after.AddDays(30)).Length == 0,
                    "Auto-confirm only acknowledges the news. The separate prize remains unclaimed.");
                Debug.Log($"Cup announcement receipts and podium passed with {games} native games.");
            }
            finally
            {
                PlayerPrefs.SetInt(language, previous);
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateIntercontinentalNews(LegacyOpeningConfig.Game game)
        {
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            int id = game == LegacyOpeningConfig.Game.FPS ? 1007 : 7;
            var league = CreateClub(config);
            var cup = Invoke(league, "GetOpeningCup", id);
            var before = ((DateTime)Read(cup, "FirstDay")).AddDays(-1);
            var after = ((DateTime)Read(cup, "LastDay")).AddDays(1);
            int[] Entrants(object edition) => ((IEnumerable)Read(edition, "Draw"))
                .Cast<(LegacyOpeningLeague.LeagueTeam Team, int Group)>().Select(row => row.Team.Id).ToArray();
            object[] News(LegacyOpeningLeague state, DateTime date) =>
                ((IEnumerable)Invoke(state, "VisibleCupNotices", date)).Cast<object>().ToArray();

            Invoke(league, "DrawIntercontinentalCups", before.AddDays(-1));
            Check(!(bool)Read(cup, "HasDraw"), "A club can still select the open slot.");
            Invoke(league, "DrawIntercontinentalCups", before);
            Invoke(league, "AdvanceCupNotices", before);
            int[] teams = Entrants(cup);
            Check(!(bool)Read(cup, "Entered") && teams.Length == 16 && teams.Distinct().Count() == 16 &&
                News(league, before).Length == 1 && (bool)Read(News(league, before)[0], "Pending"),
                $"{game} non-participants receive official news without a personal invitation.");
            var alternate = Restore(league, before);
            object late = Invoke(alternate, "GetOpeningCup", id);
            Check((bool)Invoke(late, "Register", before) && (bool)Read(late, "Entered") &&
                Entrants(late).SequenceEqual(teams.Take(15).Append(PlayerTeamId(alternate))) &&
                !(bool)Invoke(late, "Register", before) && News(alternate, before).Length == 2,
                "The last-day entry must replace exactly one club and send only the missing reminder.");
            var letter = News(league, before)[0];
            Check((bool)Invoke(league, "ReadCupNotice", letter, before, true) &&
                !(bool)Invoke(league, "ReadCupNotice", letter, before, true), "The announcement can be acknowledged once.");
            league = Restore(league, before);
            cup = Invoke(league, "GetOpeningCup", id);
            Check(Entrants(cup).SequenceEqual(teams) && !(bool)Read(league, "HasPendingCupNotices"),
                "A saved spectator draw must retain the original clubs and confirmation.");
            for (var day = before.AddDays(1); day <= after; day = day.AddDays(1))
            {
                Invoke(league, "AdvanceOpeningCupThrough", day);
                Invoke(league, "AdvanceCupNotices", day);
                Check(!ClubFixtures(league, day, id).Any(), "An AI-only cup cannot reserve player match time.");
            }
            var reloaded = Restore(league, after);
            var edition = Invoke(reloaded, "GetOpeningCup", id);
            Check((bool)Read(edition, "Completed") && !(bool)Read(edition, "Entered") &&
                Invoke(edition, "FinalRank") == null && News(reloaded, after).Length == 2 &&
                (bool)Read(News(reloaded, after)[0], "Ended") && !(bool)Read(reloaded, "HasPendingCupRewards") &&
                Entrants(edition).SequenceEqual(teams), "No player rank or prize may leak out of a spectator cup.");
            Debug.Log($"{game} intercontinental spectator draw, late entry, final and restore passed.");
        }

        private static void ValidateFps(Canvas canvas)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var league = CreateClub(config);
            league.Settings.SetEmailEnabled(Email.MatchResult, false);
            league.Settings.SetEmailEnabled(Email.StaffPositionUnlock, false);
            league.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            Check(!HasPending(Restore(league, league.OpeningDate, omitRegistration: true)),
                "Previous FPS checkpoints must restore without a new registration or prize.");
            var home = CreateHome(canvas);
            Invoke(home, "Show", league, league.OpeningDate);
            var businessNav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(nav => nav.name == "business");
            var offerBadge = (Text)typeof(LegacyOpeningHomeNav).GetField("unread", Members).GetValue(businessNav);
            var sponsorSource = Read(league, "CupSponsors");
            var businessButton = (Button)typeof(LegacyOpeningHomeNav).GetField("button", Members).GetValue(businessNav);
            Invoke(sponsorSource, "ProcessCalendarDay", league.OpeningDate);
            businessButton.onClick.Invoke();
            Check(!offerBadge.gameObject.activeInHierarchy &&
                !ButtonByName(home, "Sign Cup Sponsor 0 0").IsInteractable() &&
                !ButtonByName(home, "Sign Cup Sponsor 1 0").IsInteractable() &&
                !home.GetComponentsInChildren<Button>().Any(b => b.name == "Open League Sponsors") &&
                !(bool)Read(sponsorSource, "HasAvailableOffers") &&
                !(bool)Invoke(sponsorSource, "TrySign", 0, 1, league.OpeningDate),
                "The opening day has no sponsor requests. Visiting Business must not issue any.");
            Click(home, "Close Business");
            var delivery = league.OpeningDate.AddDays(1);
            league.Settings.SetEmailEnabled(Email.CupSponsorRemind, true);
            Invoke(sponsorSource, "ProcessCalendarDay", delivery);
            Invoke(sponsorSource, "ProcessCalendarDay", delivery);
            Check(((IEnumerable)Invoke(sponsorSource, "Reminders", delivery)).Cast<object>().Count() == 1,
                "The first calendar step issues exactly one cup offer reminder.");
            league.Settings.SetEmailEnabled(Email.CupSponsorRemind, false);
            Invoke(home, "Show", league, FebruaryMail.AddDays(-1));
            Check(offerBadge.gameObject.activeInHierarchy && offerBadge.text == "6",
                "FPS Home must advertise both batches after the first calendar delivery.");
            long beforeOverview = league.Balance;
            ((Button)typeof(LegacyOpeningHomeNav).GetField("button", Members).GetValue(businessNav)).onClick.Invoke();
            Click(home, "Sign Cup Sponsor 0 0");
            Click(home, "Compare Cup Sponsor 2");
            Click(home, "Switch Cup Sponsor Contract");
            Check(ButtonByName(home, "Compare Cup Sponsor 0").transform.Find("select").gameObject.activeSelf,
                "The second slot must start with its own first offer.");
            Click(home, "Switch Cup Sponsor Contract");
            Check(ButtonByName(home, "Compare Cup Sponsor 2").transform.Find("select").gameObject.activeSelf,
                "Switching back must restore the third offer in the first slot.");
            Click(home, "Back To Cup Sponsors");
            Check(ButtonByName(home, "Open League Sponsors").IsInteractable() &&
                ButtonByName(home, "Sign Cup Sponsor 0 0").IsInteractable() && league.Balance == beforeOverview,
                "FPS Business must allow comparing and declining cup offers before any league signing.");
            Click(home, "Close Business");
            var advancement = (IEnumerator)Invoke(home, "AdvanceToMatchDay", FebruaryMail.AddDays(2));
            while (advancement.MoveNext()) { }
            Check((DateTime)Read(home, "CurrentDate") == FebruaryMail && HasPending(league),
                "FPS management must pause for the first-of-month cup letter.");
            Click(home, "Cup Details 1005");
            Click(home, "Cup Prizes");
            Click(home, "Register Cup");
            Click(home, "Next Cup");
            Check(CupLabel(home, "Cup Title") == "月牙杯" &&
                home.GetComponentsInChildren<Text>().Any(row => row.name == "Prize Points" && row.text == "5 杯赛积分"),
                "Changing cups on the prize page must update the award bands without drawing opponents.");
            Click(home, "Cup Overview Tab");
            var pending = CupEntrants(home);
            Check(pending.Length == 4 && pending.All(button => !button.IsInteractable() &&
                button.transform.Find("RankItem/Undetermined").GetComponent<Text>().text == "待定"),
                "Opening a preview must not resolve the four semifinal slots.");
            Click(home, "Cup Overview Register");
            Check(CupLabel(home, "Draw Status").Contains("已选择") && CupEntrants(home).All(button => !button.IsInteractable()),
                "Tentative signup changes the action without drawing teams.");
            Click(home, "Close Club Cup");
            Check(CupLabel(home, "Cup Registration Status").Contains("已选 2 项") &&
                HasPending(league) && !(bool)Read(Invoke(league, "GetOpeningCup", 1006), "Entered"),
                "The second detail selection must stay tentative until both cups are confirmed.");
            league = Restore(league, FebruaryMail);
            Invoke(home, "Show", league, FebruaryMail);
            Check(ButtonByName(home, "Toggle Cup Registration 1005").GetComponentInChildren<Text>().text.Contains("已选择") &&
                ButtonByName(home, "Toggle Cup Registration 1006").GetComponentInChildren<Text>().text.Contains("已选择"),
                "Both FPS choices survive reading an unconfirmed checkpoint.");
            Click(home, "Confirm Cup Registration");
            Click(home, "Accept Cup Registration");
            Check(!HasPending(league), "Confirming both city cups must release the calendar.");
            league = Restore(league, FebruaryMail);
            var robin = Invoke(league, "GetOpeningCup", 1005);
            var knockout = Invoke(league, "GetOpeningCup", 1006);
            var robinDay = (DateTime)Read(robin, "FirstDay");
            var knockoutDay = (DateTime)Read(knockout, "FirstDay");
            Check(robinDay == new DateTime(2017, 2, 9) && knockoutDay == new DateTime(2017, 2, 13),
                "Both 2017 FPS events match the original dates.");
            Check(EligibleCoaches(league, FebruaryMail) == 1, "A cup registration cannot unlock another coach.");
            Check(ClubFixtures(league, robinDay, 1005).Length == 3 &&
                ClubFixtures(league, robinDay, 1005).All(match => match.BestOf == 1 && match.Date.Hour == 8),
                "The original four-team round robin schedules three player BO1s at 08:00.");

            Invoke(league, "AdvanceManagementDay", robinDay);
            Invoke(home, "Show", league, robinDay);
            Check(home.TryShowMatchDay(robinDay, _ => false) &&
                home.GetComponentsInChildren<Text>().Any(label => label.text == "独木桥杯"),
                "The normal FPS match-day entry must show the city cup in pregame.");
            var first = ClubFixtures(league, robinDay, 1005)[0];
            RecordNativeMap(league, first, LegacyFpsBattlefield.DefaultMapId);
            league = Restore(league, robinDay);
            var resumed = ClubFixtures(league, robinDay, 1005);
            Check(league.GetFpsMatchResult(resumed[0])?.Replay != null &&
                resumed.Skip(1).All(match => league.GetFpsMatchResult(match) == null),
                "Restart between same-day games preserves the recording and the remaining pairings.");
            foreach (var match in resumed.Skip(1))
                Check(league.TryRecordFpsMatch(match, 1729, 16, 9), "Each group match settles independently.");
            Invoke(league, "AdvanceManagementDay", robinDay.AddDays(1));
            Invoke(home, "Show", league, robinDay.AddDays(1));
            Click(home, "Confirm Cup Reward");

            Invoke(league, "AdvanceManagementDay", knockoutDay);
            var semifinal = ClubFixtures(league, knockoutDay, 1006).Single();
            Check(league.TryRecordFpsMatch(semifinal, 1729, 16, 9), "The original knockout semifinal accepts a winner.");
            league = Restore(league, knockoutDay);
            var final = ClubFixtures(league, knockoutDay, 1006).Single(match => match.CupRound == 1);
            Check(league.TryRecordFpsMatch(final, 1729, 16, 9) && !league.TryRecordFpsMatch(final, 1729, 16, 9),
                "The original same-day final restores and settles once.");
            int points = league.CupPoints;
            long balance = league.Balance;
            var awardDay = knockoutDay.AddDays(1);
            Invoke(league, "AdvanceManagementDay", awardDay);
            league = Restore(league, awardDay);
            Check(league.CupPoints == points && league.Balance == balance && EligibleCoaches(league, awardDay) == 2,
                "A saved FPS city cup champion unlocks the second coach before claiming the prize.");
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            Invoke(home, "Show", league, awardDay);
            string Report(string field) => home.GetComponentsInChildren<Text>().Single(label => label.name == "Cup Reward " + field).text;
            Check(Report("Heading") == "We won the Moon Cup!" && Report("Rank") == "Final rank  1" &&
                Report("Points Heading") == "Cup points" && Report("Points") == "+5" &&
                Report("Prize").Length > 0 && Report("Prize") == Report("Total") &&
                home.GetComponentsInChildren<Text>().Any(label => label.text == "Cup prize · Moon Cup") &&
                Report("Status") == "Pending" && league.Balance == balance && league.CupPoints == points,
                "The English cup report must not claim the championship before confirmation.");
            ValidateCupSettlementLink(home, league, awardDay);
            PlayerPrefs.SetInt("ESC2027.Language", 0);
            league = Restore(league, awardDay);
            Check(league.CupPoints == points + 5 && league.Balance == balance + 14000 && EligibleCoaches(league, awardDay) == 2,
                "The original MINI prize and transfer points are granted once and persist with the second coach slot.");
            Object.DestroyImmediate(home.gameObject);
            Debug.Log("FPS February city cups validated: native opening match, round robin, same-day knockout, reload and original MINI rewards.");
        }

        private static Button[] CupEntrants(LegacyOpeningHomeView home) =>
            home.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith("Cup Entrant ", StringComparison.Ordinal)).ToArray();

        private static Button OwnCupEntry(LegacyOpeningHomeView home, string marker) =>
            CupEntrants(home).Single(button => button.transform.Find("RankItem/Fixtures").GetComponent<Text>().text.Contains(marker));

        private static string CupLabel(LegacyOpeningHomeView home, string name) =>
            home.GetComponentsInChildren<Text>().Single(label => label.name == name).text;

        private static void ValidateCupSettlementLink(LegacyOpeningHomeView home, LegacyOpeningLeague league, DateTime day)
        {
            long balance = league.Balance;
            int points = league.CupPoints;
            void OpenCalendar()
            {
                Invoke(home, "OpenSchedule");
                Click(home, "Open Club Cup");
            }
            void CheckLedger(LegacyOpeningLeague state)
            {
                var report = Invoke(Read(state, "FinanceLedger"), "Report", state.OpeningDate.Date, day);
                var entries = ((IEnumerable)Read(report, "Entries")).Cast<object>();
                object Field(object entry, string name) => entry.GetType().GetField(name, Members).GetValue(entry);
                Check(state.Balance == balance + 14000 && state.CupPoints == points + 5 &&
                    entries.Count(entry => (DateTime)Read(entry, "Day") == day &&
                        Field(entry, "kind").ToString() == "TournamentPrize" && (long)Field(entry, "amount") == 14000) == 1,
                    "One tournament prize and one points credit must survive repeat opens and reload.");
            }

            var automatic = Restore(league, day);
            OpenCalendar();
            Check(CupLabel(home, "Cup Title") == "Moon Cup" &&
                ButtonByName(home, "Cup Settlement").GetComponentInChildren<Text>().text == "Reward mail",
                "The calendar must focus the outstanding event and offer manual collection.");
            Click(home, "Cup Overview Tab");
            Check(CupEntrants(home).Length == 4 && OwnCupEntry(home, "Your team").IsInteractable() &&
                ButtonByName(home, "Cup Schedule Tab").GetComponentInChildren<Text>().text == "Schedule",
                "The completed draw retains all entrants and an English link to our fixtures.");
            Click(home, OwnCupEntry(home, "Your team").name);
            Check(CupLabel(home, "Cup Status").StartsWith("Fixtures") &&
                home.GetComponentsInChildren<Button>().Count(button => button.name == "Cup Report") == 2 &&
                league.Balance == balance, "Viewing both played rounds must not claim the pending prize.");
            Check(home.GetComponentsInChildren<Button>().Where(button => button.name == "Cup Report").All(button =>
                button.transform.parent.Find("Score").GetComponent<Text>().text.StartsWith("Rounds")),
                "The played BO1s use round totals rather than a map count.");
            Click(home, "Cup Player Matches");
            Click(home, "Cup Prizes");
            Check(home.GetComponentsInChildren<Text>().Any(row => row.name == "Match Details" &&
                row.text.Contains("Pending") && row.text.Contains("5 cup points")), "Pending prize breakdown.");
            Click(home, "Cup Settlement");
            Check(CupLabel(home, "Cup Reward Heading") == "We won the Moon Cup!" && league.Balance == balance,
                "A previous cup receipt cannot replace the pending reward.");
            var claim = ButtonByName(home, "Confirm Cup Reward");
            var ledger = ButtonByName(home, "Cup Reward Prize Ledger");
            ledger.onClick.Invoke();
            Check(!ledger.enabled && league.Balance == balance, "An unpaid letter cannot open a transaction.");
            Click(home, "Confirm Cup Reward");
            claim.onClick.Invoke();
            Check(ledger.isActiveAndEnabled && ledger.targetGraphic.raycastTarget &&
                ledger.transform.Find("Cup Reward Prize").GetComponent<Text>().raycastTarget &&
                ((Text)ledger.targetGraphic).text.Contains("View transaction"),
                "The posted prize title and value share the ledger link.");
            ledger.onClick.Invoke();
            ledger.onClick.Invoke();
            var selected = home.GetComponentsInChildren<Button>().Single(b =>
                b.name.StartsWith("Finance Transaction ") && b.GetComponent<Text>().text == "> Moon Cup");
            selected.onClick.Invoke();
            Check(CupLabel(home, "Cup Statement Target").Contains("No sponsor selected") &&
                CupLabel(home, "Cup Statement Status").Contains("Cup points +5") &&
                !home.GetComponentsInChildren<Button>().Any(b => b.name == "Open Cup Statement Mail"),
                "An unsigned award opens its own read-only receipt, not the previous event.");
            Click(home, "Back From Cup Statements");
            Check(selected.GetComponent<Text>().text == "> Moon Cup", "Keep the highlighted prize after closing its receipt.");
            Click(home, "Close Finance");
            Check(CupLabel(home, "Cup Reward Heading") == "We won the Moon Cup!" &&
                CupLabel(home, "Cup Reward Status") == "Reward credited", "Return to the exact paid letter.");
            var inbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            ((Button)typeof(LegacyOpeningMailbox).GetField("close", Members).GetValue(inbox)).onClick.Invoke();
            Check(CupLabel(home, "Cup Title") == "Moon Cup" && home.GetComponentsInChildren<Text>()
                .Any(t => t.name == "Match Details" && t.text.Contains("Credited") && t.text.Contains("5 cup points")),
                "Closing the letter restores the original prize page and updates the settlement.");
            CheckLedger(Restore(league, day));

            Invoke(home, "Show", automatic, day);
            automatic.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, true);
            OpenCalendar();
            Check(ButtonByName(home, "Cup Settlement").GetComponentInChildren<Text>().text == "Open & claim" &&
                automatic.Balance == balance, "Previewing a cup never triggers automatic collection.");
            Click(home, "Cup Settlement");
            Check(CupLabel(home, "Cup Reward Status") == "Reward credited", "Opening the reward mail collects once.");
            automatic = Restore(automatic, day);
            Invoke(home, "Show", automatic, day);
            OpenCalendar();
            for (int i = 0; i < 39 && CupLabel(home, "Cup Title") != "Moon Cup"; i++)
                Click(home, "Previous Cup");
            Check(ButtonByName(home, "Cup Settlement").GetComponentInChildren<Text>().text == "Receipt",
                "The settled cup must offer its original receipt.");
            Click(home, "Cup Settlement");
            CheckLedger(automatic);

            var archivedDay = day.AddDays(31);
            Invoke(home, "Show", automatic, archivedDay);
            if (home.GetComponentInChildren<LegacyOpeningMailbox>() is { } open)
                ((Button)typeof(LegacyOpeningMailbox).GetField("close", Members).GetValue(open)).onClick.Invoke();
            var browser = Read(home, "CupBrowser");
            Invoke(browser, "ShowEdition", automatic, archivedDay, Invoke(automatic, "GetOpeningCup", 1006));
            Click(home, "Cup Overview Prizes");
            Check(ButtonByName(home, "Cup Settlement").GetComponentInChildren<Text>().text == "Archived receipt",
                "After the letter expires, the calendar must still offer a receipt.");
            Click(home, "Cup Settlement");
            Check(CupLabel(home, "Cup Statement Status").Contains("Message archived") &&
                home.GetComponentInChildren<LegacyOpeningMailbox>() == null, "Do not open a different letter.");
            Click(home, "Cup Statement Amount 0");
            Check(home.GetComponentsInChildren<Text>().Any(t => t.text == "> Moon Cup"), "Locate the archived award.");
            Click(home, "Close Finance");
            Click(home, "Back From Cup Statements");
            Check(CupLabel(home, "Cup Title") == "Moon Cup", "Archive review must restore the selected edition.");
            CheckLedger(automatic);
        }

        private static LegacyOpeningLeague.PlayerFixture[] ClubFixtures(LegacyOpeningLeague league, DateTime day, int cup) =>
            ((System.Collections.Generic.IEnumerable<LegacyOpeningLeague.PlayerFixture>)Invoke(league, "GetScheduledPlayerFixtures", day))
            .Where(match => match.CompetitionId == cup).ToArray();

        // Generates a fresh, synthetic desktop fixture. No real career or save directory is read.
        public static void ExportFpsCupDecider()
        {
            const int cupId = 1004;
            var path = Environment.GetEnvironmentVariable("ES2027_FPS_DECIDER");
            Check(!string.IsNullOrEmpty(path) && System.IO.Path.GetFileName(path) == "FpsCupDecider.json",
                "Select a destination named FpsCupDecider.json.");
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var league = CreateClub(config);
            league.Settings.SetEmailEnabled(Email.MatchResult, false);
            var cup = Invoke(league, "GetOpeningCup", cupId);
            var first = (DateTime)Read(cup, "FirstDay");
            Check((bool)Invoke(cup, "Register", league.OpeningDate), "Missing Cruise Challenge.");
            var qualifier = ClubFixtures(league, first, cupId).Single();
            var sponsors = Read(league, "CupSponsors");
            Invoke(sponsors, "ProcessCalendarDay", first);
            var offers = ((IEnumerable)Invoke(sponsors, "Offers", 0)).Cast<object>();
            int id = (int)offers.First().GetType().GetField("Id", Members).GetValue(offers.First());
            Check((bool)Invoke(sponsors, "TrySign", 0, id, first) && (bool)Invoke(sponsors, "TrySelect", qualifier, 0),
                "The qualifier must use a real signed offer.");
            Check(league.TryRecordFpsMatch(qualifier, 1729, 16, 9), "Missing BO1 qualification result.");
            var day = first.AddDays(1);
            var semi = ClubFixtures(league, day, cupId).Single();
            while (league.GetDuePlayerFixture(day, _ => false) is { } earlier && earlier != semi)
                Check(league.TryRecordFpsMatch(earlier, 1729, 16, 9), "Unfinished friendly.");
            int[] order = { 1, 2, 3 };
            Check((bool)Invoke(league, "TrySetFpsSeriesMaps", semi, order), "Cannot set semifinal maps.");
            float[] Morale(LegacyOpeningLeague state, LegacyOpeningLeague.PlayerFixture match) =>
                state.GetFpsLineups(match).Player.Select(player =>
                    (float)Invoke(Read(state, "TeamRelations"), "GetBaseMorale", player.Id)).ToArray();
            var morale = Morale(league, semi);
            bool won = RecordNativeMap(league, semi, order[0], rules: LegacyFpsRulesVersion.V19);
            Check(morale.SequenceEqual(Morale(league, semi)), "Map one must not pay series morale.");
            RecordNativeMap(league, semi, order[1], !won, LegacyFpsRulesVersion.V19);
            var loaded = Restore(league, day);
            var next = ClubFixtures(loaded, day, cupId).Single();
            Check(Equals(Invoke(loaded, "GetFpsSeriesScore", next), (1, 1)) &&
                (int)Invoke(loaded, "NextFpsSeriesMap", next) == order[2] &&
                !(bool)Invoke(Read(loaded, "CupSponsors"), "CanSelect", next), "The saved decider changed.");
            Check(morale.SequenceEqual(Morale(loaded, next)) &&
                ((IEnumerable)Invoke(loaded, "GetFpsGames", next)).Cast<object>().All(game =>
                    (bool)Read(game, "SeriesMorale") && ((Array)Read(game, "MatchMorale")).Length == 0),
                "A tied series carries no morale payment or receipt through a save.");
            System.IO.File.WriteAllText(path, JsonUtility.ToJson(Invoke(loaded, "CaptureCheckpoint", day)));
            Debug.Log("FPS desktop decider ready with two native maps and locked sponsor.");
        }

        private static bool RecordNativeMap(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture, int map,
            bool? requiredWin = null, LegacyFpsRulesVersion rules = LegacyFpsRulesVersion.V8)
        {
            var (players, opponents) = league.GetFpsLineups(fixture);
            static LegacyFpsStarter[] Lineup(System.Collections.Generic.IReadOnlyList<LegacyOpeningLeague.LeagueMember> members) =>
                members.Select(player => new LegacyFpsStarter(player.Id, player.Draft.PlayerIdentity.Nickname, player.Draft.Abilities)).ToArray();
            var starters = Lineup(players);
            var rivals = Lineup(opponents);
            LegacyFpsMatchInput input;
            LegacyFpsMatchSimulation simulation;
            LegacyFpsMatchFrame frame;
            int seed = 1729;
            do
            {
                input = new LegacyFpsMatchInput(seed++, starters, rivals, mapId: map, rules: rules);
                simulation = new LegacyFpsMatchSimulation(input);
                frame = simulation.Capture();
                while (!frame.WinnerSide.HasValue && simulation.ElapsedTicks < 25000)
                {
                    simulation.AdvanceTick();
                    if (simulation.Rounds.Count > (frame.LastRound?.Round ?? 0))
                        frame = simulation.Capture();
                }
            }
            while (requiredWin.HasValue && (frame.WinnerSide == 0) != requiredWin.Value && seed < 1761);
            var first = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team1Id);
            var second = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetMatchTeam", fixture.Team2Id);
            Check(frame.WinnerSide.HasValue && (!requiredWin.HasValue || (frame.WinnerSide == 0) == requiredWin.Value),
                "The native FPS simulation finishes with the requested result.");
            var replay = LegacyOpeningFpsReplay.Capture(input, first, second, simulation.TacticCommands, simulation.ElapsedTicks);
            Check(league.TryRecordFpsMatch(fixture, input.Seed, frame.FirstScore, frame.SecondScore, input.MapId,
                replay, LegacyOpeningFpsScorecard.Capture(frame, first, second)), "The cup accepts an actual native FPS result.");
            return frame.FirstScore > frame.SecondScore;
        }

        private static string ValidateFpsGrowthRotation(Transform report, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture semi, LegacyOpeningFpsMatchResult first, int reserveId)
        {
            void Press(string path)
            {
                var button = report.Find(path).GetComponent<Button>();
                Check(button.gameObject.activeInHierarchy && button.IsInteractable(), path + " is available.");
                button.onClick.Invoke();
            }
            const string panel = "FPS Growth Panel/";
            int[] Starters() => league.GetFpsLineups(semi).Player.Select(member => member.Id).ToArray();
            var before = Starters();
            var outgoing = first.Statistics.Players.Single(p => p.Side == 0 && p.Slot == 2);
            var entry = first.Development.Single(change => change.MemberId == outgoing.MemberId);
            Press("FPS Map Development");
            var cost = report.Find(panel + "Series Win Bonus").GetComponent<Text>();
            string initialCost = cost.text;
            var row = report.Find(panel + $"Growth {outgoing.MemberId}").GetComponent<Text>();
            string snapshot = row.text;
            Check(snapshot.Contains($"{entry.EnduranceBefore} → {entry.EnduranceAfter}") &&
                snapshot.Contains(FormattableString.Invariant($"{entry.ExperienceBefore:0.00} → {entry.ExperienceAfter:0.00}")) &&
                !report.Find("Common/Statistics/team1/player3/name").GetComponent<Button>().IsInteractable() &&
                !report.Find("Btn_Finish").gameObject.activeSelf, "Growth uses the selected map and blocks continuation while open.");
            Press(panel + "Change FPS Slot 0");
            var switchSlot = report.Find(panel + "Switch FPS Slot").GetComponent<Button>();
            string quote = cost.text;
            Press(panel + "Switch FPS Slot");
            var pair = league.GetFpsLineups(semi).Player;
            var secondBefore = (LegacyFpsStarter)Invoke(league, "CreateFpsStarter", pair[1], 1);
            var secondAfter = (LegacyFpsStarter)Invoke(league, "CreateFpsStarter", pair[0], 1);
            string secondPreview = report.Find(panel + "Slot Abilities").GetComponent<Text>().text;
            Check(switchSlot.image.sprite == report.Find("Btn_Finish").GetComponent<Button>().image.sprite &&
                secondPreview.StartsWith("辅助") && Enumerable.Range(0, 5).All(i => secondPreview.Contains(
                    FormattableString.Invariant($"{secondBefore.Abilities[i]:0.##} → {secondAfter.Abilities[i]:0.##}"))) &&
                Starters().SequenceEqual(before) && cost.text == quote && row.text == snapshot,
                "Switching slots previews the other five effective abilities without changing participation or history.");
            Press(panel + "Apply FPS Lineup");
            Check(Starters()[0] == before[1] && Starters()[1] == before[0] && cost.text == initialCost,
                "Swapping starters cannot change projected win bonuses.");
            Press(panel + "Change FPS Slot 0");
            Press(panel + "Apply FPS Lineup");
            Press(panel + "Change FPS Slot 2");
            Press(panel + "Previous Candidate");
            Check(!switchSlot.gameObject.activeSelf && report.Find(panel + "Lineup Preview").GetComponent<Text>().text.Contains("替补") &&
                cost.text.Contains("预计奖金支出") && cost.text.Contains(" → ") &&
                Starters().SequenceEqual(before), "Wrapping to a reserve only previews the change.");
            Press(panel + "Close FPS Growth");
            Press("FPS Map Development");
            var apply = report.Find(panel + "Apply FPS Lineup").GetComponent<Button>();
            Check(!apply.interactable && Starters().SequenceEqual(before) && cost.text == initialCost,
                "Back discards an unconfirmed substitution and its quote.");
            Press(panel + "Change FPS Slot 2");
            Press(panel + "Previous Candidate");
            string abilityPreview = report.Find(panel + "Slot Abilities").GetComponent<Text>().text;
            Press(panel + "Apply FPS Lineup");
            apply.onClick.Invoke();
            Check(!apply.interactable && Starters()[2] == reserveId && snapshot == row.text &&
                cost.text != initialCost && !cost.text.Contains(" → ") &&
                report.Find(panel + $"Player {outgoing.MemberId}").GetComponent<Text>().text == outgoing.Nickname &&
                report.Find(panel + $"Growth {reserveId}") == null, "The substitute cannot inherit the first map or trigger a second swap.");
            Press(panel + "Close FPS Growth");
            Press("Common/Statistics/team1/player3/name");
            var profile = report.Find("FPS Report Profile");
            var detail = profile.Find("Current Player").GetComponentInChildren<LegacyOpeningPlayerDetail>();
            Check(profile.Find("Map Player/Nickname").GetComponent<Text>().text == outgoing.Nickname &&
                profile.Find("Map Player/Starting Abilities").GetComponent<Text>().text.Contains("枪法") &&
                (int)typeof(LegacyOpeningPlayerDetail).GetField("displayedMemberId", Members).GetValue(detail) == outgoing.MemberId &&
                ((Text)typeof(LegacyOpeningPlayerDetail).GetField("lineup", Members).GetValue(detail)).text == "替补" &&
                !report.Find("Prepare Next FPS Map").GetComponent<Button>().IsInteractable(),
                "The played slot must show the original participant and their current reserve status, blocking preparation.");
            Press("FPS Report Profile/Map Player/Previous Player");
            Check(profile.Find("Map Player/Nickname").GetComponent<Text>().text == first.Statistics.Players[1].Nickname &&
                Starters()[2] == reserveId, "Browsing the first map cannot change the decider lineup.");
            Press("FPS Report Profile/Current Player/Btn_Close");
            return abilityPreview;
        }

        private static LegacyOpeningLeague ValidateFpsMapBreak(Canvas canvas, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture semi, System.Collections.Generic.IReadOnlyList<LegacyOpeningFpsMatchResult> games,
            int decider)
        {
            var day = semi.Date.Date;
            var home = CreateHome(canvas);
            var tactics = Read(league, "FpsTactics");
            int Experience(int map) => (int)Invoke(tactics, "Experience", map);
            int firstXp = Experience(games[0].MapId), before = Experience(decider);
            int original = games[0].Replay.Input.First[0].MemberId;
            int replacement = league.GetFpsLineups(semi).Player[1].Id;
            var reserve = ((IEnumerable)Read(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().Single();
            Transform Report() => canvas.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Match Result");
            try
            {
                Invoke(home, "Show", league, day);
                Invoke(home, "LockFpsHome");
                Invoke(home, "ShowFpsMapResult", games[1], true);
                var detail = Report().Find("Common/CupDetail");
                var formatMoney = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings")
                    .GetMethod("FormatMoney", BindingFlags.NonPublic | BindingFlags.Static);
                Check(detail.gameObject.activeInHierarchy && detail.Find("dk2/leagueIcon").GetComponent<Image>().sprite.name == "regional_10_bg_10" &&
                    detail.Find("Team/Value").GetComponent<Text>().text == "8" &&
                    detail.Find("Region/Value").GetComponent<Text>().text == "地区杯" &&
                    detail.Find("Pool/Value").GetComponent<Text>().text == (string)formatMoney.Invoke(null, new object[] { 60000L, false }),
                    "Even a score-only Cruise Challenge semifinal shows the original entrants, tier and whole prize pool.");
                Check(Report().Find("Common/Statistics/FPS Statistics Unavailable") != null && Report().Find("Watch FPS Replay") == null &&
                    Report().Find("Common/Statistics/team1/player1/name").GetComponent<Button>() == null &&
                    Report().Find("FPS Report Map 2/txt_timer").GetComponent<Text>().text.Contains("大比分 1–1"),
                    "A score-only second map must not borrow the first replay or statistics.");
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                Report().Find("FPS Map Development").GetComponent<Button>().onClick.Invoke();
                var growth = Report().Find("FPS Growth Panel");
                Check(growth.Find("Missing Growth") != null, "A score alone cannot supply growth.");
                growth.Find("Change FPS Slot 2").GetComponent<Button>().onClick.Invoke();
                var switchSlot = growth.Find("Switch FPS Slot").GetComponent<Button>();
                Check(switchSlot.GetComponentInChildren<Text>().text == "View Entry Fragger", "Identify the other slot in English.");
                switchSlot.onClick.Invoke();
                Check(switchSlot.GetComponentInChildren<Text>().text == "View Lurker" &&
                    growth.Find("Slot Abilities").GetComponent<Text>().text.StartsWith("Entry Fragger"),
                    "The selected slot and return button must name opposite sides of the same exchange.");
                switchSlot.onClick.Invoke();
                growth.Find("Previous Candidate").GetComponent<Button>().onClick.Invoke();
                Check(growth.Find("Lineup Preview").GetComponent<Text>().text.Contains("Bench") &&
                    growth.Find("Series Win Bonus").GetComponent<Text>().text.Contains("One bonus per participant") &&
                    growth.Find("Slot Abilities").GetComponent<Text>().text.Contains("Awareness") &&
                    growth.Find("Apply FPS Lineup/Label").GetComponent<Text>().text == "Confirm change",
                    "An English reserve preview compares starting abilities without changing the lineup.");
                Report().Find("FPS Growth Panel/Close FPS Growth").GetComponent<Button>().onClick.Invoke();
                PlayerPrefs.SetInt("ESC2027.Language", 0);
                Report().Find("FPS Report Map 1").GetComponent<Button>().onClick.Invoke();
                Check(Report().Find("Watch FPS Replay") != null && Report().Find("Common/Statistics/FPS Statistics Unavailable") == null &&
                    Report().Find("Score1").GetComponent<Text>().text == games[0].PlayerRounds.ToString() &&
                    Report().Find("Common/Statistics/team1/title/AvgDamage").GetComponent<Text>().text == "累计花费 ($)" &&
                    Report().Find("FPS Report Map 1/txt_timer").GetComponent<Text>().text.Contains(
                        games[0].WinnerTeamId == semi.Team1Id ? "大比分 1–0" : "大比分 0–1"),
                    "Selecting the first map restores its own stats, score and replay.");
                string abilityPreview = ValidateFpsGrowthRotation(Report(), league, semi, games[0], reserve.Id);
                Report().Find("Watch FPS Replay").GetComponent<Button>().onClick.Invoke();
                var replay = canvas.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Replay");
                replay.Find("Btn_Finish").GetComponent<Button>().onClick.Invoke();
                Check(!Report().Find("FPS Report Map 1").GetComponent<Button>().interactable &&
                    (int)Invoke(league, "NextFpsSeriesMap", semi) == decider, "Leaving replay keeps map one selected without advancing.");
                Report().Find("Prepare Next FPS Map").GetComponent<Button>().onClick.Invoke();
                Check(ButtonByName(home, "Series Map 3").transform.Find("Map Summary").GetComponent<Text>().text.Contains("下一图战术") &&
                    (int)Invoke(league, "NextFpsSeriesMap", semi) == decider, "Preparing from map one must target the decider.");
                Click(home, "Series Map 2");
                Check(Report().Find("Prepare Next FPS Map") == null &&
                    Report().Find("Btn_Finish/txt_timer").GetComponent<Text>().text == "返回",
                    "Viewing completed maps from preparation cannot advance the series.");
                Report().Find("FPS Map Development").GetComponent<Button>().onClick.Invoke();
                Check(Report().Find("FPS Growth Panel/Apply FPS Lineup") == null, "History cannot edit the live lineup.");
                Report().Find("FPS Growth Panel/Close FPS Growth").GetComponent<Button>().onClick.Invoke();
                Report().Find("Btn_Finish").GetComponent<Button>().onClick.Invoke();
                Click(home, "FPS Tactic Tab");
                Check(!ButtonByName(home, $"Tactic Map {decider}").interactable, "Tactics defaults to the unplayed map.");
                var row = home.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Tactic Rating ") &&
                    t.Find("Btn_Levelup").GetComponent<Button>().interactable);
                int tactic = int.Parse(row.name.Substring("Tactic Rating ".Length));
                float power = (float)Invoke(league, "FpsTacticPower", Read(league, "PlayerTeam"), decider, tactic);
                int cost = ((int)(power * 100) + 1) * 12;
                row.Find("Btn_Levelup").GetComponent<Button>().onClick.Invoke();
                Click(home, "Fps Lineup Slot 0");
                Click(home, "Fps Lineup Candidate 1");
                Click(home, "FPS Overview Tab");
                Check(Experience(decider) == before - cost && Experience(games[0].MapId) == firstXp &&
                    league.GetFpsLineups(semi).Player[0].Id == replacement, "Only the decider pays for its upgrade.");
                var restored = Restore(league, day);
                var fixture = restored.GetDuePlayerFixture(day, _ => false);
                var lineup = restored.GetFpsLineups(fixture);
                var input = (LegacyFpsMatchInput)restored.GetType().GetMethod("CreateFpsMatchInput", Members)
                    .Invoke(restored, new object[] { fixture, lineup.Player, lineup.Opponent, 1731, decider, true });
                var ratings = (System.Collections.Generic.IReadOnlyList<LegacyFpsTacticRating>)Read(input, "TacticRatings");
                var previous = ((IEnumerable)Invoke(restored, "GetFpsGames", fixture)).Cast<LegacyOpeningFpsMatchResult>().ToArray();
                string[] labels = { "枪法", "身法", "意识", "反应", "战术能力" };
                var prior = (LegacyFpsStarter)Invoke(league, "CreateFpsStarter",
                    ((IEnumerable)Read(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().Single(), 2);
                for (int i = 0; i < labels.Length; i++)
                    Check(abilityPreview.Contains(FormattableString.Invariant(
                        $"{labels[i]} {prior.Abilities[i]:0.##} → {input.First[2].Abilities[i]:0.##}")),
                        "The replacement preview must match the saved decider input after role penalties.");
                Check(previous.Length == 2 && previous[0].Replay.Input.First[0].MemberId == original &&
                    previous[0].Development.SequenceEqual(games[0].Development) && input.First[2].MemberId == reserve.Id &&
                    previous[0].Development.All(change => change.MemberId != reserve.Id) &&
                    ((IEnumerable)Read(restored, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().Single().Id ==
                        previous[0].Replay.Input.First[2].MemberId &&
                    input.First[0].MemberId == replacement && replacement != original &&
                    Math.Abs(ratings.Single(r => r.side == 0 && r.tacticId == tactic).power - power - 0.01f) < 0.00001f &&
                    (int)Invoke(Read(restored, "FpsTactics"), "Experience", decider) == before - cost,
                    "The next match input uses the saved upgrade and starters without rewriting map one.");
                Invoke(home, "Show", restored, day);
                Check(home.TryShowMatchDay(day, _ => false), "The reloaded decider reopens from the normal match entry.");
                Click(home, "FPS Cup Tab");
                var records = FpsCupPage(home).Find("RecordInfo");
                Check(records.Find("Score").GetComponent<Text>().text == "1 - 1" &&
                    records.Find("Scroll View/Viewport/Content").childCount == 2 &&
                    ButtonByName(home, "Cup Map 1").transform.Find("Text").GetComponent<Text>().text.Contains(
                        $"{previous[0].PlayerRounds} : {previous[0].OpponentRounds}"),
                    "Cup records show only completed maps, round scores and the series score after reload.");
                records.parent.Find("CupInfo/BtnDetail").GetComponent<Button>().onClick.Invoke();
                Click(home, OwnCupEntry(home, "本队").name);
                string filter = CupLabel(home, "Cup Status");
                // The team filter includes yesterday's BO1 qualifier before this semifinal.
                // Check both records and open the BO3 itself, never the first button by name.
                var reports = home.GetComponentsInChildren<Button>().Where(b => b.name == "Cup Report").ToArray();
                Button ReportFor(string format) => reports.Single(b =>
                    b.transform.parent.Find("System").GetComponent<Text>().text.EndsWith(format, StringComparison.Ordinal));
                string RowScore(Button row) => row.transform.parent.Find("Score").GetComponent<Text>().text;
                var semifinal = ReportFor("BO3");
                Check(reports.Length == 2 && RowScore(ReportFor("BO1")) is "回合  16 - 9" or "回合  9 - 16",
                    "The earlier qualifier must display the completed BO1 round score.");
                Check(RowScore(semifinal) == "地图  1 - 1" && semifinal.IsInteractable(),
                    "A pending BO3 shows maps won, including the score-only second map.");
                semifinal.onClick.Invoke();
                Check(Report().Find("Common/Statistics/FPS Statistics Unavailable") != null && Report().Find("Prepare Next FPS Map") == null,
                    "The schedule opens the latest saved map without advancing the series.");
                Report().Find("FPS Report Map 1").GetComponent<Button>().onClick.Invoke();
                Check(Report().Find("Watch FPS Replay") != null && Report().Find("Prepare Next FPS Map") == null,
                    "The first map keeps its own replay in the schedule report.");
                Report().Find("Btn_Finish").GetComponent<Button>().onClick.Invoke();
                Check(CupLabel(home, "Cup Status") == filter && filter.StartsWith("赛程") &&
                    (int)Invoke(restored, "NextFpsSeriesMap", previous[0].Fixture) == decider,
                    "Closing the historical report must retain the filtered schedule and pending decider.");
                Click(home, "Close Club Cup");
                Click(home, "Cup Map 1");
                Check(Report().Find("Watch FPS Replay") != null && Report().Find("Prepare Next FPS Map") == null,
                    "A cup map opens a read-only report with its own recording.");
                Report().Find("Btn_Finish").GetComponent<Button>().onClick.Invoke();
                Check(FpsCupPage(home).gameObject.activeInHierarchy &&
                    (int)Invoke(restored, "NextFpsSeriesMap", previous[0].Fixture) == decider,
                    "Back from a cup report preserves both the cup tab and the pending decider.");
                Click(home, "FPS Bonus Tab");
                var budget = home.GetComponentsInChildren<Transform>().Single(item => item.name == "FPS Bonus Preview");
                string benchedKey = $"Bonus Player {previous[0].Replay.Input.First[2].MemberId}";
                var benched = budget.Find(benchedKey);
                var incoming = budget.Find($"Bonus Player {reserve.Id}");
                string initialQuote = budget.Find("Estimated Bonuses").GetComponent<Text>().text;
                Check(benched.Find("Action").GetComponent<Text>().text == "已计入 · 选位" &&
                    benched.Find("First Map").GetComponent<Text>().text == "第 1 图" &&
                    incoming.Find("First Map").GetComponent<Text>().text == "—" &&
                    initialQuote.Contains(incoming.Find("Bonus").GetComponent<Text>().text),
                    "A resumed quote includes the benched participant and the incoming starter without fabricating an appearance.");
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                Click(home, "FPS Bonus Tab");
                Click(home, benchedKey);
                Check(!ButtonByName(home, "Start Reserve").interactable &&
                    ButtonByName(home, benchedKey).transform.Find("Selected").GetComponent<Image>().enabled,
                    "A reserve needs a target slot.");
                Click(home, $"Bonus Player {reserve.Id}");
                Check(ButtonByName(home, "Start Reserve").interactable &&
                    ButtonByName(home, "Start Reserve").transform.parent.Find("Change Summary").GetComponent<Text>().text.Contains("Estimated win bonuses") &&
                    restored.GetFpsLineups(fixture).Player[2].Id == reserve.Id,
                    "Selecting a starter must only preview the change.");
                PlayerPrefs.SetInt("ESC2027.Language", 0);
                Click(home, "Cancel Reserve");
                Check(restored.GetFpsLineups(fixture).Player[2].Id == reserve.Id &&
                    home.GetComponentsInChildren<Text>().Single(text => text.name == "Estimated Bonuses").text == initialQuote,
                    "Cancel keeps the lineup and quote.");
                Click(home, $"Bonus Player {reserve.Id}");
                var returning = ButtonByName(home, "Fps Lineup Candidate 5");
                HoverFpsCandidate(returning);
                var manager = home.GetComponentsInChildren<Transform>().Single(item => item.name == "FPS Tactic Manager");
                var money = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings")
                    .GetMethod("FormatMoney", BindingFlags.NonPublic | BindingFlags.Static);
                string reduction = (string)money.Invoke(null, new object[] { -reserve.Contract.MatchBonus, true });
                Check(manager.Find("LineUp/title").GetComponent<Text>().text == "预计胜场奖金支出变化 " + reduction &&
                    restored.GetFpsLineups(fixture).Player[2].Id == reserve.Id,
                    "Returning a prior participant drops only the unused reserve bonus without changing starters on hover.");
                Click(home, "Fps Lineup Candidate 5");
                Click(home, "FPS Bonus Tab");
                Check(restored.GetFpsLineups(fixture).Player[2].Id == previous[0].Replay.Input.First[2].MemberId &&
                    home.GetComponentsInChildren<Text>().Single(text => text.name == "Estimated Bonuses").text != initialQuote,
                    "Removing an unplayed reserve removes their projected fee.");
                Click(home, "FPS Overview Tab");
                var overview = home.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Overview");
                overview.Find("TeamMembers/Scroll View/Viewport/Content/FPS Overview Starter 5/person/Name")
                    .GetComponent<Button>().onClick.Invoke();
                Click(home, "Edit Starting Slot");
                Check(!ButtonByName(home, "Start Reserve").interactable, "The profile preselects only the reserve.");
                Click(home, $"Bonus Player {previous[0].Replay.Input.First[2].MemberId}");
                var applyReserve = ButtonByName(home, "Start Reserve");
                string projected = applyReserve.transform.parent.Find("Change Summary").GetComponent<Text>().text;
                Check(projected.Contains(reserve.Draft.PlayerIdentity.Nickname) && projected.Contains("预计胜场奖金支出"),
                    "The reserve preview includes the candidate and projected cost.");
                Click(home, "Start Reserve");
                applyReserve.onClick.Invoke();
                var reloaded = Restore(restored, day);
                Check(restored.GetFpsLineups(fixture).Player[2].Id == reserve.Id &&
                    home.GetComponentsInChildren<Text>().Single(text => text.name == "Estimated Bonuses").text == initialQuote &&
                    reloaded.GetFpsLineups(reloaded.GetDuePlayerFixture(day, _ => false)).Player[2].Id == reserve.Id &&
                    previous[0].Replay.Input.First[2].MemberId != reserve.Id,
                    "Confirm restores the decider quote and survives reload without changing map one.");
                Click(home, "FPS Overview Tab");
                Click(home, "Series Map 3");
                Check(!ButtonByName(home, $"Tactic Map {decider}").interactable, "The decider card opens its own tactics.");
                Click(home, "Btn_StartMatch");
                Check(canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "FPS Knife Round") &&
                    !canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "FPS Map Draft") &&
                    (int)Invoke(restored, "NextFpsSeriesMap", fixture) == decider, "Resume skips the veto and starts the decider knife round.");
                return restored;
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateFpsRotationReceipt(Canvas canvas, LegacyOpeningLeague league, DateTime day,
            int cupId, int secondMap, bool firstWon)
        {
            object Field(object target, string name) => target.GetType().GetField(name, Members).GetValue(target);
            object Letter(LegacyOpeningLeague club) =>
                ((IEnumerable)Invoke(Read(club, "MatchMail"), "Visible", day)).Cast<object>().Single();
            var semi = ClubFixtures(league, day, cupId).Single();
            var original = league.GetFpsLineups(semi).Player[2];
            var reserve = ((IEnumerable)Read(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().Single();
            long bonus = reserve.Contract.MatchBonus;
            Check(bonus > 100 && (bool)Invoke(league, "TryChangeFpsLineup", 2, original, reserve),
                "The paid reserve starts only the second map.");
            RecordNativeMap(league, semi, secondMap, requiredWin: !firstWon);
            // Match development replaces the starter with a new snapshot including the earned XP.
            var played = league.GetFpsLineups(semi).Player[2];
            Check(played.Id == reserve.Id && (bool)Invoke(league, "TryChangeFpsLineup", 2, played, original),
                "The player with a bonus returns to the bench at 1–1.");
            league.Settings.SetEmailAutoConfirmed(Email.MatchResult, false);
            league = Restore(league, day);
            semi = ClubFixtures(league, day, cupId).Single();
            int third = (int)Invoke(league, "NextFpsSeriesMap", semi);
            var loss = Restore(league, day);
            Check(loss.TryRecordFpsMatch(ClubFixtures(loss, day, cupId).Single(), 1731, 9, 16, third),
                "The losing branch finishes 1–2.");
            void CheckSeriesMorale(LegacyOpeningLeague state, bool won)
            {
                var match = ClubFixtures(state, day, cupId).Single();
                var games = ((IEnumerable)Invoke(state, "GetFpsGames", match)).Cast<object>().ToArray();
                var receipt = ((IEnumerable)Read(games.Last(), "MatchMorale")).Cast<object>().ToArray();
                var ids = receipt.Select(item => (int)Field(item, "memberId")).ToArray();
                Check(games.Length == 3 && games.Take(2).All(game => ((Array)Read(game, "MatchMorale")).Length == 0) &&
                    ids.Length == 6 && ids.Distinct().Count() == 6 && ids.Contains(original.Id) && ids.Contains(reserve.Id) &&
                    receipt.All(item => (bool)Field(item, "hasMood") &&
                        (won ? (float)Field(item, "amount") >= 0 : (float)Field(item, "amount") <= 0)),
                    "Exactly one series mood receipt for all six known starters on either result.");
            }
            CheckSeriesMorale(Restore(loss, day), false);
            var lostBill = Field(Letter(loss), "finance");
            Check((long)Field(lostBill, "bonus") == 0 && !(bool)Field(lostBill, "hasFpsBonuses"),
                "Winning one map does not earn a series bonus.");
            Check(league.TryRecordFpsMatch(semi, 1731, 16, 9, third), "The winning branch finishes 2–1.");
            league = Restore(league, day);
            CheckSeriesMorale(league, true);
            var letter = Letter(league);
            var bill = Field(letter, "finance");
            var rows = ((IEnumerable)Field(bill, "fpsBonuses")).Cast<object>().ToArray();
            Check(rows.Length == 6 && rows.Select(item => (int)Field(item, "memberId")).Distinct().Count() == 6 &&
                rows.Any(item => (int)Field(item, "memberId") == original.Id) &&
                (long)Field(rows.Single(item => (int)Field(item, "memberId") == reserve.Id), "amount") == bonus &&
                (long)Field(bill, "bonus") == bonus && (int)Field(bill, "credit") == 3,
                "Two recorded lineups pay six players once. The score-only decider adds no invented participants.");
            long before = league.Balance;
            var checkpoint = Invoke(league, "CaptureCheckpoint", day);
            var copy = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            var home = CreateHome(canvas);
            try
            {
                Invoke(home, "Show", league, day);
                Invoke(home, "OpenEmail");
                var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                foreach (int language in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt("ESC2027.Language", language);
                    Invoke(mailbox, "OpenMatchMail", letter);
                    var button = ButtonByName(home, $"FPS Bonus {reserve.Id}");
                    Check(ButtonByName(home, "Confirm Match Result Mail").GetComponentInChildren<Text>().text ==
                            (language == 1 ? "Settle" : "确认结算") &&
                        button.transform.Find("Player").GetComponent<Text>().text == reserve.Draft.PlayerIdentity.Nickname &&
                        button.transform.Find("Map").GetComponent<Text>().text == (language == 1 ? "View map 2" : "查看第 2 图") &&
                        ButtonByName(home, $"FPS Bonus {original.Id}").transform.Find("Map").GetComponent<Text>().text ==
                            (language == 1 ? "View map 1" : "查看第 1 图"), "Each bonus links to the first appearance.");
                    button.onClick.Invoke();
                    var report = canvas.GetComponentsInChildren<Transform>().Single(item => item.name == "FPS Match Result");
                    Check(!report.Find("FPS Report Map 2").GetComponent<Button>().interactable &&
                        report.Find("Prepare Next FPS Map") == null && league.Balance == before,
                        "Review map two without advancing or paying the bill.");
                    report.Find("Btn_Finish").GetComponent<Button>().onClick.Invoke();
                }
                Click(home, "Confirm Match Result Mail");
                Check(ButtonByName(home, "Confirm Match Result Mail").GetComponentInChildren<Text>().text == "已结算" &&
                    !(bool)Invoke(Read(league, "MatchMail"), "TryAcknowledge", letter) &&
                    league.Balance == before + 100 - bonus && Restore(league, day).Balance == league.Balance,
                    "The negative net survives confirmation and reload exactly once.");
            }
            finally
            {
                PlayerPrefs.SetInt("ESC2027.Language", 0);
                Object.DestroyImmediate(home.gameObject);
            }

            var saved = Field(((IEnumerable)Field(copy, "matchMail")).Cast<object>().Single(), "finance");
            var savedRows = (Array)Field(saved, "fpsBonuses");
            savedRows.SetValue(savedRows.GetValue(0), 1);
            try
            {
                Invoke(copy, "Restore");
                throw new InvalidOperationException("Duplicate FPS bonus accepted.");
            }
            catch (TargetInvocationException ex) when (ex.InnerException is System.IO.InvalidDataException invalid &&
                invalid.Message.Contains("match letter")) { }
            saved.GetType().GetField("hasFpsBonuses", Members).SetValue(saved, false);
            saved.GetType().GetField("fpsBonuses", Members).SetValue(saved, null);
            // Earlier releases charged only the last map, which has no scorecard here.
            saved.GetType().GetField("bonus", Members).SetValue(saved, 0L);
            var legacy = ((LegacyOpeningLeague League, DateTime Day))Invoke(copy, "Restore");
            var oldLetter = Letter(legacy.League);
            Check(legacy.League.Balance == before && !(bool)Field(Field(oldLetter, "finance"), "hasFpsBonuses") &&
                (bool)Invoke(Read(legacy.League, "MatchMail"), "TryAcknowledge", oldLetter) &&
                Restore(legacy.League, day).Balance == before + 100,
                "An older pending bill must settle its original net without inventing bonus rows.");
        }

        private static void ValidateFpsSweepReport(Canvas canvas, LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture final)
        {
            var home = CreateHome(canvas);
            try
            {
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                Invoke(home, "Show", league, final.Date.Date);
                Check((bool)Invoke(home, "ShowSavedFpsResult", league.GetFpsMatchResult(final)), "Open a completed 2–0 report.");
                var report = canvas.GetComponentsInChildren<Transform>().Single(t => t.name == "FPS Match Result");
                Check(report.Find("FPS Report Map 2/txt_timer").GetComponent<Text>().text.Contains("Series 2–0") &&
                    report.Find("FPS Report Map 3") == null && report.Find("Prepare Next FPS Map") == null &&
                    report.Find("Btn_Finish/txt_timer").GetComponent<Text>().text == "Back" &&
                    report.Find("Common/Statistics/team2/title/AvgDamage").GetComponent<Text>().text == "Spent ($)",
                    "A sweep offers only the two played maps and no continuation.");
                report.Find("FPS Map Development").GetComponent<Button>().onClick.Invoke();
                Check(report.Find("FPS Growth Panel/Missing Growth").GetComponent<Text>().text == "No growth data recorded for this map" &&
                    report.Find("FPS Growth Panel/Apply FPS Lineup") == null, "English historical scores must not invent development.");
                report.Find("FPS Growth Panel/Close FPS Growth").GetComponent<Button>().onClick.Invoke();
                report.Find("Btn_Finish").GetComponent<Button>().onClick.Invoke();
            }
            finally
            {
                PlayerPrefs.SetInt("ESC2027.Language", 0);
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static int[] ValidateFpsVetoResume(LegacyOpeningLeague league, DateTime day, int cupId)
        {
            object Pending(LegacyOpeningLeague source) =>
                Invoke(source, "PendingFpsVeto", ClubFixtures(source, day, cupId).Single());
            var copy = Restore(league, day);
            var veto = Pending(copy);
            Check((int)Read(veto, "Turn") == 1 && (int)Invoke(veto, "AssignedTurn", 1) == 0 &&
                !(bool)Read(veto, "PlayerTurn"), "A BO3 reload retains the manual ban before the opponent acts.");
            Invoke(veto, "AdvanceComputer");
            Check(!(bool)Invoke(veto, "Choose", 1), "A banned map cannot be picked.");
            int pick = Enumerable.Range(1, 5).First(id => (int)Invoke(veto, "AssignedTurn", id) < 0);
            Check((bool)Invoke(veto, "Choose", pick), "The player can pick from the remaining maps.");
            var afterPick = Restore(copy, day);
            var match = ClubFixtures(afterPick, day, cupId).Single();
            var afterVeto = Pending(afterPick);
            Check((int)Read(afterVeto, "Turn") == 3 && ((int[])Read(afterVeto, "Picks")).Single() == pick &&
                Invoke(afterPick, "NextFpsSeriesMap", match) == null, "A manual pick is not yet a locked series.");
            Invoke(afterVeto, "SkipRemaining");
            var order = (int[])Read(afterVeto, "Picks");
            Check(!(bool)Invoke(afterPick, "TrySetFpsSeriesMaps", match, order.Reverse().ToArray()) &&
                (bool)Invoke(afterPick, "TrySetFpsSeriesMaps", match, order), "Only the confirmed order may start.");

            foreach (bool duplicate in new[] { true, false })
            {
                try
                {
                    Restore(copy, day, editCheckpoint: checkpoint =>
                    {
                        var drafts = (Array)checkpoint.GetType().GetField("fpsPendingMapDrafts", Members).GetValue(checkpoint);
                        var draft = drafts.GetValue(0);
                        var moves = (int[])draft.GetType().GetField("vetoMoves", Members).GetValue(draft);
                        moves[1] = duplicate ? moves[0] : Enumerable.Range(1, 5).First(id => !moves.Contains(id));
                    });
                    throw new InvalidOperationException("Invalid opponent veto was accepted.");
                }
                catch (TargetInvocationException error) when (error.InnerException is System.IO.InvalidDataException invalid &&
                    invalid.Message.Contains("saved FPS veto"))
                {
                }
            }

            var remaining = Pending(Restore(league, day));
            Invoke(remaining, "SkipRemaining");
            return (int[])Read(remaining, "Picks");
        }

        private static void HoverFpsCandidate(Button button) =>
            button.GetComponent<UnityEngine.EventSystems.EventTrigger>().triggers
                .Single(entry => entry.eventID == UnityEngine.EventSystems.EventTriggerType.PointerEnter).callback.Invoke(null);

        private static void ValidateFullFpsBench(Canvas canvas)
        {
            var league = CreateClub(LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal));
            var market = Read(league, "Recruitment");
            var offer = Activator.CreateInstance(market.GetType().GetNestedType("Choice", BindingFlags.NonPublic),
                Members, null, new object[] { 3, 0, 2, 0, 3 }, null);
            long balance = league.Balance;
            foreach (var candidate in ((IEnumerable)Invoke(market, "Market", league.OpeningDate)).Cast<object>().Take(5).ToArray())
                Check((bool)Invoke(market, "TrySign", candidate, league.OpeningDate, offer), "Sign the opening FPS special market.");
            var reserves = ((IEnumerable)Read(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().ToArray();
            Check(reserves.Length == 5 && league.Balance == balance, "Five zero-fee signings fill the FPS bench.");
            var last = reserves[4];
            var day = league.FriendlyFixtures[0].Date.Date;
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            int slot = Array.FindIndex(new[] { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" },
                role => !last.Draft.Positions.Contains(role));
            Check(slot >= 0, "Choose a non-preferred position for the last reserve.");
            var original = league.GetFpsLineups(fixture).Player[slot];
            Check((bool)Invoke(league, "HasFpsReserveContract", last, last.Contract.EndDate) &&
                !(bool)Invoke(league, "TryChangeFpsLineupOn", last.Contract.EndDate.AddDays(1), slot, original, last),
                "A reserve remains eligible through the end date only.");
            int changes = 0;
            var presentation = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsPresentation");
            var page = (GameObject)presentation.GetMethod("ShowPregame", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { canvas.transform, league, fixture, null, (Action)(() => changes++), day, null, null });
            try
            {
                Button Find(string name) => page.GetComponentsInChildren<Button>().Single(b => b.name == name);
                Find("FPS Tactic Tab").onClick.Invoke();
                Find($"Fps Lineup Slot {slot}").onClick.Invoke();
                Canvas.ForceUpdateCanvases();
                var button = Find("Fps Lineup Candidate 9");
                var rect = (RectTransform)button.transform;
                var menu = (RectTransform)rect.parent;
                Check(button.IsInteractable() && menu.rect.Contains(menu.InverseTransformPoint(rect.TransformPoint(rect.rect.center))) &&
                    rect.Find("position").GetComponent<Text>().text.Contains("−10%"), "The last row fits and warns before substitution.");
                league.Settings.SetEmailEnabled(Email.MatchResult, false);
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                try
                {
                    HoverFpsCandidate(button);
                    Check(page.GetComponentsInChildren<Transform>().Single(item => item.name == "FPS Tactic Manager")
                        .Find("LineUp/title").GetComponent<Text>().text == "No win bonuses paid",
                        "A blocked result email must not quote a payable bonus.");
                }
                finally
                {
                    PlayerPrefs.SetInt("ESC2027.Language", 0);
                    league.Settings.SetEmailEnabled(Email.MatchResult, true);
                }
                Check(page.transform.Find("FPS Lineup Profile/Title/Text").GetComponent<Text>().text == last.Draft.PlayerIdentity.Nickname &&
                    changes == 0 && league.GetFpsLineups(fixture).Player[slot] == original, "Hover only inspects the last reserve.");
                button.onClick.Invoke();
                Find("FPS Overview Tab").onClick.Invoke();
                button.onClick.Invoke();
                var restored = Restore(league, day);
                Check(changes == 1 && restored.Balance == balance &&
                    restored.GetFpsLineups(restored.GetDuePlayerFixture(day, _ => false)).Player[slot].Id == last.Id &&
                    ((IEnumerable)Read(restored, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().Any(m => m.Id == original.Id),
                    "The last reserve starts after reload, with no extra charge or hidden-menu swap.");
            }
            finally
            {
                Object.DestroyImmediate(page);
            }
        }

        private static void ValidateFpsBo3(Canvas canvas)
        {
            const int cupId = 1004;
            var league = CreateClub(LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal));
            var market = Read(league, "Recruitment");
            var choice = Activator.CreateInstance(market.GetType().GetNestedType("Choice", BindingFlags.NonPublic),
                Members, null, new object[] { 3, 0, 2, 0, 3 }, null);
            Check(((IEnumerable)Invoke(market, "Market", league.OpeningDate)).Cast<object>()
                .Any(candidate => (bool)Invoke(market, "TrySign", candidate, league.OpeningDate, choice)),
                "Sign a reserve for the BO3 substitution.");
            league.Settings.SetEmailEnabled(Email.MatchResult, false);
            var cup = Invoke(league, "GetOpeningCup", cupId);
            var qualifierDay = (DateTime)Read(cup, "FirstDay");
            Check((bool)Invoke(cup, "Register", league.OpeningDate), "The Cruise Challenge can be entered after opening the career.");
            var qualifier = ClubFixtures(league, qualifierDay, cupId).Single();
            Check(qualifier.BestOf == 1 && league.TryRecordFpsMatch(qualifier, 1729, 16, 9),
                "The Cruise Challenge starts with its original BO1 qualifier.");
            var semiDay = qualifierDay.AddDays(1);
            var semi = ClubFixtures(league, semiDay, cupId).Single();
            Check(semi.BestOf == 3, "The Cruise Challenge semifinal is BO3.");
            while (league.GetDuePlayerFixture(semiDay, _ => false) is { } earlier && earlier != semi)
                Check(league.TryRecordFpsMatch(earlier, 1729, 16, 9), "The pre-existing friendly can settle before the same-day cup fixture.");
            var original = league.GetFpsLineups(semi).Player[0];
            var reserve = ((IEnumerable)Read(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().Single();
            var home = CreateHome(canvas);
            int language = PlayerPrefs.GetInt("ESC2027.Language");
            try
            {
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                Invoke(home, "Show", league, semiDay);
                Check(home.TryShowMatchDay(semiDay, _ => false), "The real FPS match-day entry opens the BO3 semifinal.");
                Click(home, "Btn_StartMatch");
                Click(home, "Btn_StartMatch");
                Check(ButtonByName(home, "Fps Lineup Slot 0").IsInteractable(), "Show the starting lineup before veto.");
                Click(home, "Btn_StartMatch");
                var draft = canvas.transform.Find("FPS Map Draft");
                Check(draft != null, "The semifinal opens the original map veto screen.");
                draft.Find("MapSelect/Content/Map 1/btnBan").GetComponent<Button>().onClick.Invoke();
                var banned = draft.Find("MapSelect/Content/Map 1");
                Check(banned.Find("btnBan/Text").GetComponent<Text>().text == "Ban" &&
                    banned.Find("btnPick/Text").GetComponent<Text>().text == "Pick" &&
                    banned.Find("Ban/Text").GetComponent<Text>().text == "Banned" &&
                    banned.Find("Pick/Text").GetComponent<Text>().text == "Picked",
                    "Veto actions and completed map states use separate English captions.");
                draft.Find("Members1/Veto Starter 0").GetComponent<Button>().onClick.Invoke();
                var plan = canvas.transform.Find("FPS Veto Lineup/Assignment");
                plan.Find("Previous").GetComponent<Button>().onClick.Invoke();
                var confirm = plan.Find("Confirm").GetComponent<Button>();
                Check(confirm.IsInteractable() && plan.Find("Candidate").GetComponent<Text>().text.Contains(reserve.Draft.PlayerIdentity.Nickname) &&
                    plan.Find("Win Bonuses").GetComponent<Text>().text.Contains("No match revenue or win bonuses") &&
                    league.GetFpsLineups(semi).Player[0] == original, "A signed reserve can be previewed with result emails off.");
                confirm.onClick.Invoke();
                draft.Find("BtnPass").GetComponent<Button>().onClick.Invoke();
                Check(!confirm.interactable && league.GetFpsLineups(semi).Player[0] == reserve &&
                    (int)Read(Invoke(league, "PendingFpsVeto", semi), "Turn") == 1,
                    "The substitution must not let a background skip advance the blocked veto.");
                plan.Find("Return").GetComponent<Button>().onClick.Invoke();
                int[] expectedOrder = ValidateFpsVetoResume(league, semiDay, cupId);
                draft.Find("BtnPass").GetComponent<Button>().onClick.Invoke();
                var cards = draft.Find("MapSelect/Content");
                Check(cards.Cast<Transform>().Count(card => card.Find("Ban").gameObject.activeSelf) == 2 &&
                    cards.Cast<Transform>().Count(card => card.Find("Pick").gameObject.activeSelf) == 3,
                    "The BO3 draft uses both bans, both team picks, and the remaining decider.");
                draft.Find("Confirm FPS Maps and Prepare").GetComponent<Button>().onClick.Invoke();
                Check(Read(home, "CurrentDate") is DateTime date && date == semiDay &&
                    Invoke(league, "NextFpsSeriesMap", semi) is int && !draft.gameObject.activeSelf,
                    "Confirming the veto can open preparation before the first knife round.");
                var order = ((IEnumerable)Invoke(league, "GetFpsSeriesMaps", semi)).Cast<int>().ToArray();
                Check(order.SequenceEqual(expectedOrder), "Skipping after reload must preserve both picks and the decider.");
                Click(home, "Series Map 3");
                Check(!ButtonByName(home, $"Tactic Map {order[2]}").interactable &&
                    (int)Invoke(league, "NextFpsSeriesMap", semi) == order[0], "Planning a decider does not reorder the veto.");
                Click(home, "FPS Overview Tab");
                Click(home, "FPS Tactic Tab");
                Check(!ButtonByName(home, $"Tactic Map {order[0]}").interactable, "The main tab returns to map one.");
                Click(home, "Btn_StartMatch");
                Check(canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "FPS Knife Round"),
                    "Preparing a confirmed map still enters its knife round.");
                var knife = home.GetType().GetField("fpsKnife", Members).GetValue(home);
                var names = (string[][])knife.GetType().GetField("names", Members).GetValue(knife);
                Check(names[0][0] == reserve.Draft.PlayerIdentity.Nickname, "The knife round uses the confirmed veto lineup.");
                Invoke(home, "CloseFpsKnifeRound");
            }
            finally
            {
                PlayerPrefs.SetInt("ESC2027.Language", language);
                Object.DestroyImmediate(home.gameObject);
            }

            int firstMap = (int)Invoke(league, "NextFpsSeriesMap", semi);
            league = Restore(league, semiDay);
            semi = ClubFixtures(league, semiDay, cupId).Single();
            var promoted = league.GetFpsLineups(semi).Player[0];
            var benched = ((IEnumerable)Read(league, "Reserves")).Cast<LegacyOpeningLeague.LeagueMember>().Single();
            Check((int)Invoke(league, "NextFpsSeriesMap", semi) == firstMap &&
                promoted.Id == reserve.Id && benched.Id == original.Id, "The confirmed veto and lineup reload together.");
            // Keep the paid reserve on the bench for map one in the rotation receipt case below.
            Check((bool)Invoke(league, "TryChangeFpsLineupOn", semiDay, 0, promoted, benched),
                "Preparation can still change starters before the first map.");
            league.Settings.SetEmailEnabled(Email.MatchResult, true);
            bool firstWon = RecordNativeMap(league, semi, firstMap);
            int secondMap = (int)Invoke(league, "NextFpsSeriesMap", semi);
            ValidateFpsRotationReceipt(canvas, Restore(league, semiDay), semiDay, cupId, secondMap, firstWon);
            Check(!league.TryRecordFpsMatch(semi, 1729, 16, 9, firstMap) &&
                league.TryRecordFpsMatch(semi, 1730, firstWon ? 9 : 16, firstWon ? 16 : 9, secondMap) && league.GetFpsMatchResult(semi) == null &&
                ClubFixtures(league, semiDay.AddDays(1), cupId).Length == 0,
                "A duplicate map cannot settle and a 1–1 series leaves the final unseeded.");
            Check(!((IEnumerable)Invoke(Read(league, "MatchMail"), "Visible", semiDay)).Cast<object>().Any(),
                "A partial series does not issue the match result letter.");
            int decider = (int)Invoke(league, "NextFpsSeriesMap", semi);
            league = Restore(league, semiDay);
            semi = ClubFixtures(league, semiDay, cupId).Single();
            var games = (System.Collections.Generic.IReadOnlyList<LegacyOpeningFpsMatchResult>)Invoke(league, "GetFpsGames", semi);
            Check(games.Count == 2 && games[0].Replay != null && (int)Invoke(league, "NextFpsSeriesMap", semi) == decider,
                "The 1–1 checkpoint preserves the first recording and the unplayed map.");
            league = ValidateFpsMapBreak(canvas, league, semi, games, decider);
            semi = ClubFixtures(league, semiDay, cupId).Single();
            Check(league.TryRecordFpsMatch(semi, 1731, 16, 9, decider) &&
                Equals(Invoke(league, "GetFpsSeriesScore", semi), (2, 1)), "A 1–1 checkpoint restores the decider and settles 2–1.");
            var historyRows = ((IEnumerable)Invoke(league, "GetMatchArchive", semiDay)).Cast<object>()
                .Where(row => ReferenceEquals(Read(row, "Match"), semi)).ToArray();
            Check(historyRows.Length == 3 &&
                Equals(Invoke(historyRows[0], "ScoreAfterGame", league), firstWon ? (1, 0) : (0, 1)) &&
                Equals(Invoke(historyRows[1], "ScoreAfterGame", league), (1, 1)) &&
                Equals(Invoke(historyRows[2], "ScoreAfterGame", league), (2, 1)) &&
                historyRows.Select(row => (bool)Read(row, "HasReplay")).SequenceEqual(new[] { true, false, false }),
                "Cup history must preserve the score after each map and offer only its own recording.");
            var final = ClubFixtures(league, semiDay.AddDays(1), cupId).Single();
            Check((bool)Invoke(league, "TrySetFpsSeriesMaps", final, new[] { 1, 2, 3 }) &&
                league.TryRecordFpsMatch(final, 1729, 16, 9, 1) && league.TryRecordFpsMatch(final, 1730, 16, 9, 2) &&
                !league.TryRecordFpsMatch(final, 1731, 16, 9, 3), "A 2–0 result ends the series before the third map.");
            league = Restore(league, final.Date.Date);
            final = ClubFixtures(league, final.Date.Date, cupId).Single();
            Check(Equals(Invoke(league, "GetFpsSeriesScore", final), (2, 0)) &&
                ((IEnumerable)Invoke(league, "GetFpsGames", final)).Cast<object>().Count() == 2 &&
                (int?)Invoke(Invoke(league, "GetOpeningCup", cupId), "FinalRank") == 1,
                "A completed BO3 restores both maps and the cup championship.");
            var mail = Read(league, "MatchMail");
            var notices = ((IEnumerable)Invoke(mail, "Visible", final.Date.Date)).Cast<object>().ToArray();
            Check(notices.Length == 2 && notices.All(notice => (bool)Invoke(mail, "TryAcknowledge", notice)) &&
                (int)Read(mail, "EarnedCredit") == 5 && notices.All(notice => !(bool)Invoke(mail, "TryAcknowledge", notice)),
                "The restored mail settles both series once and credits the five completed maps.");
            ValidateFpsSweepReport(canvas, league, final);
            Check((int)Read(mail, "EarnedCredit") == 5, "Reviewing a sweep must not pay the series twice.");
            Debug.Log("FPS BO3 cup validated: veto, preparation, map reports, replay, saved lineup and tactics, decider, sweep and mail.");
        }

        private static void ValidateFpsCupCalendar(Canvas canvas)
        {
            var league = CreateClub(LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal));
            var cups = ((IEnumerable)Invoke(league, "GetOpeningCups", 2017)).Cast<object>().ToArray();
            var invitationals = new System.Collections.Generic.Dictionary<int, (int Groups, int GroupSize, int Maps)>
                { [1007] = (4, 4, 3), [1018] = (2, 8, 3), [1025] = (4, 4, 1), [1036] = (2, 8, 3) };
            Check(cups.Length == 37 && cups.Count(cup => (bool)Read(cup, "IsCityCup")) == 20,
                "All 20 city cups, 13 area cups and four invitational championships are available.");
            var entries = cups.Select(cup =>
            {
                int id = (int)Read(cup, "Id");
                var firstDay = (DateTime)Read(cup, "FirstDay");
                int edition = firstDay < league.OpeningDate ? 2018 : 2017;
                var entry = Invoke(league, "GetOpeningCupEdition", id, edition);
                var open = (DateTime)Read(entry, "RegistrationOpen");
                return (Id: id, Year: edition, Open: open < league.OpeningDate ? league.OpeningDate : open,
                    First: (DateTime)Read(entry, "FirstDay"), Last: (DateTime)Read(entry, "LastDay"));
            }).ToArray();
            var castle = entries.Single(entry => entry.Id == 1011);
            var masters = entries.Single(entry => entry.Id == 1033);
            var london = entries.Single(entry => entry.Id == 1007);
            var last = entries.Max(entry => entry.Last).AddDays(1);
            var original = ((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")).Members;
            var expiry = original[0].Contract.EndDate.Date;
            Check(original.Count == 5 && original.All(player => player.Contract.EndDate.Date == expiry),
                "The opening FPS lineup shares its two-season expiry.");
            for (var day = league.OpeningDate; day <= last; day = day.AddDays(1))
            {
                league.AdvanceAiMatchesThrough(day);
                Invoke(league, "AdvancePromotionThrough", day);
                foreach (var entry in entries.Where(entry => entry.Open == day))
                {
                    var cup = Invoke(league, "GetOpeningCupEdition", entry.Id, entry.Year);
                    Check((bool)Invoke(cup, "Register", day), $"FPS cup {entry.Id} has a full original invitation draw.");
                    var fixtures = ClubFixtures(league, entry.First, entry.Id);
                    Check(fixtures.Length > 0 && fixtures.All(match => match.BestOf == 1 && match.Date.Hour == 8),
                        $"FPS cup {entry.Id} has an opening match at the original hour.");
                    if (invitationals.TryGetValue(entry.Id, out var format))
                    {
                        Check((int)Read(cup, "GroupCount") == format.Groups, $"FPS cup {entry.Id} draws its original groups.");
                        var groups = Enumerable.Range(0, format.Groups).Select(group => GroupTeams(cup, group)).ToArray();
                        Check(groups.All(group => group.Length == format.GroupSize) &&
                            groups.SelectMany(group => group).Select(team => team.Id).Distinct().Count() == 16 &&
                            groups[^1].Contains((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")),
                            $"FPS cup {entry.Id} fills 16 unique slots and places the player in the last group.");
                    }
                }
                if (entries.Any(entry => entry.Id == 1020 && entry.Open == day))
                    ValidateDatedFpsInvitations(league, day);
                PlayDay(day);
                // The home calendar stops on a short lineup. Sign real reserves before the five
                // simultaneous departures so December payroll and January matches use a full squad.
                if (day >= expiry.AddDays(-5) && day < expiry)
                {
                    int vacancies = original.Count - ((IEnumerable)Read(league, "Reserves")).Cast<object>().Count();
                    if (vacancies > 0)
                    {
                        var market = Read(league, "Recruitment");
                        var offer = Activator.CreateInstance(market.GetType().GetNestedType("Choice", BindingFlags.NonPublic),
                            Members, null, new object[] { 3, 3, 0, 0 }, null);
                        foreach (var player in ((IEnumerable)Invoke(market, "Market", day)).Cast<object>().Take(vacancies).ToArray())
                            Check((bool)Invoke(market, "TrySign", player, day, offer), "Recruit an FPS reserve for next year's cups.");
                    }
                }
                if (day == expiry)
                {
                    var notices = ((IEnumerable)Read(league, "ContractDepartures")).Cast<object>().ToArray();
                    Check(notices.Length == original.Count && !(bool)Read(league, "NeedsStartingPlayers"),
                        "All five promoted reserves must be registered before the calendar can resume.");
                    foreach (var notice in notices)
                        notice.GetType().GetField("Read", Members).SetValue(notice, true);
                }
                if (day == masters.Last.AddDays(-1))
                    league = Restore(league, day);
            }

            void PlayDay(DateTime day)
            {
                while (league.GetDuePlayerFixture(day, _ => false) is { } match)
                {
                    if (match.BestOf == 3 && Invoke(league, "NextFpsSeriesMap", match) == null)
                        Check((bool)Invoke(league, "TrySetFpsSeriesMaps", match, new[] { 1, 2, 3 }), "BO3 accepts a three-map draft.");
                    int map = (int?)Invoke(league, "NextFpsSeriesMap", match) ?? 4;
                    Check(league.TryRecordFpsMatch(match, 1729, 16, 9, map), "The club calendar accepts regular and cup matches.");
                    if (match.CompetitionId == london.Id && day == london.Last.AddDays(-2) && league.GetFpsMatchResult(match) == null)
                        league = Restore(league, day);
                }
                Invoke(league, "AdvanceManagementDay", day);
            }
            var castleCounts = Enumerable.Range(0, 3).Select(offset => ClubFixtures(league, castle.First.AddDays(offset), 1011).Length);
            Check(castleCounts.SequenceEqual(new[] { 3, 2, 2 }),
                "The Castle Challenge uses the original three-day eight-team round robin.");
            Check(ClubFixtures(league, masters.First, 1033).Length == 3 &&
                ClubFixtures(league, masters.Last.AddDays(-1), 1033).Length == 1 &&
                ClubFixtures(league, masters.Last, 1033).Length == 1,
                "The seeded final survives a restart between playoff rounds.");
            foreach (var entry in entries)
                Check((int?)Invoke(Invoke(league, "GetOpeningCupEdition", entry.Id, entry.Year), "FinalRank") == 1,
                    $"FPS cup {entry.Id} settles after an unbeaten run.");

            foreach (var entry in entries.Where(entry => invitationals.ContainsKey(entry.Id)))
            {
                var format = invitationals[entry.Id];
                var groupCounts = Enumerable.Range(0, format.GroupSize == 4 ? 1 : 2)
                    .Select(offset => ClubFixtures(league, entry.First.AddDays(offset), entry.Id).Length);
                Check(groupCounts.SequenceEqual(format.GroupSize == 4 ? new[] { 3 } : new[] { 4, 3 }),
                    $"FPS cup {entry.Id} preserves the original daily group fixtures.");
                var playoffs = Enumerable.Range(-2, 3).Select(offset => ClubFixtures(league, entry.Last.AddDays(offset), entry.Id).Single()).ToArray();
                Check(playoffs.All(match => match.BestOf == format.Maps),
                    $"FPS cup {entry.Id} uses the original format in all three playoff rounds.");
            }
            var londonCup = Invoke(league, "GetOpeningCup", london.Id);
            var quarterfinal = ClubFixtures(league, london.Last.AddDays(-2), london.Id).Single();
            Check(quarterfinal.Team2Id == GroupTeams(londonCup, 2)[1].Id &&
                Equals(Invoke(league, "GetFpsSeriesScore", quarterfinal), (2, 0)),
                "London's group-four winner meets group three's runner-up and the BO3 survives a mid-series restart.");
            var rewards = Read(league, "CupRewards");
            var award = ((IEnumerable)Invoke(rewards, "Visible", last)).Cast<object>()
                .Single(item => (int)item.GetType().GetField("CupId", Members).GetValue(item) == london.Id);
            int points = league.CupPoints;
            long balance = league.Balance;
            Check((bool)Invoke(rewards, "TryClaim", award) && !(bool)Invoke(rewards, "TryClaim", award) &&
                league.CupPoints == points + 40 && league.Balance == balance + 60000,
                "The restored London championship pays its original prize and IC points once.");

            // The opening year's Cruise Challenge is still browsable when the same event reopens.
            const int cruise = 1004;
            object Edition(int year) => Invoke(league, "GetOpeningCupEdition", cruise, year);
            var previousDraw = EntrantsOn(Edition(2017), last);
            var lineup = ((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")).Members.Select(player => player.Id).ToArray();
            league = Restore(league, last);
            Check(lineup.Length == 5 && !original.Any(player => lineup.Contains(player.Id)) &&
                !(bool)Read(league, "HasPendingContractDeparture") &&
                ((LegacyOpeningLeague.LeagueTeam)Read(league, "PlayerTeam")).Members.Select(player => player.Id).SequenceEqual(lineup),
                "The replacement lineup and departure acknowledgements survive the year-end reload.");
            var current = Edition(2018);
            ValidateReturningCup(canvas, league, last, Edition(2017), current);
            var newDraw = EntrantsOn(current, last);
            var settled = ((DateTime)Read(current, "LastDay")).AddDays(1);
            league = Restore(league, last);
            for (var day = last.AddDays(1); day <= settled; day = day.AddDays(1))
            {
                league.AdvanceAiMatchesThrough(day);
                Invoke(league, "AdvancePromotionThrough", day);
                PlayDay(day);
            }
            league = Restore(league, settled);
            Check(EntrantsOn(Edition(2017), settled).SequenceEqual(previousDraw) &&
                EntrantsOn(Edition(2018), settled).SequenceEqual(newDraw) &&
                (int?)Invoke(Edition(2017), "FinalRank") == 1 && (int?)Invoke(Edition(2018), "FinalRank") == 1,
                "Both FPS Cruise Challenge draws and results survive registration, play and reload.");
            Debug.Log("FPS repeat cup validated: live teams from last year's draw, registration, reload and second final.");
            Debug.Log("FPS cup calendar validated for 37 tournaments: 20 city cups, 13 area cups and four invitational championships.");
            Debug.Log("FPS invitationals validated: both group sizes, BO1 and BO3 brackets, London cross-seeding, mid-series reload and IC prize.");
        }

        private static void ValidateReturningCup(Canvas canvas, LegacyOpeningLeague league, DateTime day,
            object previous, object current)
        {
            var host = new GameObject("Returning FPS Cup", typeof(RectTransform));
            host.transform.SetParent(canvas.transform, false);
            try
            {
                int changed = 0;
                var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningCupView", true);
                var view = Activator.CreateInstance(type, Members, null, new object[] { host.transform,
                    Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), (Action)(() => changed++) }, null);
                Button Find(string name) => host.GetComponentsInChildren<Button>().SingleOrDefault(item => item.name == name);
                Invoke(view, "ShowEdition", league, day, previous);
                var draw = ((IEnumerable)Read(previous, "Draw")).Cast<(LegacyOpeningLeague.LeagueTeam Team, int Group)>().ToArray();
                int slot = Array.FindIndex(draw, entry => entry.Team.Id != PlayerTeamId(league));
                var squad = (LegacyOpeningLeague.LeagueTeam)Invoke(league, "GetAiRosterOn", draw[slot].Team, day);
                var row = Find("Cup Entrant " + (slot + 1));
                row.transform.Find("RankItem/ClubIcon/name").GetComponent<Button>().onClick.Invoke();
                Check(!row.gameObject.activeInHierarchy && host.GetComponentsInChildren<Text>().Single(label =>
                    label.name == "Team Home Title").text.Contains(day.Year.ToString()) &&
                    squad.Members.Select((member, index) => Find("Team Member " + index).transform.Find("person/nickname")
                        .GetComponent<Text>().text == member.Draft.PlayerIdentity.Nickname).All(match => match),
                    "An old draw links to the club's current squad.");
                Find("Close Team Home").onClick.Invoke();
                Check(row.gameObject.activeInHierarchy && Find("Cup Overview Register") == null && changed == 0,
                    "Return to the historical draw without reopening registration.");
                Find("Close Club Cup").onClick.Invoke();
                Invoke(view, "ShowEdition", league, day, current);
                var register = Find("Cup Overview Register");
                Check(register != null && register.IsInteractable() && !(bool)Read(current, "HasDraw"),
                    "The next edition has separate registration.");
                register.onClick.Invoke();
                register.onClick.Invoke();
                Check(changed == 1 && (bool)Read(current, "Entered") && Find("Cup Overview Register") == null,
                    "Accept the new entry only once.");
            }
            finally { Object.DestroyImmediate(host); }
        }

        private static void ValidateDatedFpsInvitations(LegacyOpeningLeague league, DateTime day)
        {
            const int cupId = 1020;
            var cup = Invoke(league, "GetOpeningCup", cupId);
            int[] Entrants(object record) => (int[])record.GetType().GetField("entrants", Members).GetValue(record);
            int[] Pool(string division, bool dated) => ((IEnumerable)Invoke(league, "GetRegisteredCupTeams", division, day, dated))
                .Cast<LegacyOpeningLeague.LeagueTeam>().Select(team => team.Id).ToArray();
            var newNorthAmerica = Pool("NA2", true);
            var oldNorthAmerica = Pool("NA2", false);
            var newAfrica = Pool("AF2", true);
            var oldAfrica = Pool("AF2", false);
            var departed = oldNorthAmerica.Except(newNorthAmerica).ToArray();
            var entrants = ValidateInvitationOrder(league, cup);
            Check(departed.Length > 0 && newNorthAmerica.Except(oldNorthAmerica).Any() && newAfrica.Except(oldAfrica).Any() &&
                newNorthAmerica.Contains(entrants[0]) && entrants.Skip(1).All(newAfrica.Contains),
                "The July city cup draws from the new North American and African league registrations.");
            var legacyEntrants = new[] { departed[0], oldAfrica[0], oldAfrica[1] };
            var legacy = Restore(league, day, editCheckpoint: checkpoint =>
            {
                var records = (IEnumerable)checkpoint.GetType().GetField("openingCups", Members).GetValue(checkpoint);
                var saved = records.Cast<object>().Single(record => (int)record.GetType().GetField("cupId", Members).GetValue(record) == cupId);
                saved.GetType().GetField("datedForeignInvitations", Members).SetValue(saved, false);
                saved.GetType().GetField("entrants", Members).SetValue(saved, legacyEntrants);
            });
            Check(Entrants(Invoke(Invoke(legacy, "GetOpeningCup", cupId), "Capture", day)).SequenceEqual(legacyEntrants),
                "An old draw retains the club that has since left its league, without redrawing.");
            Debug.Log("FPS dated cup invitations validated: summer promotion and relegation, current overseas pools and legacy draw restoration.");
        }

        private static Transform FpsCupPage(LegacyOpeningHomeView home) =>
            home.GetComponentsInChildren<Transform>().Single(node => node.name == "FPS Cup");

        private static void ValidateSignOnly(Canvas canvas, LegacyOpeningLeague league, DateTime day, int cupId, int slot)
        {
            int Field(object value, string name) => (int)value.GetType().GetField(name, Members).GetValue(value);
            var home = CreateHome(canvas);
            try
            {
                Invoke(home, "Show", league, day);
                Check(home.TryShowMatchDay(day, _ => false), "Sign-only requires an unlocked cup.");
                Click(home, "Open Match Cup Sponsors");
                var originalCup = FpsCupPage(home);
                Click(home, "Open Business Endorsements");
                Click(home, "Endorsement Publicity Tab");
                Click(home, "Return to Business Sponsors");
                Click(home, $"Sign Cup Sponsor {slot} 0");
                var sponsors = Read(league, "CupSponsors");
                var offers = ((IEnumerable)Invoke(sponsors, "Offers", slot)).Cast<object>().ToArray();
                var offer = offers.Last();
                Click(home, $"Compare Cup Sponsor {offers.Length - 1}");
                var sign = ButtonByName(home, "Sign Cup Sponsor Only");
                Check(sign.GetComponentInChildren<Text>().text == "仅签约，本届选择不变", "Distinguish the two signing actions.");
                long balance = league.Balance;
                Click(home, sign.name);
                sign.onClick.Invoke();
                Click(home, $"Review Cup Sponsor {slot}");
                Check(!sign.gameObject.activeInHierarchy, "Signed terms cannot be signed again.");
                Click(home, "Back To Cup Sponsors");
                Click(home, "Close Business");
                Check(FpsCupPage(home) == originalCup, "Closing after tab navigation must reveal the same FPS cup.");
                var restored = Restore(league, day);
                sponsors = Read(restored, "CupSponsors");
                var active = Invoke(sponsors, "Active", slot);
                var signed = active.GetType().GetField("Item1").GetValue(active);
                var fixture = ClubFixtures(restored, day, cupId).Single();
                Check(signed != null && Field(signed, "Id") == Field(offer, "Id") && Field(active, "Item2") == Field(offer, "Uses") &&
                    restored.Balance == balance && (int)Invoke(sponsors, "Selected", fixture) == (slot == 0 ? -1 : 0),
                    "Sign-only must preserve no sponsor or the first sponsor, all uses and cash after reload.");
                Check((bool)Invoke(sponsors, "TrySelect", fixture, slot), "The new contract remains selectable.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateMatchSponsorReport(Canvas canvas, LegacyOpeningConfig.Game game, bool english)
        {
            var league = CreateClub(LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal));
            // Pending business mail blocks match entry. Settle a real investment before registration.
            league.Settings.SetEmailEnabled(Email.ClubEndorsementResult, true);
            var plans = Read(league, "Endorsements");
            var products = (IEnumerable)plans.GetType().GetProperty("Products", BindingFlags.Static | BindingFlags.NonPublic)
                .GetValue(null);
            var plan = products.Cast<object>().Single(item => (int)item.GetType().GetField("Id", Members).GetValue(item) == 11001);
            var start = league.OpeningDate;
            Check((bool)Invoke(plans, "TryUnlock", plan, start) && (bool)Invoke(plans, "TryStart", 0, plan, 0, start),
                "Start the one-payment investment.");
            var due = start.AddDays(30);
            Invoke(plans, "Advance", due);
            var paid = ((IEnumerable)Invoke(plans, "Visible", due)).Cast<object>().Single();
            Check((bool)Invoke(plans, "TryClaim", paid, due), "Collect the report once before the cup.");
            var cup = ((IEnumerable)Invoke(league, "GetOpeningCups", start.Year)).Cast<object>()
                .First(entry => (bool)Read(entry, "IsCityCup") && (DateTime)Read(entry, "RegistrationOpen") > due &&
                    league.GetDuePlayerFixture((DateTime)Read(entry, "FirstDay"), _ => false) == null);
            Check((bool)Invoke(cup, "Register", (DateTime)Read(cup, "RegistrationOpen")), "Register for a later city cup.");
            var day = (DateTime)Read(cup, "FirstDay");
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            var sponsors = Read(league, "CupSponsors");
            Invoke(sponsors, "ProcessCalendarDay", new DateTime(day.Year, day.Month, 1));
            var home = CreateHome(canvas);
            int language = PlayerPrefs.GetInt("ESC2027.Language");
            try
            {
                PlayerPrefs.SetInt("ESC2027.Language", english ? 1 : 0);
                Invoke(home, "Show", league, day);
                Check(fixture is { IsCup: true } && home.TryShowMatchDay(day, _ => false), "Open the city's preparation page.");
                var page = home.GetComponentsInChildren<Transform>().Single(node => node.name == game + " Cup");
                long cash = league.Balance;
                Click(home, "Open Match Cup Sponsors");
                Click(home, "Sign Cup Sponsor 1 0");
                Click(home, "Confirm Cup Sponsor Contract");
                var selected = ButtonByName(home, "Select Cup Sponsor 1").transform.parent.Find("item");
                string Uses() => selected.Find("contractTime/time/seasonCount").GetComponent<Text>().text;
                string remaining = Uses();
                var badge = ButtonByName(home, "Sign Cup Sponsor 0 0").transform.parent.Find("Num").GetComponent<Button>();
                badge.onClick.Invoke();
                Click(home, "Compare Cup Sponsor 2");
                Click(home, "Back To Cup Sponsors");
                void Report()
                {
                    Click(home, "Open Business Endorsements");
                    Click(home, "Open Business Payments");
                    Click(home, "Business Report 0");
                }
                Report();
                var inbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
                var direct = ButtonByName(home, "Return To Match Sponsors");
                Check(inbox.transform.Find("Match Report Backdrop").gameObject.activeInHierarchy &&
                    direct.GetComponentInChildren<Text>().text == (english ? "Back to cup sponsors" : "返回杯赛赞助"),
                    "The report shields the match and offers a localized shortcut.");
                Click(home, "Open Endorsement Ledger");
                Click(home, "Close Finance");
                Click(home, "Repeat Report Plan");
                Click(home, "Cancel Business Plan");
                Click(home, "Return To Match Sponsors");
                direct.onClick.Invoke();
                Check(!inbox.gameObject.activeSelf && selected.Find("select").gameObject.activeInHierarchy &&
                    selected.Find("Current/Current").GetComponent<Image>().sprite.name == "bg_white_jb3" &&
                    ButtonByName(home, "Select Cup Sponsor 1").IsInteractable() && Uses() == remaining,
                    "Restore the actual cup selection and current-tier strip after tracing and canceling.");
                badge.onClick.Invoke();
                Check(ButtonByName(home, "Compare Cup Sponsor 2").transform.Find("select").gameObject.activeSelf,
                    "Browsing resumes on the unsigned brand, independently of the active sponsor.");
                Click(home, "Back To Cup Sponsors");
                Click(home, "Select Cup Sponsor 1");
                Report();
                Click(home, "Locate Endorsement Payments");
                Click(home, "Endorsement Sponsors Tab");
                Check(!selected.Find("select").gameObject.activeSelf && (int)Invoke(sponsors, "Selected", fixture) == -1,
                    "Finding payments must also preserve an explicit opt-out.");
                Click(home, "Select Cup Sponsor 1");
                Report();
                ((Button)typeof(LegacyOpeningMailbox).GetField("close", Members).GetValue(inbox)).onClick.Invoke();
                Click(home, "Endorsement Sponsors Tab");
                Click(home, "Close Business");
                Check(page.gameObject.activeInHierarchy && page.Find("SponsorInfo/Sponsor2/BtnSelect/Image").gameObject.activeInHierarchy &&
                    league.Balance == cash && !(bool)Invoke(plans, "TryClaim", paid, day),
                    "Closing the report and business returns to the same cup without collecting twice.");
                if (game == LegacyOpeningConfig.Game.FPS)
                {
                    Click(home, "Btn_StartMatch");
                    Click(home, "Btn_StartMatch");
                    Check(ButtonByName(home, "Fps Lineup Slot 0").IsInteractable(), "Show the starting lineup before veto.");
                    Click(home, "Btn_StartMatch");
                    var draft = canvas.transform.Cast<Transform>().Single(node =>
                        node.name == "FPS Map Draft" && node.gameObject.activeInHierarchy);
                    draft.Find("BtnPass").GetComponent<Button>().onClick.Invoke();
                    draft.Find("Confirm FPS Maps and Prepare").GetComponent<Button>().onClick.Invoke();
                    Click(home, "FPS Cup Tab");
                    var lockedPage = FpsCupPage(home);
                    Click(home, "Cup Sponsor Terms");
                    Report();
                    Click(home, "Return To Match Sponsors");
                    var locked = ButtonByName(home, "Select Cup Sponsor 1");
                    Check(!locked.IsInteractable() && locked.GetComponentInChildren<Text>().text == "Locked in" &&
                        Uses() == remaining, "Returning from a paid report must not unlock a confirmed veto.");
                    Click(home, "Close Business");
                    Check(FpsCupPage(home) == lockedPage && lockedPage.Find("SponsorInfo/Cover").gameObject.activeSelf,
                        "The same locked preparation and map order remain available.");
                }
                else
                {
                    Click(home, "Open Match Cup Sponsors");
                    Report();
                    Click(home, "Repeat Report Plan");
                    var invest = ButtonByName(home, "Start Business Plan");
                    Click(home, invest.name);
                    invest.onClick.Invoke();
                    cash -= 10000;
                    Click(home, "Endorsement Sponsors Tab");
                    Check(league.Balance == cash && selected.Find("select").gameObject.activeInHierarchy &&
                        Uses() == remaining, "Confirm a new investment once without spending a cup use.");
                    Click(home, "Close Business");
                }
                var restored = Restore(league, day);
                var restoredSponsors = Read(restored, "CupSponsors");
                var active = Invoke(restoredSponsors, "Active", 1);
                var resumed = restored.GetDuePlayerFixture(day, _ => false);
                Check(restored.Balance == cash && (int)Invoke(restoredSponsors, "Selected", resumed) == 1 &&
                    (bool)Invoke(restoredSponsors, "CanSelect", resumed) == (game == LegacyOpeningConfig.Game.MOBA) &&
                    (Invoke(Read(restored, "Endorsements"), "ActiveIn", 0) != null) == (game == LegacyOpeningConfig.Game.MOBA) &&
                    active.GetType().GetField("Item2").GetValue(active).ToString() == remaining,
                    "The selected contract, uses and balance survive a checkpoint.");
            }
            finally
            {
                PlayerPrefs.SetInt("ESC2027.Language", language);
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateFpsCupSponsors(Canvas canvas)
        {
            const int cupId = 1006;
            var league = CreateClub(LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal));
            league.Settings.SetEmailEnabled(Email.CupSponsorRemind, true);
            league.Settings.SetEmailEnabled(Email.MatchResult, false);
            var sponsors = Read(league, "CupSponsors");
            Invoke(sponsors, "ProcessCalendarDay", FebruaryMail);
            Invoke(sponsors, "ProcessCalendarDay", FebruaryMail);
            Check(((IEnumerable)Invoke(sponsors, "Reminders", FebruaryMail)).Cast<object>().Count() == 1,
                "FPS receives one sponsor reminder when the monthly offers refresh.");
            league = Restore(league, FebruaryMail);
            var cup = Invoke(league, "GetOpeningCup", cupId);
            Check((bool)Invoke(cup, "Register", FebruaryMail), "The sponsor test signs up for the original city cup.");
            var day = (DateTime)Read(cup, "FirstDay");
            var semifinal = ClubFixtures(league, day, cupId).Single();

            var home = CreateHome(canvas);
            try
            {
                Invoke(home, "Show", league, FebruaryMail);
                Invoke(home, "OpenEmail");
                var sponsorRow = home.GetComponentsInChildren<Button>().Single(button => button.name == "emailItem" &&
                    button.transform.Find("title")?.GetComponent<Text>().text == "获得了新的杯赛赞助");
                sponsorRow.onClick.Invoke();
                Click(home, "Choose Cup Sponsor");
                ValidateSignOnly(canvas, Restore(league, FebruaryMail), day, cupId, 0);
                Click(home, "Sign Cup Sponsor 0 0");
                Click(home, "Confirm Cup Sponsor Contract");
                Click(home, "Sign Cup Sponsor 1 0");
                Click(home, "Back To Cup Sponsors");
                Click(home, "Close Business");
                league = Restore(league, FebruaryMail);
                ValidateSignOnly(canvas, Restore(league, FebruaryMail), day, cupId, 1);
                semifinal = ClubFixtures(league, day, cupId).Single();
                Invoke(home, "Show", league, day);
                Check(home.TryShowMatchDay(day, _ => false), "Acknowledging the sponsor mail releases the FPS cup pregame.");
                var page = FpsCupPage(home);
                var first = page.Find("SponsorInfo/Sponsor1/BtnSelect").GetComponent<Button>();
                var second = page.Find("SponsorInfo/Sponsor2/BtnSelect").GetComponent<Button>();
                Check(page.Find("CupInfo/CupName").GetComponent<Text>().text == "月牙杯" &&
                    page.Find("CupInfo").GetComponent<Image>().sprite.name == "city_11_bg_2" &&
                    page.Find("CupBg").GetComponent<Image>().sprite.name == "cup_bg_2" &&
                    first.transform.Find("Image").gameObject.activeSelf && !second.gameObject.activeInHierarchy &&
                    !page.Find("SponsorInfo/Cover").gameObject.activeSelf,
                    "The initial cup tab binds the edition art and the single default sponsor.");
                page.Find("CupInfo/BtnDetail").GetComponent<Button>().onClick.Invoke();
                var overview = ButtonByName(home, "Cup Overview Tab").transform.parent.parent.Find("OverView");
                Check(overview.gameObject.activeInHierarchy &&
                    overview.Find("CupDetail/Top/Name").GetComponent<Text>().text == "月牙杯" &&
                    overview.Find("CupDetail/Top/Icon").GetComponent<Image>().sprite.name == "city_11_bg_2" &&
                    CupEntrants(home).Length == 4 && CupEntrants(home).All(button => button.IsInteractable()),
                    "The pregame tab restores the actual four-club draw after reload.");
                Click(home, OwnCupEntry(home, "本队").name);
                Check(!home.GetComponentsInChildren<Button>().Any(button => button.name == "Cup Report") &&
                    home.GetComponentsInChildren<Transform>().Count(item => item.name.StartsWith("Cup Record ")) == 1,
                    "Only our scheduled semifinal is visible before playing. No empty report is offered.");
                Click(home, "Cup Player Matches");
                Check(home.GetComponentsInChildren<Transform>().Count(item => item.name.StartsWith("Cup Record ")) == 2,
                    "Clearing the club filter restores both semifinals.");
                Click(home, "Cup Overview Tab");
                Click(home, "Cup Schedule Tab");
                Check(home.GetComponentsInChildren<Text>().Single(t => t.name == "Cup Schedule Name").text == "月牙杯" &&
                    home.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Cup Pair ")) == 3 &&
                    home.GetComponentsInChildren<Transform>().Single(t => t.name == "Cup Winner 1")
                        .Find("Team/No").gameObject.activeInHierarchy,
                    "The Moon Cup draw must have two semifinals, a final and an undecided winner.");
                Click(home, "Cup Schedule All");
                Check(!ButtonByName(home, "Next Cup").interactable,
                    "Pregame details stay on the upcoming edition.");
                Click(home, "Cup Schedule Tab");
                Click(home, "Cup Schedule Prizes");
                Click(home, "Close Club Cup");
                Check(FpsCupPage(home) == page, "Closing prizes returns to the same preparation page.");
                Click(home, "Open Match Cup Sponsors");
                Click(home, "Sign Cup Sponsor 1 0");
                var currentTier = ButtonByName(home, "Compare Cup Sponsor 0").transform.Find("mini");
                Check(currentTier.GetComponent<Image>().enabled && currentTier.Find("area").GetComponent<Text>().text == "城市杯 · 本届" &&
                    ButtonByName(home, "Confirm Cup Sponsor Contract").GetComponentInChildren<Text>().text.StartsWith("签约并选用于本届"),
                    "The pregame comparison identifies the current tier and the combined signing action.");
                Click(home, "Compare Cup Sponsor 1");
                Click(home, "Confirm Cup Sponsor Contract");
                Check((int)Invoke(Read(league, "CupSponsors"), "Selected", semifinal) == 1,
                    "Signing the second contract in pregame must also select it over the default.");
                Click(home, "Select Cup Sponsor 1");
                Check((int)Invoke(Read(league, "CupSponsors"), "Selected", semifinal) == -1,
                    "A manager can opt out before starting the cup.");
                Click(home, "Select Cup Sponsor 1");
                Check((int)Invoke(Read(league, "CupSponsors"), "Selected", semifinal) == 1,
                    "The FPS cup pregame can explicitly select the second contract.");
                Click(home, "Close Business");
                Check(second.gameObject.activeInHierarchy && second.transform.Find("Image").gameObject.activeSelf &&
                    !first.transform.Find("Image").gameObject.activeSelf &&
                    second.transform.Find("Action").GetComponent<Text>().text == "取消",
                    "Returning from business must refresh both cards and the active selection.");
                second.onClick.Invoke();
                var optedOut = Restore(league, day);
                Check((int)Invoke(Read(optedOut, "CupSponsors"), "Selected", ClubFixtures(optedOut, day, cupId).Single()) == -1 &&
                    !second.transform.Find("Image").gameObject.activeSelf,
                    "Explicitly declining on the cup tab must survive reload without defaulting to slot one.");
                first.onClick.Invoke();
                second.onClick.Invoke();
                Check(!first.transform.Find("Image").gameObject.activeSelf && second.transform.Find("Image").gameObject.activeSelf &&
                    (int)Invoke(Read(league, "CupSponsors"), "Selected", semifinal) == 1,
                    "Switching cards on the cup tab selects exactly one sponsor for the edition.");
                Click(home, "Btn_StartMatch");
                Click(home, "Btn_StartMatch");
                Check(ButtonByName(home, "Fps Lineup Slot 0").IsInteractable(), "Show the starting lineup before veto.");
                Click(home, "Btn_StartMatch");
                var draft = canvas.transform.Cast<Transform>()
                    .Single(page => page.name == "FPS Map Draft" && page.gameObject.activeInHierarchy);
                draft.Find("BtnPass").GetComponent<Button>().onClick.Invoke();
                draft.Find("BtnContinue").GetComponent<Button>().onClick.Invoke();
                Check(!(bool)Invoke(Read(league, "CupSponsors"), "CanSelect", semifinal), "Leaving the active veto locks the sponsor.");
                Invoke(home, "CloseFpsKnifeRound");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }

            league = Restore(league, day);
            semifinal = ClubFixtures(league, day, cupId).Single();
            sponsors = Read(league, "CupSponsors");
            Check((int)Invoke(sponsors, "Selected", semifinal) == 1 && !(bool)Invoke(sponsors, "TrySelect", semifinal, 0),
                "Confirming the FPS veto locks the sponsor selection across saves.");
            ValidateJanuarySponsorRefill(Invoke(sponsors, "Capture"), cupId);
            var lockedHome = CreateHome(canvas);
            try
            {
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                Invoke(lockedHome, "Show", league, day);
                Check(lockedHome.TryShowMatchDay(day, _ => false), "The locked cup can resume before the knife round.");
                Click(lockedHome, "FPS Cup Tab");
                var panel = FpsCupPage(lockedHome).Find("SponsorInfo");
                var locked = panel.Find("Sponsor2/BtnSelect").GetComponent<Button>();
                Check(panel.Find("Cover").gameObject.activeSelf && !locked.IsInteractable() &&
                    panel.Find("Sponsor2/Lock").gameObject.activeSelf &&
                    panel.Find("Title").GetComponent<Text>().text.StartsWith("Cup sponsor locked") &&
                    locked.transform.Find("Action").GetComponent<Text>().text == "Selected" &&
                    panel.Find("Sponsor2/item/mini/area").GetComponent<Text>().text == "City cup\nCurrent",
                    "English preparation shows the selected locked sponsor and the actual cup tier.");
                locked.onClick.Invoke();
                Check((int)Invoke(sponsors, "Selected", semifinal) == 1, "A stale click cannot cancel a locked sponsor.");
            }
            finally
            {
                PlayerPrefs.SetInt("ESC2027.Language", 0);
                Object.DestroyImmediate(lockedHome.gameObject);
            }
            (object Offer, int Remaining) Active(int slot)
            {
                var contract = Invoke(sponsors, "Active", slot);
                return (contract.GetType().GetField("Item1").GetValue(contract),
                    (int)contract.GetType().GetField("Item2").GetValue(contract));
            }
            var firstUses = Active(0).Remaining;
            var selected = Active(1);
            var terms = ((int Rank, int Cash))Invoke(sponsors, "Terms", selected.Offer, semifinal);
            Check(terms.Rank > 0 && terms.Cash > 0, "The signed sponsor offers an original city cup prize.");
            var eliminated = Restore(league, day);
            var lostSemi = ClubFixtures(eliminated, day, cupId).Single();
            int lockedMap = (int)Invoke(league, "NextFpsSeriesMap", semifinal);
            Check((int)Invoke(eliminated, "NextFpsSeriesMap", lostSemi) == lockedMap,
                "Direct knife entry locks the BO1 pick alongside the sponsor across both reloads.");
            Check(eliminated.TryRecordFpsMatch(lostSemi, 1729, 9, 16, lockedMap), "An early exit must still settle the contract.");
            var rewardDay = day.AddDays(1);
            Invoke(eliminated, "AdvanceManagementDay", rewardDay);
            eliminated = Restore(eliminated, rewardDay);
            Invoke(eliminated, "AdvanceOpeningCupThrough", rewardDay);
            var lostAward = ((IEnumerable)Invoke(Read(eliminated, "CupRewards"), "Visible", rewardDay)).Cast<object>().Single();
            int lostRank = (int)lostAward.GetType().GetField("Rank", Members).GetValue(lostAward);
            var lostSponsors = Read(eliminated, "CupSponsors");
            var receipt = Invoke(lostSponsors, "Receipt", cupId, lostRank, rewardDay);
            var afterLoss = Invoke(lostSponsors, "Active", 1);
            Check(lostRank > terms.Rank && (long)lostAward.GetType().GetField("SponsorCash", Members).GetValue(lostAward) == 0 &&
                (int)afterLoss.GetType().GetField("Item2").GetValue(afterLoss) == selected.Remaining - 1 &&
                receipt.GetType().GetField("Item1").GetValue(receipt) == selected.Offer,
                "Missing the target spends one use, keeps the sponsor on the receipt and pays no bonus after reload.");
            var reportHome = CreateHome(canvas);
            try
            {
                long before = eliminated.Balance;
                long prize = (long)lostAward.GetType().GetField("Cash", Members).GetValue(lostAward);
                eliminated.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
                Invoke(reportHome, "Show", eliminated, rewardDay);
                var nav = reportHome.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "business");
                ((Button)typeof(LegacyOpeningHomeNav).GetField("button", Members).GetValue(nav)).onClick.Invoke();
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                eliminated.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, true);
                Click(reportHome, "Review Cup Sponsor Results");
                Check(CupLabel(reportHome, "Cup Statement Target").Contains("Target missed, no bonus") &&
                    ButtonByName(reportHome, "Open Cup Statement Mail").GetComponentInChildren<Text>().text == "Open message & claim" &&
                    !(bool)Read(lostAward, "IsClaimed") && eliminated.Balance == before,
                    "A zero-bonus result must be reviewable before the automatic claim.");
                Click(reportHome, "Review Cup Statement Claim");
                var cancelled = ButtonByName(reportHome, "Confirm Cup Statement Claim");
                Check(cancelled.GetComponentInChildren<Text>().text == "Claim reward" &&
                    !reportHome.GetComponentsInChildren<Button>().Any(b => b.name == "Open Cup Statement Mail"),
                    "Reviewing a missed target does not open the automatic letter.");
                Click(reportHome, "Cancel Cup Statement Claim");
                cancelled.onClick.Invoke();
                Check(!(bool)Read(lostAward, "IsClaimed") && eliminated.Balance == before,
                    "A cancelled statement cannot confirm an auto-claim message.");
                Click(reportHome, "Open Cup Statement Mail");
                var mailbox = reportHome.GetComponentInChildren<LegacyOpeningMailbox>();
                Check((bool)Read(lostAward, "IsClaimed") && eliminated.Balance == before + prize &&
                    CupLabel(reportHome, "Cup Reward Breakdown") == "Prize breakdown",
                    "Opening from Business pays the cup prize and no sponsor bonus.");
                foreach (int language in new[] { 0, 1, 0 })
                {
                    PlayerPrefs.SetInt("ESC2027.Language", language);
                    Invoke(mailbox, "OpenCupReward", lostAward);
                    string line = mailbox.GetComponentsInChildren<Text>().Single(t => t.name == "Cup Sponsor Result").text;
                    Check(line.StartsWith((string)Read(selected.Offer, "DisplayName")) &&
                        line.Contains(language == 1 ? "Target missed, no bonus" : "未达标，无赞助奖金") &&
                        (bool)Read(lostAward, "IsClaimed") && eliminated.Balance == before + prize,
                        "Reopening an auto-claimed letter must explain the missed target and never credit a second prize.");
                }
            }
            finally
            {
                PlayerPrefs.SetInt("ESC2027.Language", 0);
                Object.DestroyImmediate(reportHome.gameObject);
            }
            Check(league.TryRecordFpsMatch(semifinal, 1729, 16, 9, lockedMap), "The semifinal settles without ending the sponsor contract.");
            var final = ClubFixtures(league, day, cupId).Single(match => match.CupRound == 1);
            Check(league.TryRecordFpsMatch(final, 1729, 16, 9), "The championship settles.");
            Invoke(league, "AdvanceManagementDay", rewardDay);
            league = Restore(league, rewardDay);
            sponsors = Read(league, "CupSponsors");
            Check(Active(0).Remaining == firstUses && Active(1).Remaining == selected.Remaining - 1 &&
                (int)Invoke(sponsors, "Score", rewardDay) > 0, "Only the selected contract loses one use and contributes sponsor score.");
            var rewards = Read(league, "CupRewards");
            var award = ((IEnumerable)Invoke(rewards, "Visible", rewardDay)).Cast<object>().Single();
            long balance = league.Balance;
            int points = league.CupPoints;
            ValidateSponsorStatementClaim(canvas, Restore(league, rewardDay), rewardDay, cupId, terms.Cash, selected.Remaining - 1);
            Check((bool)Invoke(rewards, "TryClaim", award) && !(bool)Invoke(rewards, "TryClaim", award),
                "Prize and sponsorship can be claimed once.");
            league = Restore(league, rewardDay);
            Check(league.Balance == balance + 14000 + terms.Cash && league.CupPoints == points + 5,
                "The original bonus and sponsor cash are both credited with the normal cup points after reload.");
            Debug.Log("FPS cup sponsorship validated: monthly mail, both contracts, pregame selection, veto lock, reload and one-time cash settlement.");
        }

        private static void ValidateSponsorStatementClaim(Canvas canvas, LegacyOpeningLeague club, DateTime day,
            int cupId, int bonus, int uses)
        {
            club.Settings.SetEmailAutoConfirmed(Email.CupSecretaryEnd, false);
            var home = CreateHome(canvas);
            try
            {
                long before = club.Balance;
                int points = club.CupPoints;
                var rewards = Read(club, "CupRewards");
                var award = Invoke(rewards, "ForEdition", cupId, day);
                Invoke(home, "Show", club, day);
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "business");
                ((Button)typeof(LegacyOpeningHomeNav).GetField("button", Members).GetValue(nav)).onClick.Invoke();
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                Click(home, "Review Cup Sponsor Results");
                Click(home, "Review Cup Statement Claim");
                var confirm = ButtonByName(home, "Confirm Cup Statement Claim");
                Check(CupLabel(home, "Cup Statement Status").Contains("Cup points +5") &&
                    !(bool)Read(award, "IsClaimed") && club.Balance == before, "A quote does not pay the sponsor.");
                confirm.onClick.Invoke();
                confirm.onClick.Invoke();
                Check((bool)Read(award, "IsRead") && (DateTime)Read(award, "ClaimedOn") == day &&
                    !(bool)Invoke(rewards, "TryClaimOn", award, day) && club.Balance == before + 14000 + bonus &&
                    club.CupPoints == points + 5 && CupLabel(home, "Cup Statement Status").StartsWith("Credited"),
                    "A second click or a stale letter cannot post either part twice.");
                Click(home, "Cup Statement Amount 1");
                Check(home.GetComponentsInChildren<Button>().Any(b => b.name.StartsWith("Finance Transaction ") &&
                    b.GetComponent<Text>().text.StartsWith("> ")), "Open the selected sponsor transaction.");
                Click(home, "Close Finance");
                Check(ButtonByName(home, "Open Cup Statement Mail").GetComponentInChildren<Text>().text == "View receipt",
                    "Closing finance restores the paid edition.");
                Click(home, "Open Cup Statement Mail");
                Check(CupLabel(home, "Cup Reward Points") == "+5" &&
                    !home.GetComponentsInChildren<Button>().Any(b => b.name == "Confirm Cup Reward"),
                    "The same receipt in the original mail is read-only.");
                var restored = Restore(club, day);
                var contract = Invoke(Read(restored, "CupSponsors"), "Active", 1);
                var report = Invoke(Read(restored, "FinanceLedger"), "Report", restored.OpeningDate, day);
                var rows = ((IEnumerable)Read(report, "Entries")).Cast<object>().Where(row => (DateTime)Read(row, "Day") == day);
                int Payments(string kind, long cash) => rows.Count(row =>
                    row.GetType().GetField("kind", Members).GetValue(row).ToString() == kind &&
                    (long)row.GetType().GetField("amount", Members).GetValue(row) == cash);
                Check(restored.Balance == before + 14000 + bonus && restored.CupPoints == points + 5 &&
                    (int)contract.GetType().GetField("Item2").GetValue(contract) == uses &&
                    Payments("Sponsorship", bonus) == 1 && Payments("TournamentPrize", 14000) == 1,
                    "Reload restores both individual payments and one use spent by the tournament.");
            }
            finally
            {
                PlayerPrefs.SetInt("ESC2027.Language", 0);
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static LegacyOpeningLeague.LeagueTeam[] GroupTeams(object cup, int group) =>
            ((IEnumerable)Invoke(cup, "GetGroupStandings", group)).Cast<object>()
                .Select(row => (LegacyOpeningLeague.LeagueTeam)row.GetType().GetField("Team", Members).GetValue(row)).ToArray();

        // The accelerated calendar still issues real payroll, upkeep, season and match mail.
        // Settle each through its normal action before asking the home view to reopen a map.
        internal static void SettleWorldCupCalendarMail(LegacyOpeningLeague league, DateTime day)
        {
            void Settle(string source, string visible, string state, bool expected, string action, bool dated)
            {
                object model = Read(league, source);
                var due = ((IEnumerable)Invoke(model, visible, day)).Cast<object>()
                    .Where(row => (bool)Read(row, state) == expected).ToArray();
                foreach (var row in due)
                    Check((bool)(dated ? Invoke(model, action, row, day) : Invoke(model, action, row)),
                        $"World cup career must settle {source} before advancing.");
            }
            foreach (var notice in (IEnumerable)Invoke(league, "VisibleCupNotices", day))
                if ((bool)Read(notice, "Pending"))
                    Check((bool)Invoke(league, "ReadCupNotice", notice, day, true),
                        "An official announcement must be acknowledged before advancing.");
            Settle("Payroll", "VisibleStatements", "IsPaid", false, "TryPay", false);
            Settle("FacilityMaintenance", "Visible", "IsPaid", false, "TryPay", true);
            Settle("MatchMail", "Visible", "Pending", true, "TryAcknowledgeOn", true);
            Settle("LeagueResultMail", "VisibleTeamSeasons", "Pending", true, "TryClaim", true);
            foreach (var notice in (IEnumerable)Read(league, "ContractReminders"))
            {
                if ((bool)Invoke(notice, "TryConfirm"))
                    Check(!(bool)Invoke(notice, "TryConfirm"), "A contract reminder cannot be confirmed twice.");
            }
            Check((int)Read(league, "UnconfirmedContractReminders") == 0,
                "The world cup manager must acknowledge the renewal mail before continuing.");
            // A mandatory June receipt must be collected before reaching the December finals.
            var rewards = Read(league, "CupRewards");
            foreach (var award in ((IEnumerable)Invoke(rewards, "Visible", day)).Cast<object>()
                         .Where(row => !(bool)Read(row, "IsClaimed")).ToArray())
            {
                int cupId = (int)award.GetType().GetField("CupId", Members).GetValue(award);
                int prize = cupId switch
                {
                    LegacyOpeningWorldCup.MidSeason or LegacyOpeningWorldCup.FpsMidSeason => 400000,
                    LegacyOpeningWorldCup.GlobalFinals or LegacyOpeningWorldCup.FpsGlobalFinals => 1000000,
                    _ => throw new InvalidOperationException($"Unexpected World Cup reward {cupId}.")
                };
                int points = league.CupPoints;
                long balance = league.Balance;
                Check((bool)Invoke(rewards, "TryClaimOn", award, day) && !(bool)Invoke(rewards, "TryClaim", award) &&
                    league.CupPoints == points + 200 && league.Balance == balance + prize,
                    "Each world cup championship pays its own original reward exactly once.");
            }
            var champions = Read(league, "ChampionAwards");
            foreach (var letter in ((IEnumerable)Invoke(champions, "Visible", day)).Cast<object>()
                         .Where(row => (bool)Read(row, "Pending")).ToArray())
            {
                Check((bool)Invoke(champions, "Answer", letter, 1, day) &&
                    !(bool)Invoke(champions, "Answer", letter, 1, day),
                    "A world cup champion must decide the starter award exactly once before continuing.");
                UnityEngine.Debug.Log($"World cup champion starter award confirmed on {day:yyyy-MM-dd}.");
            }
            var staff = Read(league, "StaffRecruitment");
            foreach (var item in ((IEnumerable)Invoke(staff, "VisibleUnlocks", day)).Cast<object>()
                         .Where(row => (bool)Read(row, "Pending")).ToArray())
                Check((bool)Invoke(item, "Confirm"), "Acknowledge the unlocked position in the World Cup career.");
        }

        private static void ValidateFpsWorldCups(Canvas canvas)
        {
            const int midId = LegacyOpeningWorldCup.FpsMidSeason, finalsId = LegacyOpeningWorldCup.FpsGlobalFinals;
            var league = CreateClub(LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal), leagueId: 11);
            league.Settings.SetEmailEnabled(Email.CupRegister, false);
            var mid = LegacyOpeningWorldCup.Load(midId, 2017);
            var finals = LegacyOpeningWorldCup.Load(finalsId, 2017);
            Check(mid.QualificationDate == new DateTime(2017, 6, 1) && finals.QualificationDate == new DateTime(2017, 12, 1) &&
                mid.FirstMatch == new DateTime(2017, 6, 9, 8, 0, 0) && finals.FirstMatch == new DateTime(2017, 12, 11, 8, 0, 0) &&
                mid.KnockoutDates[^1] == new DateTime(2017, 6, 16, 8, 0, 0) &&
                finals.KnockoutDates[^1] == new DateTime(2017, 12, 21, 8, 0, 0),
                "Both FPS world cups use the original qualification dates, kickoff and calendar.");
            Check(league.GetWorldCupStatus(midId, mid.QualificationDate).Entry == LegacyOpeningLeague.WorldCupEntry.AwaitingStandings,
                "An unfinished super league cannot qualify the player.");

            var end = finals.KnockoutDates[^1].Date.AddDays(1);
            for (DateTime day = league.OpeningDate; day <= end; day = day.AddDays(1))
            {
                Invoke(league, "AdvanceManagementDay", day);
                SettleWorldCupCalendarMail(league, day);
                if (day == mid.QualificationDate || day == finals.QualificationDate)
                {
                    bool isMid = day == mid.QualificationDate;
                    var status = league.GetWorldCupStatus(isMid ? midId : finalsId, day);
                    Check(status.Entry == LegacyOpeningLeague.WorldCupEntry.PlayerQualified &&
                        status.QualificationStandings.Count == 4, "The four settled super leagues qualify the player.");
                    var tables = Enumerable.Range(11, 4).Select(id => status.QualificationStandings[id]).ToArray();
                    Check(tables.All(table => table.ThroughDate == day.AddDays(-1) && table.SettledMatches == 132) &&
                        tables[0].Rows[0].IsPlayer, "Qualification snapshots the complete league tables on the preceding day.");
                    var seeds = isMid
                        ? Enumerable.Range(0, 2).SelectMany(rank => tables.Select(table => table.Rows[rank].TeamId))
                        : Enumerable.Range(0, 4).SelectMany(group => tables.Select((table, region) => table.Rows[(group + region) % 4].TeamId));
                    Check(status.Groups.Count == (isMid ? 1 : 4) &&
                        status.Groups.SelectMany(group => group).Select(team => team.Id).SequenceEqual(seeds),
                        "All finalists occupy the original four-region seed slots.");
                    if (isMid)
                    {
                        var home = CreateHome(canvas);
                        try
                        {
                            Invoke(home, "Show", league, day);
                            Invoke(home, "OpenSchedule");
                            Click(home, "Open World Cups");
                            var labels = home.GetComponentsInChildren<Text>().Select(label => label.text).ToArray();
                            Check(labels.Contains("淘汰赛 BO3") && labels.Contains("本队获得参赛资格"),
                                "The FPS schedule opens the qualified world cup's BO3 bracket.");
                        }
                        finally
                        {
                            Object.DestroyImmediate(home.gameObject);
                        }
                    }
                }

                if (day == mid.FirstMatch.Date.AddDays(-1))
                {
                    var legacy = Restore(league, day, omitFpsWorldCups: true);
                    Check(legacy.GetWorldCupStatus(midId, day).Entry == LegacyOpeningLeague.WorldCupEntry.BeforeSaveMigration &&
                        legacy.GetWorldCupStatus(finalsId, day).Entry == LegacyOpeningLeague.WorldCupEntry.BeforeQualification &&
                        !HasPending(legacy), "An old FPS save keeps its career and starts with the next qualification.");
                }

                while (league.GetDuePlayerFixture(day, _ => false) is { } match)
                {
                    if (match.IsWorldCup && match.BestOf == 3 && Invoke(league, "NextFpsSeriesMap", match) == null)
                        Check((bool)Invoke(league, "TrySetFpsSeriesMaps", match, new[] { 1, 2, 3 }), "A world cup BO3 accepts the original map order length.");
                    int map = (int?)Invoke(league, "NextFpsSeriesMap", match) ?? 4;
                    Check(league.TryRecordFpsMatch(match, 1729, 16, 9, map), "World cup results settle alongside the league calendar.");
                    SettleWorldCupCalendarMail(league, day);
                    if (match.IsWorldCup && match.Date == finals.KnockoutDates[^1] && league.GetFpsMatchResult(match) == null)
                    {
                        league = Restore(league, day);
                        var resumed = league.GetDuePlayerFixture(day, _ => false);
                        Check(resumed is { IsWorldCup: true, BestOf: 3 } &&
                            Invoke(league, "NextFpsSeriesMap", resumed) is 2, "The world final resumes its second map after reload.");
                        var finalHome = CreateHome(canvas);
                        try
                        {
                            Invoke(finalHome, "Show", league, day);
                            Check(finalHome.TryShowMatchDay(day, _ => false), "World finals must reopen from the manager calendar.");
                            Click(finalHome, "FPS Cup Tab");
                            var page = FpsCupPage(finalHome);
                            Check(page.Find("CupInfo").GetComponent<Image>().sprite.name == "world_1_bg_11" &&
                                page.Find("RecordInfo/Score").GetComponent<Text>().text == "1 - 0",
                                "The world final uses its own crest and the saved map score.");
                            page.Find("CupInfo/BtnDetail").GetComponent<Button>().onClick.Invoke();
                            var original = ButtonByName(finalHome, "Close Club Cup").transform.parent;
                            Check(original.Find("OverView/CupDetail/Top/Icon").GetComponent<Image>().sprite.name == "world_1_bg_11" &&
                                ButtonByName(finalHome, "Cup Schedule Tab").IsInteractable(),
                                "Open the same edition's original overview and schedule from the world final.");
                            Click(finalHome, "Close Club Cup");
                            Check(FpsCupPage(finalHome) == page && Invoke(league, "NextFpsSeriesMap", resumed) is 2,
                                "Closing the world bracket keeps the pending map.");
                        }
                        finally
                        {
                            Object.DestroyImmediate(finalHome.gameObject);
                        }
                    }
                }
                if (day == end.AddDays(-1))
                    LegacyOpeningCupValidation.ExportSeriesSample(league, day, "FpsWorldTitle");
            }
            league = Restore(league, end);
            Check((bool)Invoke(league, "WonGlobalFinalsOn", end) &&
                !(bool)Invoke(league, "WonGlobalFinalsOn", mid.KnockoutDates[^1].Date.AddDays(1)) &&
                !(bool)Invoke(league, "WonGlobalFinalsOn", end.AddDays(1)),
                "Only the Global Finals winner receives UIFinal, on the award date.");
            foreach (var (cup, groupGames, playoffGames) in new[] { (mid, 28, 3), (finals, 48, 7) })
            {
                var status = league.GetWorldCupStatus(cup.Id, end);
                var playerId = status.QualificationStandings[11].Rows[0].TeamId;
                Check(status.GroupMatches.Count == groupGames && status.KnockoutMatches.Count == playoffGames &&
                    status.KnockoutMatches.All(match => match.BestOf == 3) && status.ChampionTeamId == playerId &&
                    status.SettledFpsMaps.Count == (cup.Id == midId ? 11 : 12),
                    "The original BO1 groups, BO3 bracket and all played maps survive the championship reload.");
                var rewards = Read(league, "CupRewards");
                var award = ((IEnumerable)Invoke(rewards, "ResultsThrough", end)).Cast<object>()
                    .Single(item => (int)item.GetType().GetField("CupId", Members).GetValue(item) == cup.Id);
                int points = league.CupPoints;
                long balance = league.Balance;
                Check((bool)Read(award, "IsClaimed") && !(bool)Invoke(rewards, "TryClaim", award) &&
                    league.CupPoints == points && league.Balance == balance,
                    "Both titles remain paid after reload, even after a receipt leaves the mailbox.");
            }
            Debug.Log("FPS world cups validated: four-region league qualification, both original brackets, world finals map reload, prize and legacy save.");
        }

        private static int EligibleCoaches(LegacyOpeningLeague league, DateTime day) =>
            (int)Invoke(league, "StaffCapacity", LegacyOpeningStaff.Role.Coach, day);

        private static LegacyOpeningHomeView CreateHome(Canvas canvas)
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            var prefab = (LegacyOpeningHomeView)typeof(LegacyOpeningPreview).GetField("homePrefab", Members).GetValue(host);
            Check(prefab != null, "The league preview scene must reference the original club home prefab.");
            return Object.Instantiate(prefab, canvas.transform, false);
        }

        private static void ValidateFullWorldDraw(Canvas canvas, LegacyOpeningConfig.Game game)
        {
            bool fps = game == LegacyOpeningConfig.Game.FPS;
            int id = fps ? LegacyOpeningWorldCup.FpsMidSeason : LegacyOpeningWorldCup.MidSeason;
            var day = new DateTime(2017, 6, 1);
            var config = LegacyOpeningConfig.Load("CHN", game, 2, LegacyOpeningConfig.Finance.Normal);
            var league = CreateClub(config);
            object Process(LegacyOpeningLeague state)
            {
                var registration = Read(state, "CupRegistration");
                Invoke(registration, "ProcessDay", day);
                return registration;
            }
            var waiting = CreateClub(config, league.LeagueOptions.Single(option => option.Level == 4).Id);
            Process(waiting);
            Check(waiting.GetWorldCupStatus(id, day).Entry == LegacyOpeningLeague.WorldCupEntry.AwaitingStandings &&
                !HasPending(waiting), "An unfinished top division must not create a rejection or a mandatory letter.");

            // A June checkpoint requires a closed domestic split, even for a club outside the qualifying leagues.
            league.Settings.SetEmailEnabled(Email.MatchResult, false);
            if (fps)
            {
                league.AdvanceAiMatchesThrough(league.RegularSeasonEndDate);
                foreach (var round in league.RegularFixtures.Select(match => match.Date.Date).Distinct())
                {
                    var match = league.GetDuePlayerFixture(round, _ => false);
                    Check(match != null && league.TryRecordFpsMatch(match, 1729, 16, 9),
                        "Each spring FPS fixture must settle before the June draw.");
                }
            }
            else
                LegacyOpeningRegularSeasonValidation.SettleControlledRegularSeason(league, runnerUp: false);
            league.AdvanceAiMatchesThrough(day.AddDays(-1));
            Check(league.GetStandings(league.RegularSeasonEndDate).SettledMatches == league.RegularFixtures.Count &&
                league.GetNextSeasonMembership(day).HasValue, "The June draw needs a completed spring league and summer placement.");
            var status = league.GetWorldCupStatus(id, day);
            int[] teams = status.Groups.SelectMany(group => group).Select(team => team.Id).ToArray();
            Check(status.Entry == LegacyOpeningLeague.WorldCupEntry.AiOnly && teams.Length == (fps ? 8 : 10) &&
                teams.Distinct().Count() == teams.Length, "Only the full original draw can lock a non-qualifier.");
            league.Settings.SetEmailEnabled(Email.CupRegister, false);
            Process(league);
            Check(!HasPending(league), "Disabled cup mail must not interrupt the world cup calendar.");
            league.Settings.SetEmailEnabled(Email.CupRegister, true);
            var old = Restore(league, day, omitRegistration: true, omitFpsWorldCups: fps);
            Check(!HasPending(old), "An older checkpoint must not acquire a new letter on load.");
            if (fps)
            {
                Process(old);
                Check(!HasPending(old) && old.GetWorldCupStatus(id, day).Entry == LegacyOpeningLeague.WorldCupEntry.BeforeSaveMigration,
                    "A tournament that predates FPS world support cannot create a rejection.");
            }
            Process(league);
            league = Restore(league, day);
            var model = Process(league);
            object mail = ((IEnumerable)Invoke(model, "Visible", day)).Cast<object>().Single();
            Check(HasPending(league) && !(bool)Invoke(model, "Toggle", mail, id, day) &&
                !(bool)Invoke(mail, "IsSelected", id), "A locked draw survives reload once and cannot be selected.");
            var home = CreateHome(canvas);
            try
            {
                Invoke(home, "Show", league, day);
                var toggle = ButtonByName(home, "Toggle Cup Registration " + id);
                var notice = toggle.transform.Find("SelectBg/Select/Lock/NoQualifier").GetComponent<Text>();
                var first = home.GetComponentsInChildren<RectTransform>().Single(item =>
                    item.name == "Registration Day " + status.Definition.FirstMatch.Day);
                Check(!toggle.IsInteractable() && notice.isActiveAndEnabled && notice.text == (fps ? "Did not qualify" : "未获参赛资格") &&
                    !first.Find("cup").gameObject.activeInHierarchy && !home.GetComponentsInChildren<Button>().Any(item =>
                        item.name is "Confirm Cup Registration" or "Auto Cup Registration" or "Clear Cup Registration"),
                    "The original lock must replace registration controls without adding a personal fixture.");
                CaptureCupPreview(canvas, fps ? "registration-locked-fps-en" : "registration-locked-moba-zh");
                Click(home, "Cup Details " + id);
                Check(home.GetComponentsInChildren<Button>().Count(item => item.name.StartsWith("Cup Entrant ",
                    StringComparison.Ordinal)) == teams.Length, "Details must still show the complete qualified field.");
                Click(home, "Close Club Cup");
                Click(home, "Skip Cup Registration");
                Check(!HasPending(league), "Acknowledge the locked draw without submitting a team.");
                var restored = Restore(league, day);
                Process(restored);
                Check(!HasPending(restored) && restored.GetWorldCupStatus(id, day).Groups
                    .SelectMany(group => group).Select(team => team.Id).SequenceEqual(teams),
                    "A repeated tick and reload cannot reissue the letter or change the actual entrants.");
            }
            finally
            {
                Object.DestroyImmediate(home.gameObject);
            }
        }

        private static void ValidateRegistrationPreview(LegacyOpeningHomeView home, LegacyOpeningLeague league,
            Button toggle, string name, bool english)
        {
            var pointer = toggle.transform.parent.Find("Pointer").GetComponent<EventTrigger>();
            var panel = pointer.GetComponentsInParent<RectTransform>().Single(node => node.name == "Cup Registration Report");
            var detail = (RectTransform)panel.Find("CupDetail");
            Check(pointer.isActiveAndEnabled && pointer.GetComponent<Image>().raycastTarget && !detail.gameObject.activeSelf,
                "The original invitation hint is reachable without opening its detail page.");
            Canvas.ForceUpdateCanvases();
            pointer.OnPointerEnter(null);
            string Label(string path) => detail.Find(path).GetComponent<Text>().text;
            var format = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings")
                .GetMethod("FormatMoney", BindingFlags.Static | BindingFlags.NonPublic);
            string Money(long value) => (string)format.Invoke(null, new object[] { value, false });
            // CfgCup[501] offers 60,000 at 50/30/20. Knockout phase 4101 splits third place.
            Check(detail.gameObject.activeInHierarchy && Label("Top/Name") == name &&
                Label("Qualifier") == (english ? "Selected" : "已选择") &&
                Label("Mid/Challenge") == (english ? "Difficulty" : "挑战性") &&
                detail.Find("Mid/Bonus/Star/starMask").childCount == 5 &&
                Label("Bottom/Bg/Rank1/FirstBonus") == Money(30000) &&
                Label("Bottom/Bg/Rank2/SecondBonus") == Money(18000) &&
                Label("Bottom/Bg/Rank3/ThirdBonus") == Money(6000) &&
                detail.GetComponentsInChildren<Graphic>(true).All(graphic => !graphic.raycastTarget),
                "Hover must show the selected cup's translated original card, ratings and live prize without blocking input.");
            CaptureCupPreview(home.GetComponentInParent<Canvas>(), english ? "registration-preview-en" : "registration-preview-zh");
            pointer.OnPointerExit(null);
            Check(!detail.gameObject.activeSelf && !Entered(league) && HasPending(league) &&
                ButtonByName(home, "Confirm Cup Registration").IsInteractable(),
                "Leaving the preview keeps the pending choice without confirming or clearing it.");
        }

        private static void ValidateRegistration(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            var registration = Read(league, "CupRegistration");
            Invoke(registration, "ProcessDay", FebruaryMail.AddDays(-1));
            Check(!HasPending(league), "The original CupRegister message cannot appear on January 31.");
            Invoke(home, "Show", league, FebruaryMail.AddDays(-1));
            var advancement = (IEnumerator)Invoke(home, "AdvanceToMatchDay", new DateTime(2017, 2, 3));
            while (advancement.MoveNext()) { }
            Check((DateTime)Read(home, "CurrentDate") == FebruaryMail && HasPending(league) &&
                !home.TryShowMatchDay(new DateTime(2017, 2, 3), _ => false),
                "Normal calendar advancement pauses on February 1 before sending the player to the next fixture.");
            string fixtureDates = PlayerPrefs.GetInt("timeformat") is 1 or 2 ? "02/14–02/16" : "14/02–16/02";
            Check(ButtonByName(home, "Toggle Cup Registration 501").GetComponentInChildren<Text>().text.Contains(fixtureDates),
                "The invitation shows the unchanged original dates.");
            Invoke(registration, "ProcessDay", FebruaryMail);
            Check(((IEnumerable)Invoke(registration, "Visible", FebruaryMail)).Cast<object>().Count() == 1,
                "A repeat calendar tick cannot duplicate the monthly letter.");

            Click(home, "Cup Details 501");
            var qualifierRow = home.GetComponentsInChildren<Transform>().Single(row => row.name == "Cup Record 1");
            var qualifierFormat = qualifierRow.Find("System").GetComponent<Text>().text;
            Check(qualifierFormat.Contains("资格赛") && qualifierFormat.Contains("BO1") &&
                qualifierRow.Find("Time").GetComponent<Text>().text.StartsWith(fixtureDates.Split('–')[0], StringComparison.Ordinal) &&
                qualifierRow.Find("Club1Icon/name").GetComponent<Text>().text == "待定" &&
                qualifierRow.Find("Club2Icon/name").GetComponent<Text>().text == "待定" &&
                !qualifierRow.Find("Cup Report").gameObject.activeSelf && !Entered(league),
                "Preview the original qualifier date and BO1 round without drawing teams or opening a report.");
            Click(home, "Register Cup");
            Click(home, "Register Cup");
            Click(home, "Close Club Cup");
            Check(!ButtonByName(home, "Confirm Cup Registration").IsInteractable() && HasPending(league),
                "Removing the tentative choice returns to the same letter without skipping it.");
            Click(home, "Toggle Cup Registration 501");
            Check(!Entered(league) && HasPending(league), "A pending choice cannot create fixtures before confirmation.");
            Click(home, "Confirm Cup Registration");
            var oldAnswer = ButtonByName(home, "Accept Cup Registration");
            var pending = Restore(league, FebruaryMail);
            Invoke(home, "Show", pending, FebruaryMail);
            oldAnswer.onClick.Invoke();
            Check(!oldAnswer.gameObject.activeInHierarchy && HasPending(pending) && !Entered(league) && !Entered(pending),
                "Reload the tentative selection without restoring or accepting the old dialog.");
            Invoke(home, "Show", pending, FebruaryQualifier);
            Click(home, "Confirm Cup Registration");
            Click(home, "Accept Cup Registration");
            Check(HasPending(pending) && !Entered(pending) && CupLabel(home, "Cup Registration Status").Contains("报名已结束"),
                "An invitation left open until kickoff must fail eligibility checks before a draw.");
            Invoke(home, "Show", pending, FebruaryMail);
            var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int previous = PlayerPrefs.GetInt(language);
            try
            {
                foreach (int value in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt(language, value);
                    Invoke(home, "Show", pending, FebruaryMail);
                    mailbox.Show(pending, FebruaryMail);
                    string subject = value == 1 ? "Monthly cup registration" : "本月杯赛报名";
                    var registrationRow = mailbox.GetComponentsInChildren<Button>().Single(button =>
                        button.name == "emailItem" && button.transform.Find("title").GetComponent<Text>().text == subject);
                    registrationRow.onClick.Invoke();
                    var toggle = ButtonByName(home, "Toggle Cup Registration 501");
                    var hit = toggle.GetComponent<Image>();
                    Check(hit.isActiveAndEnabled && hit.raycastTarget && !hit.canvasRenderer.cullTransparentMesh,
                        "The full invitation row must receive pointer clicks outside the small selection box.");
                    string choice = toggle.GetComponentInChildren<Text>().text;
                    string title = toggle.transform.parent.Find("Name").GetComponent<Text>().text;
                    var calendar = mailbox.GetComponentsInChildren<RectTransform>()
                        .Single(node => node.name == "Registration Day 14");
                    CaptureCupPreview(home.GetComponentInParent<Canvas>(), value == 1 ? "registration-en" : "registration-zh");
                    Check(title == (value == 1 ? "China Youth E-Sports Competition" : "中国青年电子竞技大赛") &&
                        calendar.Find("cup/Name").GetComponent<Text>().text == title &&
                        calendar.Find("cup").gameObject.activeInHierarchy &&
                        choice.Contains(fixtureDates) && choice.Contains(value == 1 ? "Selected" : "已选择") &&
                        ButtonByName(home, "Confirm Cup Registration").GetComponentInChildren<Text>().text ==
                            (value == 1 ? "Register" : "确认报名") && !Entered(pending) && HasPending(pending),
                        "A pending selection must survive reload and language changes without creating fixtures.");
                    ValidateRegistrationPreview(home, pending, toggle, title, value == 1);
                    Click(home, "Confirm Cup Registration");
                    var answer = ButtonByName(home, "Accept Cup Registration");
                    string prompt = answer.transform.parent.parent.Find("content").GetComponent<Text>().text;
                    Check(prompt.Contains(title) && prompt.Contains(value == 1 ? "Confirm cup registration?" : "确定要完成杯赛报名？") &&
                        answer.GetComponentInChildren<Text>().text == (value == 1 ? "OK" : "确定") &&
                        ButtonByName(home, "Cancel Cup Registration").GetComponentInChildren<Text>().text == (value == 1 ? "Cancel" : "取消"),
                        "The original dialog must identify the selected cup and localize both decisions.");
                    Click(home, "Cancel Cup Registration");
                    Check(!Entered(pending) && HasPending(pending) && calendar.Find("cup").gameObject.activeInHierarchy,
                        "Cancel leaves the original monthly calendar selection intact.");
                    Click(home, "Cup Details 501");
                    Check(ButtonByName(home, "Register Cup").GetComponentInChildren<Text>().text ==
                        (value == 1 ? "Deselect" : "取消选择"), "Details restore the tentative action in either language.");
                    Click(home, "Cup Prizes");
                    Check(home.GetComponentsInChildren<Text>().Any(row => row.name == "Place" &&
                        row.transform.parent.name == "Cup Prize Band 1" && row.text == (value == 1 ? "Rank 1" : "第 1 名")), "Rank and prize locale.");
                    Click(home, "Close Club Cup");
                }
            }
            finally
            {
                if (existed) PlayerPrefs.SetInt(language, previous);
                else PlayerPrefs.DeleteKey(language);
            }
            Click(home, "Clear Cup Registration");
            Check(!ButtonByName(home, "Toggle Cup Registration 501").GetComponentInChildren<Text>().text.Contains("已选择"),
                "Clear removes all tentative entries.");
            Click(home, "Auto Cup Registration");
            Check(ButtonByName(home, "Toggle Cup Registration 501").GetComponentInChildren<Text>().text.Contains("已选择") &&
                !Entered(pending) && HasPending(pending), "Auto select must preview the youth cup without submitting.");
            Click(home, "Clear Cup Registration");
            Click(home, "Toggle Cup Registration 501");
            var confirm = ButtonByName(home, "Confirm Cup Registration");
            confirm.onClick.Invoke();
            confirm.onClick.Invoke();
            var accept = home.GetComponentsInChildren<Button>().Single(button => button.name == "Accept Cup Registration");
            Check(!Entered(pending) && HasPending(pending), "Double clicking the footer must only open one dialog.");
            accept.onClick.Invoke();
            accept.onClick.Invoke();
            Check(!HasPending(pending) && Entered(pending) && !confirm.gameObject.activeSelf &&
                ((LegacyOpeningLeague.PlayerFixture)Invoke(pending, "GetScheduledPlayerFixture", FebruaryQualifier)).IsCup,
                "Confirmation enters the real bracket once and permits the calendar to move again.");
            var saved = Restore(pending, FebruaryMail);
            Check(!HasPending(saved) && Entered(saved) && Invoke(saved, "GetScheduledPlayerFixture", FebruaryQualifier) != null,
                "The accepted invitation and the actual registration remain in the checkpoint.");
        }

        private static void ValidateSkipAndCalendar(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            var registration = Read(league, "CupRegistration");
            Invoke(registration, "ProcessDay", FebruaryMail);
            Invoke(home, "Show", league, FebruaryMail);
            Invoke(home, "OpenSchedule");
            Click(home, "Open Club Cup");
            Check(ButtonByName(home, "Skip Cup Registration").IsInteractable(),
                "Calendar reopens the actual pending monthly invitation.");
            Click(home, "Toggle Cup Registration 501");
            Click(home, "Skip Cup Registration");
            Click(home, "Cancel Cup Registration");
            Check(HasPending(league) && ButtonByName(home, "Confirm Cup Registration").IsInteractable(),
                "Canceling a skip keeps the selected event.");
            Click(home, "Skip Cup Registration");
            Click(home, "Accept Cup Registration");
            Check(!Entered(league) && !HasPending(league) && Invoke(league, "GetScheduledPlayerFixture", FebruaryQualifier) == null,
                "Skipping clears the optional selections without creating any matches.");
            var skipped = Restore(league, FebruaryMail);
            Invoke(Read(skipped, "CupRegistration"), "ProcessDay", FebruaryMail);
            Invoke(home, "Show", skipped, FebruaryMail);
            Check(!HasPending(skipped) && !Entered(skipped), "A previously skipped registration stays closed after reload.");

            Invoke(home, "OpenSchedule");
            Click(home, "Open Club Cup");
            Click(home, "Next Cup");
            Click(home, "Next Cup");
            Click(home, "Register Cup");
            Check(Entered(skipped) && !HasPending(skipped), "The Calendar can still register before the real event closes.");
            Click(home, "Close Club Cup");
        }

        private static LegacyOpeningLeague CreateClub(LegacyOpeningConfig config, int? leagueId = null)
        {
            var club = new LegacyOpeningLeague.ClubIdentity("Cup Signup Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, gameSeed: 1729, unitySeed: 1729);
            league.SelectLeague(leagueId ?? config.LeagueId);
            league.Settings.SetEmailEnabled(Email.Welcome, false);
            league.Settings.SetEmailEnabled(Email.LeagueSponsorGet, false);
            league.Settings.SetEmailEnabled(Email.CupSponsorRemind, false);
            league.ConfirmTeam();
            return league;
        }

        private static bool HasPending(LegacyOpeningLeague league) => (bool)Read(league, "HasPendingCupRegistration");
        private static bool Entered(LegacyOpeningLeague league) => (bool)Read(Invoke(league, "GetOpeningCup", 501), "Entered");

        private static LegacyOpeningLeague Restore(LegacyOpeningLeague league, DateTime day, bool omitRegistration = false,
            bool omitFpsWorldCups = false, Action<object> editCheckpoint = null)
        {
            object checkpoint = Invoke(league, "CaptureCheckpoint", day);
            editCheckpoint?.Invoke(checkpoint);
            if (omitFpsWorldCups)
            {
                checkpoint.GetType().GetField("fpsWorldCupStartTicks", Members).SetValue(checkpoint, 0L);
                checkpoint.GetType().GetField("worldCupCareer", Members).SetValue(checkpoint, null);
                checkpoint.GetType().GetField("cupNotices", Members).SetValue(checkpoint, null);
            }
            var json = JsonUtility.ToJson(checkpoint);
            if (omitRegistration)
            {
                json = json.Replace(",\"cupRegistrations\":[]", "").Replace(",\"cupRegistrations\":null", "");
                Check(!json.Contains("\"cupRegistrations\""), "The fixture omits the new journal.");
            }
            var decoded = JsonUtility.FromJson(json, checkpoint.GetType());
            var restored = ((LegacyOpeningLeague League, DateTime Day))Invoke(decoded, "Restore");
            return restored.League;
        }

        private static Button ButtonByName(LegacyOpeningHomeView home, string name) =>
            home.GetComponentsInChildren<Button>().First(button => button.name == name);

        private static void Click(LegacyOpeningHomeView home, string name)
        {
            var button = ButtonByName(home, name);
            Check(button.IsInteractable(), name + " is interactive.");
            button.onClick.Invoke();
        }

        private static void ValidateJanuarySponsorRefill(object saved, int cupId)
        {
            // Isolate the sponsor checkpoint from the live February tournament.
            object Field(object item, string key) => item.GetType().GetField(key, Members).GetValue(item);
            void Set(object item, string key, object value) => item.GetType().GetField(key, Members).SetValue(item, value);
            var first = new DateTime(2018, 1, 1);
            var delivery = first.AddDays(8);
            var contracts = (Array)Field(saved, "contracts");
            var last = contracts.GetValue(1);
            Set(last, "remaining", 1);
            contracts.SetValue(last, 1);
            contracts.SetValue(Activator.CreateInstance(last.GetType()), 0);
            var assignments = (Array)Field(saved, "assignments");
            var locked = assignments.GetValue(0);
            Set(locked, "edition", first.Year * 1000000 + cupId);
            assignments.SetValue(locked, 0);
            var parallel = Array.CreateInstance(locked.GetType(), 2);
            parallel.SetValue(locked, 0);
            Set(locked, "edition", first.Year * 1000000 + (cupId == 1004 ? 1006 : 1004));
            parallel.SetValue(locked, 1);
            Set(saved, "assignments", parallel);

            object Reload(object snapshot, DateTime day, bool mail = true)
            {
                var club = CreateClub(LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal));
                club.Settings.SetEmailEnabled(Email.CupSponsorRemind, mail);
                var source = Read(club, "CupSponsors");
                Invoke(source, "Restore", snapshot, day);
                return source;
            }
            var source = Reload(saved, first);
            int[] Options(int slot) => ((IEnumerable)Invoke(source, "Offers", slot)).Cast<object>()
                .Select(item => (int)Field(item, "Id")).ToArray();
            object[] Letters() => ((IEnumerable)Invoke(source, "Reminders", delivery.AddDays(1))).Cast<object>()
                .Where(item => (long)Field(item, "dayTicks") >= first.Ticks).ToArray();
            Invoke(source, "ProcessCalendarDay", first);
            var preserved = Options(0);
            Check(preserved.Length == 3 && Options(1).Length == 0 && Letters().Length == 1,
                "Only the open January slot receives the monthly draw.");
            long bonus = (long)Invoke(source, "Settle", cupId, 1, delivery);
            var spent = Invoke(source, "Capture");
            var other = ((Array)Field(spent, "assignments")).GetValue(0);
            Check((int)Field(other, "slot") == -1 && (int)Field(other, "id") == 0 &&
                (bool)Field(other, "locked"), "A spent contract leaves the other locked cup explicitly unsponsored.");
            source = Reload(spent, delivery, mail: false);
            Invoke(source, "ProcessCalendarDay", delivery);
            Check(Options(1).Length == 3 && Options(0).SequenceEqual(preserved) &&
                ((Array)Field(Invoke(source, "Capture"), "reminderMails")).Length ==
                ((Array)Field(spent, "reminderMails")).Length, "Disabling reminders must not suppress the January draw.");
            source = Reload(spent, delivery);
            Invoke(source, "ProcessCalendarDay", delivery);
            Invoke(source, "ProcessCalendarDay", delivery);
            source = Reload(Invoke(source, "Capture"), delivery);
            var refill = Options(1);
            var letters = Letters();
            Check(bonus > 0 && refill.Length == 3 && preserved.SequenceEqual(Options(0)) &&
                !preserved.Intersect(refill).Any() && letters.Length == 2 &&
                ((int[])Field(letters[1], "sponsorIds")).SequenceEqual(refill) &&
                Invoke(source, "MailTarget", letters[0], preserved[0], delivery) != null &&
                Invoke(source, "MailTarget", letters[1], refill[0], delivery) != null,
                "A spent January contract adds one targeted letter without replacing the other offers.");
            Check((bool)Invoke(source, "TrySign", 1, refill[0], delivery) &&
                !(bool)Invoke(source, "TrySign", 1, refill[0], delivery), "A refill signs only once.");
            source = Reload(Invoke(source, "Capture"), delivery);
            int Remaining() => (int)Field(Invoke(source, "Active", 1), "Item2");
            int uses = Remaining();
            Check((long)Invoke(source, "Settle", cupId == 1004 ? 1006 : 1004, 1, delivery) == 0 &&
                Remaining() == uses, "The other cup cannot consume a replacement contract after reload.");
            Invoke(source, "Settle", cupId, 1, delivery);
            Invoke(source, "ProcessCalendarDay", delivery.AddDays(1));
            Check(uses > 0 && Remaining() == uses && Letters().Length == 2 &&
                (long)Invoke(source, "SavedPrize", cupId, 1, delivery) == bonus,
                "Replaying the old award preserves the new contract and original bonus.");
        }

        private static object Read(object target, string name) => target.GetType().GetProperty(name, Members).GetValue(target);

        private static object Invoke(object target, string name, params object[] values) => target.GetType().GetMethods(Members)
            .Single(method => method.Name == name && method.GetParameters().Length == values.Length &&
                method.GetParameters().Select(parameter => parameter.ParameterType).Zip(values,
                    (type, argument) => type.IsInstanceOfType(argument)).All(matches => matches)).Invoke(target, values);

        private static void Check(bool condition, string label)
        {
            if (!condition)
                throw new InvalidOperationException("Cup registration validation failed. " + label);
        }
    }
}
