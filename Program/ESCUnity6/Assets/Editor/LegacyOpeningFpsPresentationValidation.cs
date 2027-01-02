using System;
using System.Collections.Generic;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateFpsPresentation()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            for (int frame = 0; host == null && frame < 10; frame++)
            {
                yield return null;
                host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            }
            var scene = SceneManager.GetActiveScene();
            Require(host != null, $"FPS presentation needs an active career host in {scene.path}. Roots: " +
                string.Join(", ", scene.GetRootGameObjects().Select(root => root.name)));
            string directory = Path.Combine(Path.GetTempPath(), "es2027-fps-presentation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            const string languageKey = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            int originalLanguage = PlayerPrefs.GetInt(languageKey);
            try
            {
                PlayerPrefs.SetInt(languageKey, 0);
                void Click(Button button)
                {
                    Require(button != null && button.isActiveAndEnabled && button.IsInteractable(),
                        $"FPS validation cannot click {button?.name ?? "missing button"}.");
                    button.onClick.Invoke();
                }

                void PointerClick(Selectable control)
                {
                    Canvas.ForceUpdateCanvases();
                    var rect = (RectTransform)(control is Toggle ? control.transform.Find("Background") : control.transform);
                    var canvas = control.GetComponentInParent<Canvas>();
                    var data = new PointerEventData(EventSystem.current)
                    {
                        button = PointerEventData.InputButton.Left,
                        position = RectTransformUtility.WorldToScreenPoint(canvas.worldCamera, rect.TransformPoint(rect.rect.center))
                    };
                    var hits = new System.Collections.Generic.List<RaycastResult>();
                    EventSystem.current.RaycastAll(data, hits);
                    Require(hits.Count != 0 && hits[0].gameObject.GetComponentInParent<Selectable>() == control,
                        $"Original FPS pointer target {control.name} at {data.position} in {Screen.width}x{Screen.height}, bounds {rect.rect}, parent {((RectTransform)rect.parent).rect}. Hits: {string.Join(", ", hits.Take(5).Select(hit => hit.gameObject.name))}.");
                    ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerClickHandler);
                }

                Transform View(string name) => host.transform.Find(name);
                Button Menu(string name) => host.GetComponentsInChildren<Button>().Single(button => button.name == name);
                Button BoundButton(object target, string field) => (Button)ReadRegionalCup(target, field);
                LegacyOpeningLeague League() => (LegacyOpeningLeague)ReadRegionalCup(host, "league");

                InvokeRegionalCup(host, "EnableCareerMenu", directory);
                Click(Menu("New Career"));
                var form = host.GetComponentInChildren<LegacyCreateClubForm>();
                ((TMP_InputField)ReadRegionalCup(form, "_name")).text = "FPS Original UI";
                ((Toggle[])ReadRegionalCup(form, "_gameType"))[(int)LegacyOpeningConfig.Game.FPS].isOn = true;
                ((Toggle[])ReadRegionalCup(form, "_finance"))[(int)LegacyOpeningConfig.Finance.Normal].isOn = true;
                Click(BoundButton(form, "_btnOK"));
                Require(League()?.GameType == LegacyOpeningConfig.Game.FPS, "The signed-off club form must select FPS.");
                var selection = host.GetComponentInChildren<LegacyLeagueSelectionView>();
                InvokeRegionalCup(selection, "Select", League().LeagueOptions.ToList().FindIndex(option => option.Id == 31));
                Click(BoundButton(selection, "next"));
                Click(BoundButton(host.GetComponentInChildren<LegacyOpeningSettingsView>(), "confirm"));
                Click(BoundButton(host.GetComponentInChildren<LegacyTeamInitView>(), "start"));
                var league = League();
                var home = host.GetComponentInChildren<LegacyOpeningHomeView>();
                var day = league.OpeningDate;
                league.WelcomeMail.MarkRead();
                league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.LeagueSponsorGet, false);
                league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.CupSponsorRemind, false);
                league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult, true);
                var fixture = league.GetNextPlayerFixture(day, _ => false);
                Click(BoundButton(home, "continueButton"));
                float deadline = Time.realtimeSinceStartup + 16;
                while (home.transform.Find("FPS Match Preparation") == null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                var prep = home.transform.Find("FPS Match Preparation");
                Require(prep != null, $"Continuing the FPS calendar must open the due fixture in its own overview. " +
                    $"Reached {ReadRegionalCup(home, "currentDate")}; first fixture {fixture?.Date}; " +
                    $"mail {ReadRegionalCup(league, "MandatoryClubMailPending")}.");
                Click(BoundButton(home, "dateButton"));
                yield return null; // Let the previous pregame page finish closing.
                var calendar = home.transform.Find("Club Schedule");
                var resume = calendar.Find("Resume FPS Fixture").GetComponent<Button>();
                Require(calendar.gameObject.activeInHierarchy && resume.GetComponentInChildren<Text>().text.Contains("赛前准备"),
                    "The calendar must offer the current FPS match after leaving pregame.");
                int dayIndex = fixture.Date.Day - 1 + (int)new DateTime(fixture.Date.Year, fixture.Date.Month, 1).DayOfWeek;
                var dayCell = calendar.Find($"Schedule Panel/Days/Day {dayIndex}").GetComponent<Button>();
                var pointer = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(dayCell.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                var detail = calendar.Find("Schedule Panel/Match Detail");
                Require(detail != null && detail.gameObject.activeInHierarchy &&
                    detail.Find("bg/team/vs").GetComponent<Text>().text == "VS" &&
                    detail.Find("bg/fighthistory/No meetings").GetComponent<Text>().text == "暂无交锋记录" &&
                    detail.Find("bg/fighthistory/No meetings").gameObject.activeInHierarchy &&
                    !detail.Find("bg/fighthistory/Scroll View/Viewport/Content/Meeting 0").gameObject.activeInHierarchy &&
                    detail.Find("bg/team/clubicon/logo").GetComponent<Image>().sprite != null &&
                    detail.GetComponentsInChildren<Graphic>().All(graphic => !graphic.raycastTarget),
                    "The first meeting must show a non-blocking preview with real badges and no invented results.");
                ExecuteEvents.Execute(dayCell.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                Require(!detail.gameObject.activeSelf, "Leaving the fixture must dismiss its preview.");
                Click(dayCell);
                yield return null;
                prep = home.transform.Find("FPS Match Preparation");
                Require(!calendar.gameObject.activeSelf && prep != null &&
                    league.GetDuePlayerFixture(fixture.Date, _ => false) == fixture,
                    "Reopening the same match must preserve the scheduled fixture without settling it.");
                var preview = prep.Find("content/FPS Overview");
                var header = preview.Find("overview");
                Require(!fixture.IsCup && !header.Find("cup").gameObject.activeSelf &&
                    !header.Find("cupScore1").gameObject.activeSelf && !header.Find("cupScore2").gameObject.activeSelf &&
                    header.Find("score").gameObject.activeInHierarchy && header.Find("competitionName").gameObject.activeInHierarchy &&
                    header.Find("matchHolder").GetComponent<Text>().text == $"BO{fixture.BestOf}",
                    "A regular FPS overview keeps the single score, competition name and actual match format.");
                var media = preview.Find("MediaPrediction/MediaPrediction/Viewport/Content/Item");
                var opponent = (LegacyOpeningLeague.LeagueTeam)InvokeRegionalCup(league, "GetMatchTeam", fixture.Team2Id);
                string mediaText = media?.Find("mediaContent").GetComponent<Text>().text ?? "";
                Require(media != null && media.gameObject.activeInHierarchy &&
                    (mediaText.Contains(league.PlayerClub.Name) || mediaText.Contains(opponent.Name)),
                    "The original media panel must use the current FPS teams.");
                var mapGrid = preview.Find("Map/maps/Scroll View/Viewport/Content");
                foreach (var map in LegacyFpsBattlefield.AvailableMaps)
                    Require(mapGrid.Find($"Map {map.MapId}/Map").GetComponent<Image>().sprite ==
                        Resources.Load<Sprite>(map.TextureResourcePath), "Pregame displays every original map asset.");
                var originalStarter = league.GetFpsLineups(fixture).Player[0];
                var secondStarter = league.GetFpsLineups(fixture).Player[1];
                Button PregameButton(string name) => prep.GetComponentsInChildren<Button>().Single(button => button.name == name);
                var mapTitle = preview.Find("Map/title").GetComponent<Text>();
                Require(mapTitle.text == "点击地图调整战术", "The initial map grid must explain the tactic shortcut.");
                PointerClick(mapGrid.Find("Map 2").GetComponent<Button>());
                yield return null;
                Require(!PregameButton("Tactic Map 2").interactable && !preview.gameObject.activeSelf,
                    "Cache must open directly on the original tactics tab.");
                PointerClick(PregameButton("FPS Overview Tab"));
                yield return null;
                Require(mapTitle.text == "Cache · 战术经验 1000" &&
                    mapGrid.Find("Map 2").GetComponent<Image>().color == (Color)new Color32(36, 45, 92, 212) &&
                    InvokeRegionalCup(league, "PendingFpsVeto", fixture) == null &&
                    InvokeRegionalCup(league, "NextFpsSeriesMap", fixture) == null,
                    "Inspecting Cache must leave the veto and series untouched.");
                var opponentKey = preview.Find("TeamMembers2/KeyPlayer");
                bool valueRule = new System.Random(opponent.Id + fixture.Date.DayOfYear).Next(7) is 3 or 4;
                var expectedKey = valueRule ? opponent.Members.OrderByDescending(m => m.Contract.PlayerValue).First() :
                    opponent.Members.OrderByDescending(m => m.Draft.Abilities.Sum()).First();
                Require(opponentKey.Find("Name").GetComponent<TMP_Text>().text == expectedKey.Draft.PlayerIdentity.Nickname &&
                    opponentKey.Find("KeyPlayerDescription").GetComponent<Text>().text ==
                        (valueRule ? "队内身价最高" : "队内综合能力最强"), "The opponent key player must follow the daily roster rule.");
                PointerClick(opponentKey.Find("Name").GetComponent<Button>());
                yield return null;
                var overviewCard = preview.Find("FPS Overview Profile");
                Require(overviewCard.Find("Title/Text").GetComponent<Text>().text == expectedKey.Draft.PlayerIdentity.Nickname &&
                    !overviewCard.Find("Edit Starting Slot").gameObject.activeSelf, "Opponent profiles must be read-only.");
                PointerClick(overviewCard.Find("Btn_Close").GetComponent<Button>());
                Require(!overviewCard.gameObject.activeSelf && preview.gameObject.activeInHierarchy,
                    "Closing the profile must return to the same overview.");
                PointerClick(preview.Find("TeamMembers/Scroll View/Viewport/Content/FPS Overview Starter 0/person/Name").GetComponent<Button>());
                yield return null;
                Require(overviewCard.Find("Title/Text").GetComponent<Text>().text == originalStarter.Draft.PlayerIdentity.Nickname &&
                    overviewCard.Find("Edit Starting Slot").gameObject.activeInHierarchy, "An own starter must expose lineup editing.");
                PointerClick(overviewCard.Find("Edit Starting Slot").GetComponent<Button>());
                yield return null;
                Require(!overviewCard.gameObject.activeSelf && PregameButton("Fps Lineup Candidate 1").interactable,
                    "The profile must open the original candidate list.");
                PointerClick(PregameButton("Fps Lineup Candidate 1"));
                Require(league.GetFpsLineups(fixture).Player[0].Id == secondStarter.Id, "Change the inspected starting slot.");
                yield return null;
                PointerClick(PregameButton("Fps Lineup Candidate 1"));
                PointerClick(PregameButton("FPS Overview Tab"));
                yield return null;
                Require(!overviewCard.gameObject.activeSelf && league.GetFpsLineups(fixture).Player[0].Id == originalStarter.Id,
                    "The restored lineup must return to the overview without a stale profile.");
                long pregameBalance = league.Balance;
                PointerClick(PregameButton("FPS Bonus Tab"));
                yield return null;
                var bonusPreview = prep.Find("content/FPS Bonus Preview");
                Require(bonusPreview.Find("Estimated Net").GetComponent<Text>().text.Contains("预计整场净额") &&
                    bonusPreview.Find($"Bonus Player {originalStarter.Id}/First Map").GetComponent<Text>().text == "—" &&
                    league.Balance == pregameBalance, "The first fixture has no prior participation or booked revenue.");
                PointerClick(PregameButton($"Bonus Player {originalStarter.Id}"));
                yield return null;
                Require(PregameButton("Fps Lineup Candidate 1").gameObject.activeInHierarchy &&
                    league.GetFpsLineups(fixture).Player[0].Id == originalStarter.Id,
                    "A projected bonus opens that starting slot without making a substitution.");
                PointerClick(PregameButton("FPS Overview Tab"));
                yield return null;
                PointerClick(PregameButton("FPS Tactic Tab"));
                yield return null;
                var starters = ValidateFpsStarterCards(prep, league, fixture, PointerClick, false);
                while (starters.MoveNext())
                    yield return starters.Current;
                yield return null;
                PointerClick(PregameButton("Fps Lineup Slot 0"));
                yield return null;
                PointerClick(PregameButton("Fps Lineup Candidate 1"));
                Require(league.GetFpsLineups(fixture).Player[0].Id == secondStarter.Id &&
                    prep.Find("FPS Lineup Profile/Title/Text").GetComponent<Text>().text == secondStarter.Draft.PlayerIdentity.Nickname,
                    "The original lineup selector must receive mouse clicks and open the new starter's profile.");
                yield return null;
                PointerClick(PregameButton("Fps Lineup Candidate 1"));
                Require(league.GetFpsLineups(fixture).Player[0].Id == originalStarter.Id,
                    "The open lineup selector must allow a second mouse selection.");
                PointerClick(PregameButton("FPS Overview Tab"));
                PointerClick(prep.Find("Btn_StartMatch").GetComponent<Button>());
                yield return null;
                Require(PregameButton("Fps Lineup Slot 0").IsInteractable() && View("FPS Map Draft") == null &&
                    InvokeRegionalCup(league, "PendingFpsVeto", fixture) == null,
                    "A fresh FPS fixture must show tactics before starting the veto.");
                PointerClick(prep.Find("Btn_StartMatch").GetComponent<Button>());
                yield return null;

                var draft = View("FPS Map Draft");
                Require(draft != null, "The original FPS map-selection panel must open before the match.");
                Require(!prep.gameObject.activeSelf && draft.Find("Members1").GetComponentsInChildren<Text>()
                    .Count(text => text.name == "name" && text.text.Length != 0) == 5,
                    "The map draft must show its own original player names without overlapping pregame text.");
                var cards = draft.Find("MapSelect/Content");
                Button PlayerBan(string name) => cards.Find($"{name}/btnBan").GetComponent<Button>();
                deadline = Time.realtimeSinceStartup + 8;
                while (!Enumerable.Range(0, cards.childCount).Any(index =>
                           PlayerBan(cards.GetChild(index).name).isActiveAndEnabled) &&
                       Time.realtimeSinceStartup < deadline)
                    yield return null;
                var trainBan = PlayerBan($"Map {LegacyFpsBattlefield.DefaultMapId}");
                var firstBan = trainBan.isActiveAndEnabled ? trainBan :
                    Enumerable.Range(0, cards.childCount).Select(index => PlayerBan(cards.GetChild(index).name))
                        .First(button => button.isActiveAndEnabled);
                Click(firstBan);
                Require(firstBan.transform.parent.Find("Ban").gameObject.activeSelf,
                    "A manual map ban must immediately mark the real map card.");
                string bannedCard = firstBan.transform.parent.name;
                var vetoLineup = ValidateFpsVetoLineup(league, fixture, draft, ReadRegionalCup(home, "fpsMapDraft"), PointerClick);
                while (vetoLineup.MoveNext())
                    yield return vetoLineup.Current;
                int[] expectedVeto = ValidateFpsVetoRecovery(league, fixture);
                var pauseVeto = draft.Find("Pause FPS Veto").GetComponent<Button>();
                Require(pauseVeto.GetComponentInChildren<Text>().text == "保留进度并返回备战" &&
                    draft.Find("BtnPass").GetComponentInChildren<Text>().text == "自动完成剩余禁选",
                    "Returning to tactics must not discard a ban.");
                PlayerPrefs.SetInt(languageKey, 1);
                Click(pauseVeto);
                yield return null;
                prep = home.transform.Find("FPS Match Preparation");
                int banCount = (int)ReadRegionalCup(InvokeRegionalCup(league, "PendingFpsVeto", fixture), "Turn");
                Require(View("FPS Map Draft") == null && !PregameButton($"Series Map {banCount}").interactable &&
                    PregameButton($"Series Map {banCount}").transform.Find("Map Summary").GetComponent<Text>().text.EndsWith("Banned by us") &&
                    PregameButton("Btn_StartMatch").GetComponentInChildren<Text>().text == $"Resume veto · {banCount}/4",
                    "A paused BO1 must show the last ban and completed turn count.");
                int availableMap = LegacyFpsBattlefield.AvailableMaps.First(map => !expectedVeto.Take(banCount).Contains(map.MapId)).MapId;
                Click(PregameButton($"Series Map {banCount + 1}"));
                Require(!PregameButton($"Tactic Map {availableMap}").interactable, "Open the first available map's tactics.");
                yield return null;
                starters = ValidateFpsStarterCards(prep, league, fixture, PointerClick, true);
                while (starters.MoveNext())
                    yield return starters.Current;
                Click(PregameButton("FPS Overview Tab"));
                PlayerPrefs.SetInt(languageKey, 0);
                Click(PregameButton("Btn_StartMatch"));
                yield return null;
                draft = View("FPS Map Draft");
                cards = draft.Find("MapSelect/Content");
                Require(cards.Find($"{bannedCard}/Ban").gameObject.activeSelf &&
                    (int)ReadRegionalCup(ReadRegionalCup(home, "fpsMapDraft"), "turn") == banCount,
                    "Returning from preparation must keep the same ban and opponent turn.");
                var comparedMap = LegacyFpsBattlefield.AvailableMaps.First();
                var comparedCard = cards.Find($"Map {comparedMap.MapId}");
                (float Player, float Opponent) Ratings(int mapId)
                {
                    var ratings = (LegacyFpsTacticRating[])InvokeRegionalCup(league, "FpsMatchTacticRatings", fixture, mapId);
                    return (ratings.Where(rating => rating.side == 0).Sum(rating => rating.power),
                        ratings.Where(rating => rating.side == 1).Sum(rating => rating.power));
                }
                foreach (var map in LegacyFpsBattlefield.AvailableMaps)
                {
                    var (playerRating, opponentRating) = Ratings(map.MapId);
                    var card = cards.Find($"Map {map.MapId}");
                    var playerBar = card.Find("MyOverall");
                    var opponentBar = card.Find("OppOverall");
                    Require(playerBar.gameObject.activeInHierarchy && opponentBar.gameObject.activeInHierarchy &&
                        Mathf.Approximately(playerBar.localScale.x, Mathf.Min(playerRating, 10) / 10) &&
                        Mathf.Approximately(opponentBar.localScale.x, Mathf.Min(opponentRating, 10) / 10),
                        $"The original {map.Name} card must show both clubs’ persistent tactical strength for that map.");
                }
                var (playerPower, opponentPower) = Ratings(comparedMap.MapId);
                var mapDraft = ReadRegionalCup(home, "fpsMapDraft");
                int turnBeforeComparison = (int)ReadRegionalCup(mapDraft, "turn");
                yield return null;
                PointerClick(comparedCard.Find("btnVS").GetComponent<Button>());
                yield return null;
                var mapComparison = View("FPS Tactic Comparison");
                Require(mapComparison != null, "The original map-card VS button must open that map’s tactic comparison.");
                float timeBeforeSkip = (float)ReadRegionalCup(mapDraft, "remaining");
                InvokeRegionalCup(mapDraft, "Advance", 8f);
                var skip = draft.Find("BtnPass").GetComponent<Button>();
                Require(turnBeforeComparison == (int)ReadRegionalCup(mapDraft, "turn") &&
                    timeBeforeSkip == (float)ReadRegionalCup(mapDraft, "remaining") && !skip.IsInteractable(),
                    "Map veto must pause and block input while comparing tactics.");
                string TopTactic(int number) => mapComparison.Find($"TacticScroll View {number}/Viewport/Content")
                    .Cast<Transform>().First(item => item.gameObject.activeSelf).Find("Text").GetComponent<Text>().text;
                var tacticsType = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsTactics");
                var comparisonTactics = (System.Collections.Generic.IReadOnlyList<LegacyFpsTacticOption>)
                    tacticsType.GetMethod("ForMap", BindingFlags.NonPublic | BindingFlags.Static)
                        .Invoke(null, new object[] { comparedMap.MapId });
                var myOffense = mapComparison.Find("Button_T").GetComponent<Button>();
                Require(TopTactic(1) == comparisonTactics.First(tactic => tactic.IsDefense).Name &&
                    TopTactic(2) == comparisonTactics.First(tactic => !tactic.IsDefense).Name &&
                    Mathf.Approximately(mapComparison.Find("TacticOverAll/team1").localScale.x, playerPower / 10) &&
                    Mathf.Approximately(mapComparison.Find("TacticOverAll/team2").localScale.x, opponentPower / 10),
                    "Comparison defaults to player CT and opponent T and uses the selected map's real totals.");
                PointerClick(myOffense);
                PointerClick(mapComparison.Find("Button_CT2").GetComponent<Button>());
                Require(TopTactic(1) == comparisonTactics.First(tactic => !tactic.IsDefense).Name &&
                    TopTactic(2) == comparisonTactics.First(tactic => tactic.IsDefense).Name,
                    "The original comparison can switch either team’s attack and defense tactics.");
                PointerClick(mapComparison.Find("Btn_Finish").GetComponent<Button>());
                Require(skip.IsInteractable(), "Closing comparison must restore map veto input and timing.");
                InvokeRegionalCup(mapDraft, "Advance", 4f);
                Require((int)ReadRegionalCup(mapDraft, "turn") == turnBeforeComparison + 1,
                    "The suspended opponent veto must resume exactly where comparison opened.");
                Debug.Log($"FPS map veto compared {comparedMap.Name} after checking both strength bars on all five maps, " +
                    "switched CT/T with mouse, and resumed the same veto turn.");
                Click(draft.Find("BtnPass").GetComponent<Button>());
                Require(Enumerable.Range(0, cards.childCount).Count(index =>
                    cards.GetChild(index).Find("Ban").gameObject.activeSelf) == 3,
                    "Original BO1 map selection completes three unique bans and one pick.");
                var picked = LegacyFpsBattlefield.AvailableMaps.Single(map =>
                    cards.Find($"Map {map.MapId}/Pick").gameObject.activeSelf);
                var (reviewLeague, reviewDay) = Reload(league, fixture.Date.Date);
                var reviewFixture = reviewLeague.GetDuePlayerFixture(reviewDay, _ => false);
                var reviewVeto = InvokeRegionalCup(reviewLeague, "PendingFpsVeto", reviewFixture);
                Require(((int[])InvokeRegionalCup(reviewVeto, "CaptureMoves")).SequenceEqual(expectedVeto) &&
                    expectedVeto.Last() == picked.MapId && InvokeRegionalCup(reviewLeague, "NextFpsSeriesMap", reviewFixture) == null &&
                    (bool)InvokeRegionalCup(reviewLeague, "TrySetFpsSeriesMaps", reviewFixture, new[] { picked.MapId }) &&
                    InvokeRegionalCup(reviewLeague, "PendingFpsVeto", reviewFixture) == null,
                    "Reloading an unconfirmed skip must reproduce all turns and lock only on confirmation.");
                Require(picked.MapId != LegacyFpsBattlefield.DefaultMapId,
                    "Train was banned so a different authored map must start.");
                yield return null;
                var knifeType = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsDaggerView");
                void AdvanceToSideChoice(object knifeView, Transform knifeRoot)
                {
                    var start = knifeRoot.Find("ChooseSidePanel/Start").GetComponent<Button>();
                    for (int step = 0; step < 60 && (!start.isActiveAndEnabled || !start.IsInteractable()); step++)
                        InvokeRegionalCup(knifeView, "Advance", .25f);
                    Require(start.isActiveAndEnabled && start.IsInteractable(), "The full original knife reveal must reach side selection.");
                }
                const int playerChoiceSeed = 3, opponentChoiceSeed = 9, playerDefaultSeed = 6;
                foreach (int knifeSeed in new[] { playerChoiceSeed, opponentChoiceSeed, playerDefaultSeed })
                {
                    bool? assignedCt = null;
                    bool englishKnife = knifeSeed == opponentChoiceSeed;
                    PlayerPrefs.SetInt(languageKey, englishKnife ? 1 : 0);
                    var trial = Activator.CreateInstance(knifeType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                        new object[] { draft.parent, league, fixture, knifeSeed, picked.MapId,
                            (Action<bool, bool>)((defense, setup) => assignedCt = defense) }, null);
                    AdvanceToSideChoice(trial, View("FPS Knife Round"));
                    yield return null;
                    var options = View("FPS Knife Round").Find("ChooseSidePanel");
                    var strikes = options.parent.Find("DaggerPanel/TextMeshPro Text").GetComponent<TMP_Text>().text
                        .Split('\n').Where(line => line.Contains("<sprite")).ToArray();
                    Require(strikes.Length >= 5 && strikes.All(line => line.EndsWith(englishKnife ? "." : "。")) &&
                        options.Find("Opening Round Settings/Label").GetComponent<Text>().text ==
                            (englishKnife ? "Set tactics and buys before round 1" : "首回合开始前设置战术和采购"),
                        "The knife feed and opening setup must use the selected language before the first simulation step.");
                    var trialCt = options.Find("CT").GetComponent<Button>();
                    var trialT = options.Find("T").GetComponent<Button>();
                    if (knifeSeed == playerChoiceSeed)
                    {
                        Require(options.Find("Win").gameObject.activeSelf && !trialCt.IsInteractable() && trialT.IsInteractable(),
                            "A player knife winner defaults to CT but can choose T.");
                        PointerClick(trialT);
                        Require(trialCt.IsInteractable() && !trialT.IsInteractable(), "Picking T must enable the CT alternative.");
                        PointerClick(trialCt);
                        Require(!trialCt.IsInteractable() && trialT.IsInteractable(), "The player can return to CT before play.");
                        PointerClick(trialT);
                        PointerClick(options.Find("Btn_VS").GetComponent<Button>());
                        yield return null;
                        var comparison = View("FPS Knife Round").Find("FPS Tactic Comparison");
                        InvokeRegionalCup(trial, "Advance", 11f);
                        Require(comparison != null && !assignedCt.HasValue,
                            "The original knife tactic comparison must stop the automatic start.");
                        const string attackRow = "TacticScroll View 1/Viewport/Content/Tactic 1";
                        PointerClick(comparison.Find("Button_CT").GetComponent<Button>());
                        Require(!comparison.Find("TacticScroll View 1/Viewport/Content/Tactic 10001").GetComponent<Button>().interactable,
                            "The opposite side is for inspection only.");
                        PointerClick(comparison.Find("Button_T").GetComponent<Button>());
                        PointerClick(comparison.Find(attackRow).GetComponent<Button>());
                        yield return null;
                        var setupToggle = options.Find("Opening Round Settings").GetComponent<Toggle>();
                        Require(setupToggle.isOn && (int)ReadRegionalCup(trial, "OpeningTacticId") == 1,
                            "Picking a route must enable opening setup.");
                        PointerClick(options.Find("Btn_VS").GetComponent<Button>());
                        yield return null;
                        comparison = View("FPS Knife Round").Find("FPS Tactic Comparison");
                        PointerClick(comparison.Find("Btn_Finish").GetComponent<Button>());
                        yield return null;
                        Require((int)ReadRegionalCup(trial, "OpeningTacticId") == 1, "Back must retain the pick.");
                        PointerClick(trialCt);
                        Require(setupToggle.isOn && ReadRegionalCup(trial, "OpeningTacticId") == null &&
                            setupToggle.transform.Find("Label").GetComponent<Text>().text.Contains("已换边"),
                            "Changing side clears the route but keeps the setup request.");
                        PointerClick(trialT);
                        PointerClick(options.Find("Btn_VS").GetComponent<Button>());
                        yield return null;
                        PointerClick(View("FPS Knife Round").Find("FPS Tactic Comparison/" + attackRow).GetComponent<Button>());
                        yield return null; // Return from comparison before toggling the revealed setup panel.
                        PointerClick(setupToggle);
                        Require(ReadRegionalCup(trial, "OpeningTacticId") == null && !setupToggle.isOn,
                            "Unchecking setup must discard the route.");
                        PointerClick(options.Find("Start").GetComponent<Button>());
                        InvokeRegionalCup(trial, "Advance", .9f);
                    }
                    else if (knifeSeed == opponentChoiceSeed)
                    {
                        Require(options.Find("Lose").gameObject.activeSelf && options.Find("Cover").gameObject.activeSelf &&
                            !trialCt.IsInteractable() && !trialT.IsInteractable(), "The AI winner's side selection must be locked.");
                        InvokeRegionalCup(trial, "Advance", 11f);
                    }
                    else
                        InvokeRegionalCup(trial, "Advance", 11f);
                    Require(assignedCt == (knifeSeed == playerDefaultSeed), "Manual T, locked AI side and the player default CT must launch their actual sides.");
                    InvokeRegionalCup(trial, "Dispose");
                    yield return null;
                }
                var preparePick = draft.Find("Confirm FPS Maps and Prepare").GetComponent<Button>();
                Require(preparePick.GetComponentInChildren<Text>().text == "确认并备战" &&
                    draft.Find("Msg").GetComponent<Text>().text.Contains("锁定地图"), "BO1 explains its single-map lock.");
                PlayerPrefs.SetInt(languageKey, 1);
                PointerClick(preparePick);
                yield return null;
                prep = home.transform.Find("FPS Match Preparation");
                Require(prep != null && View("FPS Map Draft") == null && View("FPS Knife Round") == null &&
                    prep.Find("content/FPS Overview/Map/title").GetComponent<Text>().text == "Locked map" &&
                    PregameButton("Series Map 1").transform.Find("Map Summary").GetComponent<Text>().text.EndsWith("Edit map tactics") &&
                    prep.Find("Btn_StartMatch").GetComponentInChildren<Text>().text.StartsWith("Knife round · "),
                    "The single confirmed map replaces the veto without starting the knife round.");
                PointerClick(PregameButton("Series Map 1"));
                Require(!PregameButton($"Tactic Map {picked.MapId}").interactable, "The card opens the picked map's tactics.");
                PointerClick(PregameButton("FPS Overview Tab"));
                ValidateFpsSingleMapLock(league, fixture, picked.MapId);
                var receipts = ValidateFpsPurchaseReceipts(host.transform, league, fixture, picked.MapId, PointerClick);
                while (receipts.MoveNext())
                    yield return receipts.Current;
                var handoffs = ValidateFpsGunHandoffs(host.transform, league, fixture, picked.MapId, PointerClick);
                while (handoffs.MoveNext())
                    yield return handoffs.Current;
                var plannedUtility = ValidateFpsTacticUtility(host.transform, playerChoiceSeed, PointerClick);
                while (plannedUtility.MoveNext())
                    yield return plannedUtility.Current;
                var utilityOrders = ValidateFpsUtilityRestock(host.transform, playerChoiceSeed, PointerClick);
                while (utilityOrders.MoveNext())
                    yield return utilityOrders.Current;
                var boundaries = ValidateFpsReplayBoundaries(host.transform, league, fixture, picked.MapId, PointerClick);
                while (boundaries.MoveNext())
                    yield return boundaries.Current;
                PlayerPrefs.SetInt(languageKey, 0);
                PointerClick(prep.Find("Btn_StartMatch").GetComponent<Button>());
                yield return null;
                var knife = View("FPS Knife Round");
                Require(knife != null && View("FPS Spectator") == null, "The picked map must enter the original knife screen before FPS play.");
                Require(Resources.Load<AudioClip>("Audio/knife_hit1") != null &&
                    Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Any(listener => listener.isActiveAndEnabled),
                    "The original knife audio must have a clip and an active listener.");
                var liveKnife = ReadRegionalCup(home, "fpsKnife");
                var loading = View("UILoadingMatch");
                Require(loading != null, "The locked map must show both lineups before the first knife exchange.");
                float introRemaining = (float)ReadRegionalCup(liveKnife, "remaining");
                float introDeadline = Time.realtimeSinceStartup + 5;
                while (loading != null && loading.gameObject.activeInHierarchy && Time.realtimeSinceStartup < introDeadline)
                {
                    Require(Mathf.Approximately((float)ReadRegionalCup(liveKnife, "remaining"), introRemaining),
                        "The knife round cannot advance behind loading.");
                    yield return null;
                }
                Require(loading == null || !loading.gameObject.activeInHierarchy, "Loading did not finish.");
                AdvanceToSideChoice(liveKnife, knife);
                yield return null;
                var sidePanel = knife.Find("ChooseSidePanel");
                var sideLog = knife.Find("DaggerPanel/TextMeshPro Text").GetComponent<TMP_Text>();
                sideLog.ForceMeshUpdate();
                int knifeFirst = int.Parse(knife.Find("DaggerPanel/Score/Score1").GetComponent<Text>().text);
                int knifeSecond = int.Parse(knife.Find("DaggerPanel/Score/Score2").GetComponent<Text>().text);
                int logLines = sideLog.text.Count(character => character == '\n');
                int drawnKnives = sideLog.textInfo.characterInfo.Take(sideLog.textInfo.characterCount)
                    .Count(character => character.elementType == TMP_TextElementType.Sprite && character.isVisible);
                Require((knifeFirst == 5 || knifeSecond == 5) && knifeFirst + knifeSecond <= 9 &&
                    sideLog.GetParsedText().Length > 30 && logLines == knifeFirst + knifeSecond + 2 &&
                    drawnKnives == knifeFirst + knifeSecond,
                    $"The knife screen must present the real elimination log and winning score. Score {knifeFirst}:{knifeSecond}, " +
                    $"lines {logLines}, sprites {drawnKnives}, parsed {sideLog.GetParsedText().Length}, " +
                    $"asset {sideLog.spriteAsset?.name}, glyphs {sideLog.spriteAsset?.spriteCharacterTable.Count}.");
                bool chosenCt = sidePanel.Find("CT/Normal").gameObject.activeSelf;
                var openingToggle = sidePanel.Find("Opening Round Settings").GetComponent<Toggle>();
                Require(openingToggle.gameObject.activeSelf && !openingToggle.isOn,
                    "The original pistol-round settings option must default to off in the knife result panel.");
                PointerClick(openingToggle);
                Require(openingToggle.isOn, "The original opening-round checkbox must accept the pointer.");
                int knifePick = chosenCt ? 10002 : 2;
                PointerClick(sidePanel.Find("Btn_VS").GetComponent<Button>());
                yield return null;
                PointerClick(knife.Find($"FPS Tactic Comparison/TacticScroll View 1/Viewport/Content/Tactic {knifePick}").GetComponent<Button>());
                yield return null;
                PointerClick(sidePanel.Find("Start").GetComponent<Button>());
                InvokeRegionalCup(liveKnife, "Advance", .9f);
                yield return null;

                var spectator = View("FPS Spectator");
                Require(spectator != null && spectator.Find("Battlefield").GetComponent<Image>().sprite ==
                    Resources.Load<Sprite>(picked.TextureResourcePath), "The observer must run the selected authored map.");
                Require(spectator.Find("GameScoreBoard/clubicon1/logo").GetComponent<Image>().sprite != null,
                    "The original FPS scoreboard must bind the active club badge.");
                object liveSpectator = ReadRegionalCup(home, "fpsSpectator");
                void AdvanceSpectator(float seconds) => InvokeRegionalCup(liveSpectator, "Advance", seconds);
                var simulation = (LegacyFpsMatchSimulation)ReadRegionalCup(liveSpectator, "simulation");
                var liveInput = (LegacyFpsMatchInput)ReadRegionalCup(liveSpectator, "input");
                var actionLabel = spectator.Find("Battlefield/FPS Bomb Action").GetComponent<Text>();
                var actionFill = actionLabel.transform.Find("Progress/Fill").GetComponent<Image>();
                Require(!actionFill.raycastTarget && !actionFill.transform.parent.GetComponent<Image>().raycastTarget &&
                    actionFill.rectTransform.pivot.x == 0, "C4 progress must fill from the left without blocking player selection.");
                Require(liveInput.Rules == LegacyFpsRulesVersion.V19 && !actionLabel.gameObject.activeSelf && !actionLabel.raycastTarget,
                    "The current rules must start with an inactive C4 HUD that permits clicks on the map.");
                var opening = spectator.Find("FPS Round Tactics");
                AdvanceSpectator(1f);
                Require(opening != null && opening.Find("GameScoreBoard/txt_roundTip").GetComponent<Text>().text.Contains(" 1 ") &&
                    simulation.ElapsedTicks == 0 && simulation.Capture().FirstOnDefense == chosenCt &&
                    simulation.Capture().Players[0].SecondaryWeapon == (chosenCt ? "USP" : "Glock18") &&
                    !opening.Find("Btn_Back").gameObject.activeSelf,
                    "Checking the original option must freeze the actual pistol round and display its own tactics.");
                Require(opening.Find($"My_Tactic/Scroll View/Viewport/Content/Tactic {knifePick}/select").gameObject.activeSelf &&
                    opening.Find("Plan Preview").GetComponent<Text>().text.Contains("指定战术") &&
                    opening.Find("Plan utility/Text").GetComponent<Text>().text == "按战术备货" && simulation.TacticCommands.Count == 0,
                    "The knife choice must enter the real manager's opening draft without applying a command.");
                PointerClick(opening.Find("Auto Tactic").GetComponent<Button>());
                const string opponentEconomy = "AI_Tactic/Scroll View/Viewport/Content/Item_ChooseTactic/EcoChoose/Label";
                var openingEconomy = opening.Find(opponentEconomy).GetComponent<Text>();
                Require(openingEconomy.gameObject.activeInHierarchy && openingEconomy.text == "手枪局",
                    "The original opponent card must show its automatic opening purchase preset.");
                const string opponentList = "AI_Tactic/Scroll View/Viewport/Content";
                var openingCards = opening.Find(opponentList).GetComponentsInChildren<Button>();
                int openingId = (int)ReadRegionalCup(simulation, "CurrentFirstTeamTacticId");
                var initialRatings = (IReadOnlyList<LegacyFpsTacticRating>)ReadRegionalCup(liveInput, "TacticRatings");
                float openingPower = initialRatings.Single(item => item.side == 0 && item.tacticId == openingId).power;
                var firstRoute = opening.Find($"My_Tactic/Scroll View/Viewport/Content/Tactic {openingId}");
                string firstRouteName = firstRoute.Find("Text").GetComponent<Text>().text;
                Require(firstRoute.Find("select").gameObject.activeSelf &&
                    Mathf.Approximately(firstRoute.Find("Effect/CurrentValue").localScale.x, openingPower) &&
                    !opening.Find("Auto Tactic").GetComponent<Button>().interactable &&
                    opening.Find("Plan Preview").GetComponent<Text>().text.Contains("自动采购 (手枪局)"),
                    "Opening preview must show the automatic route at its power before the first use.");
                Require(openingCards.Length == 3 && openingCards.All(card =>
                    card.transform.Find("EcoChoose/Label").GetComponent<Text>().text == "手枪局"),
                    "All three opposing opening tactics must show the same pistol-round economy.");
                var shopReturn = ValidateFpsShopReturn(spectator, opening, simulation, PointerClick);
                while (shopReturn.MoveNext())
                    yield return shopReturn.Current;
                PointerClick(opening.Find("BuyTendency_Setting/Custom").GetComponent<Button>());
                yield return null;
                var openingShop = spectator.Find("FPS Custom Equipment");
                var openingWallet = openingShop.Find("Panel/Player/Player1/money/money").GetComponent<Text>();
                Require(openingWallet.text == "$800" && openingShop.Find("Panel/Weapons").gameObject.activeInHierarchy &&
                    openingShop.Find("Panel/BtnConfirm/Text").GetComponent<Text>().text == "采用清单" &&
                    !openingShop.Find("Panel/Switcher/BtnWeapon").GetComponent<Button>().interactable &&
                    !openingShop.Find("Panel/Weapons/Toggles/ToggleSecondary").GetComponent<Button>().interactable &&
                    openingShop.Find("Panel/Weapons/Scroll View/Viewport/Content").GetComponentsInChildren<Transform>()
                        .Count(node => node.name.StartsWith("Inventory ")) == 5,
                    "Open the pistol round on five owned sidearms with the original $800 per player.");
                PointerClick(openingShop.Find("Panel/Weapons/Toggles/TogglePrimary").GetComponent<Button>());
                Require(openingShop.Find("Panel/Weapons/Title").GetComponent<Text>().text.Contains("暂无库存"),
                    "A pistol-only loadout must explain the empty primary category.");
                PointerClick(openingShop.Find("Panel/Switcher/BtnStore").GetComponent<Button>());
                yield return null;
                Require(!openingShop.Find("Panel/Store/Group/Toggle (3)").GetComponent<Button>().interactable &&
                    !openingShop.Find("Panel/Switcher/BtnStore").GetComponent<Button>().interactable,
                    "The store should highlight pistols on the opening round.");
                var openingP250 = openingShop.Find("Panel/Store/Scroll View/Viewport/Content/Store P250");
                ExecuteEvents.Execute(openingP250.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
                    ExecuteEvents.pointerClickHandler);
                Require(openingWallet.text == "$500" && simulation.Capture().Players[0].Money == 800,
                    "Buying a pistol must update the planned wallet while keeping the running simulation frozen.");
                var purchases = ValidateFpsPurchaseReview(openingShop, simulation, PointerClick);
                while (purchases.MoveNext())
                    yield return purchases.Current;
                var swap = ValidateFpsGunSwap(openingShop, simulation, PointerClick, false);
                while (swap.MoveNext())
                    yield return swap.Current;
                PointerClick(openingShop.Find("Panel/BtnConfirm").GetComponent<Button>());
                yield return null;
                Require(!openingShop || !openingShop.gameObject.activeSelf,
                    "A reclaimed gun must clear the warning when confirming the draft.");
                var openingCustom = opening.Find("BuyTendency_Setting/Custom").GetComponent<Button>();
                Require(openingCustom.IsInteractable() && openingCustom.transform.Find("Label").GetComponent<Text>().text == "编辑清单" &&
                    opening.Find("Plan Preview").GetComponent<Text>().text.Contains("全队预计花费 $300") &&
                    opening.Find("Btn_Finish/Text").GetComponent<Text>().text == "开始首局",
                    "A frozen opening order must remain editable and show its cost before starting round one.");
                yield return null;
                PointerClick(opening.Find("Button_Yellow").GetComponent<Button>());
                yield return null;
                var openingRows = spectator.Find("FPS Tactic Comparison/TacticScroll View 1/Viewport/Content");
                var currentRow = openingRows.Find($"Tactic {openingId}").GetComponent<Button>();
                Require(currentRow.transform.Find("Text").GetComponent<Text>().text.StartsWith("自动 · ", StringComparison.Ordinal) &&
                    Mathf.Approximately(currentRow.transform.Find("Effect/CurrentValue").localScale.x, openingPower),
                    "Comparison must agree with the automatic opening preview.");
                Click(currentRow);
                yield return null;
                Require(opening.gameObject.activeInHierarchy && opening.Find("Plan Preview").GetComponent<Text>().text.Contains("全队预计花费 $300") &&
                    simulation.ElapsedTicks == 0 && simulation.TacticCommands.Count == 0,
                    "Returning from the opening comparison must preserve the draft purchase without starting play.");
                Require(opening.Find("Plan Preview").GetComponent<Text>().text.Contains("指定战术"),
                    "Selecting the suggested route explicitly must pin it even when its ID stays the same.");
                PointerClick(opening.Find("Auto Tactic").GetComponent<Button>());
                Require(opening.Find("Plan Preview").GetComponent<Text>().text.Contains("自动战术") &&
                    opening.Find("Plan Preview").GetComponent<Text>().text.Contains("全队预计花费 $300"),
                    "Releasing only the opening tactic must keep the buyer and pistol.");
                PointerClick(openingCustom);
                yield return null;
                openingShop = spectator.Find("FPS Custom Equipment");
                Require(openingShop.Find("Panel/Player/Player1/money/money").GetComponent<Text>().text == "$500" &&
                    simulation.ElapsedTicks == 0 && simulation.TacticCommands.Count == 0,
                    "Reopening a custom draft must keep the planned balance without committing or charging again.");
                PlayerPrefs.SetInt(languageKey, 1);
                var swapBack = ValidateFpsGunSwap(openingShop, simulation, PointerClick, true);
                while (swapBack.MoveNext())
                    yield return swapBack.Current;
                PlayerPrefs.SetInt(languageKey, 0);
                var reclaimedGun = openingShop.Find("Panel/Player/Player2/Other/Secondary/Weapon");
                Require(reclaimedGun.GetComponent<EventTrigger>().enabled &&
                    reclaimedGun.GetComponent<Image>().sprite.name == simulation.Capture().Players[1].SecondaryWeapon,
                    "Reopening must restore a usable gun, not just the vacant slot silhouette.");
                void UnassignReclaimedGun() => ExecuteEvents.Execute(reclaimedGun.gameObject, new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Right }, ExecuteEvents.pointerClickHandler);
                PlayerPrefs.SetInt(languageKey, 1);
                UnassignReclaimedGun();
                PointerClick(openingShop.Find("Panel/BtnConfirm").GetComponent<Button>());
                yield return null;
                var englishReclaim = openingShop.Find("Equipment confirmation/Animation/btn/Reclaim");
                Require(englishReclaim.Find("Text").GetComponent<Text>().text == "Reclaim guns",
                    "The direct confirmation must offer the same recovery in English.");
                PointerClick(englishReclaim.GetComponent<Button>());
                yield return null;
                Require(openingShop.Find("Panel/Text").GetComponent<Text>().text.Contains("Reclaimed") &&
                    reclaimedGun.GetComponent<EventTrigger>().enabled && simulation.TacticCommands.Count == 0,
                    "Direct recovery must stay in the shop with the gun ready to move again.");
                PlayerPrefs.SetInt(languageKey, 0);
                UnassignReclaimedGun();
                PointerClick(openingShop.Find("Panel/BtnConfirm").GetComponent<Button>());
                yield return null;
                PointerClick(openingShop.Find("Equipment confirmation/Animation/btn/Accept").GetComponent<Button>());
                yield return null;
                PointerClick(opening.Find("Btn_Finish").GetComponent<Button>());
                AdvanceSpectator(.25f);
                var firstFrame = simulation.Capture();
                Require(firstFrame.Round == 1 && firstFrame.Players[0].SecondaryWeapon == "P250" &&
                    firstFrame.Players[1].SecondaryWeapon == (chosenCt ? "USP" : "Glock18") &&
                    firstFrame.Players[1].RoundSpend == 0 &&
                    firstFrame.Players[0].RoundSpend == 300 && simulation.TacticCommands.Single().Round == 1 &&
                    !simulation.TacticCommands.Single().TacticId.HasValue && firstFrame.FirstTactic == firstRouteName,
                    "Charge the buyer once and issue the unarmed teammate a free sidearm at round start.");
                var purchase = firstFrame.Events.Single(entry => entry.Kind == LegacyFpsMatchEventKind.WeaponPurchased &&
                    entry.Side == 0 && entry.Slot == 0);
                var pistolAudio = spectator.Find("FPS Match Sounds/awp_clipin")?.GetComponent<AudioSource>();
                Require(purchase.Side == 0 && purchase.Slot == 0 && purchase.WeaponName == "P250" &&
                    pistolAudio?.clip != null && pistolAudio.clip.name == "awp_clipin",
                    "A confirmed pistol purchase must play the released clip on the actual opening tick.");
                var play = spectator.Find("GameController/Btn_Play").GetComponent<Button>();
                Click(play);
                Require(play.image.sprite.name == "btn_play" && !pistolAudio.isPlaying,
                    "Pausing must show the original play sprite and stop the purchase one-shot.");
                var speed = spectator.Find("GameController/Btn_PlaySpeed").GetComponent<Button>();
                Click(speed);
                Require(speed.GetComponentInChildren<Text>().text == "X2", "Playback uses the original speed steps.");
                for (int step = 0; step < 3; step++)
                    Click(speed);
                var firstRow = spectator.Find("Player 1-1");
                var secondRow = spectator.Find("Player 2-1");
                Require(firstRow.gameObject.activeSelf && secondRow.gameObject.activeSelf,
                    "The original spectator presents both five-slot player panels.");
                Click(secondRow.GetComponent<Button>());
                Require(secondRow.Find("selected").gameObject.activeSelf, "A roster selection highlights its original row.");
                ValidateFpsRosterFocus(spectator, firstFrame, false, PointerClick);
                ValidateGearHover(spectator, firstFrame.Players[0], false);
                var tacticButton = spectator.Find("Btn_Setting").GetComponent<Button>();
                var queuedHint = tacticButton.transform.Find("SettingDesc").GetComponent<Text>();
                Require(!queuedHint.gameObject.activeSelf, "No live plan before the first instruction.");
                int pausedTick = simulation.ElapsedTicks;
                PlayerPrefs.SetInt(languageKey, 1);
                PointerClick(tacticButton);
                yield return null;
                var tactics = spectator.Find("FPS Round Tactics");
                Require(tactics != null && !play.IsInteractable(), "The original tactics panel must pause spectator controls.");
                Require(tactics.Find("GameScoreBoard/txt_roundTip").GetComponent<Text>().text ==
                    $"Round {simulation.NextRound} tactics and economy" &&
                    tactics.Find("BuyTendency_Setting/HalfForceBuy").GetComponentInChildren<Text>(true).text == "Half buy" &&
                    tactics.Find("BuyTendency_Setting/Custom/Label").GetComponent<Text>().text == "Queue buy" &&
                    tactics.Find("BuyTendency_Setting/Custom").GetComponent<Button>().IsInteractable() &&
                    tactics.Find("Plan Preview").GetComponent<Text>().text.Contains("Queue a buy") &&
                    tactics.Find("Plan utility") == null &&
                    tactics.Find("Btn_Finish/Text").GetComponent<Text>().text == "Set next round" &&
                    tactics.Find("Discard Changes") == null &&
                    tactics.Find("Btn_Back/Text").GetComponent<Text>().text == "Cancel",
                    "An English pause must display the live next round and localized economy choices.");
                PointerClick(tactics.Find("BuyTendency_Setting/Custom").GetComponent<Button>());
                Require(tactics.Find("BuyTendency_Setting/Custom/Label").GetComponent<Text>().text == "Unqueue" &&
                    spectator.Find("FPS Custom Equipment") == null, "Queueing must wait for settled balances.");
                var opponentCards = tactics.Find(opponentList).GetComponentsInChildren<Button>();
                var expectedOpponents = simulation.GetNextRoundTactics(1)
                    .OrderByDescending(option => simulation.GetCurrentTacticPower(1, option.Id)).Take(3).ToArray();
                Require(opponentCards.Length == 3 && opponentCards.Select(card =>
                    card.transform.Find("Item_Tactic/Text").GetComponent<Text>().text)
                    .SequenceEqual(expectedOpponents.Select(option => option.Name)) &&
                    opponentCards.All(card => !card.transform.Find("EcoChoose").gameObject.activeSelf),
                    "Live opponent cards must rank incoming tactics without promising an unsettled purchase.");
                PointerClick(opponentCards[1]);
                yield return null;
                var pausedComparison = spectator.Find("FPS Tactic Comparison");
                var inspected = expectedOpponents[1];
                var opponentRows = pausedComparison.Find("TacticScroll View 2/Viewport/Content");
                Transform FocusedOpponent() => opponentRows.Cast<Transform>().First(row => row.gameObject.activeSelf);
                Require(FocusedOpponent().name == $"Tactic {inspected.Id}" &&
                    FocusedOpponent().Find("Text").GetComponent<Text>().text == "Opponent · " + inspected.Name &&
                    !FocusedOpponent().GetComponent<Button>().interactable,
                    "Inspecting a candidate must bring it to the top without making it playable.");
                PointerClick(pausedComparison.Find(inspected.IsDefense ? "Button_T2" : "Button_CT2").GetComponent<Button>());
                Require(!FocusedOpponent().Find("Text").GetComponent<Text>().text.StartsWith("Opponent · ", StringComparison.Ordinal),
                    "The other side must not inherit the inspected tactic marker.");
                PointerClick(pausedComparison.Find(inspected.IsDefense ? "Button_CT2" : "Button_T2").GetComponent<Button>());
                Require(FocusedOpponent().name == $"Tactic {inspected.Id}", "Returning must restore the inspected tactic.");
                var draftChoice = simulation.GetNextRoundTactics(0).First(option => option.Id != simulation.GetNextRoundTactic(0).Id);
                var draftRow = pausedComparison.Find($"TacticScroll View 1/Viewport/Content/Tactic {draftChoice.Id}");
                Require(pausedComparison.Find("Button_CT/Text").GetComponent<Text>().text == "CT" &&
                    pausedComparison.Find("TacticOverAll (2)").GetComponent<Text>().text == "T vs CT" &&
                    pausedComparison.Find("Btn_Finish/Text").GetComponent<Text>().text == "Back" &&
                    draftRow.Find("Text").GetComponent<Text>().text == "Pick · " + draftChoice.Name,
                    "English comparison must label the incoming choices and both sides.");
                PointerClick(draftRow.GetComponent<Button>());
                yield return null;
                Require(tactics.gameObject.activeInHierarchy &&
                    tactics.Find("Plan Preview").GetComponent<Text>().text.Contains(draftChoice.Name) &&
                    tactics.Find("BuyTendency_Setting/Custom/Label").GetComponent<Text>().text == "Unqueue" &&
                    simulation.GetPendingNextRoundPlan(0) == null,
                    "Picking a route must return to the live draft without submitting it.");
                PointerClick(tactics.Find("Auto Tactic").GetComponent<Button>());
                Require(tactics.Find("Plan Preview").GetComponent<Text>().text.Contains("Auto tactic · " + simulation.GetNextRoundTactic(0).Name) &&
                    tactics.Find("BuyTendency_Setting/Custom/Label").GetComponent<Text>().text == "Unqueue",
                    "Returning to automatic tactics must keep a shop reservation in the draft.");
                PointerClick(tactics.Find("Btn_Back").GetComponent<Button>());
                PlayerPrefs.SetInt(languageKey, 0);
                Require(simulation.ElapsedTicks == pausedTick && simulation.TacticCommands.Single().Round == 1 &&
                    !queuedHint.gameObject.activeSelf && tacticButton.transform.Find("Text").GetComponent<Text>().text != "Buy queued",
                    "Cancelling the translated panel must not advance the match or add a replay command.");
                yield return null;
                PointerClick(tacticButton);
                yield return null;
                tactics = spectator.Find("FPS Round Tactics");
                PointerClick(tactics.Find("BuyTendency_Setting/HalfForceBuy").GetComponent<Button>());
                yield return null;
                PointerClick(tactics.Find("Btn_Finish").GetComponent<Button>());
                Require(simulation.ElapsedTicks == pausedTick && simulation.GetPendingNextRoundPlan(0)?.BuyMode == LegacyFpsBuyMode.HalfForceBuy &&
                    simulation.GetPendingNextRoundPlan(0).TacticId == null &&
                    queuedHint.gameObject.activeSelf && queuedHint.text.Contains("第 2 回合") &&
                    spectator.Find("GameLogger/Scroll View/Viewport/Content/TextMeshPro Text").GetComponent<TMP_Text>().text.Contains("已安排第 2 回合"),
                    "A live instruction must acknowledge its target round and leave paused playback untouched.");
                Click(play);
                yield return null;

                var mapEffects = spectator.Find("Battlefield/FPS Map Effects");
                var openingEventText = spectator.Find("GameLogger/Scroll View/Viewport/Content/TextMeshPro Text").GetComponent<TMP_Text>();
                Require(openingEventText.richText && openingEventText.spriteAsset != null &&
                    openingEventText.spriteAsset.GetSpriteIndexFromName("HeadBoom") >= 0 &&
                    openingEventText.spriteAsset.GetSpriteIndexFromName("AK47") >= 0,
                    "The original gun and headshot resources must be present.");
                var mapSize = ((RectTransform)spectator.Find("Battlefield")).rect.size;
                Vector2 Tile(LegacyFpsPlayerFrame player) => new Vector2(
                    (player.X / (float)simulation.Battlefield.Width - .5f) * mapSize.x,
                    (player.Y / (float)simulation.Battlefield.Height - .5f) * mapSize.y);
                bool sawFacing = false, sawWalk = false, sawCombatMotion = false, sawCombatReturn = false;
                bool sawDefense = false, sawAttack = false, sawHit = false, sawMiss = false;
                var prior = simulation.Capture();
                for (int step = 0; step < 300 && spectator.Find("FPS Round Review") == null; step++)
                {
                    AdvanceSpectator(.25f);
                    var live = simulation.Capture();
                    float progress = (float)ReadRegionalCup(liveSpectator, "elapsed") / .25f;
                    bool continuous = prior.Round == live.Round && live.RoundTick == prior.RoundTick + 1 &&
                        live.RoundTick > 1 && live.LastRound?.Round != live.Round;
                    foreach (var observed in live.Players)
                    {
                        var direction = observed.DisplayFacing;
                        var anchor = spectator.Find($"Battlefield/Player {observed.Side + 1}-{observed.Slot + 1}");
                        var indicator = anchor.Find("Facing").GetComponent<Image>();
                        var body = anchor.Find("Body").GetComponent<Image>();
                        bool visible = observed.IsAlive && direction != Vector2.zero;
                        Require(indicator.gameObject.activeSelf == visible &&
                            (!visible || Vector2.Dot(indicator.rectTransform.anchoredPosition.normalized, direction.normalized) > .99f),
                            "The spectator must display the active player's facing direction.");
                        var token = indicator.transform.parent;
                        Require(token.GetComponent<Image>().raycastTarget == observed.IsAlive &&
                            token.Find("Number").gameObject.activeSelf == observed.IsAlive,
                            "Dead markers must hide their number and allow clicks through to living players.");
                        Require(indicator.sprite.name == "fps_player_view" && !indicator.raycastTarget &&
                            !body.raycastTarget && anchor.Find("Shadow").gameObject.activeSelf == observed.IsAlive &&
                            Mathf.Abs(Quaternion.Angle(token.Find("Number").localRotation, Quaternion.identity)) < .01f &&
                            (!visible || (Vector2.Dot(body.rectTransform.up, direction.normalized) > .99f &&
                                Mathf.Abs(body.rectTransform.rect.width - 41.32f) < .1f &&
                                Mathf.Abs(indicator.rectTransform.anchoredPosition.magnitude - 50.89f) < .1f)),
                            "CSGame must rotate the sprite and light together without turning the number or intercepting clicks.");
                        sawFacing |= visible;
                        var point = (RectTransform)anchor;
                        var previous = prior.Players[observed.Side * 5 + observed.Slot];
                        bool fighting = observed.IsAlive && observed.IsInCombat;
                        bool walking = continuous && observed.IsAlive && !fighting &&
                            (previous.X != observed.X || previous.Y != observed.Y);
                        var expected = walking ? Vector2.Lerp(Tile(previous), Tile(observed), progress) : Tile(observed);
                        var shift = point.anchoredPosition - expected;
                        Require(Mathf.Abs(shift.y) < .01f &&
                            (fighting ? shift.x >= -.01f && shift.x <= 3.29f : Mathf.Abs(shift.x) < .01f),
                            $"{anchor.name} tick {live.RoundTick}: expected {expected}, got {point.anchoredPosition} " +
                            $"(walk={walking}, progress={progress}, combat={fighting}).");
                        sawWalk |= walking;
                        sawCombatMotion |= fighting && shift.x > 1f;
                        sawCombatReturn |= previous.IsAlive && previous.IsInCombat && !fighting;
                    }
                    prior = live;
                    Require(actionLabel.gameObject.activeSelf == live.BombAction.HasValue,
                        "The C4 HUD must track the current simulation frame.");
                    if (live.BombAction is { } action)
                    {
                        int duration = action.Kind == LegacyFpsBombActionKind.Plant ? 3 :
                            live.Players[action.Side * 5 + action.Slot].HasDefuseKit ? 5 : 10;
                        Require(actionLabel.text.EndsWith($"{action.CompletedTicks * 100 / duration}%", StringComparison.Ordinal) &&
                            Mathf.Approximately(actionFill.rectTransform.localScale.x, action.CompletedTicks / (float)duration),
                            "The C4 bar and percentage must use the original 3/5/10 tick progress, before settlement.");
                    }
                    foreach (var shot in live.Events.Where(entry => entry.Kind == LegacyFpsMatchEventKind.Shot))
                    {
                        var line = mapEffects.Find($"Trajectory {shot.Side}-{shot.Slot}")?.GetComponent<Image>();
                        if (line == null || !line.gameObject.activeSelf)
                            continue;
                        bool defense = (shot.Side == 0) == live.FirstOnDefense;
                        Require(line.sprite.name == "trajectory" && !line.raycastTarget &&
                            line.color == (defense ? new Color(0f, .04827571f, 1f, 1f) : Color.red),
                            "The original reusable CT and T trajectory must use its shipped sprite and side tint.");
                        Require(shot.TargetX >= 0 && shot.TargetY >= 0 && line.rectTransform.sizeDelta.x > 0f,
                            "The displayed trajectory must come from the live shot’s real target coordinates.");
                        sawDefense |= defense;
                        sawAttack |= !defense;
                        sawHit |= shot.HitTarget;
                        sawMiss |= !shot.HitTarget;
                    }
                }
                Require(sawWalk, "Observe a real step between two consecutive map tiles.");
                Require(sawCombatMotion, "Observe playerCombat1 during a real gunfight.");
                Require(sawCombatReturn, "A marker leaving combat must return to its exact tile or walking path.");
                Require(sawDefense && sawAttack && sawHit && sawMiss,
                    "Real normal-speed play must show both trajectory colors and both shot outcomes.");
                yield return null;
                var review = spectator.Find("FPS Round Review");
                Require(review != null && simulation.Capture().Round == 1 && simulation.Rounds.Count == 1 &&
                    review.Find("GameScoreBoard/txt_round").GetComponent<Text>().text == "第1回合",
                    "Normal playback must stop on the completed round and display its original scorecard.");
                var round = simulation.Rounds[0];
                var matchSounds = spectator.Find("FPS Match Sounds");
                string winnerSound = (round.WinnerSide == 0) == round.FirstOnDefense ? "CT_WIN" : "T_WIN";
                var winVoice = matchSounds.Find(winnerSound)?.GetComponent<AudioSource>();
                var shotVoices = matchSounds.GetComponentsInChildren<AudioSource>()
                    .Where(voice => voice.name is "USP" or "Glock18" or "P250" or "Tec9" or "FN57" or "DesertEagle")
                    .ToArray();
                Require(winVoice?.clip != null && winVoice.clip.name == winnerSound && shotVoices.Length != 0 &&
                    shotVoices.All(voice => voice.clip != null && Mathf.Approximately(voice.volume, winVoice.volume * .1f)),
                    "Real first-round shots and the winning side must select the original audio and shot-volume multiplier at X1.");
                var p250Voice = matchSounds.Find("P250")?.GetComponent<AudioSource>();
                if (p250Voice != null)
                    Require(p250Voice.clip.name == "p90-1", "The published original maps P250 shots to its shared p90 clip.");
                Debug.Log($"FPS spectator played {shotVoices.Length} original first-round weapon sounds and {winnerSound} at X1.");
                var roundBackground = spectator.Find("FPS Round Background")?.GetComponent<RawImage>();
                Require(roundBackground?.texture is RenderTexture && !roundBackground.raycastTarget &&
                    roundBackground.transform.GetSiblingIndex() < review.GetSiblingIndex(),
                    "The original review must remain sharp and clickable above the blurred match HUD.");
                var blur = (RenderTexture)roundBackground.texture;
                var canvasSize = spectator.GetComponentInParent<Canvas>().rootCanvas.pixelRect.size;
                Require(blur.width == (int)canvasSize.x / 2 && blur.height == (int)canvasSize.y / 2,
                    "The original FastBlur must downsample the rendered spectator background by half.");
                var pixels = new Texture2D(blur.width, blur.height, TextureFormat.RGB24, false);
                var previousTarget = RenderTexture.active;
                try
                {
                    RenderTexture.active = blur;
                    pixels.ReadPixels(new Rect(0, 0, blur.width, blur.height), 0, 0);
                    Require(pixels.GetPixels32().Distinct().Take(64).Count() == 64,
                        "The capture camera must render the actual colorful FPS HUD under the review.");
                }
                finally
                {
                    RenderTexture.active = previousTarget;
                    Object.Destroy(pixels);
                }
                Debug.Log($"FPS round review rendered a {blur.width}x{blur.height} blurred spectator HUD with the original shader.");
                var teamLabels = review.Find("GameScoreBoard").GetComponentsInChildren<Text>(true);
                Require(teamLabels.Any(label => label.text == league.PlayerClub.Name) &&
                    teamLabels.Any(label => label.text == opponent.Name),
                    "The round review must show both actual club names on their original badges.");
                if (round.MvpSlot >= 0)
                    Require(review.Find("Mvp/Player/name").GetComponent<Text>().text ==
                        simulation.Capture().Players[round.WinnerSide * 5 + round.MvpSlot].Nickname,
                        "The original round MVP card must identify the earned player.");
                var winIcon = review.Find($"RoundHistory/Team{round.WinnerSide + 1}/Round 1").GetComponent<Image>();
                Require(winIcon.enabled && winIcon.sprite.name.StartsWith("win_", StringComparison.Ordinal) &&
                    review.Find("Score/TextMeshPro Text (2)/TextMeshPro Text team1 (2)").GetComponent<Text>().text ==
                    round.FirstStartingEquipment.ToString("F0", System.Globalization.CultureInfo.InvariantCulture),
                    "Round history and starting weapon value must come from the actual simulation.");
                var reviewNext = review.Find("Btn_Finish").GetComponent<Button>();
                var reviewPlan = review.Find("txt_roundDesc").GetComponent<Text>();
                var restoreAuto = review.Find("Restore Auto").GetComponent<Button>();
                Require(reviewPlan.text.Contains("第 2 回合 · 已安排") && reviewPlan.text.Contains("半强起") &&
                    reviewPlan.text.Contains("自动战术") &&
                    restoreAuto.gameObject.activeSelf && restoreAuto.IsInteractable() &&
                    reviewPlan.text.Contains(simulation.GetNextRoundTactic(0).Name) &&
                    review.Find("txt_tip").GetComponent<Text>().text == "点击空白处暂停倒计时" &&
                    review.Find("Score/TextMeshPro Text (2)").GetComponent<Text>().text == "开局人均装备价值",
                    "The review must separate the completed round's gear value from the upcoming manual plan.");
                Require(reviewNext.GetComponentInChildren<Text>().text == "开始下一局(5)" && !play.IsInteractable(),
                    "Opening the review must start its five-second timer and pause the match.");
                foreach (var viewStep in ValidateFpsInstantReplay(liveSpectator, review, simulation, PointerClick))
                    yield return viewStep;
                yield return null;
                PointerClick(review.Find("btn_pause").GetComponent<Button>());
                AdvanceSpectator(6f);
                Require(review.gameObject.activeSelf && simulation.Capture().Round == 1 &&
                    reviewNext.GetComponentInChildren<Text>().text == "开始下一局",
                    "Stopping automatic progression must hold the completed round.");
                const string historyPath = "FPS Round History/Rounds";
                yield return null;
                PointerClick(review.Find("Round history").GetComponent<Button>());
                var firstHistory = spectator.Find(historyPath);
                var historyRow = firstHistory.Find("Page/Round 1");
                Require(firstHistory.Find("Title").GetComponent<Text>().text == "回合记录" &&
                    historyRow.Find("First").GetComponent<Text>().text == firstFrame.FirstTactic &&
                    historyRow.Find("Score").GetComponent<Text>().text == $"{round.FirstScore}–{round.SecondScore}" &&
                    historyRow.GetComponent<Button>() == null && !reviewNext.IsInteractable(),
                    "The live record must use earned results, block continuation and never seek a running match.");
                int beforeFeed = simulation.ElapsedTicks;
                yield return null;
                PointerClick(firstHistory.Find("Page/Weapons").GetComponent<Button>());
                var gunFeed = firstHistory.Find("Gun Feed");
                Require(gunFeed.Find("Round").GetComponent<Text>().text == "捡枪与交枪" &&
                    gunFeed.Find("Hint").GetComponent<Text>().text.Contains("自定义采购") &&
                    simulation.ElapsedTicks == beforeFeed, "The Chinese gun log must explain the custom plan and keep the round frozen.");
                yield return null;
                PointerClick(gunFeed.Find("Rounds").GetComponent<Button>());
                var liveC4 = firstHistory.Find("Page/C4").GetComponent<Button>();
                if (liveC4.IsInteractable())
                {
                    yield return null;
                    PointerClick(liveC4);
                    var feed = firstHistory.Find("C4 Feed");
                    Require(feed.Find("Event 1/Watch/Text").GetComponent<Text>().text == "回看" &&
                        feed.Find("Event 1/Time").GetComponent<Text>().text.StartsWith("1 / ") &&
                        feed.Find("Event 1/Action").GetComponent<Text>().text == "开始安包",
                        "Live C4 history starts with a real attempt in a completed round.");
                    yield return null;
                    PointerClick(feed.Find("Event 1/Watch").GetComponent<Button>());
                    var c4Clip = ReadRegionalCup(liveSpectator, "instantReplay");
                    Require((int)ReadRegionalCup(c4Clip, "pinnedSide") == (round.FirstOnDefense ? 1 : 0) &&
                        (bool)ReadRegionalCup(c4Clip, "paused"), "The clip must pin the attacker for a plant attempt.");
                    yield return null;
                    PointerClick(View("FPS Instant Replay").Find("Btn_Finish").GetComponent<Button>());
                    Require(feed.gameObject.activeInHierarchy, "Returning must preserve the C4 page.");
                    AdvanceSpectator(6f);
                    yield return null;
                    PointerClick(feed.Find("Rounds").GetComponent<Button>());
                    Require(simulation.ElapsedTicks == beforeFeed && historyRow.gameObject.activeInHierarchy,
                        "Live C4 details must leave the round review frozen.");
                }
                else
                    Require(liveC4.GetComponentInChildren<Text>().text == "暂无 C4 记录" &&
                        round.Reason is not (LegacyFpsRoundReason.BombDefused or LegacyFpsRoundReason.BombExploded),
                        "An empty C4 history must be disabled and cannot hide a bomb win.");
                yield return null;
                PointerClick(historyRow.Find("Kills").GetComponent<Button>());
                var liveFeed = firstHistory.Find("Kill Feed");
                var liveKills = liveFeed.GetComponentsInChildren<Image>().Where(image => image.name == "Weapon icon").ToArray();
                Require(liveKills.Length > 0 && liveKills.Length == simulation.Capture().Players.Sum(player => player.Kills) &&
                    liveKills.All(image => image.sprite.name == image.transform.parent.Find("Weapon").GetComponent<Text>().text) &&
                    liveFeed.GetComponentsInChildren<Image>().Count(image => image.name == "Headshot" && image.sprite.name == "HeadBoom") ==
                        simulation.Capture().Players.Sum(player => player.HeadshotKills) &&
                    liveFeed.Find("Kill 1/Watch/Text").GetComponent<Text>().text == "回看交火" && !historyRow.gameObject.activeInHierarchy,
                    "Live kill details must reflect actual weapons and lethal headshots.");
                yield return null;
                PointerClick(liveFeed.Find("Kill 1/Victim").GetComponent<Button>());
                var victimClip = ReadRegionalCup(liveSpectator, "instantReplay");
                var clipFrames = (IReadOnlyList<LegacyFpsMatchFrame>)ReadRegionalCup(liveSpectator, "currentFrames");
                var killFrame = clipFrames.First(f => f.Events.Any(e => e.Kind == LegacyFpsMatchEventKind.Kill));
                var firstKill = killFrame.Events.First(e => e.Kind == LegacyFpsMatchEventKind.Kill);
                Require((int)ReadRegionalCup(victimClip, "pinnedSide") == firstKill.TargetSide &&
                    (int)ReadRegionalCup(victimClip, "pinnedSlot") == firstKill.TargetSlot &&
                    ((LegacyFpsMatchFrame)InvokeRegionalCup(victimClip, "CaptureFrame")).RoundTick == Math.Max(1, killFrame.RoundTick - 8),
                    "Clicking the victim must pause up to four game seconds before the kill and pin the correct player.");
                yield return null;
                PointerClick(View("FPS Instant Replay").Find("Btn_Finish").GetComponent<Button>());
                Require(liveFeed.gameObject.activeInHierarchy && !historyRow.gameObject.activeInHierarchy,
                    "Back must restore the same kill feed, not the round list.");
                AdvanceSpectator(6f);
                yield return null;
                PointerClick(liveFeed.Find("Rounds").GetComponent<Button>());
                Require(simulation.ElapsedTicks == beforeFeed && historyRow.gameObject.activeInHierarchy,
                    "Reading kills must preserve the frozen match and return to the same history page.");
                foreach (var inputFrame in ValidateLivePlayerFights(liveSpectator, spectator, firstHistory, simulation, firstKill, PointerClick))
                    yield return inputFrame;
                yield return null;
                PointerClick(historyRow.Find("Reuse").GetComponent<Button>());
                var reusedOpening = simulation.GetPendingNextRoundPlan(0);
                Require(reusedOpening?.BuyMode == LegacyFpsBuyMode.HalfForceBuy &&
                    reusedOpening.TacticId == (int)ReadRegionalCup(simulation, "CurrentFirstTeamTacticId") &&
                    reviewPlan.text.Contains(firstFrame.FirstTactic) && reviewNext.IsInteractable(),
                    "Reusing the opening tactic must keep the previously scheduled purchase and return to the review.");
                yield return null;
                PointerClick(restoreAuto);
                var automaticPlan = simulation.GetPendingNextRoundPlan(0);
                Require(automaticPlan?.BuyMode == LegacyFpsBuyMode.Auto && !automaticPlan.TacticId.HasValue &&
                    !restoreAuto.gameObject.activeSelf && reviewPlan.text.Contains("自动安排") &&
                    reviewPlan.text.Contains(simulation.GetNextRoundTactic(0).Name),
                    "Restoring automatic selection must release both manual choices and keep the review open.");
                yield return null;
                PointerClick(review.Find("Btn_Setting").GetComponent<Button>());
                yield return null;
                tactics = spectator.Find("FPS Round Tactics");
                var nextEconomy = tactics.Find(opponentEconomy).GetComponent<Text>();
                Require(nextEconomy.gameObject.activeInHierarchy && nextEconomy.text is "经济局" or "半强起" or "钢枪局" or "长枪局",
                    "The completed round must display the opponent's computed next-round purchase preset.");
                yield return null;
                PointerClick(tactics.Find("Btn_Back").GetComponent<Button>());
                Require(review.gameObject.activeSelf && simulation.Capture().Round == 1 &&
                    simulation.GetPendingNextRoundPlan(0) == automaticPlan && reviewPlan.text.Contains("自动安排"),
                    "Returning from tactics must restore the paused round review.");
                yield return null;

                yield return null;
                PointerClick(review.Find("Btn_Setting").GetComponent<Button>());
                yield return null;
                tactics = spectator.Find("FPS Round Tactics");
                var choiceList = tactics.Find("My_Tactic/Scroll View/Viewport/Content");
                var choice = choiceList.GetComponentsInChildren<Button>().First(button =>
                    button.name.StartsWith("Tactic ", StringComparison.Ordinal) &&
                    !button.transform.Find("select").gameObject.activeSelf);
                yield return null;
                PointerClick(choice);
                int chosenTactic = int.Parse(choice.name.Substring("Tactic ".Length));
                string chosenName = choice.transform.Find("Text").GetComponent<Text>().text;
                yield return null;
                PointerClick(tactics.Find("BuyTendency_Setting/Custom").GetComponent<Button>());
                yield return null;
                var equipment = spectator.Find("FPS Custom Equipment");
                var wallet = equipment.Find("Panel/Player/Player1/money/money").GetComponent<Text>();
                Require(!equipment.Find("Panel/Weapons/Toggles/TogglePrimary").GetComponent<Button>().interactable,
                    "Ordinary rounds should open on primary weapons.");
                yield return null;
                PointerClick(equipment.Find("Panel/Switcher/BtnStore").GetComponent<Button>());
                yield return null;
                Require(!equipment.Find("Panel/Store/Group/Toggle (1)").GetComponent<Button>().interactable,
                    "Ordinary rounds should select rifles in the store.");
                yield return null;
                PointerClick(equipment.Find("Panel/Store/Group/Toggle (3)").GetComponent<Button>());
                yield return null;
                var p250 = equipment.Find("Panel/Store/Scroll View/Viewport/Content/Store P250");
                int roundWallet = int.Parse(wallet.text.Substring(1));
                ExecuteEvents.Execute(p250.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
                    ExecuteEvents.pointerClickHandler);
                Require(int.Parse(wallet.text.Substring(1)) == roundWallet - 300 &&
                    equipment.Find("Panel/Player/Player1/Other/Secondary/Weapon").GetComponent<Image>().sprite.name == "P250" &&
                    simulation.Rounds.Count == 1,
                    "The original buy prefab must update the chosen player's planned loadout and wallet while the match is frozen.");
                int secondBudget = simulation.Capture().Players[1].Money;
                yield return null;
                PointerClick(equipment.Find("Panel/Review orders").GetComponent<Button>());
                yield return null;
                const string sheet = "Purchase review/Orders/";
                yield return null;
                PointerClick(equipment.Find(sheet + "Change buyer 0").GetComponent<Button>());
                yield return null;
                PointerClick(equipment.Find(sheet + "Pay 1").GetComponent<Button>());
                yield return null;
                Require(wallet.text == $"${roundWallet}" &&
                    equipment.Find("Panel/Player/Player2/money/money").GetComponent<Text>().text == $"${secondBudget - 300}" &&
                    simulation.Capture().Players[1].Money == secondBudget,
                    "Moving a settled-round charge must leave the real balances untouched.");
                yield return null;
                PointerClick(equipment.Find(sheet + "Back").GetComponent<Button>());
                yield return null;
                PointerClick(equipment.Find("Panel/BtnConfirm").GetComponent<Button>());
                int frozenTick = simulation.ElapsedTicks;
                yield return null;
                PointerClick(tactics.Find(opponentList).GetComponentsInChildren<Button>()[0]);
                yield return null;
                var settledComparison = spectator.Find("FPS Tactic Comparison");
                Require(settledComparison.Find("TacticScroll View 2/Viewport/Content").Cast<Transform>()
                    .First(row => row.gameObject.activeSelf).Find("Text").GetComponent<Text>().text
                    .StartsWith("对手 · ", StringComparison.Ordinal), "The settled comparison must mark the inspected opponent.");
                yield return null;
                PointerClick(settledComparison.Find($"TacticScroll View 1/Viewport/Content/Tactic {chosenTactic}").GetComponent<Button>());
                yield return null;
                Require(tactics.Find("Btn_Back/Text").GetComponent<Text>().text == "保存并返回" &&
                    tactics.Find("Discard Changes/Text").GetComponent<Text>().text == "放弃修改",
                    "Saving to review and discarding edits must be distinct actions.");
                yield return null;
                PointerClick(tactics.Find("Btn_Back").GetComponent<Button>());
                var savedPlan = simulation.GetPendingNextRoundPlan(0);
                AdvanceSpectator(6f);
                Require(savedPlan?.TacticId == chosenTactic && savedPlan.BuyMode == LegacyFpsBuyMode.Custom &&
                    savedPlan.Equipment.Single(row => row.purchase).from == 1 && savedPlan.Equipment.Single(row => row.purchase).to == 0 &&
                    simulation.ElapsedTicks == frozenTick && simulation.Capture().Players[0].Money == roundWallet &&
                    review.gameObject.activeSelf && reviewPlan.text.Contains(chosenName) &&
                    reviewPlan.text.Contains("已安排") && reviewPlan.text.Contains("全队预计花费 $300") &&
                    review.Find("txt_tip").GetComponent<Text>().text == "倒计时已暂停",
                    "Saving a custom plan must leave the review paused and the live wallet untouched.");
                yield return null;
                PointerClick(review.Find("Watch round").GetComponent<Button>());
                yield return null;
                PointerClick(View("FPS Instant Replay").Find("Btn_Finish").GetComponent<Button>());
                Require(simulation.GetPendingNextRoundPlan(0) == savedPlan && simulation.ElapsedTicks == frozenTick &&
                    reviewPlan.text.Contains("全队预计花费 $300"), "Watching must preserve the confirmed equipment order.");
                yield return null;
                PlayerPrefs.SetInt(languageKey, 1);
                yield return null;
                PointerClick(review.Find("Btn_Setting").GetComponent<Button>());
                yield return null;
                tactics = spectator.Find("FPS Round Tactics");
                equipment = spectator.Find("FPS Custom Equipment");
                Require(!tactics.gameObject.activeSelf && equipment.gameObject.activeInHierarchy &&
                    !equipment.Find("Panel/Store/Group/Toggle (3)").GetComponent<Button>().interactable &&
                    equipment.Find("Panel/Player/Player2/money/money").GetComponent<Text>().text == $"${secondBudget - 300}" &&
                    simulation.GetPendingNextRoundPlan(0) == savedPlan && simulation.ElapsedTicks == frozenTick,
                    "Reopen the saved shop, pistol filter and balances directly from the review.");
                PointerClick(equipment.Find("Panel/Back to tactics").GetComponent<Button>());
                yield return null;
                Require(tactics.Find("Btn_Back/Text").GetComponent<Text>().text == "Save and return" &&
                    tactics.Find("Discard Changes/Text").GetComponent<Text>().text == "Discard changes" &&
                    tactics.Find("BuyTendency_Setting/Custom/Label").GetComponent<Text>().text == "Edit plan" &&
                    tactics.Find("Plan Preview").GetComponent<Text>().text.Contains("Planned team spend $300"),
                    "Reopening the review must restore the planned custom order and localized choices.");
                yield return null;
                PointerClick(tactics.Find("BuyTendency_Setting/Custom").GetComponent<Button>());
                yield return null;
                equipment = spectator.Find("FPS Custom Equipment");
                PointerClick(equipment.Find("Panel/Switcher/BtnWeapon").GetComponent<Button>());
                yield return null;
                ExecuteEvents.Execute(equipment.Find("Panel/Player/Player1/Other/Secondary/Weapon").gameObject,
                    new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right },
                    ExecuteEvents.pointerClickHandler);
                Require(equipment.Find("Panel/BtnConfirm/Text").GetComponent<Text>().text == "Review costs" &&
                    equipment.Find("Panel/Back to tactics/Text").GetComponent<Text>().text == "Back to tactics",
                    "An unassigned purchase must lead to review, not silently accept the cost.");
                yield return null;
                PointerClick(equipment.Find("Panel/BtnConfirm").GetComponent<Button>());
                var unassigned = equipment.Find("Purchase review/Orders");
                Require(unassigned.Find("Warning").GetComponent<Text>().text.Contains("Unassigned purchases cost $300") &&
                    unassigned.Find("Buyer 0").GetComponent<Text>().text ==
                        equipment.Find("Panel/Player/Player2/name/nickName").GetComponent<Text>().text &&
                    unassigned.Find("Owner 0").GetComponent<Text>().text == "Unassigned" &&
                    unassigned.Find("Accept/Text").GetComponent<Text>().text == "Accept $300 in unassigned costs",
                    "An English review must distinguish unassigning from cancelling a paid order.");
                yield return null;
                Require(unassigned.Find("Back/Text").GetComponent<Text>().text == "Back to inventory",
                    "The review must return to the panel that opened it.");
                yield return null;
                PointerClick(unassigned.Find("Accept").GetComponent<Button>());
                // A surviving player may also have displaced their only carried gun.
                var checkGuns = equipment.Find("Equipment confirmation/Animation");
                if (checkGuns != null)
                {
                    Require(checkGuns.Find("title").GetComponent<Text>().text == "Check weapon assignments",
                        "The weapon check must follow the unassigned cost decision.");
                    yield return null;
                    PointerClick(checkGuns.Find("btn/Accept").GetComponent<Button>());
                }
                Require(tactics.Find("Plan Preview").GetComponent<Text>().text.Contains("includes $300 unassigned") &&
                    simulation.GetPendingNextRoundPlan(0) == savedPlan && savedPlan.Equipment.Single(row => row.purchase).to == 0,
                    "Keeping the paid order must change only the editable copy before saving.");
                yield return null;
                PointerClick(tactics.Find("BuyTendency_Setting/Custom").GetComponent<Button>());
                yield return null;
                equipment = spectator.Find("FPS Custom Equipment");
                yield return null;
                PointerClick(equipment.Find("Panel/Weapons/Toggles/ToggleSecondary").GetComponent<Button>());
                yield return null;
                PointerClick(equipment.Find("Panel/BtnReset").GetComponent<Button>());
                yield return null;
                var resetBox = equipment.Find("Equipment confirmation/Animation");
                Require(resetBox.Find("title").GetComponent<Text>().text == "Reset orders" &&
                    resetBox.Find("btn/Cancel/Text").GetComponent<Text>().text == "Back to editing",
                    "Reset needs an explicit choice in the current language.");
                yield return null;
                PointerClick(resetBox.Find("btn/Cancel").GetComponent<Button>());
                Require(!equipment.Find("Panel/Weapons/Toggles/ToggleSecondary").GetComponent<Button>().interactable &&
                    equipment.Find("Panel/Player/Player1/money/money").GetComponent<Text>().text == $"${roundWallet}" &&
                    equipment.Find("Panel/Player/Player2/money/money").GetComponent<Text>().text == $"${secondBudget - 300}" &&
                    simulation.GetPendingNextRoundPlan(0) == savedPlan,
                    "Cancelling reset must keep the filter, draft balance and saved order.");
                yield return null;
                PointerClick(equipment.Find("Panel/BtnReset").GetComponent<Button>());
                yield return null;
                PointerClick(equipment.Find("Equipment confirmation/Animation/btn/Accept").GetComponent<Button>());
                Require(equipment.Find("Panel/Weapons").gameObject.activeInHierarchy &&
                    equipment.Find("Panel/BtnConfirm/Text").GetComponent<Text>().text == "Use orders" &&
                    !equipment.Find("Panel/Weapons/Toggles/TogglePrimary").GetComponent<Button>().interactable &&
                    equipment.Find("Panel/Player/Player2/money/money").GetComponent<Text>().text == $"${secondBudget}" &&
                    equipment.Find("Panel/Player/Player1/money/money").GetComponent<Text>().text == $"${roundWallet}",
                    "Reset must keep inventory open, restore its ordinary-round filter and refund the draft.");
                yield return null;
                PointerClick(equipment.Find("Panel/Back to tactics").GetComponent<Button>());
                yield return null;
                var discardShop = equipment.Find("Equipment confirmation/Animation");
                Require(discardShop.Find("btn/Accept/Text").GetComponent<Text>().text == "Discard and return" &&
                    discardShop.Find("btn/Cancel/Text").GetComponent<Text>().text == "Back to editing",
                    "Distinguish discarding the shop edits from resetting all orders.");
                yield return null;
                PointerClick(discardShop.Find("btn/Accept").GetComponent<Button>());
                yield return null;
                Require(tactics.gameObject.activeInHierarchy &&
                    tactics.Find("Plan Preview").GetComponent<Text>().text.Contains("includes $300 unassigned") &&
                    simulation.GetPendingNextRoundPlan(0) == savedPlan && savedPlan.Equipment.Single(row => row.purchase).to == 0,
                    "Discard reset back to the local unassigned order, not the earlier saved assignment.");
                yield return null;
                PointerClick(tactics.Find("BuyTendency_Setting/Custom").GetComponent<Button>());
                yield return null;
                equipment = spectator.Find("FPS Custom Equipment");
                Require(equipment.Find("Panel/Review orders/Text").GetComponent<Text>().text.Contains("$300 unassigned") &&
                    equipment.Find("Panel/Player/Player2/money/money").GetComponent<Text>().text == $"${secondBudget - 300}",
                    "Reopening the shop must recover the unassigned purchase with its actual buyer.");
                yield return null;
                PointerClick(equipment.Find("Panel/BtnReset").GetComponent<Button>());
                yield return null;
                PointerClick(equipment.Find("Equipment confirmation/Animation/btn/Accept").GetComponent<Button>());
                yield return null;
                PointerClick(equipment.Find("Panel/BtnConfirm").GetComponent<Button>());
                Require(tactics.Find("Plan Preview").GetComponent<Text>().text.Contains("Planned team spend $0"),
                    "Resetting a reopened list must change the draft only.");
                yield return null;
                PointerClick(tactics.Find("Discard Changes").GetComponent<Button>());
                Require(simulation.GetPendingNextRoundPlan(0) == savedPlan && reviewPlan.text.Contains("Scheduled") &&
                    reviewPlan.text.Contains("Planned team spend $300") && simulation.ElapsedTicks == frozenTick,
                    "Discard must preserve the previous order, cost and clock.");
                yield return null;
                PlayerPrefs.SetInt(languageKey, 0);
                yield return null;
                PointerClick(review.Find("Btn_Setting").GetComponent<Button>());
                yield return null;
                equipment = spectator.Find("FPS Custom Equipment");
                Require(!equipment.Find("Panel/Store/Group/Toggle (3)").GetComponent<Button>().interactable &&
                    equipment.Find("Panel/Player/Player2/money/money").GetComponent<Text>().text == $"${secondBudget - 300}",
                    "Discarding the reset must preserve the saved shop filter and gift.");
                PointerClick(equipment.Find("Panel/Back to tactics").GetComponent<Button>());
                yield return null;
                tactics = spectator.Find("FPS Round Tactics");
                yield return null;
                PointerClick(tactics.Find("Btn_Back").GetComponent<Button>());
                Require(simulation.GetPendingNextRoundPlan(0) == savedPlan && simulation.TacticCommands.Count == 5 &&
                    reviewPlan.text.Contains("全队预计花费 $300"),
                    "Saving an unchanged custom plan must not append a duplicate command.");
                yield return null;
                PointerClick(review.Find("Btn_Setting").GetComponent<Button>());
                yield return null;
                PointerClick(spectator.Find("FPS Custom Equipment/Panel/Back to tactics").GetComponent<Button>());
                yield return null;
                tactics = spectator.Find("FPS Round Tactics");
                yield return null;
                PointerClick(tactics.Find("BuyTendency_Setting/ECO").GetComponent<Button>());
                Require(tactics.Find("Plan Preview").GetComponent<Text>().text.Contains("保存后将替换自定义清单") &&
                    tactics.Find("BuyTendency_Setting/Custom/Label").GetComponent<Text>().text == "取回清单" &&
                    simulation.GetPendingNextRoundPlan(0) == savedPlan, "Changing the preset must warn before the order is replaced.");
                yield return null;
                PointerClick(tactics.Find("Btn_Finish").GetComponent<Button>());
                Require(!tactics.gameObject.activeSelf && !review.gameObject.activeSelf &&
                    !roundBackground.gameObject.activeSelf && play.IsInteractable(),
                    "Confirming next-round tactics must dismiss the review and restore playback.");
                AdvanceSpectator(.25f);
                var secondFrame = simulation.Capture();
                Require(secondFrame.Round == 2 && secondFrame.FirstTactic == chosenName &&
                    secondFrame.Events.Single(entry => entry.Kind == LegacyFpsMatchEventKind.TacticApplied && entry.Side == 0)
                        .Plan.BuyMode == LegacyFpsBuyMode.Eco && simulation.GetPendingNextRoundPlan(0) == null,
                    "Only the last plan at the frozen tick may take effect in round two.");
                yield return null;
                for (int step = 0; step < 50 && spectator.Find("FPS Round Review") == null; step++)
                    AdvanceSpectator(3f);
                var autoReview = spectator.Find("FPS Round Review");
                Require(autoReview != null && simulation.Rounds.Count == 2,
                    "The following round must stop for its own review.");
                AdvanceSpectator(5f);
                Require(!autoReview.gameObject.activeSelf && simulation.Rounds.Count == 2,
                    "The five-second review should continue automatically without advancing two rounds at once.");
                yield return null;
                AdvanceSpectator(.25f);
                int beforeQueue = simulation.TacticCommands.Count;
                var queueLabel = tacticButton.transform.Find("Text").GetComponent<Text>();
                foreach (bool queue in new[] { true, false, true })
                {
                    yield return null;
                    PointerClick(tacticButton);
                    yield return null;
                    tactics = spectator.Find("FPS Round Tactics");
                    Require(tactics.Find("BuyTendency_Setting/Custom/Label").GetComponent<Text>().text ==
                        (queue ? "预约采购" : "取消预约"), "Reopening tactics must restore the reservation.");
                    yield return null;
                    PointerClick(tactics.Find("BuyTendency_Setting/Custom").GetComponent<Button>());
                    yield return null;
                    PointerClick(tactics.Find("Btn_Finish").GetComponent<Button>());
                    Require(queueLabel.text == (queue ? "已预约采购" : "战术暂停") &&
                        queuedHint.gameObject.activeSelf == queue && (!queue || queuedHint.text.Contains("第 4 回合")) &&
                        simulation.TacticCommands.Count == beforeQueue && simulation.GetPendingNextRoundPlan(0) == null,
                        "A shop reservation alone must not force a tactic or change the replay.");
                    yield return null;
                }
                for (int step = 0; step < 60 && spectator.Find("FPS Round Review") == null; step++)
                    AdvanceSpectator(3f);
                yield return null;
                var queuedShop = spectator.Find("FPS Custom Equipment");
                int settledTick = simulation.ElapsedTicks;
                AdvanceSpectator(6f);
                Require(queuedShop != null && queuedShop.gameObject.activeInHierarchy && queueLabel.text == "战术暂停" &&
                    !queuedHint.gameObject.activeSelf &&
                    simulation.ElapsedTicks == settledTick && simulation.Rounds.Count == 3 && !play.IsInteractable(),
                    "The settled shop must consume the reservation and suspend the review countdown.");
                var settledBuyer = simulation.Capture().Players.Single(player => player.Side == 0 && player.Slot == 0);
                Require(queuedShop.Find("Panel/Player/Player1/money/money").GetComponent<Text>().text == "$" + settledBuyer.Money,
                    "The reservation must open with the post-round wallet.");
                yield return null;
                PointerClick(queuedShop.Find("Panel/Back to tactics").GetComponent<Button>());
                yield return null;
                tactics = spectator.Find("FPS Round Tactics");
                Require(tactics.gameObject.activeInHierarchy && spectator.Find("FPS Custom Equipment") == null &&
                    !tactics.Find("BuyTendency_Setting/Auto").GetComponent<Button>().interactable &&
                    tactics.Find("BuyTendency_Setting/Custom/Label").GetComponent<Text>().text == "自定义" &&
                    simulation.TacticCommands.Count == beforeQueue && simulation.ElapsedTicks == settledTick,
                    "Leaving an untouched reservation must not create custom orders or resume the round.");
                yield return null;
                PointerClick(tactics.Find("BuyTendency_Setting/Custom").GetComponent<Button>());
                yield return null;
                queuedShop = spectator.Find("FPS Custom Equipment");
                yield return null;
                PointerClick(queuedShop.Find("Panel/BtnConfirm").GetComponent<Button>());
                yield return null;
                PointerClick(spectator.Find("FPS Round Tactics/Discard Changes").GetComponent<Button>());
                yield return null;
                Require(simulation.TacticCommands.Count == beforeQueue && simulation.GetPendingNextRoundPlan(0) == null,
                    "Discarding the reserved draft must leave the next round automatic.");
                var thirdReview = spectator.Find("FPS Round Review");
                Require(thirdReview != null && simulation.Rounds.Count == 3, "Round three must have a review.");
                int reuseTick = simulation.ElapsedTicks;
                PlayerPrefs.SetInt(languageKey, 1);
                yield return null;
                PointerClick(thirdReview.Find("Round history").GetComponent<Button>());
                var roundTwo = spectator.Find(historyPath + "/Page/Round 2");
                yield return null;
                PointerClick(roundTwo.Find("Watch").GetComponent<Button>());
                for (int step = 0; step < 10 && View("FPS Instant Replay") == null; step++)
                    AdvanceSpectator(.1f);
                var earlier = View("FPS Instant Replay");
                var earlierViewer = ReadRegionalCup(liveSpectator, "instantReplay");
                Require(earlier != null && earlier.Find("Btn_Setting/Text").GetComponent<Text>().text == "Restart round" &&
                    earlier.Find("Btn_Finish/txt_timer").GetComponent<Text>().text == "Back" &&
                    earlier.Find("Reuse round tactic/Text").GetComponent<Text>().text == "Reuse in round 4\n" + chosenName &&
                    earlier.Find("GameController/txt_timer").GetComponent<Text>().text.StartsWith("Replay R2") &&
                    ((LegacyFpsMatchFrame)InvokeRegionalCup(earlierViewer, "CaptureFrame")).Events.Single(e =>
                        e.Kind == LegacyFpsMatchEventKind.TacticApplied && e.Side == 0).Plan.BuyMode == LegacyFpsBuyMode.Eco,
                    "An older clip must reconstruct the last order at the boundary, including the final purchase.");
                AdvanceSpectator(6f);
                Require(simulation.ElapsedTicks == reuseTick && simulation.TacticCommands.Count == beforeQueue,
                    "Watching an older round must not commit the tactic.");
                PlayerPrefs.SetInt(languageKey, 0);
                yield return null;
                PointerClick(earlier.Find("Reuse round tactic").GetComponent<Button>());
                AdvanceSpectator(6f);
                Require(thirdReview.gameObject.activeInHierarchy && spectator.Find(historyPath) == null &&
                    simulation.ElapsedTicks == reuseTick && simulation.GetPendingNextRoundPlan(0)?.TacticId == chosenTactic,
                    "Consulting an earlier round must pause the timer and schedule its actual tactic.");
                foreach (var (sourceRound, discardBuy) in new[] { (2, true), (2, false), (3, false) })
                {
                    yield return null;
                    PointerClick(thirdReview.Find("Round history").GetComponent<Button>());
                    var historyView = spectator.Find(historyPath);
                    yield return null;
                    PointerClick(historyView.Find("Page/Toggle plans").GetComponent<Button>());
                    var planPage = historyView.Find("Page");
                    Require(planPage.Find("Round 1/Preview buy") == null &&
                        planPage.Find("Round 1/First buy").GetComponent<Text>().text == "自定义" &&
                        planPage.Find("Round 2/Preview buy/Text").GetComponent<Text>().text == "预览 · 经济局" &&
                        planPage.Find("Round 3/First").GetComponent<Text>().text.StartsWith("自动战术", StringComparison.Ordinal),
                        "Only the final buy preset can be reused. A custom receipt is not a portable loadout.");
                    var beforePreview = simulation.GetPendingNextRoundPlan(0);
                    yield return null;
                    PointerClick(planPage.Find($"Round {sourceRound}/Preview buy").GetComponent<Button>());
                    yield return null;
                    tactics = spectator.Find("FPS Round Tactics");
                    Require(simulation.ElapsedTicks == reuseTick && simulation.GetPendingNextRoundPlan(0) == beforePreview &&
                        tactics.Find("Plan Preview").GetComponent<Text>().text.Contains("指定战术 · " + chosenName) &&
                        tactics.Find("Plan Preview").GetComponent<Text>().text.Contains($"沿用第 {sourceRound} 回合采购预设") &&
                        !tactics.Find(sourceRound == 2 ? "BuyTendency_Setting/ECO" : "BuyTendency_Setting/Auto").GetComponent<Button>().interactable,
                        "Loading a historical preset must change only the draft buy selection.");
                    yield return null;
                    PointerClick(tactics.Find(discardBuy ? "Discard Changes" : "Btn_Back").GetComponent<Button>());
                    yield return null;
                    var fourth = simulation.GetPendingNextRoundPlan(0);
                    Require(thirdReview.gameObject.activeInHierarchy && fourth.TacticId == chosenTactic &&
                        (discardBuy ? fourth == beforePreview : fourth.BuyMode == (sourceRound == 2 ? LegacyFpsBuyMode.Eco : LegacyFpsBuyMode.Auto)),
                        "Discard or save the buy preset without losing the previously reused tactic.");
                }
                yield return null;
                PointerClick(thirdReview.Find("Btn_Finish").GetComponent<Button>());
                AdvanceSpectator(.25f);
                Require(simulation.Capture().Round == 4 && simulation.Capture().FirstTactic == chosenName &&
                    simulation.GetPendingNextRoundPlan(0) == null, "Round four must execute the reused round two tactic.");
                Click(speed);
                Require(matchSounds.GetComponentsInChildren<AudioSource>().All(voice => !voice.isPlaying),
                    "Accelerated playback must stop match sounds.");
                var beforeDevelopment = PlayerMembers(league).ToDictionary(member => member.Id);
                PlayerPrefs.SetInt(languageKey, 1);
                Click(spectator.Find("Btn_Finish").GetComponent<Button>());
                var finishPanel = spectator.Find("UIFinishMatch");
                Require(finishPanel != null && finishPanel.Find("GameBoard/txt_hintInfo").GetComponent<Text>().text.StartsWith("Tip: ") &&
                    finishPanel.GetComponentsInChildren<Text>(true).Any(label => label.text == "Simulating match …"),
                    "The FPS finish panel must use the selected language for both the heading and tip.");
                PlayerPrefs.SetInt(languageKey, 0);
                deadline = Time.realtimeSinceStartup + 15;
                while (View("FPS Match Result") == null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                var result = league.GetFpsMatchResult(fixture);
                var page = View("FPS Match Result");
                Require(page != null && result != null && result.PlayerRounds != result.OpponentRounds &&
                    page.Find("Score1").GetComponent<Text>().text == result.PlayerRounds.ToString(),
                    "Skipping must complete the same live simulation, persist its round score and show the original result.");
                ValidateFpsDevelopment(league, result, beforeDevelopment);
                yield return null;
                var rivalLink = page.Find("Common/Statistics/clubicon2/name").GetComponent<Button>();
                PointerClick(rivalLink);
                yield return null;
                var reportTeam = View("FPS Report Team");
                Require(reportTeam != null && !page.gameObject.activeSelf &&
                    reportTeam.GetComponentsInChildren<Button>().Single(b => b.name == "Team Member 0")
                        .transform.Find("person/nickname").GetComponent<Text>().text ==
                        league.GetFpsLineups(fixture).Opponent[0].Draft.PlayerIdentity.Nickname,
                    "Open the opposing roster from the live FPS scorecard.");
                page.Find("Btn_Finish").GetComponent<Button>().onClick.Invoke();
                Require(reportTeam.gameObject.activeInHierarchy && !page.gameObject.activeSelf,
                    "A stale finish event must not dismiss a report under the team page.");
                PointerClick(reportTeam.GetComponentsInChildren<Button>().Single(b => b.name == "Close Team Home"));
                yield return null;
                Require(reportTeam == null && page.gameObject.activeInHierarchy &&
                    EventSystem.current.currentSelectedGameObject == rivalLink.gameObject &&
                    league.GetFpsMatchResult(fixture) == result, "Restore the same live result and selected team.");
                PointerClick(page.Find("FPS Map Development").GetComponent<Button>());
                var growthPanel = page.Find("FPS Growth Panel");
                Require(growthPanel.gameObject.activeInHierarchy && growthPanel.Find("Apply FPS Lineup") == null &&
                    result.Development.Count == 5 && result.Development.All(change =>
                        growthPanel.Find($"Growth {change.MemberId}").GetComponent<Text>().text.Contains(
                            $"{change.EnduranceBefore} → {change.EnduranceAfter}")),
                    "A completed BO1 shows every starter's stamina and has no next-map substitution.");
                yield return null;
                PointerClick(growthPanel.Find("Close FPS Growth").GetComponent<Button>());
                var roundCommands = result.Replay.Commands.Where(item => item.Round == 2).ToArray();
                var instruction = roundCommands.Last();
                var fourthPlans = result.Replay.Commands.Where(item => item.Round == 4).ToArray();
                Require(fourthPlans.All(command => command.TacticId == chosenTactic && command.Tick == reuseTick) &&
                    fourthPlans.Select(command => command.BuyMode).SequenceEqual(new[] {
                        LegacyFpsBuyMode.Auto, LegacyFpsBuyMode.Eco, LegacyFpsBuyMode.Auto }) &&
                    roundCommands.Length == 5 && roundCommands[0].Tick == pausedTick &&
                    roundCommands[0].BuyMode == LegacyFpsBuyMode.HalfForceBuy && roundCommands[1].TacticId == reusedOpening.TacticId &&
                    roundCommands[1].BuyMode == LegacyFpsBuyMode.HalfForceBuy && !roundCommands[2].TacticId.HasValue &&
                    roundCommands[2].BuyMode == LegacyFpsBuyMode.Auto && roundCommands[3].BuyMode == LegacyFpsBuyMode.Custom &&
                    roundCommands.Skip(1).All(command => command.Tick == frozenTick) &&
                    result.MapId == picked.MapId && instruction.TacticId == chosenTactic &&
                    instruction.BuyMode == LegacyFpsBuyMode.Eco &&
                    result.Replay.Input.IncludesKnifeRound && result.Replay.Input.FirstOnDefense == chosenCt &&
                    result.Replay.Commands.Single(item => item.Round == 1).BuyMode == LegacyFpsBuyMode.Custom,
                    "The result must archive the map, original pistol-round purchase and the actual next-round tactic.");
                PlayerPrefs.SetInt(languageKey, 1);
                yield return null;
                PointerClick(page.Find("Watch FPS Replay").GetComponent<Button>());
                yield return null;
                var replay = View("FPS Replay");
                Require(replay != null && !page.gameObject.activeSelf &&
                    replay.Find("Btn_Setting/Text").GetComponent<Text>().text == "Round history" &&
                    replay.Find("Btn_Finish/txt_timer").GetComponent<Text>().text == "Exit replay",
                    "Replay must reuse the selected map HUD and expose only playback controls.");
                var replaySounds = replay.Find("FPS Match Sounds");
                var replayEffects = replay.Find("Battlefield/FPS Map Effects");
                var replaySpectator = ReadRegionalCup(home, "fpsSpectator");
                Click(replay.Find("Player 2-1").GetComponent<Button>());
                ValidateFpsRosterFocus(replay, ReplayFrame(), true, PointerClick);
                Require(sawFacing && replay.Find("Battlefield/Player 1-1/Facing").GetComponent<Image>().sprite.name == "fps_player_view",
                    "Both the completed live match and its replay must present the V7 facing indicators.");
                LegacyFpsMatchFrame ReplayFrame() =>
                    (LegacyFpsMatchFrame)InvokeRegionalCup(replaySpectator, "CaptureFrame");
                Transform OpenRecords(Transform hud)
                {
                    var viewer = ReadRegionalCup(home, "fpsSpectator");
                    var visible = (LegacyOpeningFpsReplayPlayback)ReadRegionalCup(viewer, "playback");
                    int before = visible.ElapsedTicks;
                    PointerClick(hud.Find("Btn_Setting").GetComponent<Button>());
                    var records = hud.Find(historyPath);
                    for (int step = 0; step < 120 && records.Find("Page") == null; step++)
                        InvokeRegionalCup(viewer, "Advance", .25f);
                    Require(records.Find("Page") != null && visible.ElapsedTicks == before &&
                        (bool)ReadRegionalCup(viewer, "paused") && !hud.Find("Btn_Finish").GetComponent<Button>().IsInteractable(),
                        "Checking the score and building the index must leave the visible replay frozen.");
                    return records;
                }
                void AdvanceToEffect()
                {
                    bool HasTrajectory() => replayEffects.GetComponentsInChildren<Image>()
                        .Any(image => image.isActiveAndEnabled && image.sprite.name == "trajectory");
                    for (int tick = 0; tick < 160 && !HasTrajectory(); tick++)
                        InvokeRegionalCup(replaySpectator, "Advance", .25f);
                    Require(HasTrajectory() && replaySounds.GetComponentsInChildren<AudioSource>().Any(voice => voice.clip != null),
                        "Normal replay playback must show the recorded trajectory with its audio clip.");
                }
                // Let the replay controls finish layout first. The observer still plays while we yield,
                // so sample both pools on the same frame as the seek, with a trajectory on screen.
                yield return null;
                AdvanceToEffect();
                int soundsBeforeSeek = replaySounds.childCount, effectsBeforeSeek = replayEffects.childCount;
                PointerClick(replay.Find("GameController/Btn_NextRound").GetComponent<Button>());
                deadline = Time.realtimeSinceStartup + 5;
                while (ReplayFrame().Round < instruction.Round && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Require(ReplayFrame().Round == instruction.Round && ReplayFrame().FirstTactic == chosenName,
                    "Seeking to the next round must reproduce the recorded tactic.");
                Require(replaySounds.childCount == soundsBeforeSeek && replayEffects.childCount == effectsBeforeSeek,
                    $"Seek created voices or effects ({soundsBeforeSeek}/{effectsBeforeSeek} to " +
                    $"{replaySounds.childCount}/{replayEffects.childCount}).");
                Require(replaySounds.GetComponentsInChildren<AudioSource>().All(voice => !voice.isPlaying),
                    "Seeking through older frames must silence all replay voices.");
                Require(!replayEffects.GetComponentsInChildren<Graphic>().Any(graphic => graphic.isActiveAndEnabled),
                    "Seeking through older frames must clear all map effects.");
                yield return null;
                PointerClick(replay.Find("GameController/Btn_LastRound").GetComponent<Button>());
                Require(ReplayFrame().Round == 1 && ReplayFrame().RoundTick == 1 &&
                    ReplayFrame().Players[0].RoundSpend == firstFrame.Players[0].RoundSpend &&
                    replay.Find("Player 1-1/stat/M/View purchases").gameObject.activeInHierarchy,
                    "Previous must apply the same opening order and receipt as a direct jump to round one.");
                Click(replay.Find("GameController/Btn_Play").GetComponent<Button>());
                AdvanceToEffect();
                InvokeRegionalCup(ReadRegionalCup(replaySpectator, "mapEffects"), "Advance", .05f);
                Require(replayEffects.GetComponentsInChildren<Image>().Length == 0,
                    "The original 0.05-second trajectory must expire after the shot.");
                ValidateFpsExplosionTexture(replaySpectator, replayEffects, result.Replay.Input);
                yield return null;
                var replayHistory = OpenRecords(replay);
                Require(replayHistory.Find("Title").GetComponent<Text>().text == "Round history" &&
                    !replayHistory.Find("Page/Player fights").GetComponent<Button>().IsInteractable() &&
                    replayHistory.Find("Page/Round 2/First").GetComponent<Text>().text == chosenName &&
                    replayHistory.Find("Page/Round 2/Reuse") == null &&
                    replayHistory.Find("Page/Round 4/First").GetComponent<Text>().text == chosenName &&
                    replayHistory.Find("Page/Round 1/First gear").GetComponent<Text>().text ==
                        (round.FirstOnDefense ? "CT" : "T") + " · $" + round.FirstStartingEquipment.ToString("F0",
                            System.Globalization.CultureInfo.InvariantCulture),
                    "The read-only replay must reproduce the opening gear and both uses of the same tactic.");
                yield return null;
                PointerClick(replayHistory.Find("Page/Toggle plans").GetComponent<Button>());
                Require(replayHistory.Find("Page/Round 1/First").GetComponent<Text>().text == "Auto tactic · " + firstRouteName &&
                    replayHistory.Find("Page/Round 2/First buy").GetComponent<Text>().text == "Eco" &&
                    replayHistory.Find("Page/Round 4/First buy").GetComponent<Text>().text == "Auto buy" &&
                    replayHistory.Find("Page/Round 2/Preview buy") == null, "Replay plans must be read-only and use the last instruction.");
                yield return null;
                PointerClick(replayHistory.Find("Page/Toggle plans").GetComponent<Button>());
                yield return null;
                PointerClick(replayHistory.Find("Page/Choose player").GetComponent<Button>());
                yield return null;
                var manual = replayHistory.Find("Fight roster");
                PointerClick(manual.Find("TeamSwitch/Bth_Team2").GetComponent<Button>());
                yield return null;
                PointerClick(manual.Find("Team 2/Player 2").GetComponent<Button>());
                yield return null;
                Require(replay.Find("Player 2-2/selected").gameObject.activeSelf &&
                    replayHistory.Find("Kill Feed/Round").GetComponent<Text>().text.StartsWith(ReplayFrame().Players[6].Nickname),
                    "The replay roster must work without first pinning anyone in the HUD.");
                PointerClick(replayHistory.Find("Kill Feed/Choose player").GetComponent<Button>());
                yield return null;
                manual = replayHistory.Find("Fight roster");
                PointerClick(manual.Find("TeamSwitch/Bth_Team1").GetComponent<Button>());
                yield return null;
                PointerClick(manual.Find("Team 1/Player 1").GetComponent<Button>());
                yield return null;
                Require(replay.Find("Player 1-1/selected").gameObject.activeSelf &&
                    replayHistory.Find("Kill Feed/Round").GetComponent<Text>().text.StartsWith(ReplayFrame().Players[0].Nickname),
                    "Switching team in the personal feed must replace the pin and filter together.");
                PointerClick(replayHistory.Find("Kill Feed/Rounds").GetComponent<Button>());
                var referencePlayback = result.Replay.CreatePlayback(result.PlayerRounds, result.OpponentRounds);
                LegacyFpsMatchEvent openingKill = null;
                while (referencePlayback.ElapsedTicks < frozenTick && openingKill == null)
                {
                    referencePlayback.AdvanceTick();
                    openingKill = referencePlayback.Capture().Events.FirstOrDefault(entry => entry.Kind == LegacyFpsMatchEventKind.Kill);
                }
                Require(openingKill != null, "The recorded first round must reproduce a kill.");
                int killTick = referencePlayback.Capture().RoundTick;
                yield return null;
                PointerClick(replayHistory.Find("Page/Round 1/Kills").GetComponent<Button>());
                var killRow = replayHistory.Find("Kill Feed/Kill 1");
                Require(killRow.Find("Weapon icon").GetComponent<Image>().sprite.name == openingKill.WeaponName &&
                    (killRow.Find("Headshot") != null) == openingKill.HeadshotKill &&
                    killRow.Find("Watch/Text").GetComponent<Text>().text == "Watch fight",
                    "Replay kill details must match the indexed shot.");
                yield return null;
                PointerClick(killRow.Find("Watch").GetComponent<Button>());
                InvokeRegionalCup(replaySpectator, "Advance", .25f);
                InvokeRegionalCup(replaySpectator, "Advance", 1f);
                Require(ReplayFrame().Round == 1 && ReplayFrame().RoundTick == Math.Max(1, killTick - 8) &&
                    (bool)ReadRegionalCup(replaySpectator, "paused") &&
                    replay.Find($"Player {openingKill.Side + 1}-{openingKill.Slot + 1}/selected").gameObject.activeSelf,
                    "Watch fight must pause just before the kill and pin its shooter.");
                yield return null;
                replayHistory = OpenRecords(replay);
                yield return null;
                PointerClick(replayHistory.Find("Page/Round 1/Kills").GetComponent<Button>());
                yield return null;
                PointerClick(replayHistory.Find("Kill Feed/Kill 1/Victim").GetComponent<Button>());
                InvokeRegionalCup(replaySpectator, "Advance", .25f);
                InvokeRegionalCup(replaySpectator, "Advance", 1f);
                var victimRow = replay.Find($"Player {openingKill.TargetSide + 1}-{openingKill.TargetSlot + 1}");
                var victimStatus = replay.Find("Battlefield/Player Status").GetComponent<Text>();
                Require(ReplayFrame().RoundTick == Math.Max(1, killTick - 8) &&
                    (bool)ReadRegionalCup(replaySpectator, "paused") && victimRow.Find("selected").gameObject.activeSelf &&
                    victimStatus.text.Contains("HP "), "Clicking the victim must replay the same lead-in with the victim pinned.");
                Click(replay.Find("GameController/Btn_Play").GetComponent<Button>());
                for (int step = 0; step < 8 && ReplayFrame().RoundTick < killTick; step++)
                    InvokeRegionalCup(replaySpectator, "Advance", .25f);
                Require(ReplayFrame().Events.Any(entry => entry.Kind == LegacyFpsMatchEventKind.Kill &&
                    entry.Side == openingKill.Side && entry.Slot == openingKill.Slot && entry.TargetSlot == openingKill.TargetSlot &&
                    entry.WeaponName == openingKill.WeaponName && entry.HeadshotKill == openingKill.HeadshotKill),
                    "Resuming from the lead-in must reproduce the selected kill.");
                Require(victimStatus.text.EndsWith(" · Dead", StringComparison.Ordinal) &&
                    victimRow.Find("selected").gameObject.activeSelf, "The pin must track the victim through death.");
                yield return null;
                replayHistory = OpenRecords(replay);
                while (referencePlayback.ElapsedTicks < result.Replay.FinishedTick)
                    referencePlayback.AdvanceTick();
                var victimStats = referencePlayback.Capture().Players[openingKill.TargetSide * 5 + openingKill.TargetSlot];
                yield return null;
                PointerClick(replayHistory.Find("Page/Player fights").GetComponent<Button>());
                var personalFeed = replayHistory.Find("Kill Feed");
                Require(personalFeed.Find("Round").GetComponent<Text>().text ==
                    $"{victimStats.Nickname} · Kills {victimStats.Kills} · Deaths {victimStats.Deaths}" &&
                    personalFeed.Find("Kill 1/Time").GetComponent<Text>().text.StartsWith("1 / ", StringComparison.Ordinal) &&
                    personalFeed.Find("Kill 1/Victim").GetComponent<Text>().text.EndsWith(" · " + victimStats.Nickname, StringComparison.Ordinal),
                    "The pinned victim's feed must start at the opening death and match final totals across sides.");
                int fightCount = victimStats.Kills + victimStats.Deaths;
                for (int offset = 0; offset < fightCount; offset += 10)
                {
                    if (offset > 0)
                    {
                        yield return null;
                        PointerClick(personalFeed.Find("Next").GetComponent<Button>());
                        personalFeed = replayHistory.Find("Kill Feed");
                    }
                    for (int i = 0; i < Math.Min(10, fightCount - offset); i++)
                    {
                        var fight = personalFeed.Find($"Kill {i + 1}");
                        Require(new[] { "Killer", "Victim" }.Any(key => fight.Find(key).GetComponent<Text>().text
                            .EndsWith(" · " + victimStats.Nickname, StringComparison.Ordinal)), "Unexpected player in filtered replay.");
                    }
                    if (fightCount > 10)
                        Require(personalFeed.Find("Next").GetComponent<Button>().IsInteractable() == (offset + 10 < fightCount),
                            "Personal fight paging must stop at the final event.");
                }
                yield return null;
                PointerClick(personalFeed.Find("Rounds").GetComponent<Button>());
                Require(ReplayFrame().RoundTick == killTick && replayHistory.Find("Page/Round 1").gameObject.activeInHierarchy,
                    "Browsing fights must restore the round list without moving playback.");
                yield return null;
                PointerClick(replayHistory.Find("Page/Player fights").GetComponent<Button>());
                yield return null;
                PointerClick(replayHistory.Find("Kill Feed/Kill 1/Watch").GetComponent<Button>());
                InvokeRegionalCup(replaySpectator, "Advance", .25f);
                InvokeRegionalCup(replaySpectator, "Advance", 1f);
                Require(ReplayFrame().RoundTick == Math.Max(1, killTick - 8) && victimRow.Find("selected").gameObject.activeSelf &&
                    (bool)ReadRegionalCup(replaySpectator, "paused"), "Personal Watch must follow the victim on a death.");
                yield return null;
                replayHistory = OpenRecords(replay);
                int lastNumber = result.PlayerRounds + result.OpponentRounds;
                for (int index = 0; index < (lastNumber - 1) / 8; index++)
                {
                    yield return null;
                    PointerClick(replayHistory.Find("Page/Next").GetComponent<Button>());
                }
                var lastRecord = replayHistory.Find($"Page/Round {lastNumber}");
                Require(lastRecord.Find("Score").GetComponent<Text>().text == $"{result.PlayerRounds}–{result.OpponentRounds}" &&
                    !replayHistory.Find("Page/Next").GetComponent<Button>().IsInteractable(),
                    "The last history page must end with the recorded score.");
                yield return null;
                PointerClick(lastRecord.GetComponent<Button>());
                for (int step = 0; step < 120 && ReplayFrame().Round < lastNumber; step++)
                    InvokeRegionalCup(replaySpectator, "Advance", .25f);
                InvokeRegionalCup(replaySpectator, "Advance", 2f);
                Require(ReplayFrame().Round == lastNumber && ReplayFrame().RoundTick == 1 &&
                    !ReplayFrame().WinnerSide.HasValue, "Seeking must stop at the start of the selected round.");
                var tracked = ReplayFrame().Players[openingKill.TargetSide * 5 + openingKill.TargetSlot];
                string trackedSide = (openingKill.TargetSide == 0) == ReplayFrame().FirstOnDefense ? "CT" : "T";
                Require(victimStatus.text == $"{trackedSide} · HP {tracked.Health}  Armor {tracked.Armor}" &&
                    victimRow.Find("selected").gameObject.activeSelf, "A round jump must refresh the same player's side and vitals.");
                victimRow.GetComponent<Button>().onClick.Invoke();
                yield return null;
                replayHistory = OpenRecords(replay);
                for (int index = 0; index < (lastNumber - 1) / 8; index++)
                {
                    yield return null;
                    PointerClick(replayHistory.Find("Page/Previous").GetComponent<Button>());
                }
                yield return null;
                PointerClick(replayHistory.Find("Page/Round 1").GetComponent<Button>());
                Require(ReplayFrame().Round == 1 && ReplayFrame().RoundTick == 1 &&
                    ReplayFrame().Players[0].RoundSpend == firstFrame.Players[0].RoundSpend,
                    "Returning to the opener must apply the recorded order and leave it paused.");
                ValidateGearHover(replay, ReplayFrame().Players[0], true);
                Click(replay.Find("Btn_Finish").GetComponent<Button>());
                PlayerPrefs.SetInt(languageKey, 0);
                Require(page.gameObject.activeSelf && ReferenceEquals(result, league.GetFpsMatchResult(fixture)),
                    "Exiting the replay must return to the same result without another settlement.");
                foreach (var inputFrame in ValidateFpsSkillRoster(page.parent, PointerClick))
                    yield return inputFrame;
                ValidateFpsUtilityPresentation(page.parent, Click);
                ValidateFpsBombStartPresentation(page.parent, Click);
                Click(page.Find("Btn_Finish").GetComponent<Button>());
                Click(BoundButton(home, "continueButton"));
                yield return null;
                Click(Menu("GameVideo"));
                var fromVideo = View("FPS Replay");
                Require(fromVideo != null, "The original 801 video button must open the archived FPS replay.");
                yield return null;
                var mailRecords = OpenRecords(fromVideo);
                Require(mailRecords.Find("Title").GetComponent<Text>().text == "回合记录" &&
                    mailRecords.Find("Page/Round 4/First").GetComponent<Text>().text == chosenName,
                    "Opening 801 in Chinese must show the same reused tactic as the immediate replay.");
                yield return null;
                PointerClick(mailRecords.Find("Return").GetComponent<Button>());
                Require(!(bool)ReadRegionalCup(ReadRegionalCup(home, "fpsSpectator"), "paused"),
                    "Closing the index without seeking must resume a playing replay.");
                Click(fromVideo.Find("Btn_Finish").GetComponent<Button>());
                var fromVideoResult = host.GetComponentsInChildren<Button>().Single(button =>
                    button.name == "Btn_Finish" && button.transform.parent.name == "FPS Match Result");
                Click(fromVideoResult);
                yield return null;
                Click(Menu("GameStat"));
                var fromMail = View("FPS Match Result");
                Require(fromMail != null && fromMail.Find("Score2").GetComponent<Text>().text == result.OpponentRounds.ToString(),
                    "The original 801 result link must open its exact FPS score.");
                var archivedPlayer = result.Statistics.Players[0];
                var savedRow = fromMail.Find("Common/Statistics/team1/player1");
                var awpRate = savedRow.Find("Accuracy (2)").GetComponent<Text>();
                string expectedRate = FormattableString.Invariant($"{(archivedPlayer.AwpShots == 0 ? 0f : archivedPlayer.AwpHits / (float)archivedPlayer.AwpShots) * 100:0.00}%");
                Require(archivedPlayer.HasAwpStats && awpRate.gameObject.activeInHierarchy && awpRate.text == expectedRate,
                    "The archived AWP percentage must use the shooter's own attempts.");
                yield return null;
                PointerClick(fromMail.Find("Common/Statistics/team1/title/Accuracy (1)").GetComponent<Button>());
                var lines = result.Statistics.Players;
                foreach (var shooter in result.Statistics.Players)
                {
                    var statsRow = fromMail.Find($"Common/Statistics/team{shooter.Side + 1}/player{shooter.Slot + 1}");
                    var awpCount = statsRow.GetComponentsInChildren<Text>().Single(cell => cell.name.StartsWith("Accuracy ("));
                    Require(statsRow.Find("name").GetComponent<Button>().IsInteractable() &&
                        statsRow.Find("k").GetComponent<Text>().color == (shooter.Kills == lines.Max(p => p.Kills) ? Color.yellow : Color.white) &&
                        statsRow.Find("d").GetComponent<Text>().color == (shooter.Deaths == lines.Min(p => p.Deaths) ? Color.yellow : Color.white) &&
                        statsRow.Find("a").GetComponent<Text>().color == (shooter.Assists == lines.Max(p => p.Assists) ? Color.yellow : Color.white),
                        "Both teams must link to participants and highlight every tie for best K/D/A columns.");
                    Require(awpCount.text == $"{shooter.AwpHits}/{shooter.AwpShots}" &&
                        statsRow.Find("Accuracy").GetComponent<Text>().text == $"{shooter.Hits}/{shooter.Shots}",
                        "Both teams must show hit/shot counts for the selected map.");
                }
                yield return null;
                var mapWinner = fromMail.Find("Common/MVP");
                Require(mapWinner.Find("Head").GetComponent<Button>().IsInteractable() &&
                    mapWinner.Find("nation/img_nation").GetComponent<Image>().sprite != null &&
                    mapWinner.Find("nation/img_nation/nationName").GetComponent<Text>().text.Length > 0 &&
                    mapWinner.Find("Position/Position/Position1/Text").GetComponent<Text>().text.Length > 0 &&
                    (mapWinner.Find("start/Text").GetComponent<Text>().text is "Starter" or "首发"),
                    "The saved map MVP must show identity, position, and lineup with a link from the portrait.");
                PointerClick(fromMail.Find("Common/MVP/Head/name").GetComponent<Button>());
                var best = lines.Where(line => line.Side == result.Statistics.WinnerSide)
                    .OrderByDescending(line => line.Rating).ThenByDescending(line => line.Kills).First();
                var mvpProfile = fromMail.Find("FPS Report Profile");
                Require(mvpProfile.Find("Map Player/Nickname").GetComponent<Text>().text == best.Nickname &&
                    mvpProfile.Find("Map Player/Player Fights/txt_timer").GetComponent<Text>().text == "查看本图交火" &&
                    mvpProfile.Find("Map Player/Player Utility/txt_timer").GetComponent<Text>().text == "查看本图投掷" &&
                    !fromMail.Find("Btn_Finish").GetComponent<Button>().IsInteractable(),
                    "The 801 MVP link must open the winning player's map profile above the report.");
                yield return null;
                PointerClick(mvpProfile.Find("Current Player/Btn_Close").GetComponent<Button>());
                yield return null;
                PointerClick(savedRow.Find("name").GetComponent<Button>());
                Require(mvpProfile.Find("Current Player/Btn_Close").GetComponent<Button>().isActiveAndEnabled &&
                    mvpProfile.Find("Map Player/Nickname").GetComponent<Text>().text == archivedPlayer.Nickname,
                    "Opening a second name must reactivate both cards and their shared close button.");
                yield return null;
                PointerClick(mvpProfile.Find("Current Player/Btn_Close").GetComponent<Button>());
                Require(awpRate.text == $"{archivedPlayer.AwpHits}/{archivedPlayer.AwpShots}",
                    "Returning from the MVP must keep the chosen accuracy units.");
                yield return null;
                PointerClick(savedRow.Find("AvgDamage").GetComponent<Button>());
                var mailViewer = ReadRegionalCup(home, "fpsSpectator");
                var mailHistory = View("FPS Replay").Find("FPS Round History/Rounds");
                for (int step = 0; step < 120 && mailHistory.Find("Spending") == null; step++)
                    InvokeRegionalCup(mailViewer, "Advance", .25f);
                Require(mailHistory.Find("Spending/Round 2/Receipt/Text").GetComponent<Text>().text == "经济局" &&
                    mailHistory.Find("Return/Text").GetComponent<Text>().text == "返回战报",
                    "Mail 801 must link the selected player to the executed preset on the recorded map.");
                yield return null;
                PointerClick(mailHistory.Find("Return").GetComponent<Button>());
                Require(fromMail.gameObject.activeInHierarchy && awpRate.text == $"{archivedPlayer.AwpHits}/{archivedPlayer.AwpShots}" &&
                    savedRow.Find("AvgDamage").GetComponent<Button>().IsInteractable(),
                    "Return to the same mail report and accuracy units without opening a new settlement.");
                yield return null;
                PointerClick(fromMail.Find("Common/Statistics/team2/title/Accuracy").GetComponent<Button>());
                Require(awpRate.text == expectedRate, "The other team header must restore percentages.");
                Require(result.Statistics.Players.Count == 10 && savedRow.gameObject.activeInHierarchy &&
                    savedRow.Find("name").GetComponent<TMP_Text>().text == archivedPlayer.Nickname &&
                    savedRow.Find("k").GetComponent<Text>().text == archivedPlayer.Kills.ToString() &&
                    fromMail.Find("Common/MVP").gameObject.activeInHierarchy,
                    "The original 801 statistics link must reopen the full earned scorecard and MVP.");
                yield return null;
                PointerClick(fromMail.Find("FPS Map Development").GetComponent<Button>());
                var mailGrowth = fromMail.Find("FPS Growth Panel");
                Require(mailGrowth.Find("Change FPS Slot 0") == null &&
                    mailGrowth.Find($"Player {archivedPlayer.MemberId}").GetComponent<Text>().text == archivedPlayer.Nickname &&
                    result.Development.All(change => mailGrowth.Find($"Growth {change.MemberId}").GetComponent<Text>().text.Contains(
                        FormattableString.Invariant($"{change.ExperienceBefore:0.00} → {change.ExperienceAfter:0.00}"))),
                    "The 801 report preserves the earned XP for the archived lineup and stays read-only.");
                yield return null;
                PointerClick(mailGrowth.Find("Close FPS Growth").GetComponent<Button>());
                Click(fromMail.Find("Btn_Finish").GetComponent<Button>());
                yield return null;
                Click(Menu("Confirm Match Result Mail"));
                Click(Menu("Return to Career Menu"));
                yield return null;
                Click(Menu("Continue Latest Career"));
                var restored = League();
                var fixtures = (System.Collections.Generic.IEnumerable<LegacyOpeningLeague.PlayerFixture>)
                    InvokeRegionalCup(restored, "GetScheduledPlayerFixtures", fixture.Date);
                var resumedFixture = fixtures.Single(item => item.Team2Id == fixture.Team2Id);
                var resumed = restored.GetFpsMatchResult(resumedFixture);
                Require(resumed != null && resumed.Seed == result.Seed && resumed.MapId == picked.MapId &&
                    resumed.PlayerRounds == result.PlayerRounds && resumed.OpponentRounds == result.OpponentRounds &&
                    resumed.Replay?.FinishedTick == result.Replay.FinishedTick &&
                    resumed.Statistics?.Players[0].Damage == archivedPlayer.Damage &&
                    resumed.Development.SequenceEqual(result.Development) &&
                    resumed.Replay.Commands.Where(item => item.Round == 2).Select(item => item.BuyMode)
                        .SequenceEqual(new[] { LegacyFpsBuyMode.HalfForceBuy, LegacyFpsBuyMode.HalfForceBuy,
                            LegacyFpsBuyMode.Auto, LegacyFpsBuyMode.Custom, LegacyFpsBuyMode.Eco }) &&
                    !resumed.Replay.Commands.Where(item => item.Round == 2).ElementAt(2).TacticId.HasValue &&
                    resumed.Replay.Commands.Single(item => item.Round == 2 && item.BuyMode == LegacyFpsBuyMode.Custom)
                        .Equipment.SequenceEqual(savedPlan.Equipment) &&
                    resumed.Replay.Commands.Where(item => item.Round == 4).Select(item => (item.TacticId, item.BuyMode))
                        .SequenceEqual(fourthPlans.Select(item => (item.TacticId, item.BuyMode))) &&
                    resumed.Replay.Commands.Single(item => item.Round == 1).TacticId == null &&
                    resumed.Replay.Commands.Last(item => item.Round == 2).TacticId == chosenTactic,
                    "Continuing the FPS slot must restore the settled fixture and original round score.");
                var continuedPlayback = resumed.Replay.CreatePlayback(resumed.PlayerRounds, resumed.OpponentRounds);
                for (int tick = 0; tick <= frozenTick; tick++)
                    continuedPlayback.AdvanceTick();
                var restoredFrame = continuedPlayback.Capture();
                Require(restoredFrame.Round == 2 && restoredFrame.FirstTactic == chosenName &&
                    restoredFrame.Events.Single(entry => entry.Kind == LegacyFpsMatchEventKind.TacticApplied && entry.Side == 0)
                        .Plan.BuyMode == LegacyFpsBuyMode.Eco &&
                    restoredFrame.Players.Select(player => (player.Money, player.RoundSpend, player.EquipmentValue))
                        .SequenceEqual(secondFrame.Players.Select(player => (player.Money, player.RoundSpend, player.EquipmentValue))),
                    "Replaying a reopened slot must apply only the final order and reproduce each live balance and spend.");
                while (continuedPlayback.ElapsedTicks <= reuseTick && continuedPlayback.ElapsedTicks < resumed.Replay.FinishedTick)
                    continuedPlayback.AdvanceTick();
                Require(continuedPlayback.Capture().Round == 4 && continuedPlayback.Capture().FirstTactic == chosenName,
                    "A reopened save must apply the reused tactic on its recorded tick.");
                var rematch = restored.RegularFixtures.Where(item => item.Date > fixture.Date)
                    .Select(item => item.Date.Date).Distinct()
                    .SelectMany(date => (System.Collections.Generic.IEnumerable<LegacyOpeningLeague.PlayerFixture>)
                        InvokeRegionalCup(restored, "GetScheduledPlayerFixtures", date))
                    .First(item => item.Team2Id == fixture.Team2Id);
                home = host.GetComponentInChildren<LegacyOpeningHomeView>();
                PlayerPrefs.SetInt(languageKey, 1);
                InvokeRegionalCup(home, "ShowFpsPregame", rematch, null);
                var renewed = home.transform.Find("FPS Match Preparation/content/FPS Overview");
                Require(renewed.Find("Map/title").GetComponent<Text>().text == "Select a map to edit tactics",
                    "A new fixture must reset the inspected map and show the English action.");
                string keyReason = renewed.Find("TeamMembers/KeyPlayer/KeyPlayerDescription").GetComponent<Text>().text;
                Require(keyReason == "Highest value on the team" || keyReason == "Best overall ability on the team",
                    "The English overview must explain the key player selection.");
                string prediction = renewed.Find("MediaPrediction/MediaPrediction/Viewport/Content/Item/mediaContent").GetComponent<Text>().text;
                Require(renewed.Find("MediaPrediction/title").GetComponent<Text>().text == "Media prediction" &&
                    renewed.Find("PastRecords/pastRecords").GetComponent<Text>().text == "Head-to-head" &&
                    !prediction.Contains("{") && (prediction.Contains(restored.PlayerClub.Name) || prediction.Contains(opponent.Name)),
                    "The English rematch overview must bind media placeholders to the current clubs.");
                var history = home.transform.Find("FPS Match Preparation/content/FPS Overview/PastRecords/PastRecord/Viewport/Content");
                Require(history.GetComponentsInChildren<Text>().Any(label => label.name == "vs" &&
                    label.text == (resumed.WinnerTeamId == fixture.Team1Id ? "1 : 0" : "0 : 1")),
                    "A later meeting must show the earlier settled BO1 using original series notation.");
                var rematchRow = history.GetComponentsInChildren<Button>().First();
                Require(rematchRow.transform.Find("View Report").GetComponent<Text>().text == "Report" &&
                    rematchRow.transform.Find("date").GetComponent<Text>().text.Contains(resumedFixture.Date.Year.ToString()),
                    "The rematch row must identify the season and offer an English report link.");
                long historyBalance = restored.Balance;
                yield return null;
                PointerClick(rematchRow);
                var historyReport = View("FPS Match Result");
                Require(historyReport != null && historyReport.Find("Btn_Finish/txt_timer").GetComponent<Text>().text == "Back" &&
                    historyReport.Find("Score1").GetComponent<Text>().text == resumed.PlayerRounds.ToString() &&
                    historyReport.Find("Score2").GetComponent<Text>().text == resumed.OpponentRounds.ToString() &&
                    historyReport.Find("Common/Statistics/team1/player1/name").GetComponent<TMP_Text>().text == archivedPlayer.Nickname &&
                    historyReport.Find("Prepare Next FPS Map") == null,
                    "The rematch must open the archived map, not a live settlement.");
                foreach (var viewStep in ValidateFpsReportSpending(historyReport, home, resumed, PointerClick))
                    yield return viewStep;
                yield return null;
                foreach (var viewStep in ValidateFpsReportFights(historyReport, home, resumed, PointerClick))
                    yield return viewStep;
                yield return null;
                Click(historyReport.Find("Watch FPS Replay").GetComponent<Button>());
                Require(!historyReport.gameObject.activeSelf && View("FPS Replay") != null,
                    "A restored meeting must play its recording over the report.");
                Click(View("FPS Replay").Find("Btn_Finish").GetComponent<Button>());
                Require(historyReport.gameObject.activeSelf, "Closing the recording must restore the same report.");
                Click(historyReport.Find("Btn_Finish").GetComponent<Button>());
                yield return null;
                Require(View("FPS Match Result") == null && renewed.gameObject.activeInHierarchy && rematchRow.IsInteractable() &&
                    restored.Balance == historyBalance && ReferenceEquals(restored.GetFpsMatchResult(resumedFixture), resumed) &&
                    restored.GetFpsMatchResult(rematch) == null,
                    "Review must return to the same usable overview without paying again or playing the rematch.");
                restored.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult, false);
                Click(Menu("FPS Bonus Tab"));
                Require(renewed.parent.Find("FPS Bonus Preview/Estimated Net").GetComponent<Text>().text.Contains(
                    "No match revenue or win bonuses will be paid.") &&
                    renewed.parent.Find("FPS Bonus Preview/Estimated Bonuses").GetComponent<Text>().text ==
                        "Amounts shown are contractual win bonuses.",
                    "A blocked 801 must not promise a payment in English.");
                restored.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult, true);
            }
            finally
            {
                if (hadLanguage)
                    PlayerPrefs.SetInt(languageKey, originalLanguage);
                else
                    PlayerPrefs.DeleteKey(languageKey);
                if (host != null)
                    Object.DestroyImmediate(host.gameObject);
                Directory.Delete(directory, recursive: true);
            }
        }

        private static IEnumerable ValidateLivePlayerFights(object live, Transform hud, Transform history,
            LegacyFpsMatchSimulation simulation, LegacyFpsMatchEvent kill, Action<Selectable> click)
        {
            int tick = simulation.ElapsedTicks;
            int commands = simulation.TacticCommands.Count;
            var plan = simulation.GetPendingNextRoundPlan(0);
            var frame = simulation.Capture();
            var victim = frame.Players[kill.TargetSide * 5 + kill.TargetSlot];
            var killer = frame.Players[kill.Side * 5 + kill.Slot];
            var page = history.Find("Page");
            yield return null;
            click(page.Find("Choose player").GetComponent<Button>());
            var picker = history.Find("Fight roster");
            var tabs = picker.Find("TeamSwitch");
            for (int step = 0; step < 2; step++)
            {
                int team = step == 0 ? killer.Side : victim.Side;
                var tab = tabs.Find($"Bth_Team{team + 1}");
                var button = tab.GetComponent<Button>();
                if (button.interactable)
                {
                    yield return null;
                    click(button);
                }
                Require(tab.Find("selected").gameObject.activeInHierarchy && !button.interactable &&
                    picker.Find($"Team {team + 1}").gameObject.activeInHierarchy &&
                    !picker.Find($"Team {2 - team}").gameObject.activeInHierarchy,
                    "The current team must have the original selection frame and five visible players.");
            }
            var card = picker.Find($"Team {victim.Side + 1}/Player {victim.Slot + 1}");
            Require(card.Find("Dead").gameObject.activeSelf && card.Find("txt_name").GetComponent<Text>().text == victim.Nickname &&
                card.Find("stat/D/txt_dead").GetComponent<Text>().text == victim.Deaths.ToString(),
                "The player picker must show the settled roster, including eliminated players.");
            yield return null;
            click(card.GetComponent<Button>());
            var feed = history.Find("Kill Feed");
            Require(history.Find("Return/Text").GetComponent<Text>().text == "返回回合结算" &&
                feed.Find("Hint").GetComponent<Text>().text.Contains("只切换回看视角") &&
                feed.Find("Round").GetComponent<Text>().text == $"{victim.Nickname} · 击杀 {victim.Kills} · 阵亡 {victim.Deaths}" &&
                hud.Find($"Player {victim.Side + 1}-{victim.Slot + 1}/selected").gameObject.activeSelf,
                "Selecting an eliminated player must pin the live slot and show only earned kills and deaths.");
            yield return null;
            click(feed.Find("Choose player").GetComponent<Button>());
            picker = history.Find("Fight roster");
            Require(picker.Find($"Team {victim.Side + 1}/Player {victim.Slot + 1}/selected").gameObject.activeInHierarchy,
                "Reopening the picker must keep the active team and pinned row.");
            yield return null;
            click(picker.Find("Cancel").GetComponent<Button>());
            Require(feed.gameObject.activeInHierarchy, "Cancel must restore the exact personal feed.");
            yield return null;
            click(feed.Find("Kill 1/Watch").GetComponent<Button>());
            var clip = ReadRegionalCup(live, "instantReplay");
            var clipHud = ((GameObject)ReadRegionalCup(clip, "root")).transform;
            Require((int)ReadRegionalCup(clip, "pinnedSide") == victim.Side && (int)ReadRegionalCup(clip, "pinnedSlot") == victim.Slot,
                "Watch fight must pin the selected victim, not the killer.");
            yield return null;
            click(clipHud.Find("Btn_Finish").GetComponent<Button>());
            Require(feed.gameObject.activeInHierarchy &&
                ((Color32)feed.Find("Kill 1").GetComponent<Image>().color).Equals(new Color32(43, 94, 130, 255)),
                "Returning must keep the watched fight highlighted.");
            yield return null;
            click(feed.Find("Kill 1/Killer").GetComponent<Button>());
            clip = ReadRegionalCup(live, "instantReplay");
            clipHud = ((GameObject)ReadRegionalCup(clip, "root")).transform;
            var pin = clipHud.GetComponentsInChildren<Button>().Single(b => b.name == $"Pin and show fights {killer.Side + 1}");
            Require(pin.transform.Find("Text").GetComponent<Text>().text == $"固定到实况并查交火 · {killer.Nickname}" &&
                (int)ReadRegionalCup(live, "pinnedSide") == victim.Side, "A clip selection must be local until explicitly pinned.");
            yield return null;
            click(pin);
            var next = history.Find("Kill Feed");
            Require(next != feed && next.Find("Round").GetComponent<Text>().text ==
                $"{killer.Nickname} · 击杀 {killer.Kills} · 阵亡 {killer.Deaths}" && !clipHud.gameObject.activeSelf,
                "Pinning from a clip must replace the feed and follow the killer.");
            yield return null;
            click(next.Find("Rounds").GetComponent<Button>());
            Require(page.gameObject.activeInHierarchy && page.Find("Player fights/Text").GetComponent<Text>().text ==
                $"查看交火 · {killer.Nickname}" && simulation.ElapsedTicks == tick && simulation.TacticCommands.Count == commands &&
                simulation.GetPendingNextRoundPlan(0) == plan, "The round page and pending order must survive the pin change.");
        }

        private static IEnumerator ValidateFpsPurchaseReceipts(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, int map, Action<Selectable> click)
        {
            var (copy, day) = Reload(league, fixture.Date.Date);
            var due = copy.GetDuePlayerFixture(day, _ => false);
            var (first, second) = copy.GetFpsLineups(due);
            var type = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsSpectatorView");
            var viewer = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { parent, copy, due, first, second, 38467, map, (Action<LegacyFpsMatchFrame>)(_ =>
                    throw new InvalidOperationException("A receipt must not settle a map.")), (Action)(() => { }), null, false, null }, null);
            try
            {
                var hud = ((GameObject)ReadRegionalCup(viewer, "root")).transform;
                var sim = (LegacyFpsMatchSimulation)ReadRegionalCup(viewer, "simulation");
                void Advance(float delta) => InvokeRegionalCup(viewer, "Advance", delta);
                var draft = InvokeRegionalCup(sim, "CreateOpeningEquipmentDraft", 0);
                bool Buy(int id, int payer, int target) => (bool)InvokeRegionalCup(draft, "TryBuy", id, payer, target);
                Require((bool)InvokeRegionalCup(draft, "TryAssign", 4, 3) &&
                    Buy(10001, 0, 1) && Buy(1003, 2, 1) && Buy(10002, 3, 2) &&
                    (bool)InvokeRegionalCup(draft, "TryAssign", 7, -1) &&
                    Buy(10003, 4, 4) && Buy(10001, 4, 2) &&
                    sim.TrySetOpeningRoundPlan(0, null, LegacyFpsBuyMode.Custom,
                        (IReadOnlyList<LegacyFpsEquipmentOrder>)ReadRegionalCup(draft, "Orders")),
                    "Set up an owned pistol transfer, paid gifts and a charged but unassigned grenade.");
                Advance(.25f);
                yield return null;
                var frame = sim.Capture();
                string Name(int slot) => frame.Players[slot].Nickname;
                string log = hud.Find("GameLogger/Scroll View/Viewport/Content/TextMeshPro Text").GetComponent<TMP_Text>().text;
                Require(log.Contains($"Team buy · {Name(0)} → {Name(1)} · Flashbang") &&
                    log.Contains($"Transfer · {Name(4)} → {Name(3)} · USP") && !log.Contains("HE grenade") &&
                    frame.Players[0].RoundSpend == 200 && frame.Players[1].RoundSpend == 0 &&
                    frame.Players[1].Flashbangs == 1 && frame.Players[1].HasDefuseKit,
                    "Log real gifts in the right direction, without inventing a recipient.");
                yield return null;
                click(hud.Find("Player 1-2/stat/M/View purchases").GetComponent<Button>());
                yield return null;
                var panel = hud.Find("FPS Purchase Receipt/Panel");
                Advance(2);
                Require(sim.ElapsedTicks == 1 && !hud.Find("Btn_Setting").GetComponent<Button>().IsInteractable() &&
                    panel.Find("Lines/Spend").GetComponent<Text>().text.Contains("Paid $0") &&
                    panel.Find("Lines/Buyer 0").GetComponent<Text>().text == $"1 · {Name(0)}" &&
                    panel.Find("Lines/Recipient 0").GetComponent<Text>().text == $"2 · {Name(1)}" &&
                    panel.Find("Player/Player1/money/money").GetComponent<Text>().text == "$600" &&
                    panel.Find("Lines/Repeat 0") == null && panel.Find("Lines/Spares 0") == null,
                    "Incoming gifts must not count as personal purchases. Live receipts are read-only.");
                yield return null;
                click(panel.Find("Player/Player4").GetComponent<Button>());
                Require(panel.Find("Lines/Recipient 0").GetComponent<Text>().text == "Unassigned" &&
                    panel.Find("Lines/Cost 0").GetComponent<Text>().text == "$300" &&
                    panel.Find("Lines/Unassigned").GetComponent<Text>().text.Contains("charged"),
                    "Unassigned purchases remain charged to the payer.");
                yield return null;
                click(panel.Find("BtnReset").GetComponent<Button>());
                yield return null; // Reset repopulates the receipt and reactivates its pager.
                click(panel.Find("Lines/Next").GetComponent<Button>());
                Require(panel.Find("Lines/Page").GetComponent<Text>().text == "2 / 2" &&
                    panel.Find("Lines/Cost 0").GetComponent<Text>().text == "Owned", "Owned transfers must be free.");
                yield return null;
                click(panel.Find("BtnConfirm").GetComponent<Button>());
                for (int step = 0; step < 60 && ReadRegionalCup(viewer, "roundReview") == null; step++)
                    Advance(3);
                int frozen = sim.ElapsedTicks, cash = sim.Capture().Players[0].Money;
                Require(sim.Rounds.Count == 1, "Closing a running purchase view must resume playback.");
                yield return null;
                click(hud.Find("FPS Round Review/Btn_Setting").GetComponent<Button>());
                yield return null;
                var tactics = hud.Find("FPS Round Tactics");
                var autoRoute = sim.GetNextRoundTactic(0);
                var other = sim.GetNextRoundTactics(0).First(option => option.Id != autoRoute.Id);
                yield return null;
                click(tactics.Find($"My_Tactic/Scroll View/Viewport/Content/Tactic {other.Id}").GetComponent<Button>());
                yield return null;
                click(tactics.Find("BuyTendency_Setting/Custom").GetComponent<Button>());
                yield return null;
                var shop = hud.Find("FPS Custom Equipment");
                yield return null;
                click(shop.Find("Panel/Previous purchases").GetComponent<Button>());
                yield return null;
                panel = shop.Find("FPS Purchase Receipt/Panel");
                Require(panel.Find("Lines/Repeat 2") == null &&
                    panel.Find("Lines/Repeat 0").GetComponent<Button>().IsInteractable() &&
                    panel.Find("Lines/Repeat 0/Text").GetComponent<Text>().text == "Buy again for $200",
                    "Quote only assigned gifts with the current draft's price.");
                yield return null;
                click(panel.Find("Lines/Repeat 0").GetComponent<Button>());
                yield return null;
                Require(sim.ElapsedTicks == frozen && sim.Capture().Players[0].Money == cash &&
                    shop.Find("Panel/Player/Player1/money/money").GetComponent<Text>().text == $"${cash - 200}" &&
                    sim.GetPendingNextRoundPlan(0) == null, "Reuse must affect the draft only.");
                var spareCheck = ValidateFpsReceiptSpare(shop, sim, click);
                while (spareCheck.MoveNext())
                    yield return spareCheck.Current;
                yield return null;
                click(shop.Find("Purchase review/Orders/Accept").GetComponent<Button>());
                yield return null;
                click(tactics.Find("Btn_Back").GetComponent<Button>());
                yield return null;
                var plan = sim.GetPendingNextRoundPlan(0);
                var gift = plan.Equipment.Single(order => order.purchase);
                Require(gift.from == 0 && gift.to == 1 && gift.itemId == 10001 && sim.ElapsedTicks == frozen &&
                    plan.TacticId == other.Id, "Save and return must preserve the selected route and both ends of the purchase.");
                yield return null;
                click(hud.Find("FPS Round Review/Btn_Setting").GetComponent<Button>());
                yield return null;
                click(hud.Find("FPS Custom Equipment/Panel/Back to tactics").GetComponent<Button>());
                yield return null;
                tactics = hud.Find("FPS Round Tactics");
                yield return null;
                click(tactics.Find("Auto Tactic").GetComponent<Button>());
                Require(tactics.Find("Plan Preview").GetComponent<Text>().text.Contains("Auto tactic · " + autoRoute.Name) &&
                    sim.GetPendingNextRoundPlan(0) == plan, "Preview the automatic route without replacing the saved gift.");
                yield return null;
                click(tactics.Find("Btn_Back").GetComponent<Button>());
                var released = sim.GetPendingNextRoundPlan(0);
                Require(released.TacticId == null && released.BuyMode == LegacyFpsBuyMode.Custom &&
                    released.Equipment.SequenceEqual(plan.Equipment) && sim.ElapsedTicks == frozen &&
                    sim.Capture().Players[0].Money == cash, "Auto tactic must release just the route without charging the gift.");
                yield return null;
                click(hud.Find("FPS Round Review/Btn_Finish").GetComponent<Button>());
                Advance(.25f);
                var next = sim.Capture();
                Require(next.Round == 2 && next.FirstTactic == autoRoute.Name &&
                    next.Players[0].RoundSpend == 200 && next.Players[0].Money == cash - 200 &&
                    next.Players[1].Flashbangs > 0 && next.Players[1].RoundSpend == 0 &&
                    next.Players[0].TotalSpend == 400, "Execute the one repeated gift once at round start.");
            }
            finally
            {
                InvokeRegionalCup(viewer, "Dispose");
            }
            yield return null;
        }

        private static IEnumerator ValidateFpsReceiptSpare(Transform shop, LegacyFpsMatchSimulation sim, Action<Selectable> click)
        {
            const string review = "Purchase review/Orders/";
            const string panel = "FPS Purchase Receipt/Panel/";
            const string lines = panel + "Lines/";
            void Press(string path) => click(shop.Find(path).GetComponent<Button>());
            string Read(string path) => shop.Find(path).GetComponent<Text>().text;
            var frame = sim.Capture();
            int frozen = sim.ElapsedTicks;
            string buyer = frame.Players[4].Nickname, recipient = frame.Players[1].Nickname;
            yield return null;
            var equipment = shop.Find("Panel");
            var controls = equipment.GetComponent<CanvasGroup>();
            Require(controls != null && !controls.interactable && !controls.blocksRaycasts &&
                equipment.GetComponents<CanvasGroup>().Length == 1 && shop.Find(review + "Remove 0") != null,
                "Buying again must open the order sheet and block the underlying shop with one CanvasGroup.");
            Press(review + "Back");
            yield return null;
            Require(controls.interactable && controls.blocksRaycasts && shop.Find("Purchase review") == null,
                "Returning from the order sheet must restore shop controls.");
            Press("Panel/Review orders");
            yield return null;
            Require(equipment.GetComponent<CanvasGroup>() == controls && equipment.GetComponents<CanvasGroup>().Length == 1 &&
                !controls.interactable && !controls.blocksRaycasts && sim.ElapsedTicks == frozen &&
                sim.GetPendingNextRoundPlan(0) == null && shop.Find(review + "Remove 0") != null,
                "Reopening must reuse the controls and keep the uncommitted order available.");
            Press(review + "Remove 0");
            yield return null;
            Press(review + "Previous purchases");
            yield return null;
            Press(panel + "Player/Player1");
            yield return null;
            Press(lines + "Pick buyer 0");
            Require(Read(lines + "Buy as 4/Text") == "Buy again for $200", "Quote the new buyer.");
            yield return null;
            Press(lines + "Cancel buyer");
            Require(Read(lines + "Spend").Contains(frame.Players[0].Nickname) && shop.Find(review + "Remove 0") == null,
                "Cancel back to the same player without buying.");
            PlayerPrefs.SetInt("ESC2027.Language", 0);
            yield return null;
            Press(lines + "Pick buyer 0");
            Require(Read(lines + "Buy as 4/Text") == "再次购买 $200", "Check the Chinese rebuy price.");
            yield return null;
            Press(lines + "Buy as 4");
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            Require(Read(review + "Buyer 0") == buyer && Read(review + "Owner 0") == recipient &&
                shop.Find(review + "Remove 1") == null, "Only replace the payer, keeping the original recipient.");
            yield return null;
            Press(review + "Assign 0");
            yield return null;
            Press(review + "Unassign");
            yield return null;
            string balance = Read("Panel/Player/Player5/money/money");
            Require(balance == $"${frame.Players[4].Money - 200}" && Read(review + "Warning").Contains("$200"),
                "Keep the paid flash in inventory with the new buyer.");
            yield return null;
            Press(review + "Previous purchases");
            yield return null;
            Press(panel + "Player/Player1");
            Require(Read(lines + "Spares 0/Text") == "Pick spare" && Read(lines + "Repeat 0/Text") == "Buy again for $200",
                "Keep the explicit purchase available when an identical spare exists.");
            yield return null;
            Press(lines + "Spares 0");
            Require(Read(lines + "Buyer 0") == $"5 · {buyer}" && Read(lines + "Cost 0") == "$200" &&
                Read(lines + "Recipient 0") == $"2 · {recipient}" && Read(lines + "Spend").Contains("No extra cost"),
                "Use the draft payer and the previous recipient.");
            yield return null;
            Press(lines + "Cancel spare");
            Require(Read(lines + "Spend").Contains($"1 · {frame.Players[0].Nickname}") &&
                Read(lines + "Buyer 0") == $"1 · {frame.Players[0].Nickname}" && Read(review + "Owner 0") == "Unassigned",
                "Cancel back to the original filtered receipt without issuing the spare.");
            PlayerPrefs.SetInt("ESC2027.Language", 0);
            yield return null;
            Press(lines + "Spares 0");
            Require(Read(lines + "Assign spare 0/Text") == "分配库存" && Read(lines + "Spend").Contains("不增加费用"),
                "Explain the charge before assigning in Chinese.");
            yield return null;
            Press(lines + "Assign spare 0");
            yield return null;
            Require(Read(review + "Feedback").Contains("已分配库存") && Read(review + "Buyer 0") == buyer &&
                Read(review + "Owner 0") == recipient && Read(review + "Cost 0") == "$200" &&
                Read("Panel/Player/Player5/money/money") == balance && shop.Find(review + "Remove 1") == null &&
                sim.ElapsedTicks == frozen && sim.GetPendingNextRoundPlan(0) == null,
                "Assign the spare once without committing or charging a second order.");
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            yield return null;
            Press(review + "Previous purchases");
            Require(shop.Find(lines + "Spares 0") == null && Read(lines + "Buyer 0") == $"1 · {frame.Players[0].Nickname}",
                "An assigned item is no longer a spare. Preserve the original receipt.");
            yield return null;
            Press(panel + "BtnConfirm");
            yield return null;
            Press(review + "Change buyer 0");
            yield return null;
            Press(review + "Pay 0");
            yield return null;
        }

        private static IEnumerator ValidateFpsTacticUtility(Transform parent, int seed, Action<Selectable> click)
        {
            // Inferno T DEFAULT has ten throws across five slots, including two smokes for slot zero.
            const int map = 5;
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Utility plan", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var day = league.FriendlyFixtures[0].Date;
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var type = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsSpectatorView");
            var viewer = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { parent, league, fixture, first, second, seed, map, null, (Action)(() => { }), null, true, false }, null);
            try
            {
                var hud = ((GameObject)ReadRegionalCup(viewer, "root")).transform;
                var sim = (LegacyFpsMatchSimulation)ReadRegionalCup(viewer, "simulation");
                const string tactics = "FPS Round Tactics/";
                const string shop = "FPS Custom Equipment/";
                const string panel = shop + "Panel/";
                const string store = panel + "Store/";
                const string cards = store + "Scroll View/Viewport/Content/";
                const string orders = shop + "Purchase review/Orders/";
                const string dialog = shop + "Equipment confirmation/Animation/";
                void Press(string path) => click(hud.Find(path).GetComponent<Button>());
                string Caption(string path) => hud.Find(path).GetComponent<Text>().text;
                yield return null;
                Press(tactics + "Button_Yellow");
                yield return null;
                Press("FPS Tactic Comparison/TacticScroll View 1/Viewport/Content/Tactic 1");
                yield return null;
                Press(tactics + "Plan utility");
                yield return null;
                Require(Caption(store + "Title").Contains("0/9") && Caption(store + "Title").Contains("exceed carry limits") &&
                    Caption(cards + "Utility 0 10003/Text").Contains("Throws ×2") &&
                    Caption(store + "Fill utility/Text").Contains("$2400"), "Count each carryable throw only once.");
                yield return null;
                Press(store + "Fill utility");
                yield return null;
                Press(dialog + "btn/Cancel");
                Require(Caption(store + "Title").Contains("0/9"), "Cancelling the quote must not allocate gear.");
                yield return null;
                Press(cards + "Utility 0 10001");
                yield return null;
                Press(orders + "Cancel restock");
                Require(hud.Find(store).gameObject.activeInHierarchy, "Return to the tactic list, not the round.");
                yield return null;
                Press(cards + "Utility 0 10001");
                yield return null;
                Press(orders + "Restock 1");
                yield return null;
                Press(orders + "Back");
                yield return null;
                Require(!hud.Find(store + "Fill utility").GetComponent<Button>().IsInteractable() &&
                    Caption(store + "Utility instructions").Contains("$200 short"),
                    "Paying for a teammate must reduce the buyer's remaining budget.");
                yield return null;
                Press(cards + "Utility 1 10001");
                yield return null;
                Press(orders + "Restock 4");
                yield return null;
                Press(orders + "Back");
                yield return null;
                ExecuteEvents.Execute(hud.Find(panel + "Player/Player1/Other/Grenade/Flashbang1").gameObject,
                    new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Right },
                    ExecuteEvents.pointerClickHandler);
                yield return null;
                Press(store + "Fill utility");
                Require(Caption(dialog + "content").Contains("Spares ×1") && Caption(dialog + "content").Contains("$2000"),
                    "A paid but unassigned flash must not be charged twice.");
                yield return null;
                Press(dialog + "btn/Accept");
                yield return null;
                Require(Caption(store + "Title").Contains("9/9") && !hud.Find(store + "Fill utility").GetComponent<Button>().interactable &&
                    sim.ElapsedTicks == 0 && sim.TacticCommands.Count == 0, "A full draft cannot be filled twice.");
                yield return null;
                Press(panel + "Switcher/BtnStore");
                yield return null;
                Press(panel + "Switcher/Tactic utility");
                Require(Caption(store + "Title").Contains("9/9"), "Switching tabs must retain all orders.");
                yield return null;
                Press(panel + "BtnConfirm");
                yield return null;
                Press(tactics + "My_Tactic/Scroll View/Viewport/Content/Tactic 2");
                Require(Caption(tactics + "Plan Preview").Contains("Utility 5/5") && Caption(tactics + "Plan Preview").Contains("$2400"),
                    "Changing the route must recalculate coverage without silently cancelling a paid order.");
                yield return null;
                Press(tactics + "My_Tactic/Scroll View/Viewport/Content/Tactic 1");
                yield return null;
                Press(tactics + "Plan utility");
                yield return null;
                Press(panel + "BtnReset");
                yield return null;
                Press(dialog + "btn/Accept");
                Require(Caption(store + "Title").Contains("0/9"), "Reset must restore opening inventory.");
                yield return null;
                Press(panel + "Back to tactics");
                yield return null;
                Press(dialog + "btn/Accept");
                Require(Caption(tactics + "Plan Preview").Contains("Utility 9/9") && sim.TacticCommands.Count == 0,
                    "Discarding the reset must restore the accepted local orders.");
                yield return null;
                Press(tactics + "Btn_Finish");
                var command = sim.TacticCommands.Single();
                Require(command.Tick == 0 && command.TacticId == 1 && command.Equipment.Count(order => order.purchase) == 9 &&
                    command.Equipment.Any(order => order.itemId == 10001 && order.to == 0 && order.from == 1),
                    "Commit one opening command with the original flash buyer.");
                void CheckIssue(LegacyFpsMatchFrame frame)
                {
                    var players = frame.Players.Take(5).ToArray();
                    Require(frame.FirstTactic == "DEFAULT" && players.Select(player => player.RoundSpend)
                        .SequenceEqual(new[] { 300, 800, 600, 300, 400 }) && players[0].HasSmoke && players[0].Flashbangs == 1 &&
                        players[1].HasSmoke && players[1].HasGrenade && players[1].Flashbangs == 1 && players[2].HasSmoke &&
                        players[2].HasGrenade && players[3].HasSmoke && players[4].Flashbangs == 1,
                        "Issue the selected tactic's utility to the correct players and debit the quoted buyers.");
                }
                sim.AdvanceTick();
                CheckIssue(sim.Capture());
                for (int step = 0; step < 100000 && !sim.Capture().WinnerSide.HasValue; step++)
                    sim.AdvanceTick();
                var final = sim.Capture();
                var recording = (LegacyOpeningFpsReplay)InvokeRegionalCup(viewer, "CaptureReplay",
                    InvokeRegionalCup(league, "GetMatchTeam", fixture.Team1Id), InvokeRegionalCup(league, "GetMatchTeam", fixture.Team2Id));
                Require(league.TryRecordFpsMatch(fixture, seed, final.FirstScore, final.SecondScore, map, recording),
                    "Record the custom opening orders with the map.");
                var (loaded, _) = Reload(league, day.Date);
                var game = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(loaded, "FindScheduledPlayerFixture",
                    fixture.Date, ReadRegionalCup(fixture, "SeasonId"), ReadRegionalCup(fixture, "MatchId"));
                var playback = loaded.GetFpsMatchResult(game).Replay.CreatePlayback(final.FirstScore, final.SecondScore);
                playback.AdvanceTick();
                CheckIssue(playback.Capture());
            }
            finally
            {
                InvokeRegionalCup(viewer, "Dispose");
            }
            yield return null;
        }

        private static IEnumerator ValidateFpsUtilityRestock(Transform parent, int seed, Action<Selectable> click)
        {
            // Use the Train attack from RunUtilityReplay with current manager rules and real round-end money.
            const int map = 4, flash = 10001;
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Utility", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var day = league.FriendlyFixtures[0].Date;
            var fixture = league.GetDuePlayerFixture(day, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var type = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsSpectatorView");
            var viewer = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { parent, league, fixture, first, second, seed, map, null, (Action)(() => { }), null, false, false }, null);
            try
            {
                var hud = ((GameObject)ReadRegionalCup(viewer, "root")).transform;
                var sim = (LegacyFpsMatchSimulation)ReadRegionalCup(viewer, "simulation");
                void Press(string path) => click(hud.Find(path).GetComponent<Button>());
                var opening = InvokeRegionalCup(sim, "CreateOpeningEquipmentDraft", 0);
                foreach (int slot in new[] { 0, 1, 3 })
                    Require((bool)InvokeRegionalCup(opening, "TryBuy", flash, slot, slot), "Buy the Train flashes.");
                // RUSH A has no throw orders for slot 4. A donated pair must still be visible, even after death.
                Require((bool)InvokeRegionalCup(opening, "TryBuy", flash, 2, 4) &&
                    (bool)InvokeRegionalCup(opening, "TryBuy", flash, 4, 4), "Split the cost of the unused flashes.");
                Require(sim.TrySetOpeningRoundPlan(0, 1, LegacyFpsBuyMode.Custom,
                    (IReadOnlyList<LegacyFpsEquipmentOrder>)ReadRegionalCup(opening, "Orders")), "Start with the authored Train attack.");
                yield return null;
                Press("GameController/Btn_PlaySpeed");
                for (int step = 0; step < 32 && ReadRegionalCup(viewer, "roundReview") == null; step++)
                    InvokeRegionalCup(viewer, "Advance", 1.5f);
                var frames = (List<LegacyFpsMatchFrame>)ReadRegionalCup(viewer, "currentFrames");
                var events = frames.SelectMany(frame => frame.Events.Where(e => e.Kind == LegacyFpsMatchEventKind.UtilityLanded)
                    .Select(e => (frame.RoundTick, Event: e))).ToList();
                int index = events.FindIndex(e => e.Event.Side == 0 && e.Event.Utility == LegacyFpsUtility.Flashbang);
                Require(index >= 0 && index < 10, "Locate our actual flash in the opening round.");
                var (tick, entry) = events[index];
                int recipient = entry.Slot, payer = (recipient + 1) % 5;
                int frozen = sim.ElapsedTicks;
                int route = sim.GetNextRoundTactic(0).Id;
                const string records = "FPS Round History/Rounds/";
                const string orders = "FPS Custom Equipment/Purchase review/Orders/";
                const string loadouts = records + "Utility Loadouts/";
                const string shop = "FPS Custom Equipment/";
                const string store = shop + "Panel/Store/";
                const string dialog = shop + "Equipment confirmation/Animation/btn/";
                string Caption(string path) => hud.Find(path).GetComponent<Text>().text;
                Require(sim.TrySetNextRoundPlan(0, route), "Keep the chosen tactic when matching a loadout.");
                var original = sim.GetPendingNextRoundPlan(0);
                yield return null;
                Press("FPS Round Review/Round history");
                yield return null;
                Press(records + "Page/Utility");
                yield return null;
                Press(records + "Utility Feed/Loadouts");
                yield return null;
                Press(loadouts + "Previous player");
                Require(Caption(loadouts + "Round 1/Flashbang") == "2 / 0" &&
                    hud.Find(loadouts + "Round 1/Repeat") != null, "Count the two received flashes, not just paid or thrown items.");
                yield return null;
                Press(loadouts + "Round 1/Watch");
                var startClip = ReadRegionalCup(viewer, "instantReplay");
                var startHud = ((GameObject)ReadRegionalCup(startClip, "root")).transform;
                Require(((LegacyFpsMatchFrame)InvokeRegionalCup(startClip, "CaptureFrame")).RoundTick == 1 &&
                    startHud.Find("Player 1-5/selected").gameObject.activeSelf, "Watch the issued loadout before any throw.");
                yield return null;
                click(startHud.Find("Btn_Finish").GetComponent<Button>());
                yield return null;
                Press(loadouts + "Next player");
                for (int i = 0; i < recipient; i++)
                {
                    yield return null;
                    Press(loadouts + "Next player");
                }
                Require(Caption(loadouts + "Round 1/Flashbang/Text") == "1 / 1", "Count the actual landing once.");
                yield return null;
                Press(loadouts + "Round 1/Flashbang");
                var throwClip = ReadRegionalCup(viewer, "instantReplay");
                Require(((LegacyFpsMatchFrame)InvokeRegionalCup(throwClip, "CaptureFrame")).RoundTick == tick,
                    "The highlighted count must locate this player's first flash.");
                yield return null;
                click(((GameObject)ReadRegionalCup(throwClip, "root")).transform.Find("Btn_Finish").GetComponent<Button>());
                yield return null;
                Press(loadouts + "Round 1/Repeat");
                yield return null;
                Require(Caption(store + "Title").Contains("0/1") && Caption(store + "Fill utility/Text").Contains("$200") &&
                    Caption(shop + "Panel/Text").Contains($"Round 1 start · #{recipient + 1}"),
                    "Quote only the selected player's missing flash.");
                yield return null;
                Press(store + "Fill utility");
                yield return null;
                Press(dialog + "Cancel");
                Require(Caption(store + "Title").Contains("0/1") && sim.GetPendingNextRoundPlan(0) == original,
                    "Cancelling the quote must leave the draft and current plan alone.");
                yield return null;
                Press(store + "Fill utility");
                yield return null;
                Press(dialog + "Accept");
                Require(Caption(store + "Title").Contains("1/1") && !hud.Find(store + "Fill utility").GetComponent<Button>().interactable &&
                    sim.GetPendingNextRoundPlan(0) == original && sim.ElapsedTicks == frozen, "A draft fills once without advancing play.");
                yield return null;
                Press(shop + "Panel/BtnConfirm");
                yield return null;
                Press("FPS Round Tactics/Btn_Back");
                var saved = sim.GetPendingNextRoundPlan(0);
                Require(saved.TacticId == route && saved.BuyMode == LegacyFpsBuyMode.Custom &&
                    saved.Equipment.Single(order => order.purchase).to == recipient, "Save one flash and preserve the next tactic.");
                yield return null;
                Press("FPS Round Review/Round history");
                yield return null;
                Press(records + "Page/Utility");
                yield return null;
                Press(records + "Utility Feed/Loadouts");
                for (int i = 0; i < recipient; i++)
                {
                    yield return null;
                    Press(loadouts + "Next player");
                }
                yield return null;
                Press(loadouts + "Round 1/Repeat");
                Require(Caption(store + "Title").Contains("1/1") &&
                    !hud.Find(store + "Fill utility").GetComponent<Button>().interactable &&
                    hud.Find(shop + "Panel/BtnConfirm").GetComponentInChildren<Text>().text == "Keep current plan",
                    "Reopening the same round must credit pending orders without doubling them.");
                yield return null;
                Press(shop + "Panel/BtnConfirm");
                yield return null;
                Press("FPS Round Tactics/Btn_Back");
                Require(sim.GetPendingNextRoundPlan(0) == saved, "Leave an unchanged quote without a duplicate command.");
                yield return null;
                string row = records + $"Utility Feed/Event {index + 1}/";
                for (int visit = 0; visit < 3; visit++)
                {
                    yield return null;
                    Press("FPS Round Review/Round history");
                    yield return null;
                    Press(records + "Page/Utility");
                    if (visit == 0)
                    {
                        yield return null;
                        Press(row + "Locate");
                        var clip = ReadRegionalCup(viewer, "instantReplay");
                        var replay = ((GameObject)ReadRegionalCup(clip, "root")).transform;
                        Require(((LegacyFpsMatchFrame)InvokeRegionalCup(clip, "CaptureFrame")).RoundTick == tick &&
                            replay.Find($"Player 1-{recipient + 1}/selected").gameObject.activeSelf &&
                            replay.Find("Battlefield/Utility landing/Item").GetComponent<Image>().sprite.name == "Flashbang",
                            "The paused clip must isolate the requested throw.");
                        yield return null;
                        click(replay.Find("Btn_Finish").GetComponent<Button>());
                        Require(hud.Find(row).gameObject.activeInHierarchy, "Return to the same utility list.");
                    }
                    yield return null;
                    Press(row + "Restock");
                    yield return null;
                    Require(!hud.Find(orders + "Accept").GetComponent<Button>().IsInteractable(),
                        "Opening restock alone must not accept a custom plan.");
                    if (visit == 2)
                    {
                        Require(hud.Find(orders + "Prompt").GetComponent<Text>().text.Contains("2/2") &&
                            hud.Find(orders + $"Restock {payer}") == null, "Do not sell a third flash.");
                        yield return null;
                        Press(orders + "Cancel restock");
                        yield return null;
                        Press("FPS Round Tactics/Discard Changes");
                        yield return null;
                        break;
                    }
                    Require(hud.Find(orders + "Prompt").GetComponent<Text>().text.Contains("Flashbang 1/2"),
                        "Count the existing order against capacity.");
                    yield return null;
                    Press(orders + $"Restock {payer}");
                    Require(hud.Find(orders + "Feedback").GetComponent<Text>().text.Contains("Added to draft") &&
                        sim.GetPendingNextRoundPlan(0) == saved && sim.ElapsedTicks == frozen,
                        "The payer only changes the draft while the real round is paused.");
                    yield return null;
                    Press(orders + "Accept");
                    yield return null;
                    Press("FPS Round Tactics/" + (visit == 0 ? "Discard Changes" : "Btn_Back"));
                    yield return null;
                    if (visit == 0)
                        Require(sim.GetPendingNextRoundPlan(0) == saved, "Discard must retain the first order.");
                }
                var planned = sim.GetPendingNextRoundPlan(0);
                Require(planned.TacticId == route && planned.Equipment.Count(order => order.purchase) == 2 &&
                    planned.Equipment.Any(order => order.purchase && order.from == payer && order.to == recipient && order.itemId == flash),
                    "Keep the tactic, first purchase and teammate's order.");
                var unassigned = planned.Equipment.ToArray();
                int spare = Array.FindIndex(unassigned, order => order.purchase && order.from == payer && order.itemId == flash);
                unassigned[spare].to = -1;
                Require(sim.TrySetNextRoundPlan(0, route, LegacyFpsBuyMode.Custom, unassigned), "Keep a paid flash in inventory.");
                yield return null;
                Press("FPS Round Review/Round history");
                yield return null;
                Press(records + "Page/Utility");
                yield return null;
                Press(row + "Restock");
                Require(hud.Find(orders + $"Restock {payer}") == null, "Prefer an existing spare over another charge.");
                yield return null;
                Press(orders + "Use spare");
                yield return null;
                Press(orders + "Accept");
                yield return null;
                Press("FPS Round Tactics/Btn_Back");
                Require(sim.GetPendingNextRoundPlan(0).Equipment.SequenceEqual(planned.Equipment),
                    "Reassign the paid flash without changing the original order or buyer.");
                yield return null;
                Press("FPS Round Review/Btn_Finish");
                InvokeRegionalCup(viewer, "Advance", .125f);
                void CheckIssue(LegacyFpsMatchFrame frame) =>
                    Require(frame.Round == 2 && frame.RoundTick == 1 && frame.Players[recipient].Flashbangs == 2 &&
                        frame.Players[payer].RoundSpend == 200 && frame.Players[recipient].RoundSpend == 200,
                        "Issue both flashes to the thrower and charge each buyer once.");
                CheckIssue(sim.Capture());
                for (int step = 0; step < 100000 && !sim.Capture().WinnerSide.HasValue; step++)
                    sim.AdvanceTick();
                var final = sim.Capture();
                var recording = (LegacyOpeningFpsReplay)InvokeRegionalCup(viewer, "CaptureReplay",
                    InvokeRegionalCup(league, "GetMatchTeam", fixture.Team1Id), InvokeRegionalCup(league, "GetMatchTeam", fixture.Team2Id));
                Require(league.TryRecordFpsMatch(fixture, seed, final.FirstScore, final.SecondScore, map, recording),
                    "Record the map with the restock command.");
                var (loaded, _) = Reload(league, day.Date);
                var game = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(loaded, "FindScheduledPlayerFixture",
                    fixture.Date, ReadRegionalCup(fixture, "SeasonId"), ReadRegionalCup(fixture, "MatchId"));
                var playback = loaded.GetFpsMatchResult(game).Replay.CreatePlayback(final.FirstScore, final.SecondScore);
                for (int i = 0; i <= frozen; i++)
                    playback.AdvanceTick();
                CheckIssue(playback.Capture());
                var loadout = InvokeRegionalCup(playback.Capture().LastRound, "StartingUtility", 0, 4);
                Require((int)ReadRegionalCup(loadout, "Flashbangs") == 2,
                    "Rebuild the unused pair at round start from the reloaded commands.");
            }
            finally
            {
                InvokeRegionalCup(viewer, "Dispose");
            }
            yield return null;
        }

        private static IEnumerator ValidateFpsGunHandoffs(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, int map, Action<Selectable> click)
        {
            var (copy, day) = Reload(league, fixture.Date.Date);
            var due = copy.GetDuePlayerFixture(day, _ => false);
            var (first, second) = copy.GetFpsLineups(due);
            const int pistol = 402;
            var exchange = new LegacyFpsMatchSimulation((LegacyFpsMatchInput)InvokeRegionalCup(copy,
                "CreateFpsMatchInput", due, first, second, 38467, map, null));
            var orders = InvokeRegionalCup(exchange, "CreateOpeningEquipmentDraft", 0);
            Require((bool)InvokeRegionalCup(orders, "TryBuy", pistol, 2, 0) &&
                (bool)InvokeRegionalCup(orders, "TryBuy", 401, 3, 1), "Order two different pistols for teammates.");
            int gun = (int)InvokeRegionalCup(orders, "AssignedGun", 0, 1);
            Require(gun >= 0 && !(bool)InvokeRegionalCup(orders, "TrySwapGuns", gun, 0) &&
                (bool)InvokeRegionalCup(orders, "TrySwapGuns", gun, 1) &&
                exchange.TrySetOpeningRoundPlan(0, null, LegacyFpsBuyMode.Custom,
                    (IReadOnlyList<LegacyFpsEquipmentOrder>)ReadRegionalCup(orders, "Orders")),
                "Reject a self-swap and commit both new holders together.");
            exchange.AdvanceTick();
            var issuedGuns = exchange.Capture().Players;
            Require(issuedGuns[0].SecondaryWeapon == "DesertEagle" && issuedGuns[1].SecondaryWeapon == "P250" &&
                issuedGuns[2].RoundSpend == 300 && issuedGuns[3].RoundSpend == 700 &&
                issuedGuns.Take(5).Sum(player => player.RoundSpend) == 1000,
                "Issue both guns and charge each original buyer exactly once.");
            void Equip(LegacyFpsMatchSimulation match)
            {
                var draft = InvokeRegionalCup(match, "CreateOpeningEquipmentDraft", 0);
                for (int i = 0; i < 5; i++)
                    Require((bool)InvokeRegionalCup(draft, "TryBuy", pistol, i, (i + 1) % 5), "Buy a P250 for the next slot.");
                Require(match.TrySetOpeningRoundPlan(0, null, LegacyFpsBuyMode.Custom,
                    (IReadOnlyList<LegacyFpsEquipmentOrder>)ReadRegionalCup(draft, "Orders")), "Confirm the five gifts.");
            }
            // Choose a played round with at least one survivor. Never inject a gun into the next inventory.
            int seed = 38467;
            for (; seed < 38483; seed++)
            {
                var trial = new LegacyFpsMatchSimulation((LegacyFpsMatchInput)InvokeRegionalCup(copy,
                    "CreateFpsMatchInput", due, first, second, seed, map, null));
                Equip(trial);
                for (int i = 0; i < 320 && trial.Rounds.Count == 0; i++)
                    trial.AdvanceTick();
                if (trial.Rounds.Count == 1 && trial.Capture().Players.Take(5).Any(player => player.IsAlive))
                    break;
            }
            Require(seed < 38483, "Need a surviving recipient for the carry-over case.");
            var type = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsSpectatorView");
            object Viewer(LegacyOpeningLeague state, LegacyOpeningLeague.PlayerFixture game, LegacyOpeningFpsMatchResult archive) =>
                Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null, new object[]
                {
                    parent, state, game, first, second, seed, map, null, (Action)(() => { }), archive, false, null
                }, null);
            var viewer = Viewer(copy, due, null);
            try
            {
                var hud = ((GameObject)ReadRegionalCup(viewer, "root")).transform;
                var sim = (LegacyFpsMatchSimulation)ReadRegionalCup(viewer, "simulation");
                Equip(sim);
                void Advance() => InvokeRegionalCup(viewer, "Advance", 3f);
                void Press(string path) => click(hud.Find(path).GetComponent<Button>());
                yield return null;
                Press("GameController/Btn_PlaySpeed");
                for (int i = 0; i < 32 && ReadRegionalCup(viewer, "roundReview") == null; i++)
                    Advance();
                var end = sim.Capture();
                int frozen = sim.ElapsedTicks;
                int owner = end.Players.Take(5).First(player => player.IsAlive).Slot;
                int payer = (owner + 4) % 5, blocked = (owner + 1) % 5, recipient = (owner + 2) % 5;
                var next = InvokeRegionalCup(sim, "CreateNextRoundEquipmentDraft", 0);
                int route = sim.GetNextRoundTactic(0).Id;
                var reserved = InvokeRegionalCup(sim, "CreateNextRoundEquipmentDraft", 0);
                Require((bool)InvokeRegionalCup(reserved, "TryBuy", pistol, owner, blocked) &&
                    (bool)InvokeRegionalCup(reserved, "TryBuy", 401, blocked, blocked) &&
                    sim.TrySetNextRoundPlan(0, route, LegacyFpsBuyMode.Custom,
                        (IReadOnlyList<LegacyFpsEquipmentOrder>)ReadRegionalCup(reserved, "Orders")),
                    "Leave a paid P250 spare and reserve a Desert Eagle for its previous recipient.");
                yield return null;
                Press("FPS Round Review/Btn_Setting");
                yield return null;
                const string equipment = "FPS Custom Equipment/Panel/";
                Require(hud.Find(equipment + "Previous purchases").gameObject.activeInHierarchy,
                    "A saved custom plan must open directly, even before the buyer has been selected.");
                yield return null;
                Press(equipment + "Previous purchases");
                var lines = hud.Find("FPS Custom Equipment/FPS Purchase Receipt/Panel/Lines");
                Require(lines.Find($"Spares {owner}") == null && lines.Find($"Repeat {owner}") == null &&
                    lines.Find($"Unavailable {owner}").GetComponent<Text>().text == "Review existing order first" &&
                    lines.Find($"Recipient {owner}").GetComponent<Text>().text.StartsWith($"{blocked + 1} · "),
                    "Neither buying nor assigning a spare can push out a paid gun.");
                yield return null;
                Press("FPS Custom Equipment/FPS Purchase Receipt/Panel/BtnConfirm");
                yield return null;
                Press(equipment + "Back to tactics");
                yield return null;
                Press("FPS Round Tactics/Discard Changes");
                yield return null;
                Require((bool)InvokeRegionalCup(next, "TryBuy", pistol, blocked, blocked) &&
                    sim.TrySetNextRoundPlan(0, route, LegacyFpsBuyMode.Custom,
                        (IReadOnlyList<LegacyFpsEquipmentOrder>)ReadRegionalCup(next, "Orders")), "Reserve one paid pistol.");
                var saved = sim.GetPendingNextRoundPlan(0);
                const string records = "FPS Round History/Rounds/";
                const string feed = records + "Gun Feed/";
                const string shop = "FPS Custom Equipment/";
                const string review = shop + "Purchase review/Orders/";
                string row = feed + $"Event {payer + 1}/";
                for (int attempt = 0; attempt < 2; attempt++)
                {
                    yield return null;
                    Press("FPS Round Review/Round history");
                    yield return null;
                    Press(records + "Page/Weapons");
                    Require(hud.Find(row + "Action").GetComponent<Text>().text == "CT · Team buy" &&
                        hud.Find(row + "Weapon icon").GetComponent<Image>().sprite.name == "P250" &&
                        hud.Find(row + "To/Text").GetComponent<Text>().text == $"{owner + 1} · {end.Players[owner].Nickname}",
                        "Index the executed team purchase by recipient, not payer.");
                    if (attempt == 0)
                    {
                        yield return null;
                        Press(row + "To");
                        var clip = parent.Find("FPS Instant Replay");
                        Require(clip.Find($"Player 1-{owner + 1}/selected").gameObject.activeSelf,
                            "A handoff clip must follow its recipient.");
                        yield return null;
                        click(clip.Find("Btn_Finish").GetComponent<Button>());
                    }
                    yield return null;
                    Press(row + "Assign");
                    yield return null;
                    Require(hud.Find(review + "Cost 0").GetComponent<Text>().text == "Owned" &&
                        !hud.Find(review + $"Give {blocked}").GetComponent<Button>().interactable &&
                        hud.Find(review + "Buyer 0").GetComponent<Text>().text == end.Players[owner].Nickname,
                        "Only offer the carried gun. Protect paid orders and show the current owner.");
                    yield return null;
                    Press(review + $"Give {recipient}");
                    Require(sim.GetPendingNextRoundPlan(0) == saved && sim.ElapsedTicks == frozen, "Only change the draft.");
                    yield return null;
                    Press(review + "Accept");
                    if (hud.Find(shop + "Equipment confirmation") != null)
                    {
                        yield return null;
                        Press(shop + "Equipment confirmation/Animation/btn/Accept");
                    }
                    yield return null;
                    Press("FPS Round Tactics/" + (attempt == 0 ? "Discard Changes" : "Btn_Back"));
                    yield return null;
                    if (attempt == 0)
                        Require(sim.GetPendingNextRoundPlan(0) == saved, "Discard must leave the original order intact.");
                }
                var plan = sim.GetPendingNextRoundPlan(0);
                Require(plan.TacticId == route && plan.Equipment.Single(order => order.purchase).to == blocked &&
                    plan.Equipment.Any(order => !order.purchase && order.from == owner && order.to == recipient && order.itemId == pistol),
                    "Save the transfer and retain the tactic and paid order.");
                yield return null;
                Press("FPS Round Review/Btn_Finish");
                InvokeRegionalCup(viewer, "Advance", .125f);
                var issued = sim.Capture();
                Require(issued.Round == 2 && issued.Players[recipient].SecondaryWeapon == "P250" &&
                    issued.Players[owner].SecondaryWeapon == "USP" && issued.Players.Take(5).Sum(p => p.RoundSpend) == 300,
                    "Issue the carried weapon without charging for it again.");

                for (int tick = 0; tick < 100000 && !sim.Capture().WinnerSide.HasValue; tick++)
                    sim.AdvanceTick();
                var final = sim.Capture();
                var replay = (LegacyOpeningFpsReplay)InvokeRegionalCup(viewer, "CaptureReplay",
                    InvokeRegionalCup(copy, "GetMatchTeam", due.Team1Id), InvokeRegionalCup(copy, "GetMatchTeam", due.Team2Id));
                Require(final.WinnerSide.HasValue && copy.TryRecordFpsMatch(due, seed, final.FirstScore, final.SecondScore, map, replay),
                    "Save the real map containing the handoff.");
                var (loaded, _) = Reload(copy, day);
                var game = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(loaded, "FindScheduledPlayerFixture",
                    due.Date, ReadRegionalCup(due, "SeasonId"), ReadRegionalCup(due, "MatchId"));
                InvokeRegionalCup(viewer, "Dispose");
                viewer = Viewer(loaded, game, loaded.GetFpsMatchResult(game));
                hud = ((GameObject)ReadRegionalCup(viewer, "root")).transform;
                yield return null;
                Press("Btn_Setting");
                for (int step = 0; step < 120 && hud.Find(records + "Page") == null; step++)
                    Advance();
                yield return null;
                Press(records + "Page/Weapons");
                var transfer = hud.Find(feed).GetComponentsInChildren<Transform>().Single(node =>
                    node.name.StartsWith("Event ") && node.Find("Time").GetComponent<Text>().text == "2 / 00:00" &&
                    node.Find("To/Text").GetComponent<Text>().text.StartsWith($"{recipient + 1} · ") &&
                    node.Find("Action").GetComponent<Text>().text == "CT · Handoff");
                Require(transfer.Find("Assign") == null, "Saved weapon logs must be read-only.");
                yield return null;
                click(transfer.Find("To").GetComponent<Button>());
                Advance();
                var resumed = (LegacyFpsMatchFrame)InvokeRegionalCup(viewer, "CaptureFrame");
                Require(resumed.Round == 2 && resumed.RoundTick == 1 && resumed.Players[recipient].SecondaryWeapon == "P250" &&
                    (bool)ReadRegionalCup(viewer, "paused"), "Replay the executed transfer after JSON reload.");
            }
            finally
            {
                InvokeRegionalCup(viewer, "Dispose");
            }
            yield return null;
        }

        private static IEnumerator ValidateFpsReplayBoundaries(Transform parent, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, int map, Action<Selectable> click)
        {
            var (copy, day) = Reload(league, fixture.Date.Date);
            var due = copy.GetDuePlayerFixture(day, _ => false);
            var (first, second) = copy.GetFpsLineups(due);
            int settlements = 0;
            Action<LegacyFpsMatchFrame> settle = _ => settlements++;
            var type = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsSpectatorView");
            var viewer = Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { parent, copy, due, first, second, 38467, map, settle, (Action)(() => { }), null, false, null }, null);
            try
            {
                var hud = ((GameObject)ReadRegionalCup(viewer, "root")).transform;
                var simulation = (LegacyFpsMatchSimulation)ReadRegionalCup(viewer, "simulation");
                yield return null;
                click(hud.Find("Player 2-1").GetComponent<Button>());
                yield return null;
                click(hud.Find("GameController/Btn_PlaySpeed").GetComponent<Button>());
                for (int round = 1; round <= 120; round++)
                {
                    for (int i = 0; i < 32 && ReadRegionalCup(viewer, "roundReview") == null; i++)
                        InvokeRegionalCup(viewer, "Advance", 3f);
                    var panel = hud.Find("FPS Round Review");
                    Require(panel != null && simulation.Rounds.Count == round, "Expected the next completed live round.");
                    bool final = simulation.Capture().WinnerSide.HasValue;
                    if (round == LegacyFpsMatchSimulation.RegulationRounds / 2 + 1 || final)
                        foreach (var viewStep in ValidateLiveFightPages(viewer, hud, panel, simulation, click))
                            yield return viewStep;
                    if (round == LegacyFpsMatchSimulation.RegulationRounds / 2 || final)
                    {
                        int before = simulation.ElapsedTicks;
                        yield return null;
                        click(panel.Find("Round history").GetComponent<Button>());
                        var records = hud.Find("FPS Round History/Rounds");
                        yield return null;
                        click(records.Find("Page/Pick round").GetComponent<Button>());
                        var picker = records.Find("Round picker");
                        var finished = simulation.Rounds.Last();
                        var winner = picker.Find($"Round {round}/Winner").GetComponent<Image>();
                        Require(winner.sprite != null && (winner.rectTransform.anchoredPosition.y > 0) == (finished.WinnerSide == 0) &&
                            picker.Find($"Round {round + 1}") == null && picker.Find("Next stage") == null &&
                            picker.Find("Following").GetComponent<Text>().text.EndsWith(simulation.Capture().Players[5].Nickname),
                            "Show only settled rounds in this stage, on the winning team's row, following the pinned opponent.");
                        if (!final)
                        {
                            yield return null;
                            click(picker.Find("Choose player").GetComponent<Button>());
                            yield return null;
                            var roster = records.Find("Round roster");
                            click(roster.Find("TeamSwitch/Bth_Team1").GetComponent<Button>());
                            yield return null;
                            click(roster.Find("Team 1/Player 2").GetComponent<Button>());
                            yield return null;
                            click(picker.Find($"Round {round}").GetComponent<Button>());
                            var instant = parent.Find("FPS Instant Replay");
                            Require(instant.Find("Player 1-2/selected").gameObject.activeSelf &&
                                instant.Find("GameController/Btn_Play").GetComponent<Button>().image.sprite.name == "btn_play",
                                "Preview the chosen player's opening without repinning the live match.");
                            yield return null;
                            click(instant.Find("Btn_Finish").GetComponent<Button>());
                            yield return null;
                            Require(picker.gameObject.activeInHierarchy && hud.Find("Player 2-1/selected").gameObject.activeSelf &&
                                simulation.ElapsedTicks == before, "Returning must preserve the live pin and paused round review.");
                        }
                        else if (finished.Overtime > 0)
                        {
                            yield return null;
                            click(picker.Find("Previous stage").GetComponent<Button>());
                            yield return null;
                            click(records.Find("Round picker/Next stage").GetComponent<Button>());
                            picker = records.Find("Round picker");
                            Require(picker.Find($"Round {round}") != null && picker.Find("Round 1") == null,
                                "Returning to overtime must use absolute round numbers.");
                        }
                        yield return null;
                        click(picker.Find("Rounds").GetComponent<Button>());
                        yield return null;
                        click(records.Find("Page/Weapons").GetComponent<Button>());
                        var guns = records.Find("Gun Feed");
                        Require(guns.GetComponentsInChildren<Button>().All(button => button.name != "Assign") &&
                            (guns.Find("Next round") == null) == final,
                            "No carried inventory may cross the economy reset or final round.");
                        yield return null;
                        click(guns.Find("Filter").GetComponent<Button>());
                        Require(records.Find("Gun Feed/Round").GetComponent<Text>().text.EndsWith(simulation.Capture().Players[5].Nickname) &&
                            records.Find("Gun Feed/Filter/Text").GetComponent<Text>().text == "All players",
                            "Use the pinned team and starting slot even after switching sides.");
                        yield return null;
                        click(records.Find("Gun Feed/Rounds").GetComponent<Button>());
                        yield return null;
                        click(records.Find("Page/Utility").GetComponent<Button>());
                        var utility = records.Find("Utility Feed");
                        Require((utility.Find("Next round") == null) == final &&
                            (!final || utility.GetComponentsInChildren<Button>().All(button => button.name != "Restock")),
                            "A side switch still allows a new buy. The final round cannot take orders.");
                        yield return null;
                        click(utility.Find("Filter").GetComponent<Button>());
                        utility = records.Find("Utility Feed");
                        Require(utility.Find("Round").GetComponent<Text>().text.EndsWith(simulation.Capture().Players[5].Nickname) &&
                            utility.GetComponentsInChildren<Button>().All(button => button.name != "Restock"),
                            "Never restock an opponent's utility, including after a side switch.");
                        yield return null;
                        click(utility.Find("Loadouts").GetComponent<Button>());
                        var carried = records.Find("Utility Loadouts");
                        Require(carried.Find("Next round") == null && carried.Find($"Round {round}/Watch") != null &&
                            carried.GetComponentsInChildren<Button>().All(button => button.name != "Repeat"),
                            "Start with the pinned opponent and the current page.");
                        yield return null;
                        click(carried.Find("Switch team").GetComponent<Button>());
                        carried = records.Find("Utility Loadouts");
                        Require((carried.Find("Next round") == null) == final &&
                            (!final || carried.GetComponentsInChildren<Button>().All(button => button.name != "Repeat")) &&
                            carried.Find($"Round {round}/Watch/Text").GetComponent<Text>().text ==
                                $"{round} / {(simulation.Rounds.Last().FirstOnDefense ? "CT" : "T")}",
                            "Use historical sides for display. Only an unfinished game can offer fresh utility.");
                        yield return null;
                        click(carried.Find("Log").GetComponent<Button>());
                        Require(records.Find("Utility Feed/Round").GetComponent<Text>().text.EndsWith(simulation.Capture().Players[5].Nickname),
                            "Browsing loadouts must not change the pinned player or filter.");
                        yield return null;
                        click(records.Find("Return").GetComponent<Button>());
                        Require(panel.Find("Watch round/Text").GetComponent<Text>().text == "Watch round",
                            "Both the switch and the final review must allow playback.");
                        yield return null;
                        click(panel.Find("Watch round").GetComponent<Button>());
                        var clip = parent.Find("FPS Instant Replay");
                        Require(clip.Find("Player 2-1/selected").gameObject.activeSelf &&
                            clip.GetComponentsInChildren<Button>().Any(button => button.name == "Pin and show fights 2"),
                            "Replaying the whole round must inherit the live selection across side changes.");
                        var reuse = clip.Find("Reuse round tactic");
                        string side = simulation.Rounds.Last().FirstOnDefense ? "T" : "CT";
                        Require(final ? reuse == null : !reuse.GetComponent<Button>().IsInteractable() &&
                            reuse.Find("Text").GetComponent<Text>().text == $"Round 16 · {side}\nTactic unavailable",
                            "A side switch must block the outgoing tactic. The final clip must offer no next round.");
                        yield return null;
                        click(clip.Find("Btn_Setting").GetComponent<Button>());
                        for (int i = 0; i < 30; i++)
                            InvokeRegionalCup(viewer, "Advance", 3f);
                        yield return null;
                        click(clip.Find("Btn_Finish").GetComponent<Button>());
                        Require(simulation.ElapsedTicks == before && settlements == 0 && panel.gameObject.activeInHierarchy,
                            "Playing to a boundary must not settle or advance the real fixture.");
                        if (!final)
                        {
                            yield return null;
                            click(panel.Find("Btn_Setting").GetComponent<Button>());
                            yield return null;
                            click(hud.Find("FPS Round Tactics/Plan utility").GetComponent<Button>());
                            yield return null;
                            var shop = hud.Find("FPS Custom Equipment/Panel");
                            Require(shop.Find("Text").GetComponent<Text>().text.StartsWith($"{side} · {simulation.GetNextRoundTactic(0).Name} · ") &&
                                Enumerable.Range(1, 5).All(i => shop.Find($"Player/Player{i}/money/money").GetComponent<Text>().text == "$800") &&
                                (shop.Find("Store/Title").GetComponent<Text>().text.StartsWith("Ready: 0/") ||
                                 shop.Find("Store/Title").GetComponent<Text>().text.Contains("no planned throws")),
                                "Halftime utility must use the incoming tactic and fresh pistol wallets.");
                            yield return null;
                            click(shop.Find("Back to tactics").GetComponent<Button>());
                            yield return null;
                            click(hud.Find("FPS Round Tactics/Discard Changes").GetComponent<Button>());
                            Require(simulation.ElapsedTicks == before && simulation.GetPendingNextRoundPlan(0) == null,
                                "Inspecting the new side must not create a buy command.");
                        }
                    }
                    yield return null;
                    click(panel.Find("Btn_Finish").GetComponent<Button>());
                    if (final)
                        break;
                    if (round == LegacyFpsMatchSimulation.RegulationRounds / 2)
                    {
                        int frozen = simulation.ElapsedTicks;
                        var toggle = hud.Find("GameController/Btn_Play").GetComponent<Button>();
                        yield return null;
                        click(toggle);
                        var log = hud.Find("GameLogger");
                        var text = log.Find("Scroll View/Viewport/Content/TextMeshPro Text").GetComponent<TMP_Text>();
                        var older = log.Find("Older log").GetComponent<Button>();
                        var newer = log.Find("Newer log").GetComponent<Button>();
                        string latest = text.text;
                        Require(older.IsInteractable() && !newer.IsInteractable(), "Pause at the newest page of the match log.");
                        yield return null;
                        click(older);
                        InvokeRegionalCup(viewer, "Advance", 3f);
                        Require(text.text != latest && simulation.ElapsedTicks == frozen, "Earlier events must survive log paging.");
                        yield return null;
                        click(newer);
                        Require(text.text == latest, "Return to the latest events without advancing the match.");
                        yield return null;
                        click(older);
                        yield return null;
                        click(toggle);
                        Require(text.text == latest && !older.gameObject.activeSelf, "Resume following the live log.");
                    }
                    yield return null;
                }
                Require(settlements == 1, "Only confirming the final review may settle the live map.");
            }
            finally
            {
                InvokeRegionalCup(viewer, "Dispose");
            }
            yield return null;
        }

        private static IEnumerable ValidateLiveFightPages(object live, Transform hud, Transform review,
            LegacyFpsMatchSimulation simulation, Action<Selectable> click)
        {
            int tick = simulation.ElapsedTicks;
            var player = simulation.Capture().Players[5];
            yield return null;
            click(review.Find("Round history").GetComponent<Button>());
            var history = hud.Find("FPS Round History/Rounds");
            var page = history.Find("Page");
            Require(history.Find("Return/Text").GetComponent<Text>().text == "Back to round review" &&
                page.Find("Player fights/Text").GetComponent<Text>().text == $"Fights · {player.Nickname}",
                "The same slot must remain pinned after the side switch.");
            yield return null;
            click(page.Find("Player fights").GetComponent<Button>());
            // Opening the same player's feed again restores the last clip, which may be on a later page.
            for (int back = 0; back <= player.Kills + player.Deaths; back++)
            {
                var previous = history.Find("Kill Feed/Previous")?.GetComponent<Button>();
                if (previous == null || !previous.interactable)
                    break;
                yield return null;
                click(previous);
            }
            int count = 0;
            Transform feed;
            do
            {
                feed = history.Find("Kill Feed");
                Require(feed.Find("Hint").GetComponent<Text>().text.Contains("only the replay view") &&
                    feed.Find("Round").GetComponent<Text>().text ==
                    $"{player.Nickname} · Kills {player.Kills} · Deaths {player.Deaths}",
                    "Live fights must match the current totals without future rounds.");
                foreach (Transform row in feed)
                {
                    if (!row.name.StartsWith("Kill ", StringComparison.Ordinal))
                        continue;
                    int number = int.Parse(row.Find("Time").GetComponent<Text>().text.Split('/')[0]);
                    bool defense = !simulation.Rounds[number - 1].FirstOnDefense;
                    string name = (defense ? "CT · " : "T · ") + player.Nickname;
                    Require(row.Find("Killer").GetComponent<Text>().text == name ||
                        row.Find("Victim").GetComponent<Text>().text == name,
                        "The faction must come from the recorded round, not the current side.");
                    count++;
                }
                var next = feed.Find("Next")?.GetComponent<Button>();
                if (next == null || !next.interactable)
                    break;
                yield return null;
                click(next);
            } while (count <= player.Kills + player.Deaths);
            Require(count == player.Kills + player.Deaths,
                $"Each completed player fight must appear once. Found {count} for {player.Kills} kills and {player.Deaths} deaths.");
            if (count > 0)
            {
                yield return null;
                click(feed.Find("Kill 1/Watch").GetComponent<Button>());
                for (int i = 0; i < 128 && ReadRegionalCup(live, "instantReplay") == null; i++)
                    InvokeRegionalCup(live, "Advance", .1f);
                var clip = ReadRegionalCup(live, "instantReplay");
                var root = ((GameObject)ReadRegionalCup(clip, "root")).transform;
                Require(root.Find("Player 2-1/selected").gameObject.activeSelf && (bool)ReadRegionalCup(clip, "paused"),
                    "Opening a fight from the last page must follow the pinned player.");
                yield return null;
                click(root.Find("Btn_Finish").GetComponent<Button>());
                Require(feed.gameObject.activeInHierarchy, "Back must keep the same page of fights.");
            }
            yield return null;
            click(feed.Find("Rounds").GetComponent<Button>());
            Require(page.gameObject.activeInHierarchy, "Closing the filtered feed must preserve the original round page.");
            yield return null;
            click(history.Find("Return").GetComponent<Button>());
            Require(simulation.ElapsedTicks == tick && review.gameObject.activeInHierarchy,
                "A late-round or final review must remain paused after reading player fights.");
        }

        private static IEnumerable ValidateFpsInstantReplay(object live, Transform review, LegacyFpsMatchSimulation simulation,
            Action<Selectable> click)
        {
            var plan = simulation.GetPendingNextRoundPlan(0);
            int tick = simulation.ElapsedTicks;
            int orders = simulation.TacticCommands.Count;
            var original = simulation.Capture();
            var watch = review.Find("Watch round").GetComponent<Button>();
            Require(watch.transform.Find("Text").GetComponent<Text>().text == "回看本回合",
                "The round review must expose the original setting button style for instant replay.");
            yield return null;
            click(watch);
            var viewer = ReadRegionalCup(live, "instantReplay");
            var hud = ((GameObject)ReadRegionalCup(viewer, "root")).transform;
            LegacyFpsMatchFrame Frame() => (LegacyFpsMatchFrame)InvokeRegionalCup(viewer, "CaptureFrame");
            void Advance(float delta) => InvokeRegionalCup(live, "Advance", delta);
            Advance(6);
            Require(!review.gameObject.activeInHierarchy && hud.gameObject.activeInHierarchy &&
                Frame().RoundTick == 1 && Frame().Round == original.Round && Frame().FirstTactic == original.FirstTactic &&
                hud.Find("Btn_Setting/Text").GetComponent<Text>().text == "从头回看" &&
                hud.Find("Reuse round tactic/Text").GetComponent<Text>().text == "第 2 回合沿用\n" + original.FirstTactic &&
                !hud.Find("GameController/Btn_NextRound").gameObject.activeSelf,
                "Instant replay must start paused after the opening orders, without a route into the next round.");
            yield return null;
            click(hud.Find("Player 1-1/stat/M/View purchases").GetComponent<Button>());
            var receipt = hud.Find("FPS Purchase Receipt/Panel");
            Require(receipt.Find("Lines/Spend").GetComponent<Text>().text.Contains("实付 $300") &&
                receipt.Find("Lines/Item 0").GetComponent<Text>().text == "P250" &&
                receipt.Find("Lines/Repeat 0") == null, "The paused clip must show only the actual opening buy.");
            yield return null;
            click(receipt.Find("BtnConfirm").GetComponent<Button>());
            Advance(1);
            Require(Frame().RoundTick == 1, "Closing a receipt must preserve an already paused clip.");
            yield return null;
            click(hud.Find("GameController/Btn_PlaySpeed").GetComponent<Button>());
            yield return null;
            click(hud.Find("GameController/Btn_Play").GetComponent<Button>());
            Advance(.25f);
            Require(Frame().RoundTick == 3, "The clip must use its own speed and play controls.");
            for (int i = 0; i < 30; i++)
                Advance(3);
            Require((bool)ReadRegionalCup(viewer, "paused") && Frame().LastRound == original.LastRound &&
                Frame().RoundTick == original.RoundTick && Frame().Players.Select(p => p.Money)
                    .SequenceEqual(original.Players.Select(p => p.Money)),
                "Only recorded frames may play. The clip must stop at the actual settlement.");
            yield return null;
            click(hud.Find("Btn_Setting").GetComponent<Button>());
            Require(Frame().RoundTick == 1 && !(bool)ReadRegionalCup(viewer, "paused"),
                "Restart round must rewind the clip without simulating a new round.");
            yield return null;
            click(hud.Find("Btn_Finish").GetComponent<Button>());
            Advance(6);
            Require(review.gameObject.activeInHierarchy && !hud.gameObject.activeSelf &&
                simulation.ElapsedTicks == tick && simulation.GetPendingNextRoundPlan(0) == plan &&
                simulation.TacticCommands.Count == orders && review.Find("txt_tip").GetComponent<Text>().text == "倒计时已暂停",
                "Returning must preserve both live orders and the paused review.");
            var icon = review.Find($"RoundHistory/Team{original.LastRound.WinnerSide + 1}/Round 1");
            yield return null;
            click(icon.GetComponent<Button>());
            viewer = ReadRegionalCup(live, "instantReplay");
            hud = ((GameObject)ReadRegionalCup(viewer, "root")).transform;
            Require(Frame().Round == 1 && Frame().RoundTick == 1, "The win icon must open its own round.");
            yield return null;
            click(hud.Find("Btn_Finish").GetComponent<Button>());
        }

        private static IEnumerable ValidateFpsReportSpending(Transform report, LegacyOpeningHomeView home,
            LegacyOpeningFpsMatchResult game, Action<Selectable> click)
        {
            var player = game.Statistics.Players.Single(row => row.Side == 0 && row.Slot == 0);
            var amount = report.Find("Common/Statistics/team1/player1/AvgDamage");
            yield return null;
            click(amount.GetComponent<Button>());
            var viewer = ReadRegionalCup(home, "fpsSpectator");
            var hud = ((GameObject)ReadRegionalCup(viewer, "root")).transform;
            var history = hud.Find("FPS Round History/Rounds");
            for (int step = 0; step < 120 && history.Find("Spending") == null; step++)
                InvokeRegionalCup(viewer, "Advance", .25f);
            var page = history.Find("Spending");
            Require(page != null && page.Find("Round").GetComponent<Text>().text ==
                $"{player.Nickname} · Spent on this map ${player.TotalSpend}" &&
                page.Find("Round 1/Spend").GetComponent<Text>().text == "$300" &&
                page.Find("Round 1/After buy").GetComponent<Text>().text == "$500" &&
                page.Find("Round 2/Receipt/Text").GetComponent<Text>().text == "Eco" &&
                history.Find("Return/Text").GetComponent<Text>().text == "Back to report",
                "Use the executed eco buy, never the custom plan it superseded.");
            yield return null;
            click(page.Find("Round 2/Receipt").GetComponent<Button>());
            var eco = hud.Find("FPS Round History/FPS Purchase Receipt/Panel");
            Require(eco.Find("Text").GetComponent<Text>().text.Contains("Round 2") &&
                eco.Find("Text").GetComponent<Text>().text.Contains("Eco") &&
                eco.Find("Player/Player1/money/money").GetComponent<Text>().text ==
                    page.Find("Round 2/After buy").GetComponent<Text>().text && eco.Find("Lines/Repeat 0") == null,
                "The archived preset receipt must match the post-buy column and stay read-only.");
            yield return null;
            click(eco.Find("BtnConfirm").GetComponent<Button>());
            yield return null;
            click(page.Find("Next").GetComponent<Button>());
            page = history.Find("Spending");
            string incoming = game.Replay.Input.FirstOnDefense ? "T" : "CT";
            Require(page.Find("Round 16/Side").GetComponent<Text>().text == $"16 · {incoming}",
                "The ledger must keep the same slot across the side switch.");
            yield return null;
            click(page.Find("Previous").GetComponent<Button>());
            page = history.Find("Spending");
            yield return null;
            click(page.Find("Round 1/Receipt").GetComponent<Button>());
            var receipt = hud.Find("FPS Round History/FPS Purchase Receipt/Panel");
            Require(receipt.Find("Lines/Item 0").GetComponent<Text>().text == "P250" &&
                receipt.Find("Player/Player1/money/money").GetComponent<Text>().text == "$500" &&
                receipt.Find("Lines/Repeat 0") == null && !history.Find("Return").GetComponent<Button>().IsInteractable(),
                "The reopened report must show post-buy cash, without letting the player order or leave through a modal.");
            yield return null;
            click(receipt.Find("BtnConfirm").GetComponent<Button>());
            Require(((LegacyOpeningFpsReplayPlayback)ReadRegionalCup(viewer, "playback")).ElapsedTicks == 0,
                "Indexing and reading a receipt may not seek the visible replay.");
            yield return null;
            click(page.Find("Round 1/Watch").GetComponent<Button>());
            yield return null;
            click(hud.Find("Player 1-1/stat/M/View purchases").GetComponent<Button>());
            receipt = hud.Find("FPS Purchase Receipt/Panel");
            Require(receipt.Find("Lines/Cost 0").GetComponent<Text>().text == "$300" &&
                hud.Find("Player 1-1/selected").gameObject.activeSelf,
                "Watching the start must preserve the selected buyer and actual payment.");
            yield return null;
            click(receipt.Find("BtnConfirm").GetComponent<Button>());
            yield return null;
            click(hud.Find("Back to spending").GetComponent<Button>());
            yield return null;
            history = hud.Find("FPS Round History/Rounds");
            click(history.Find("Spending/Next").GetComponent<Button>());
            yield return null;
            click(history.Find("Spending/Choose player").GetComponent<Button>());
            yield return null;
            var picker = history.Find("Spending roster");
            click(picker.Find("TeamSwitch/Bth_Team2").GetComponent<Button>());
            yield return null;
            click(picker.Find("Team 2/Player 1").GetComponent<Button>());
            yield return null;
            page = history.Find("Spending");
            var opponent = game.Statistics.Players.Single(row => row.Side == 1 && row.Slot == 0);
            string opponentTitle = $"{opponent.Nickname} · Spent on this map ${opponent.TotalSpend}";
            Require(page.Find("Round").GetComponent<Text>().text == opponentTitle &&
                page.Find("Round 16/Side").GetComponent<Text>().text == $"16 · {(incoming == "CT" ? "T" : "CT")}" &&
                hud.Find("Player 1-1/selected").gameObject.activeSelf,
                "Switch ledgers on the same page without repinning the replay.");
            click(page.Find("Round 16/Receipt").GetComponent<Button>());
            yield return null;
            receipt = hud.Find("FPS Round History/FPS Purchase Receipt/Panel");
            click(receipt.Find("Player/Player2").GetComponent<Button>());
            yield return null;
            string after = receipt.Find("Player/Player2/money/money").GetComponent<Text>().text;
            click(receipt.Find("Watch opening").GetComponent<Button>());
            var playback = (LegacyOpeningFpsReplayPlayback)ReadRegionalCup(viewer, "playback");
            for (int step = 0; step < 60 && playback.Capture().Round < 16; step++)
                InvokeRegionalCup(viewer, "Advance", .25f);
            var start = playback.Capture();
            Require(start.Round == 16 && start.RoundTick == 1 && (bool)ReadRegionalCup(viewer, "paused") &&
                hud.Find("Player 2-2/selected").gameObject.activeSelf && after == "$" + start.Players[6].Money,
                "At the side switch, follow the receipt filter and pause after executing the actual purchases.");
            yield return null;
            click(hud.Find("Back to spending").GetComponent<Button>());
            yield return null;
            history = hud.Find("FPS Round History/Rounds");
            Require(history.Find("Spending/Round").GetComponent<Text>().text == opponentTitle &&
                history.Find("Spending/Round 16") != null && history.Find("Return/Text").GetComponent<Text>().text == "Back to report" &&
                playback.Capture().RoundTick == 1,
                "Restore the initiating player's ledger page, not the temporary receipt filter.");
            click(history.Find("Return").GetComponent<Button>());
            Require(report.gameObject.activeInHierarchy && amount.GetComponent<Button>().IsInteractable(),
                "Leaving the replay must return to the original report.");
        }

        private static IEnumerable ValidateFpsReportFights(Transform report, LegacyOpeningHomeView home,
            LegacyOpeningFpsMatchResult game, Action<Selectable> click)
        {
            var player = game.Statistics.Players.Where(item => item.Side == 1)
                .OrderByDescending(item => item.Kills + item.Deaths).First();
            yield return null;
            click(report.Find($"Common/Statistics/team2/player{player.Slot + 1}/name").GetComponent<Button>());
            var overlay = report.Find("FPS Report Profile");
            var card = overlay.Find("Map Player");
            var detail = overlay.Find("Current Player").GetComponentInChildren<LegacyOpeningPlayerDetail>();
            var ability = (Button)ReadRegionalCup(detail, "abilityTab");
            yield return null;
            click(ability);
            Require(!ability.interactable && (int)ReadRegionalCup(detail, "displayedMemberId") == player.MemberId &&
                card.Find("Nickname").GetComponent<Text>().text == player.Nickname &&
                card.Find("Starting Abilities").GetComponent<Text>().text.Contains("Awareness") &&
                card.Find("Player Fights/txt_timer").GetComponent<Text>().text == "View fights on this map",
                "An English rematch report must distinguish the opponent's current profile from recorded abilities.");
            yield return null;
            click(card.Find("Next Player").GetComponent<Button>());
            yield return null;
            click(card.Find("Previous Player").GetComponent<Button>());
            yield return null;
            click(card.Find("Player Utility").GetComponent<Button>());
            var utilityViewer = ReadRegionalCup(home, "fpsSpectator");
            var records = ((GameObject)ReadRegionalCup(utilityViewer, "root")).transform.Find("FPS Round History/Rounds");
            for (int step = 0; step < 120 && records.Find("Utility Feed") == null; step++)
                InvokeRegionalCup(utilityViewer, "Advance", .25f);
            Require(records.Find("Utility Feed/Round").GetComponent<Text>().text == $"Utility log · {player.Nickname}" &&
                records.Find("Utility Feed/Filter/Text").GetComponent<Text>().text == "All players" &&
                records.Find("Return/Text").GetComponent<Text>().text == "Back to profile" &&
                records.Find("Utility Feed/Next round") == null &&
                ((LegacyOpeningFpsReplayPlayback)ReadRegionalCup(utilityViewer, "playback")).ElapsedTicks == 0,
                "Reports must open the recorded player's read-only utility feed, even when empty.");
            yield return null;
            click(records.Find("Utility Feed/Loadouts").GetComponent<Button>());
            var loadouts = records.Find("Utility Loadouts");
            Require(loadouts.Find("Round").GetComponent<Text>().text.EndsWith(player.Nickname) &&
                loadouts.Find("Round 1/Watch") != null && loadouts.Find("Next round") == null,
                "Include rounds without throws on the archived player's page.");
            yield return null;
            click(loadouts.Find("Switch team").GetComponent<Button>());
            loadouts = records.Find("Utility Loadouts");
            Require(loadouts.GetComponentsInChildren<Button>().All(button => button.name != "Repeat") &&
                ((LegacyOpeningFpsReplayPlayback)ReadRegionalCup(utilityViewer, "playback")).ElapsedTicks == 0,
                "Neither team can order from a report.");
            if (loadouts.Find("Next") is { } nextPage)
            {
                yield return null;
                click(nextPage.GetComponent<Button>());
                Require(records.Find("Utility Loadouts/Round 11") != null, "Page through rounds, not just landing events.");
                yield return null;
                click(records.Find("Utility Loadouts/Previous").GetComponent<Button>());
            }
            yield return null;
            click(records.Find("Return").GetComponent<Button>());
            Require(overlay.gameObject.activeInHierarchy && !ability.interactable &&
                card.Find("Nickname").GetComponent<Text>().text == player.Nickname, "Preserve the selected player and tab.");
            yield return null;
            click(card.Find("Player Fights").GetComponent<Button>());
            var viewer = ReadRegionalCup(home, "fpsSpectator");
            var hud = report.parent.GetComponentsInChildren<Transform>().Single(item => item.name == "FPS Replay");
            var history = hud.Find("FPS Round History/Rounds");
            for (int step = 0; step < 120 && history.Find("Kill Feed") == null; step++)
                InvokeRegionalCup(viewer, "Advance", .25f);
            Require(!report.gameObject.activeSelf && history.Find("Kill Feed/Round").GetComponent<Text>().text ==
                $"{player.Nickname} · Kills {player.Kills} · Deaths {player.Deaths}" &&
                history.Find("Return/Text").GetComponent<Text>().text == "Back to profile" &&
                ((LegacyOpeningFpsReplayPlayback)ReadRegionalCup(viewer, "playback")).ElapsedTicks == 0,
                "The restored map must open the selected opponent's checked fights before playback advances.");
            yield return null;
            click(history.Find("Kill Feed/Kill 1/Watch").GetComponent<Button>());
            for (int step = 0; step < 100 && (int)ReadRegionalCup(viewer, "seekRound") != 0; step++)
                InvokeRegionalCup(viewer, "Advance", .25f);
            Require((int)ReadRegionalCup(viewer, "seekRound") == 0 && (bool)ReadRegionalCup(viewer, "paused") &&
                hud.Find($"Player 2-{player.Slot + 1}/selected").gameObject.activeSelf,
                "A report fight must follow the requested opponent even on a death.");
            yield return null;
            click(hud.Find("Back to fights").GetComponent<Button>());
            yield return null;
            history = hud.Find("FPS Round History/Rounds");
            var feed = history.Find("Kill Feed");
            if (feed.Find("Next") != null)
            {
                click(feed.Find("Next").GetComponent<Button>());
                yield return null;
                feed = history.Find("Kill Feed");
            }
            string time = feed.Find("Kill 1/Time").GetComponent<Text>().text;
            string other = feed.Find("Kill 1/Victim").GetComponent<Text>().text.EndsWith(" · " + player.Nickname) ? "Killer" : "Victim";
            click(feed.Find("Kill 1/" + other).GetComponent<Button>());
            for (int step = 0; step < 100 && (int)ReadRegionalCup(viewer, "seekRound") != 0; step++)
                InvokeRegionalCup(viewer, "Advance", .25f);
            Require((int)ReadRegionalCup(viewer, "pinnedSide") == 0, "Clicking the other name must follow that opponent.");
            yield return null;
            click(hud.Find("Back to fights").GetComponent<Button>());
            yield return null;
            history = hud.Find("FPS Round History/Rounds");
            Require(history.Find("Kill Feed/Kill 1/Time").GetComponent<Text>().text == time &&
                ((Color32)history.Find("Kill Feed/Kill 1").GetComponent<Image>().color).Equals(new Color32(43, 94, 130, 255)) &&
                hud.Find($"Player 2-{player.Slot + 1}/selected").gameObject.activeSelf,
                "Restore the selected fight, its page and the profile player's pin after watching the other side.");
            click(history.Find("Kill Feed/Rounds").GetComponent<Button>());
            yield return null;
            click(history.Find("Page/Pick round").GetComponent<Button>());
            yield return null;
            var picker = history.Find("Round picker");
            while (picker.Find("Previous stage") != null)
            {
                click(picker.Find("Previous stage").GetComponent<Button>());
                yield return null;
                picker = history.Find("Round picker");
            }
            bool ct = game.Replay.Input.FirstOnDefense;
            Require(picker.Find("Round").GetComponent<Text>().text.StartsWith("Map ") &&
                picker.Find("Half 1 team 2").GetComponent<Text>().text.StartsWith(ct ? "T · " : "CT · ") &&
                picker.Find("Half 2 team 2").GetComponent<Text>().text.StartsWith(ct ? "CT · " : "T · ") &&
                picker.Find("Following").GetComponent<Text>().text.EndsWith(player.Nickname),
                "The two halves must show their actual factions and retain the selected player.");
            click(picker.Find("Round 16").GetComponent<Button>());
            for (int step = 0; step < 100 && (int)ReadRegionalCup(viewer, "seekRound") != 0; step++)
                InvokeRegionalCup(viewer, "Advance", .25f);
            var frame = ((LegacyOpeningFpsReplayPlayback)ReadRegionalCup(viewer, "playback")).Capture();
            Require(frame.Round == 16 && frame.RoundTick == 1 && frame.FirstOnDefense != ct &&
                (bool)ReadRegionalCup(viewer, "paused") && hud.Find($"Player 2-{player.Slot + 1}/selected").gameObject.activeSelf,
                "Jump to the second-half opener on the recorded team and slot.");
            yield return null;
            click(hud.Find("Back to rounds").GetComponent<Button>());
            yield return null;
            history = hud.Find("FPS Round History/Rounds");
            Require(history.Find("Round picker/Following").GetComponent<Text>().text.EndsWith(player.Nickname) &&
                history.Find("Return/Text").GetComponent<Text>().text == "Back to profile",
                "Returning to the round picker must keep its originating report.");
            click(history.Find("Return").GetComponent<Button>());
            Require(overlay.gameObject.activeInHierarchy && !ability.interactable &&
                (int)ReadRegionalCup(detail, "displayedMemberId") == player.MemberId,
                "Exit replay must return to the same player and tab.");
            yield return null;
            click(overlay.Find("Current Player/Btn_Close").GetComponent<Button>());
            Require(report.Find("Watch FPS Replay").GetComponent<Button>().IsInteractable(),
                "Closing the player must restore the ordinary replay controls.");
        }

        private static IEnumerator ValidateFpsEquipmentDrag(Transform shop, Action<Selectable> click)
        {
            var panel = shop.Find("Panel");
            var first = panel.Find("Player/Player1");
            var second = panel.Find("Player/Player2");
            var gun = first.Find("Other/Secondary/Weapon");
            var other = second.Find("Other/Secondary/Weapon");
            var ghost = panel.Find("TempItem");
            var title = panel.Find("Text").GetComponent<Text>();
            var camera = panel.GetComponentInParent<Canvas>().worldCamera;
            Vector2 Center(Transform node)
            {
                var rect = (RectTransform)node;
                return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
            }
            PointerEventData Aim(Transform node)
            {
                Canvas.ForceUpdateCanvases();
                var data = new PointerEventData(EventSystem.current)
                    { position = Center(node), button = PointerEventData.InputButton.Left, eligibleForClick = true };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(data, hits);
                Require(hits.Count > 0 && ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject) == node.gameObject,
                    $"The equipped pistol on {node.parent.parent.parent.name} must be reachable.");
                data.pointerPressRaycast = hits[0];
                return data;
            }
            void Drag(Transform source, Transform target, string hint)
            {
                var data = Aim(source);
                ExecuteEvents.Execute(source.gameObject, data, ExecuteEvents.beginDragHandler);
                data.dragging = true;
                data.position = Center(target);
                ExecuteEvents.Execute(source.gameObject, data, ExecuteEvents.dragHandler);
                Require(!data.eligibleForClick && ghost.gameObject.activeInHierarchy && source.Find("Bg").gameObject.activeInHierarchy &&
                    ghost.Find("Image").GetComponent<Image>().rectTransform.sizeDelta == new Vector2(61, 46) &&
                    title.text.Contains(hint), "Show the original pistol drag art and current drop action.");
                ExecuteEvents.Execute(source.gameObject, data, ExecuteEvents.endDragHandler);
                Require(!ghost.gameObject.activeSelf && !source.Find("Bg").gameObject.activeSelf, "Clear drag art after release.");
            }
            ExecuteEvents.Execute(other.gameObject, Aim(other), ExecuteEvents.pointerClickHandler);
            Require(!second.GetComponent<Button>().interactable && gun.GetComponent<Image>().sprite.name == "P250" &&
                other.GetComponent<EventTrigger>().enabled, "Clicking equipped gear selects its wearer without giving away a gun.");
            string before = title.text;
            Drag(gun, first, "拖给队友");
            Require(title.text == before && gun.GetComponent<Image>().sprite.name == "P250", "Dropping on the wearer cancels.");
            Drag(gun, second, second.Find("name/nickName").GetComponent<Text>().text);
            Require(!gun.GetComponent<EventTrigger>().enabled && other.GetComponent<Image>().sprite.name == "P250",
                "Dragging to another player moves the purchase and displaces their original pistol.");
            Drag(other, panel.Find("Store"), "仍计费");
            Require(!other.GetComponent<EventTrigger>().enabled && panel.Find("Review orders/Text").GetComponent<Text>().text.Contains("$300"),
                "Dropping into the visible store unassigns the purchase without refunding it.");

            yield return null;
            click(panel.Find("Switcher/BtnWeapon").GetComponent<Button>());
            yield return null;
            click(panel.Find("Weapons/Toggles/ToggleSecondary").GetComponent<Button>());
            void EquipFromInventory(Func<Transform, bool> matches)
            {
                var row = panel.Find("Weapons/Scroll View/Viewport/Content").GetComponentsInChildren<Transform>()
                    .Single(node => node.name.StartsWith("Inventory ") && matches(node));
                if (row.name.StartsWith("Inventory P250 "))
                {
                    var hover = new PointerEventData(EventSystem.current);
                    ExecuteEvents.Execute(row.gameObject, hover, ExecuteEvents.pointerEnterHandler);
                    Require(row.Find("Owner/Owner").GetComponent<Text>().text == "P250" &&
                        row.Find("Text").GetComponent<Text>().text == "未分配" &&
                        panel.Find("Weapons/Title").GetComponent<Text>().text.Contains("$300"),
                        "Inventory must distinguish the gun, recipient and original charge.");
                    ExecuteEvents.Execute(row.gameObject, hover, ExecuteEvents.pointerExitHandler);
                }
                ExecuteEvents.Execute(row.gameObject, new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
            }
            // The opening inventory contains one pistol per starter before the new order.
            EquipFromInventory(row => row.name.EndsWith(" 1", StringComparison.Ordinal));
            yield return null;
            click(first.GetComponent<Button>());
            EquipFromInventory(row => row.name.StartsWith("Inventory P250 "));
            yield return null;
            click(panel.Find("Switcher/BtnStore").GetComponent<Button>());
            Require(gun.GetComponent<Image>().sprite.name == "P250" && other.GetComponent<EventTrigger>().enabled &&
                first.Find("money/money").GetComponent<Text>().text == "$500" && second.Find("money/money").GetComponent<Text>().text == "$800" &&
                !panel.Find("Review orders/Text").GetComponent<Text>().text.Contains("$300"),
                "Re-equipping inventory must preserve the original payer and clear the unassigned cost.");
        }

        private static IEnumerator ValidateFpsShopReturn(Transform hud, Transform tactics, LegacyFpsMatchSimulation simulation,
            Action<Selectable> click)
        {
            var eco = tactics.Find("BuyTendency_Setting/ECO").GetComponent<Button>();
            var custom = tactics.Find("BuyTendency_Setting/Custom").GetComponent<Button>();
            yield return null;
            click(eco);
            string plan = tactics.Find("Plan Preview").GetComponent<Text>().text;
            yield return null;
            click(custom);
            yield return null;
            var shop = hud.Find("FPS Custom Equipment");
            var panel = shop.Find("Panel");
            yield return null;
            click(panel.Find("Switcher/BtnStore").GetComponent<Button>());
            // Five carried pistols and ten purchases put the last five guns below the fold.
            for (int player = 1; player <= 5; player++)
            {
                if (player > 1)
                {
                    yield return null;
                    click(panel.Find($"Player/Player{player}").GetComponent<Button>());
                }
                for (int gun = 0; gun < 2; gun++)
                {
                    var pistol = panel.Find("Store/Scroll View/Viewport/Content").GetComponentsInChildren<Transform>()
                        .Single(child => child.name == "Store P250");
                    ExecuteEvents.Execute(pistol.gameObject, new PointerEventData(EventSystem.current)
                        { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
                }
            }
            yield return null;
            click(panel.Find("Switcher/BtnWeapon").GetComponent<Button>());
            yield return null;
            var list = panel.Find("Weapons/Scroll View").GetComponent<ScrollRect>();
            var cards = list.content.Cast<RectTransform>().Where(row => row.gameObject.activeSelf).ToArray();
            Require(cards.Length == 15 && list.verticalScrollbar.gameObject.activeInHierarchy &&
                list.content.rect.height > list.viewport.rect.height && cards[0].rect.height <= -cards[5].anchoredPosition.y,
                "Long inventory must expose the original scrollbar without overlapping the next row.");
            PointerEventData Aim(RectTransform row)
            {
                Canvas.ForceUpdateCanvases();
                var camera = panel.GetComponentInParent<Canvas>().worldCamera;
                var pointer = new PointerEventData(EventSystem.current)
                    { position = RectTransformUtility.WorldToScreenPoint(camera, row.TransformPoint(row.rect.center)) };
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(pointer, hits);
                Require(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == row.gameObject,
                    "The inventory card must be reachable through the viewport.");
                return pointer;
            }
            var wheel = Aim(cards[0]);
            wheel.scrollDelta = Vector2.down;
            ExecuteEvents.ExecuteHierarchy(cards[0].gameObject, wheel, ExecuteEvents.scrollHandler);
            Require(list.content.anchoredPosition.y > 1, "Scrolling over an item must move the inventory.");
            list.verticalScrollbar.value = 0;
            yield return null;
            var last = cards.Last();
            var remove = Aim(last);
            remove.button = PointerEventData.InputButton.Right;
            ExecuteEvents.Execute(last.gameObject, remove, ExecuteEvents.pointerClickHandler);
            yield return null;
            var back = panel.Find("Back to tactics").GetComponent<Button>();
            yield return null;
            click(back);
            yield return null;
            const string question = "Equipment confirmation/Animation/";
            Require(shop.Find(question + "btn/Accept/Text").GetComponent<Text>().text == "放弃并返回",
                "Returning with edits must ask before dropping the order changes.");
            yield return null;
            click(shop.Find(question + "btn/Cancel").GetComponent<Button>());
            Require(panel.Find("Review orders/Text").GetComponent<Text>().text.Contains("$1800") &&
                panel.Find("BtnConfirm/Text").GetComponent<Text>().text == "核对费用" &&
                list.content.anchoredPosition.y > 1 && panel.Find("Player/Player5/money/money").GetComponent<Text>().text == "$200",
                "Keep editing with six unassigned purchases, the original payer and the last row visible.");
            yield return null;
            click(back);
            yield return null;
            click(shop.Find(question + "btn/Accept").GetComponent<Button>());
            Require(tactics.gameObject.activeInHierarchy && !eco.interactable &&
                tactics.Find("Plan Preview").GetComponent<Text>().text == plan &&
                custom.transform.Find("Label").GetComponent<Text>().text == "自定义" &&
                simulation.TacticCommands.Count == 0 && simulation.ElapsedTicks == 0 &&
                simulation.Capture().Players.Take(5).All(player => player.Money == 800),
                "Discard only this shop visit, preserving the opening preset without a hidden draft or charges.");
            yield return null;
            click(tactics.Find("BuyTendency_Setting/Auto").GetComponent<Button>());
            yield return null;
        }

        private static IEnumerator ValidateFpsGunSwap(Transform shop, LegacyFpsMatchSimulation simulation,
            Action<Selectable> click, bool reverse)
        {
            Transform Sheet() => shop.Find("Purchase review/Orders");
            void Press(string path) => click(Sheet().Find(path).GetComponent<Button>());
            string Read(string path) => Sheet().Find(path).GetComponent<Text>().text;
            string Card(int slot, string path) => shop.Find($"Panel/Player/Player{slot}/{path}").GetComponent<Text>().text;
            string Weapon(int slot) => shop.Find($"Panel/Player/Player{slot}/Other/Secondary/Weapon").GetComponent<Image>().sprite.name;
            string original = simulation.Capture().Players[1].SecondaryWeapon;
            int source = reverse ? 2 : 1, target = reverse ? 1 : 2;
            Require(Weapon(source) == "P250" && Weapon(target) == original,
                "Both assigned sidearms must survive the trip through tactics and comparison.");
            if (!reverse)
            {
                yield return null;
                click(shop.Find("Panel/Switcher/BtnWeapon").GetComponent<Button>());
                yield return null;
                var swapButton = shop.Find("Panel/Swap guns").GetComponent<Button>();
                Require(swapButton.GetComponentInChildren<Text>().text == "互换副武器", "Offer the active inventory slot.");
                yield return null;
                click(swapButton);
                yield return null;
                Require(!Sheet().Find("Swap 0").GetComponent<Button>().interactable &&
                    !Sheet().Find("Accept").GetComponent<Button>().interactable && Read("Swap 1/Text").Contains(original),
                    "Only an occupied teammate slot can complete the exchange.");
                yield return null;
                Press("Cancel swap");
                yield return null;
                Require(Weapon(1) == "P250" && Weapon(2) == original, "Cancel must leave both assignments alone.");
                yield return null;
                Press("Back");
                yield return null;
                click(swapButton);
            }
            else
            {
                yield return null;
                click(shop.Find("Panel/Review orders").GetComponent<Button>());
                yield return null;
                Press("Assign 0");
                yield return null;
                Require(Read("Swap guns/Text") == "Swap guns", "Offer an exchange alongside one-way reassignment.");
                yield return null;
                Press("Swap guns");
            }
            yield return null;
            Press($"Swap {target - 1}");
            yield return null;
            Require(Read("Feedback").Contains(reverse ? "Swapped" : "已互换") && Read("Cost 0") == "$300" &&
                Read("Owner 0") == Card(target, "name/nickName") && Read("Buyer 0") == Card(1, "name/nickName") &&
                Card(1, "money/money") == "$500" && Card(2, "money/money") == "$800" &&
                Weapon(source) == original && Weapon(target) == "P250" &&
                simulation.ElapsedTicks == 0 && simulation.TacticCommands.Count == 0,
                "Exchange both recipients without moving the charge, losing a gun or advancing the match.");
            yield return null;
            Press("Back");
            yield return null;
        }

        private static IEnumerator ValidateFpsBuyerReview(Transform shop, LegacyFpsMatchSimulation simulation, Action<Selectable> click)
        {
            Transform Orders() => shop.Find("Purchase review/Orders");
            Transform Quote() => shop.Find("Equipment confirmation/Animation");
            void Press(string path) => click(Orders().Find(path).GetComponent<Button>());
            string Read(string path) => Orders().Find(path).GetComponent<Text>().text;
            string Cash(int number) => shop.Find($"Panel/Player/Player{number}/money/money").GetComponent<Text>().text;
            string Name(int number) => shop.Find($"Panel/Player/Player{number}/name/nickName").GetComponent<Text>().text;
            void Vest()
            {
                var item = shop.Find("Panel/Store/Scroll View/Viewport/Content").GetComponentsInChildren<Transform>()
                    .Single(child => child.name == "Store KevlarVest");
                ExecuteEvents.Execute(item.gameObject, new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
            }
            yield return null;
            click(shop.Find("Panel/Store/Group/Toggle (6)").GetComponent<Button>());
            yield return null;
            Vest();
            yield return null;
            Require(Quote().Find("title").GetComponent<Text>().text.Contains("$150") &&
                Quote().Find("content").GetComponent<Text>().text.Contains(Name(2)) &&
                Quote().Find("btn/Accept/Text").GetComponent<Text>().text == "改付并买甲",
                "The wearer is $150 short. Offer to move the pistol charge, never the vest.");
            yield return null;
            click(Quote().Find("btn/Cancel").GetComponent<Button>());
            Require(Cash(1) == "$500" && Cash(2) == "$800", "Closing the quote must preserve both wallets.");
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            Vest();
            yield return null;
            click(Quote().Find("btn/Next buyer").GetComponent<Button>());
            string preview = Quote().Find("content").GetComponent<Text>().text;
            Require(preview.Contains(Name(3)) && preview.Contains("P250") && preview.Contains("$300") &&
                preview.Contains("$650") && preview.Contains("$150") && preview.Contains("$500") && Cash(3) == "$800",
                "Cycling must quote both charges and resulting balances before any changes.");
            yield return null;
            click(Quote().Find("btn/Accept").GetComponent<Button>());
            yield return null;
            click(shop.Find("Panel/Review orders").GetComponent<Button>());
            yield return null;
            Require(Read("Buyer 0") == Name(3) && Read("Owner 0") == Name(1) && Read("Buyer 1") == Name(1) &&
                Read("Item 1") == "Kevlar vest" && Read("Total").Contains("$950") && Cash(1) == "$150" && Cash(3) == "$500" &&
                Orders().Find("Change buyer 1") == null && Orders().Find("Change buyer 2") == null,
                "The vest and owned pistol cannot change buyers. Only the P250 can.");
            yield return null;
            Press("Change buyer 0");
            yield return null;
            Require(!Orders().Find("Pay 0").GetComponent<Button>().interactable && Read("Pay 0/Text").Contains("$150 short") &&
                !Orders().Find("Pay 2").GetComponent<Button>().interactable && Read("Pay 1/Text").Contains("$500 left"),
                "Disable the current buyer and an unaffordable buyer. Show the projected balance for an eligible buyer.");
            yield return null;
            Press("Cancel buyer");
            yield return null;
            Require(Read("Buyer 0") == Name(3) && Cash(1) == "$150" && Cash(3) == "$500", "Cancel without moving the charge.");
            yield return null;
            Press("Remove 1");
            yield return null;
            PlayerPrefs.SetInt("ESC2027.Language", 0);
            yield return null;
            Press("Change buyer 0");
            yield return null;
            Press("Pay 0");
            yield return null;
            Require(Read("Feedback").Contains("余额 $500") && Read("Buyer 0") == Name(1) && Read("Owner 0") == Name(1) &&
                Cash(1) == "$500" && Cash(3) == "$800" && simulation.TacticCommands.Count == 0 && simulation.ElapsedTicks == 0,
                "After removing the vest the wearer can pay again without changing the gun or starting the round.");
            yield return null;
            Press("Back");
            yield return null;
            click(shop.Find("Panel/Store/Group/Toggle (3)").GetComponent<Button>());
            yield return null;
        }

        private static IEnumerator ValidateFpsPurchaseReview(Transform shop, LegacyFpsMatchSimulation simulation, Action<Selectable> click)
        {
            Transform Orders() => shop.Find("Purchase review/Orders");
            void Press(string path) => click(Orders().Find(path).GetComponent<Button>());
            string Read(string path) => Orders().Find(path).GetComponent<Text>().text;
            string Balance() => shop.Find("Panel/Player/Player1/money/money").GetComponent<Text>().text;
            void BuyAgain()
            {
                var pistol = shop.Find("Panel/Store/Scroll View/Viewport/Content").GetComponentsInChildren<Transform>()
                    .Single(child => child.name == "Store P250");
                ExecuteEvents.Execute(pistol.gameObject, new PointerEventData(EventSystem.current)
                    { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
            }

            var dragCheck = ValidateFpsEquipmentDrag(shop, click);
            while (dragCheck.MoveNext())
                yield return dragCheck.Current;
            yield return null;
            var changes = ValidateFpsBuyerReview(shop, simulation, click);
            while (changes.MoveNext())
                yield return changes.Current;
            var affordable = shop.Find("Panel/Store/Scroll View/Viewport/Content").GetComponentsInChildren<Transform>()
                .Single(node => node.name == "Store P250");
            ExecuteEvents.Execute(affordable.gameObject, new PointerEventData(EventSystem.current)
                { button = PointerEventData.InputButton.Right }, ExecuteEvents.pointerClickHandler);
            yield return null;
            var quote = shop.Find("Equipment confirmation/Animation");
            Require(quote.Find("title").GetComponent<Text>().text == "队友代购" && Balance() == "$500",
                "A right-click should allow a gift even when the recipient could pay.");
            yield return null;
            click(quote.Find("btn/Cancel").GetComponent<Button>());
            BuyAgain();
            var blocked = shop.Find("Panel/Store/Scroll View/Viewport/Content").GetComponentsInChildren<Transform>()
                .Single(node => node.name == "Store P250");
            var drag = new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left, eligibleForClick = true };
            ExecuteEvents.Execute(blocked.gameObject, drag, ExecuteEvents.beginDragHandler);
            ExecuteEvents.Execute(blocked.gameObject, drag, ExecuteEvents.endDragHandler);
            Require(!drag.eligibleForClick && !shop.Find("Panel/TempItem").gameObject.activeSelf &&
                blocked.GetComponent<Image>().color.r > .75f &&
                blocked.Find("Image").GetComponent<RectTransform>().sizeDelta == new Vector2(61, 46) &&
                shop.Find("Panel/Text").GetComponent<Text>().text.Contains("$100") && Balance() == "$200",
                "An unaffordable drag must stop before creating a ghost or spending money.");
            Transform Offer() => shop.Find("Equipment confirmation/Animation");
            string PartnerBalance() => shop.Find("Panel/Player/Player2/money/money").GetComponent<Text>().text;
            PlayerPrefs.SetInt("ESC2027.Language", 1);
            BuyAgain();
            yield return null;
            Require(Offer().Find("title").GetComponent<Text>().text.Contains("$100 short") &&
                Offer().Find("content").GetComponent<Text>().text.Contains("still costs $300") &&
                Offer().Find("content").GetComponent<Text>().text.Contains("$500") && PartnerBalance() == "$800",
                "The proposed payer must see the displaced cost and remaining balance before committing.");
            yield return null;
            click(Offer().Find("btn/Cancel").GetComponent<Button>());
            PlayerPrefs.SetInt("ESC2027.Language", 0);
            Require(Balance() == "$200" && PartnerBalance() == "$800", "Cancelling must preserve both wallets.");
            void SelectUtility(PointerEventData.InputButton button)
            {
                var smoke = shop.Find("Panel/Store/Scroll View/Viewport/Content").GetComponentsInChildren<Transform>()
                    .Single(node => node.name == "Store SmokeGrenade");
                ExecuteEvents.Execute(smoke.gameObject, new PointerEventData(EventSystem.current) { button = button },
                    ExecuteEvents.pointerClickHandler);
            }
            string ThirdBalance() => shop.Find("Panel/Player/Player3/money/money").GetComponent<Text>().text;
            string thirdName = shop.Find("Panel/Player/Player3/name/nickName").GetComponent<Text>().text;
            yield return null;
            click(shop.Find("Panel/Store/Group/Toggle (7)").GetComponent<Button>());
            yield return null;
            SelectUtility(PointerEventData.InputButton.Left);
            yield return null;
            click(Offer().Find("btn/Next buyer").GetComponent<Button>());
            Require(Offer().Find("content").GetComponent<Text>().text.Contains(thirdName) &&
                Offer().Find("content").GetComponent<Text>().text.Contains("烟雾弹") && ThirdBalance() == "$800",
                "Cycling the quote must select the next eligible buyer without charging anyone.");
            yield return null;
            click(Offer().Find("btn/Accept").GetComponent<Button>());
            yield return null;
            SelectUtility(PointerEventData.InputButton.Right);
            Require(Offer() == null && shop.Find("Panel/Text").GetComponent<Text>().text.Contains("携带上限") &&
                ThirdBalance() == "$500" && PartnerBalance() == "$800" && Balance() == "$200",
                "A full smoke slot must prevent a duplicate order.");
            yield return null;
            click(shop.Find("Panel/Review orders").GetComponent<Button>());
            yield return null;
            Require(Read("Item 2") == "烟雾弹" && Read("Buyer 2") == thirdName && Read("Owner 2") ==
                shop.Find("Panel/Player/Player1/name/nickName").GetComponent<Text>().text,
                "Show the chosen buyer and the actual smoke recipient.");
            yield return null;
            Press("Remove 2");
            yield return null;
            Require(ThirdBalance() == "$800" && Balance() == "$200", "Refund the selected buyer only.");
            yield return null;
            Press("Back");
            yield return null;
            click(shop.Find("Panel/Store/Group/Toggle (3)").GetComponent<Button>());
            yield return null;
            BuyAgain();
            yield return null;
            Require(Offer().Find("btn/Accept/Text").GetComponent<Text>().text == "确认代购", "Localize the team purchase.");
            yield return null;
            click(Offer().Find("btn/Accept").GetComponent<Button>());
            Require(Balance() == "$200" && PartnerBalance() == "$500" && simulation.Capture().Players[1].Money == 800,
                "Only the teammate's draft wallet pays for the third pistol.");
            yield return null;
            click(shop.Find("Panel/Review orders").GetComponent<Button>());
            yield return null;
            Require(Read("Buyer 2") == shop.Find("Panel/Player/Player2/name/nickName").GetComponent<Text>().text &&
                Read("Owner 2") == shop.Find("Panel/Player/Player1/name/nickName").GetComponent<Text>().text &&
                Read("Warning").Contains("$600"), "Both previous purchases are now unassigned.");
            yield return null;
            Press("Remove 2");
            yield return null;
            Require(PartnerBalance() == "$800" && Balance() == "$200", "Refund only the teammate who paid.");
            yield return null;
            Press("Assign 1");
            yield return null;
            Press("Give 0");
            yield return null;
            Press("Back");
            yield return null;
            click(shop.Find("Panel/BtnConfirm").GetComponent<Button>());
            Require(Read("Warning").Contains("仍会扣除 $300") && Read("Total").Contains("全队预计花费 $600") &&
                Read("Owner 0") == "未分配" && Read("Cost 0") == "$300",
                "A displaced purchase must appear first and require an explicit decision.");
            // Each change replaces the order sheet. Raycast the rendered controls on the next frame.
            yield return null;
            Press("Assign 0");
            yield return null;
            Press("Give 1");
            yield return null;
            Require(!Read("Total").Contains("未分配") && Read("Owner 0") ==
                shop.Find("Panel/Player/Player2/name/nickName").GetComponent<Text>().text &&
                shop.Find("Panel/Player/Player2/money/money").GetComponent<Text>().text == "$800" && Balance() == "$200",
                "Reassignment must move the pistol without changing the payer.");
            yield return null;
            Press("Remove 0");
            yield return null;
            Require(Balance() == "$500" && Read("Total").Contains("全队预计花费 $300") &&
                Read("Feedback").Contains("余额 $500") && Orders().Find("Remove 1") == null &&
                simulation.ElapsedTicks == 0 && simulation.TacticCommands.Count == 0,
                "Only the selected purchase can be removed. Owned equipment cannot be refunded.");
            Require(Read("Cost 2") == "已有", "Both displaced starting pistols must remain available in inventory.");
            yield return null;
            Press("Assign 2");
            yield return null;
            Press("Give 1");
            yield return null;
            Require(Orders().Find("Item 2") == null && Balance() == "$500" &&
                shop.Find("Panel/Player/Player2/Other/Secondary/Weapon").GetComponent<Image>().sprite.name ==
                    simulation.Capture().Players[1].SecondaryWeapon,
                "Restoring the second starter's original pistol must leave the budget unchanged.");
            yield return null;
            Press("Back");
            yield return null;
            click(shop.Find("Panel/Review orders").GetComponent<Button>());
            yield return null;
            Require(Orders().Find("Back/Text").GetComponent<Text>().text == "返回商店" &&
                Orders().Find("Equipment 0").GetComponent<Image>().sprite.name == "P250" &&
                Read("Item 0") == "P250" && Read("Cost 0") == "$300" && Read("Owner 0") ==
                shop.Find("Panel/Player/Player1/name/nickName").GetComponent<Text>().text,
                "Reviewing again must preserve the other purchase and recipient.");
            // Transfer the displaced starter pistol, then unassign it from the same review.
            yield return null;
            Press("Assign 1");
            yield return null;
            Press("Give 1");
            yield return null;
            string teammate = shop.Find("Panel/Player/Player2/name/nickName").GetComponent<Text>().text;
            Require(Read("Cost 1") == "已有" && Read("Owner 1") == teammate && Read("Owner 2") == "未分配" &&
                Orders().Find("Remove 1") == null, "Transferred owned guns must remain editable without a refund.");
            yield return null;
            Press("Assign 1");
            yield return null;
            Press("Unassign");
            yield return null;
            var sidearm = shop.Find("Panel/Player/Player2/Other/Secondary/Weapon");
            Require(Read("Owner 1") == "未分配" && Balance() == "$500" &&
                !sidearm.GetComponent<EventTrigger>().enabled &&
                sidearm.GetComponent<Image>().sprite.name == simulation.Capture().Players[1].SecondaryWeapon,
                "A vacant slot must show the side's non-draggable default pistol without changing the budget.");
            yield return null;
            Press("Accept");
            yield return null;
            var warning = shop.Find("Equipment confirmation/Animation");
            Require(warning.Find("content").GetComponent<Text>().text.Contains(teammate) &&
                warning.Find("content").GetComponent<Text>().text.Contains(simulation.Capture().Players[1].SecondaryWeapon),
                "Identify the unarmed teammate and actual fallback pistol before closing.");
            yield return null;
            click(warning.Find("btn/Cancel").GetComponent<Button>());
            Require(Read("Owner 2") == "未分配" && simulation.TacticCommands.Count == 0,
                "Returning to the order sheet must neither issue a weapon nor submit a plan.");
            yield return null;
            Press("Accept");
            yield return null;
            var reclaim = shop.Find("Equipment confirmation/Animation/btn/Reclaim");
            Require(reclaim.Find("Text").GetComponent<Text>().text == "取回闲置枪械",
                "Offer recovery when the unarmed starter's original pistol is in inventory.");
            yield return null;
            click(reclaim.GetComponent<Button>());
            yield return null;
            Require(Read("Feedback").Contains(teammate) && Read("Feedback").Contains(simulation.Capture().Players[1].SecondaryWeapon) &&
                sidearm.GetComponent<EventTrigger>().enabled && Orders().Find("Item 2") == null &&
                Read("Item 0") == "P250" && Read("Owner 1") == "未分配" && Balance() == "$500" &&
                simulation.TacticCommands.Count == 0 && simulation.ElapsedTicks == 0,
                "Reclaim only the empty starter's gun. Preserve the buyer's purchase, displaced pistol and paused clock.");
            yield return null;
            Press("Back");
            Require(shop.Find("Panel/Store").gameObject.activeInHierarchy &&
                !shop.Find("Panel/Store/Group/Toggle (3)").GetComponent<Button>().interactable && Balance() == "$500",
                "Returning must keep the selected store tab, category and planned wallet.");
        }

        private static IEnumerator ValidateFpsStarterCards(Transform prep, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture, Action<Selectable> click, bool english)
        {
            var lineup = prep.Find("content/FPS Tactic Manager/LineUp");
            var warning = lineup.Find("positionDebuffer").GetComponent<Text>();
            var before = league.GetFpsLineups(fixture).Player.ToArray();
            var balance = league.Balance;
            var card = lineup.Find("Scroll View/Viewport/Content/FPS Starter Card 1");
            var button = card.GetComponent<Button>();
            Require(ExecuteEvents.GetEventHandler<IPointerClickHandler>(card.Find("name/nickName").gameObject) == card.gameObject &&
                ExecuteEvents.GetEventHandler<IPointerClickHandler>(card.Find("bg").gameObject) == card.gameObject,
                "Both the original name strip and the background must inspect the starter.");
            yield return null;
            click(button);
            // Newly opened graphics are registered for raycasts on the next frame.
            yield return null;
            var profile = prep.Find("FPS Lineup Profile");
            var title = profile.Find("Title/Text").GetComponent<Text>();
            var edit = profile.Find("Edit Starting Slot").GetComponent<Button>();
            Button Candidate() => lineup.GetComponentsInChildren<Button>().Single(b => b.name == "Fps Lineup Candidate 0");
            Require(card.Find("selected").gameObject.activeSelf && title.text == before[1].Draft.PlayerIdentity.Nickname &&
                edit.GetComponentInChildren<Text>().text == (english ? "Edit lineup" : "调整首发"),
                "Inspecting the second starter must select that card and offer the localized lineup action.");
            yield return null;
            click(edit);
            yield return null;
            var candidate = Candidate();
            var data = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(candidate.gameObject, data, ExecuteEvents.pointerEnterHandler);
            var proposed = before.ToArray();
            (proposed[0], proposed[1]) = (proposed[1], proposed[0]);
            string[] roles = { "EntryFragger", "Support", "Lurker", "IGL", "Sniper" };
            string slots = string.Join(", ", Enumerable.Range(0, roles.Length)
                .Where(i => !proposed[i].Draft.Positions.Contains(roles[i])).Select(i => $"#{i + 1}"));
            string expected = slots.Length == 0 ? (english ? "After change: all roles match" : "调整后全员位置匹配")
                : english ? $"After change: {slots} · Abilities −10%" : $"调整后非擅长位 {slots} · 能力 −10%";
            Require(warning.gameObject.activeInHierarchy && warning.text == expected &&
                title.text == before[0].Draft.PlayerIdentity.Nickname && !edit.gameObject.activeSelf &&
                league.GetFpsLineups(fixture).Player.SequenceEqual(before), "Preview both role changes without swapping anyone.");
            ExecuteEvents.Execute(candidate.transform.parent.gameObject, data, ExecuteEvents.pointerExitHandler);
            Require(!candidate.gameObject.activeInHierarchy && title.text == before[1].Draft.PlayerIdentity.Nickname &&
                edit.gameObject.activeInHierarchy && league.GetFpsLineups(fixture).Player.SequenceEqual(before),
                "Leaving the candidates must restore the inspected starter.");
            if (!english)
            {
                yield return null;
                click(edit);
                yield return null;
                click(Candidate());
                Require(league.GetFpsLineups(fixture).Player.SequenceEqual(proposed) &&
                    warning.gameObject.activeSelf == (slots.Length != 0) &&
                    (slots.Length == 0 || warning.text == $"非擅长位置 {slots} · 比赛能力 −10%") &&
                    title.text == before[0].Draft.PlayerIdentity.Nickname, "Apply the swap to the inspected slot.");
                var (copy, day) = Reload(league, fixture.Date.Date);
                var due = copy.GetDuePlayerFixture(day, _ => false);
                Require(copy.GetFpsLineups(due).Player.Select(m => m.Id).SequenceEqual(proposed.Select(m => m.Id)),
                    "The next map must use the swapped lineup after reloading.");
                yield return null;
                click(Candidate());
                ExecuteEvents.Execute(candidate.transform.parent.gameObject, data, ExecuteEvents.pointerExitHandler);
            }
            yield return null;
            click(profile.Find("Btn_Close").GetComponent<Button>());
            Require(!profile.gameObject.activeSelf && !candidate.gameObject.activeInHierarchy &&
                league.Balance == balance && league.GetFpsLineups(fixture).Player.SequenceEqual(before),
                "Return to the same tactics page without booking any projected bonus.");
        }

        private static IEnumerator ValidateFpsVetoLineup(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture,
            Transform draft, object controller, Action<Selectable> click)
        {
            var (players, opponents) = league.GetFpsLineups(fixture);
            var starter = draft.Find("Members1/Veto Starter 0").GetComponent<Button>();
            var skip = draft.Find("BtnPass").GetComponent<Button>();
            var veto = InvokeRegionalCup(league, "PendingFpsVeto", fixture);
            var moves = (int[])InvokeRegionalCup(veto, "CaptureMoves");
            // The clock runs on the veto page between real clicks. Freeze only while the profile is open.
            float Countdown() => (float)ReadRegionalCup(controller, "remaining");
            float scale = (float)ReadRegionalCup(league, "RatingMagnification");
            long balance = league.Balance;
            Transform Panel() => ((GameObject)ReadRegionalCup(controller, "overlay")).transform;
            Button Control(string name) => Panel().Find("Assignment/" + name).GetComponent<Button>();
            string Line(string name) => Panel().Find("Assignment/" + name).GetComponent<Text>().text;

            void CheckStars(int side, int slot, LegacyOpeningLeague.LeagueMember member)
            {
                var row = draft.Find($"Members{side}/Veto Starter {slot}");
                var stars = row.Find("Head/overall");
                var edit = row.GetComponent<Button>();
                Require(edit.isActiveAndEnabled == (side == 1) && edit.interactable == (side == 1),
                    "Enable the original button only on our roster.");
                if (side == 2)
                {
                    var report = InvokeRegionalCup(ReadRegionalCup(league, "Scouting"), "GetSpectatorReport", member.Id, fixture.Date);
                    if ((float)ReadRegionalCup(report, "Current") + (float)ReadRegionalCup(report, "Potential") == 0)
                    {
                        Require(!stars.gameObject.activeSelf && row.Find("Head/Unknown Rating") != null,
                            "An unknown opponent must not disclose a rating.");
                        return;
                    }
                }
                void CheckStrip(string path, string method)
                {
                    var mask = (RectTransform)stars.Find(path);
                    float rating = (float)InvokeRegionalCup(member.Draft, method, scale);
                    Require(mask.gameObject.activeInHierarchy && mask.childCount == 5 &&
                        Mathf.Approximately(mask.sizeDelta.x, 80 * Mathf.Min(1, rating / 100f)),
                        "Veto stars must use the actual starter and expand only once.");
                }
                CheckStrip("starMask", "GetOverallRating");
                CheckStrip("bg", "GetPotentialRating");
            }

            for (int i = 0; i < players.Count; i++)
            {
                CheckStars(1, i, players[i]);
                CheckStars(2, i, opponents[i]);
            }
            var hint = draft.Find("FPS Veto Rating");
            void HoverRating(LegacyOpeningLeague.LeagueMember member)
            {
                ExecuteEvents.Execute(starter.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
                float potential = (float)InvokeRegionalCup(member.Draft, "GetPotentialRating", scale);
                Require(hint.gameObject.activeInHierarchy && hint.GetComponentsInChildren<Graphic>().All(g => !g.raycastTarget) &&
                    hint.Find("content/content").GetComponent<Text>().text.Contains(
                        FormattableString.Invariant($"{Mathf.Min(5, potential / 20):0.00} 星")),
                    "The original hint shows the current starter's potential without blocking the roster.");
            }
            HoverRating(players[0]);
            yield return null;
            float remaining = Countdown();
            click(starter);
            yield return null; // Let the newly opened controls participate in the next input frame.
            Require(!hint.gameObject.activeSelf, "A roster hint must not cover lineup editing.");
            yield return null;
            click(Control("Next"));
            InvokeRegionalCup(controller, "Advance", 8f);
            var incoming = (LegacyFpsStarter)InvokeRegionalCup(league, "CreateFpsStarter", players[1], 0);
            Require(!skip.IsInteractable() && (float)ReadRegionalCup(controller, "remaining") == remaining &&
                Line("Starting Abilities").Contains(FormattableString.Invariant($"→ {incoming.Abilities[0]:0.##}")) &&
                Line("Candidate").Contains(players[1].Draft.PlayerIdentity.Nickname) && Line("Candidate").Contains("士气") &&
                Line("Win Bonuses").Contains("预计胜场奖金支出") && league.GetFpsLineups(fixture).Player.SequenceEqual(players),
                "Preview must use effective slot abilities and freeze the opponent without making a substitution.");
            string firstPreview = Line("Starting Abilities");
            Require(Line("Switch FPS Slot/Text") == "改看辅助", "Name the other destination before swapping.");
            yield return null; // Next activates the switch control and registers a new raycast target.
            click(Control("Switch FPS Slot"));
            var reverse = (LegacyFpsStarter)InvokeRegionalCup(league, "CreateFpsStarter", players[0], 1);
            Require(Line("Starter").Contains(players[1].Draft.PlayerIdentity.Nickname) &&
                Line("Candidate").Contains(players[0].Draft.PlayerIdentity.Nickname) &&
                Line("Switch FPS Slot/Text") == "改看突破手" &&
                reverse.Abilities.All(value => Line("Starting Abilities").Contains(FormattableString.Invariant($"→ {value:0.##}"))) &&
                league.GetFpsLineups(fixture).Player.SequenceEqual(players),
                "Inspecting the second slot must use its actual role without applying the exchange.");
            yield return null;
            click(Control("Switch FPS Slot"));
            Require(Line("Starting Abilities") == firstPreview, "Switching back must preserve the proposed pair.");
            yield return null;
            click(Panel().Find("Player/Btn_Close").GetComponent<Button>());
            Require(skip.IsInteractable() && Countdown() == remaining && league.GetFpsLineups(fixture).Player.SequenceEqual(players),
                "Closing the profile cancels the substitution.");
            yield return null;
            remaining = Countdown();
            click(starter);
            yield return null;
            click(Control("Next"));
            yield return null;
            click(Control("Switch FPS Slot"));
            yield return null;
            click(Control("Confirm"));
            Require(!Control("Confirm").interactable && !Control("Switch FPS Slot").gameObject.activeSelf &&
                Line("Feedback").Contains("首发已更新") &&
                league.GetFpsLineups(fixture).Player[0] == players[1] && league.GetFpsLineups(fixture).Player[1] == players[0],
                "One click swaps starters and invalidates the old confirmation.");
            CheckStars(1, 0, players[1]);
            CheckStars(1, 1, players[0]);
            yield return null;
            click(Control("Return"));
            Require(Countdown() == remaining, "Applying the lineup must keep the veto clock frozen until returning.");
            HoverRating(players[1]);
            ExecuteEvents.Execute(starter.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
            Require(!hint.gameObject.activeSelf, "Leaving the row dismisses the updated star hint.");
            yield return null;
            remaining = Countdown();
            click(starter);
            yield return null;
            var (copy, day) = Reload(league, fixture.Date.Date);
            var due = copy.GetDuePlayerFixture(day, _ => false);
            var restored = InvokeRegionalCup(copy, "PendingFpsVeto", due);
            var saved = (LegacyFpsStarter)InvokeRegionalCup(copy, "CreateFpsStarter", copy.GetFpsLineups(due).Player[1], 1);
            Require(copy.GetFpsLineups(due).Player.Select(m => m.Id).SequenceEqual(league.GetFpsLineups(fixture).Player.Select(m => m.Id)) &&
                saved.Abilities.SequenceEqual(reverse.Abilities) &&
                ((int[])InvokeRegionalCup(restored, "CaptureMoves")).SequenceEqual(moves),
                "The saved lineup and veto must resume together.");
            yield return null;
            click(Control("Next"));
            yield return null;
            click(Control("Confirm"));
            yield return null;
            click(Control("Return"));
            Require(league.GetFpsLineups(fixture).Player.SequenceEqual(players) && league.Balance == balance &&
                skip.IsInteractable() && remaining == (float)ReadRegionalCup(controller, "remaining") &&
                ((int[])InvokeRegionalCup(veto, "CaptureMoves")).SequenceEqual(moves),
                "Returning from a second swap resumes the same veto without charging a projected bonus.");
        }

        private static int[] ValidateFpsVetoRecovery(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture)
        {
            var (copy, day) = Reload(league, fixture.Date.Date);
            var due = copy.GetDuePlayerFixture(day, _ => false);
            var pending = InvokeRegionalCup(copy, "PendingFpsVeto", due);
            var moves = (int[])InvokeRegionalCup(pending, "CaptureMoves");
            Require(moves.Length is 1 or 2 && !(bool)ReadRegionalCup(pending, "PlayerTurn") &&
                !copy.TryRecordFpsMatch(due, 1729, 16, 9, moves[0]) &&
                !(bool)InvokeRegionalCup(copy, "TrySetFpsSeriesMaps", due, new[] { moves[0] }),
                "A partial veto cannot become a BO1 result or a locked map.");
            InvokeRegionalCup(pending, "AdvanceComputer");
            InvokeRegionalCup(pending, "SkipRemaining");
            return (int[])InvokeRegionalCup(pending, "CaptureMoves");
        }

        private static void ValidateFpsSingleMapLock(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture, int map)
        {
            var (restored, day) = Reload(league, fixture.Date.Date);
            var due = restored.GetDuePlayerFixture(day, _ => false);
            int other = LegacyFpsBattlefield.AvailableMaps.First(item => item.MapId != map).MapId;
            Require(due != null && due.BestOf == 1 && due.Date == fixture.Date &&
                (int)InvokeRegionalCup(restored, "NextFpsSeriesMap", due) == map &&
                !(bool)InvokeRegionalCup(restored, "TrySetFpsSeriesMaps", due, new[] { other }) &&
                !restored.TryRecordFpsMatch(due, 1729, 16, 9, other) &&
                restored.GetFpsMatchResult(due) == null &&
                (int)InvokeRegionalCup(restored, "NextFpsSeriesMap", due) == map,
                "The reloaded BO1 rejects a second veto and a result on another map without losing its pick.");
        }

        private static void ValidateFpsDevelopment(LegacyOpeningLeague league, LegacyOpeningFpsMatchResult result,
            IReadOnlyDictionary<int, LegacyOpeningLeague.LeagueMember> before)
        {
            var fixture = result.Fixture;
            var starters = result.Statistics.Players.Where(player => player.Side == 0).ToArray();
            var changed = PlayerMembers(league).ToDictionary(member => member.Id);
            float enemyAbility = result.Statistics.Players.Where(player => player.Side == 1)
                .Max(player => (float)ReadRegionalCup(player, "OverallAbility"));
            Require(result.Development.Select(entry => entry.MemberId).SequenceEqual(starters.Select(player => player.MemberId)),
                "A finished FPS match must record development for its five starters.");
            foreach (var entry in result.Development)
            {
                var prior = before[entry.MemberId];
                var player = starters.Single(item => item.MemberId == entry.MemberId);
                float Kda(LegacyOpeningFpsScorecard.Player starter) =>
                    (starter.Kills + starter.Assists) / (float)(starter.Deaths + 1);
                int rank = 1 + starters.Count(other => Kda(other) > Kda(player));
                bool won = result.WinnerTeamId == fixture.Team1Id;
                float baseExperience = (float)InvokeRegionalCup(prior.Draft, "GetOverallAbility") > enemyAbility + 240f ? 0f : .34f;
                float gain = baseExperience * (1f + (rank <= 2 ? .5f : 0f) + (won && rank == 1 ? .5f : 0f) + (won ? .5f : 0f));
                Require(entry.EnduranceBefore == prior.Draft.Endurance &&
                    entry.EnduranceAfter == Math.Max(0, prior.Draft.Endurance - 1) &&
                    entry.ExperienceBefore == prior.Experience &&
                    Mathf.Approximately(entry.ExperienceAfter, Math.Min(prior.Draft.Growth.ExperienceMax, prior.Experience + gain)),
                    "The FPS settlement must use the released ability threshold, original result rating, win bonus and cap.");
            }
            Require(changed.Values.Where(member => starters.All(player => player.MemberId != member.Id))
                .All(member => member.Experience == before[member.Id].Experience && member.Draft.Endurance == before[member.Id].Draft.Endurance),
                "Members outside the recorded lineup must retain their development.");
            Require(!league.TryRecordFpsMatch(fixture, result.Seed, result.PlayerRounds, result.OpponentRounds,
                result.MapId, result.Replay, result.Statistics), "Recording the same result again must be rejected.");
            VerifyRoster(league);

            var (pending, _) = Reload(league, fixture.Date.Date);
            var pendingFixture = pending.GetDuePlayerFixture(fixture.Date, _ => false);
            Require(pendingFixture == null, "A reloaded completed FPS fixture must stay settled.");
            var archivedFixture = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(pending, "FindScheduledPlayerFixture",
                fixture.Date, ReadRegionalCup(fixture, "SeasonId"), ReadRegionalCup(fixture, "MatchId"));
            Require(InvokeRegionalCup(pending, "NextFpsSeriesMap", archivedFixture) == null &&
                !(bool)InvokeRegionalCup(pending, "TrySetFpsSeriesMaps", archivedFixture, new[] { result.MapId }) &&
                ((IEnumerable)InvokeRegionalCup(pending, "GetFpsGames", archivedFixture)).Cast<LegacyOpeningFpsMatchResult>().Single().MapId == result.MapId,
                "A completed BO1 reloads as one game and cannot be reopened for veto.");
            Require(pending.GetFpsMatchResult(archivedFixture).Development.SequenceEqual(result.Development),
                "Reloading while result mail is pending must preserve the exact settlement.");
            VerifyRoster(pending);

            var checkpoint = InvokeRegionalCup(league, "CaptureCheckpoint", fixture.Date.Date);
            string json = JsonUtility.ToJson(checkpoint);
            string legacyJson = System.Text.RegularExpressions.Regex.Replace(json,
                "," + (char)34 + "development" + (char)34 + @":\[[^\]]*\]", string.Empty);
            Require(legacyJson != json, "The legacy fixture must omit the new match development field.");
            var saved = JsonUtility.FromJson(legacyJson, checkpoint.GetType());
            var (legacy, _) = ((LegacyOpeningLeague, DateTime))InvokeRegionalCup(saved, "Restore");
            var legacyFixture = (LegacyOpeningLeague.PlayerFixture)InvokeRegionalCup(legacy, "FindScheduledPlayerFixture",
                fixture.Date, ReadRegionalCup(fixture, "SeasonId"), ReadRegionalCup(fixture, "MatchId"));
            Require(legacy.GetFpsMatchResult(legacyFixture).Development.Count == 0,
                "An older checkpoint without this field must leave the historical result intact.");
            VerifyRoster(legacy);
            Debug.Log("FPS match development passed: five starters, rating and experience, duplicate rejection, pending-mail reload and legacy compatibility.");

            void VerifyRoster(LegacyOpeningLeague state)
            {
                var members = PlayerMembers(state).ToDictionary(member => member.Id);
                Require(result.Development.All(entry => members[entry.MemberId].Experience == entry.ExperienceAfter &&
                    members[entry.MemberId].Draft.Endurance == entry.EnduranceAfter),
                    "The persisted roster must reflect each settlement exactly once.");
            }
        }

        private static void ValidateGearHover(Transform hud, LegacyFpsPlayerFrame player, bool english)
        {
            var row = hud.Find($"Player {player.Side + 1}-{player.Slot + 1}");
            var gear = row.Find("gear");
            var detail = row.Find("Gear Detail");
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(gear.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            string text = detail.Find("Text").GetComponent<Text>().text;
            Require(detail.gameObject.activeInHierarchy && !detail.GetComponent<Image>().raycastTarget &&
                text.Contains((english ? "Gear value $" : "装备价值 $") + player.EquipmentValue) &&
                text.Contains((english ? "Flashbang ×" : "闪光弹 ×") + player.Flashbangs) &&
                text.Contains(player.HasDefuseKit ? (english ? "Defuse kit" : "有拆弹器") : (english ? "No defuse kit" : "无拆弹器")),
                "Gear details must use current inventory value, quantities and kit ownership.");
            var button = gear.GetComponent<Button>();
            // Watch fight may already have pinned this shooter.
            if (row.Find("selected").gameObject.activeSelf)
                button.onClick.Invoke();
            button.onClick.Invoke();
            ExecuteEvents.Execute(gear.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Require(!detail.gameObject.activeSelf && row.Find("selected").gameObject.activeSelf,
                "Leaving gear must close the tip and preserve the pinned player.");
            button.onClick.Invoke();
        }

        private static void ValidateFpsRosterFocus(Transform hud, LegacyFpsMatchFrame frame, bool english,
            Action<Selectable> click)
        {
            var first = hud.Find("Player 1-1");
            var second = hud.Find("Player 2-1");
            var map = hud.Find("Battlefield");
            var ring = (RectTransform)map.Find("Player Selection");
            bool Focused(Transform row) => row.Find("selected").gameObject.activeSelf && ring.gameObject.activeSelf &&
                ring.anchoredPosition == ((RectTransform)map.Find(row.name)).anchoredPosition;
            var pointer = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(first.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Require(Focused(first) && !second.Find("selected").gameObject.activeSelf &&
                ring.GetComponent<Image>().sprite.name == "fps_player_ct_effect", "Hover must preview the other team on the map.");
            ExecuteEvents.Execute(first.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Require(Focused(second) && !first.Find("selected").gameObject.activeSelf, "Leaving restores the pinned player.");
            second.GetComponent<Button>().onClick.Invoke();
            Require(!ring.gameObject.activeSelf && !second.Find("selected").gameObject.activeSelf, "Click again to release focus.");

            for (int team = 1; team <= 2; team++)
                for (int slot = 1; slot <= 5; slot++)
                {
                    var digit = map.Find($"Player {team}-{slot}/Number").GetComponent<Image>();
                    Require(digit.sprite.name == slot.ToString() && !digit.raycastTarget &&
                        digit.gameObject.activeSelf == frame.Players[(team - 1) * 5 + slot - 1].IsAlive,
                        "Both teams must use original slot digits without blocking marker clicks.");
                }

            // The last token draws above any teammates sharing its spawn point.
            var target = frame.Players[9];
            var row = hud.Find("Player 2-5");
            var marker = map.Find(row.name);
            var name = map.Find("Player Name").GetComponent<Text>();
            var stats = map.Find("Player Status").GetComponent<Text>();
            var hint = map.Find("Stack Hint").GetComponent<Text>();
            ExecuteEvents.Execute(first.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Require(Focused(first) && hint.gameObject.activeSelf &&
                hint.text == (english ? "Hover to follow · Click to pin" : "移开继续跟看 · 点击固定"),
                "Hovering a starter without a pin must offer hands-free tracking.");
            ExecuteEvents.Execute(first.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Require(Focused(first) && !name.gameObject.activeSelf && !stats.gameObject.activeSelf && !hint.gameObject.activeSelf,
                "Leaving the roster must retain the row and ring without obscuring the battlefield.");
            string faction = frame.FirstOnDefense ? "T" : "CT";
            string values = english ? $"HP {target.Health}  Armor {target.Armor}" : $"生命 {target.Health}  护甲 {target.Armor}";
            ExecuteEvents.Execute(marker.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Require(Focused(row) && name.gameObject.activeSelf && name.text == target.Nickname &&
                stats.gameObject.activeSelf && stats.text == faction + " · " + values && !name.raycastTarget && !stats.raycastTarget,
                "Map hover must identify the same player and display current side, health and armor.");
            ExecuteEvents.Execute(marker.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Require(Focused(first) && !Focused(row) && !name.gameObject.activeSelf,
                "Leaving a temporary map preview must restore the last roster highlight.");
            ExecuteEvents.Execute(marker.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            click(marker.GetComponent<Button>());
            ExecuteEvents.Execute(marker.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Require(Focused(row), "A map click must pin the roster row after pointer exit.");
            ExecuteEvents.Execute(first.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
            Require(Focused(first) && name.text == frame.Players[0].Nickname, "Hover must temporarily override the map pin.");
            ExecuteEvents.Execute(first.gameObject, pointer, ExecuteEvents.pointerExitHandler);
            Require(Focused(row) && name.text == target.Nickname, "Leaving the roster must restore the map pin.");
            row.GetComponent<Button>().onClick.Invoke();
            Require(!ring.gameObject.activeSelf && !name.gameObject.activeSelf && !stats.gameObject.activeSelf,
                "Releasing the map pin from the roster must hide both labels.");

            // Force a cross-team overlap without changing the simulation or its replay input.
            var tokens = Enumerable.Range(0, 10).Select(index =>
                (RectTransform)map.Find($"Player {index / 5 + 1}-{index % 5 + 1}")).ToArray();
            var positions = tokens.Select(token => token.anchoredPosition).ToArray();
            try
            {
                for (int i = 1; i < 9; i++)
                    tokens[i].anchoredPosition = positions[9] + Vector2.right * 60;
                tokens[0].anchoredPosition = positions[9];
                click(marker.GetComponent<Button>());
                Require(Focused(row) && hint.gameObject.activeSelf && !hint.raycastTarget &&
                    hint.text == (english ? "Click again to cycle players" : "再点原位置切换选手"),
                    "Topmost player must offer cycling when a second token is covered.");
                click(marker.GetComponent<Button>());
                ExecuteEvents.Execute(marker.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                ExecuteEvents.Execute(marker.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Require(Focused(first) && !Focused(row) && name.text == frame.Players[0].Nickname &&
                    hint.text == (english ? "Click again to unpin" : "再点原位置取消固定"),
                    "The covered opponent must remain pinned after leaving the stack.");
                click(marker.GetComponent<Button>());
                Require(!ring.gameObject.activeSelf && !hint.gameObject.activeSelf,
                    "Clicking past the bottom player must release the pin.");
            }
            finally
            {
                for (int i = 0; i < tokens.Length; i++)
                    tokens[i].anchoredPosition = positions[i];
            }
        }

        private static IEnumerable ValidateFpsSkillRoster(Transform parent, Action<Selectable> click)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("FPS Skills", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 38467);
            league.SelectLeague(31);
            league.ConfirmTeam();
            var fixture = league.GetDuePlayerFixture(league.FriendlyFixtures[0].Date, _ => false);
            var (first, second) = league.GetFpsLineups(fixture);
            var model = ReadRegionalCup(league, "FpsResearch");
            var learned = (IList)ReadRegionalCup(model, "learnedSkills");
            var type = learned.GetType().GetGenericArguments()[0];
            for (int family = 0; family < 11; family++)
            {
                var skill = Activator.CreateInstance(type);
                type.GetField("memberId").SetValue(skill, first[0].Id);
                type.GetField("skillId").SetValue(skill, family * 5 + 1);
                type.GetField("mapId").SetValue(skill, 3);
                learned.Add(skill);
            }
            var viewType = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsSpectatorView");
            var viewer = Activator.CreateInstance(viewType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { parent, league, fixture, first, second, 1729, 3, null, null, null, false, null }, null);
            try
            {
                var root = ((GameObject)ReadRegionalCup(viewer, "root")).transform;
                var row = root.Find("Player 1-1");
                var strip = row.Find("Skills");
                var cell = strip.Find("SkillEffect");
                var next = strip.Find("Next Skills").GetComponent<Button>();
                Require(!root.Find("Player 2-1/Skill").gameObject.activeSelf &&
                    cell.Find("disable").GetComponent<Image>().sprite.name == "icon_m4-king" &&
                    cell.Find("disable").gameObject.activeSelf, "Opener must show learned skills as inactive without AK47.");
                Require((bool)InvokeRegionalCup(model, "TryForgetSkill", first[0].Id, 0), "Release the first learned skill.");
                yield return null;
                click(next);
                yield return null;
                click(next);
                Require(cell.Find("disable").GetComponent<Image>().sprite.name == "icon_resistance" &&
                    !strip.GetChild(1).gameObject.activeSelf, "The final page must hide surplus cells.");
                yield return null;
                click(next);
                var pointer = new PointerEventData(EventSystem.current);
                ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                var detail = row.Find("Skill Detail/Text").GetComponent<Text>();
                Require(detail.gameObject.activeInHierarchy && detail.text.Contains("M4之王 · 1 星") && detail.text.Contains("未生效"),
                    "The active match must keep its kickoff snapshot after research changes.");
                PlayerPrefs.SetInt("ESC2027.Language", 1);
                var sim = (LegacyFpsMatchSimulation)ReadRegionalCup(viewer, "simulation");
                const BindingFlags fields = BindingFlags.NonPublic | BindingFlags.Instance;
                var teams = (Array)typeof(LegacyFpsMatchSimulation).GetField("teams", fields).GetValue(sim);
                var player = ((Array)teams.GetValue(0)).GetValue(0);
                var rifle = typeof(LegacyFpsMatchSimulation).GetField("Ak47", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                player.GetType().GetField("Weapon", fields).SetValue(player, rifle);
                InvokeRegionalCup(viewer, "Render", sim.Capture());
                Require(cell.Find("enable").gameObject.activeSelf && !cell.Find("disable").gameObject.activeSelf &&
                    detail.text.Contains("M4 King · Tier 1") && detail.text.Contains("+110 percentage points") && detail.text.Contains("Active"),
                    "AK47 must light the original icon and refresh the total without another pointer event.");
                var facing = player.GetType().GetField("Facing", fields);
                facing.SetValue(player, new Vector2Int(-1, -10));
                InvokeRegionalCup(viewer, "Render", sim.Capture());
                var marker = root.Find("Battlefield/Player 1-1");
                var ray = marker.Find("Facing");
                var body = marker.Find("Body");
                void RenderNextFrame() =>
                    InvokeRegionalCup(viewer, "RenderFrame", sim.Capture(), ReadRegionalCup(viewer, "displayedFrame"));
                facing.SetValue(player, new Vector2Int(1, -10));
                RenderNextFrame();
                InvokeRegionalCup(viewer, "AdvancePlayers", .025f);
                Require(Mathf.Abs(Mathf.DeltaAngle(ray.localEulerAngles.z, 180)) < .01f &&
                    Quaternion.Angle(body.localRotation, ray.localRotation) < .01f,
                    "Cross the 180 degree seam by the shorter route, keeping light and body together.");
                InvokeRegionalCup(viewer, "AdvancePlayers", .025f);
                Require(Vector2.Dot(ray.up, new Vector2(1, -10).normalized) > .9999f,
                    "Turning takes one fifth of the original quarter second tick.");
                var health = player.GetType().GetField("Health", fields);
                health.SetValue(player, 0f);
                InvokeRegionalCup(viewer, "Render", sim.Capture());
                for (int i = 0; i < 200; i++)
                {
                    if (i % 10 == 0)
                        RenderNextFrame();
                    InvokeRegionalCup(viewer, "AdvancePlayers", .01f);
                }
                Require(body.gameObject.activeSelf && !marker.GetComponent<Image>().raycastTarget,
                    "The dead marker must remain visible through frame 200 without blocking input.");
                InvokeRegionalCup(viewer, "AdvancePlayers", .01f);
                RenderNextFrame();
                Require(!body.gameObject.activeSelf && !ray.gameObject.activeSelf,
                    "The next tick must not revive a marker hidden on frame 201.");
                InvokeRegionalCup(viewer, "Render", sim.Capture());
                Require(body.gameObject.activeSelf, "Seeking to a death must discard previous display time.");
                health.SetValue(player, 100f);
                RenderNextFrame();
                Require(body.gameObject.activeSelf && ray.gameObject.activeSelf && marker.Find("Number").gameObject.activeSelf,
                    "A fresh life must restore the marker, light and slot number.");
                health.SetValue(player, 0f);
                InvokeRegionalCup(viewer, "Render", sim.Capture());
                Require(cell.Find("disable").gameObject.activeSelf && detail.text.Contains("Inactive"), "Death disables the bonus.");
                ExecuteEvents.Execute(cell.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                Require(!detail.gameObject.activeInHierarchy, "Leaving the skill restores the gear display.");
            }
            finally
            {
                PlayerPrefs.SetInt("ESC2027.Language", 0);
                InvokeRegionalCup(viewer, "Dispose");
            }
        }

        private static void ValidateFpsUtilityPresentation(Transform parent, Action<Button> click)
        {
            var (league, result) = LegacyOpeningFpsReplayValidation.RunUtilityReplay();
            Type viewType = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsSpectatorView");
            object spectator = null;
            bool disposed = false;
            void Dispose()
            {
                if (disposed)
                    return;
                InvokeRegionalCup(spectator, "Dispose");
                disposed = true;
            }

            spectator = Activator.CreateInstance(viewType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { parent, league, result.Fixture, null, null, result.Seed, result.MapId,
                    null, (Action)Dispose, result, false, null }, null);
            try
            {
                var root = ((GameObject)ReadRegionalCup(spectator, "root")).transform;
                var map = (RectTransform)root.Find("Battlefield");
                var effects = map.Find("FPS Map Effects");
                var mapEffects = ReadRegionalCup(spectator, "mapEffects");
                var audio = root.Find("FPS Match Sounds");
                Button Controller(string name) => root.Find("GameController/" + name).GetComponent<Button>();
                void Advance(float seconds) => InvokeRegionalCup(spectator, "Advance", seconds);
                LegacyFpsMatchFrame Frame() => (LegacyFpsMatchFrame)InvokeRegionalCup(spectator, "CaptureFrame");
                RawImage[] Landings() => effects.GetComponentsInChildren<RawImage>()
                    .Where(image => image.name.EndsWith(" landing", StringComparison.Ordinal)).ToArray();
                void CheckInventory()
                {
                    foreach (var player in Frame().Players)
                    {
                        var gear = root.Find($"Player {player.Side + 1}-{player.Slot + 1}/gear");
                        var expected = new List<string>();
                        if (player.HasDefuseKit) expected.Add("DefuseKit");
                        expected.AddRange(Enumerable.Repeat("Flashbang", player.Flashbangs));
                        if (player.HasGrenade) expected.Add("HighExplosiveGrenade");
                        if (player.HasSmoke) expected.Add("SmokeGrenade");
                        var visible = Enumerable.Range(2, 6).Select(i => gear.Find($"img_gear1 ({i})"))
                            .Where(icon => icon.gameObject.activeInHierarchy)
                            .Select(icon => icon.GetComponent<Image>().sprite.name);
                        Require(gear.gameObject.activeSelf == player.IsAlive && visible.SequenceEqual(expected),
                            "Both original HUD rows must track every remaining grenade and kit after playback or seeking.");
                    }
                }
                void ToFirstLanding()
                {
                    Advance(.25f);
                    CheckInventory();
                    var buyer = Frame().Players[3];
                    Require(buyer.Flashbangs == 1 && buyer.HasGrenade && buyer.HasSmoke,
                        "Replaying the Train opener must restore all three purchased grenades.");
                    for (int i = 0; i < 30 && !Frame().Events.Any(e => e.Kind == LegacyFpsMatchEventKind.UtilityLanded); i++)
                        Advance(.25f);
                    Require(Frame().Round == 1 && Frame().RoundTick == 19, "Replay must reach the recorded Train opening throw tick.");
                    CheckInventory();
                }
                bool AllSilent() => !audio.GetComponentsInChildren<AudioSource>(true).Any(voice => voice.isPlaying);

                ToFirstLanding();
                var first = Frame().Events.Where(e => e.Kind == LegacyFpsMatchEventKind.UtilityLanded).ToArray();
                var images = Landings();
                Require(first.Length == 4 && images.Length == first.Length &&
                    images.Count(image => image.name == "Flashbang landing") == 3 &&
                    images.Select(image => image.texture).Distinct().Count() == images.Length,
                    "Simultaneous flash and smoke landings must each own a separate visible render target.");
                for (int i = 0; i < first.Length; i++)
                {
                    Vector2 point = images[i].rectTransform.anchoredPosition;
                    Require(!images[i].raycastTarget && Vector2.Distance(point, new Vector2(
                        (first[i].TargetX / 40f - .5f) * map.rect.width,
                        (first[i].TargetY / 40f - .5f) * map.rect.height)) < .01f,
                        "The overlay position must use the recorded landing, not the thrower's waypoint.");
                }
                Advance(.13f);
                Require(LegacyMirageValidation.VisibleParticlePixels(images[0]) > 12, "Flash particles must render visible pixels.");
                Advance(.12f);
                Advance(.25f);
                Advance(.12f);
                var grenade = Landings().Single(image => image.name == "Grenade landing");
                CheckInventory();
                var smoke = Landings().First(image => image.name == "Smoke landing");
                Require(LegacyMirageValidation.VisibleParticlePixels(grenade) > 12 && LegacyMirageValidation.VisibleParticlePixels(smoke) > 12,
                    "Grenade and smoke particles must render on the map.");
                var flashVoice = audio.Find("Flashbang").GetComponent<AudioSource>();
                var grenadeVoice = audio.Find("Grenade").GetComponent<AudioSource>();
                var smokeVoice = audio.Find("Smoke").GetComponent<AudioSource>();
                Require(flashVoice.clip.name == "flashbang_explode1" && grenadeVoice.clip.name == "explode4" &&
                    smokeVoice.clip.name == "sg_explode" && Mathf.Approximately(smokeVoice.volume * 2, flashVoice.volume) &&
                    Mathf.Approximately(grenadeVoice.volume, flashVoice.volume), "Use the three released sound bindings and relative volumes.");

                var play = Controller("Btn_Play");
                click(play);
                Advance(5.1f);
                Require(Landings().Length == 6 && Frame().RoundTick == 21 &&
                    !flashVoice.isPlaying && !grenadeVoice.isPlaying && !smokeVoice.isPlaying,
                    $"Pause must freeze the tick and particle lifetime and stop utility audio. Active={Landings().Length}, " +
                    $"tick={Frame().RoundTick}, flash={flashVoice.isPlaying}, grenade={grenadeVoice.isPlaying}, smoke={smokeVoice.isPlaying}.");
                click(play);
                InvokeRegionalCup(mapEffects, "Advance", 1f);
                Require(Landings().Length == 2 && Landings().All(image => image.name == "Smoke landing"),
                    "Short effects must expire while smoke continues.");
                InvokeRegionalCup(mapEffects, "Advance", 5f);
                Require(Landings().Length == 0, "Smoke must expire without blocking the round.");

                var speed = Controller("Btn_PlaySpeed");
                click(speed);
                Require(AllSilent(), "Switching playback speed must stop the utility voices.");
                for (int rate = 2; rate <= 4; rate++)
                {
                    click(Controller("Btn_LastRound"));
                    Require(Landings().Length == 0 && AllSilent(), "Rewinding must clear every accelerated landing.");
                    click(play);
                    for (int i = 0; i < 22 && Frame().RoundTick < 21; i++)
                        Advance(.25f / rate);
                    var fast = Landings();
                    Require(Frame().RoundTick == 21 && fast.Length == 6 && AllSilent() &&
                        fast.Count(image => image.name == "Flashbang landing") == 3 &&
                        fast.Count(image => image.name == "Smoke landing") == 2 &&
                        fast.Count(image => image.name == "Grenade landing") == 1,
                        $"X{rate} must show all six Train landings at their recorded ticks without utility audio.");
                    CheckInventory();
                    InvokeRegionalCup(mapEffects, "Advance", .13f);
                    Require(LegacyMirageValidation.VisibleParticlePixels(grenade) > 12,
                        $"The X{rate} grenade must reuse its texture and display the explosion.");
                    click(speed);
                    Require(Landings().SequenceEqual(fast) && AllSilent(),
                        "Changing the speed must preserve active particles without replaying sounds.");
                }
                Advance(.0625f);
                Require(speed.GetComponentInChildren<Text>().text == "X1" && Frame().RoundTick == 21 &&
                    Landings().Length == 6 && AllSilent(), "Return to X1 without replaying any previous landing.");
                click(Controller("Btn_LastRound"));
                click(play);
                ToFirstLanding();
                Require(Landings().Length == 4, "A subsequent normal replay must render a single set of four landings.");
                click(Controller("Btn_NextRound"));
                Advance(.25f);
                Require(Landings().Length == 0 && AllSilent(),
                    "Jumping across the rest of the utility events must clear the effects and audio.");
                click(Controller("Btn_LastRound"));
                void OpenThrows()
                {
                    click(root.Find("Btn_Setting").GetComponent<Button>());
                    var rounds = root.Find("FPS Round History/Rounds");
                    for (int step = 0; step < 140 && rounds.Find("Page") == null; step++)
                        Advance(.25f);
                    click(rounds.Find("Page/Utility").GetComponent<Button>());
                }
                OpenThrows();
                const string feedPath = "FPS Round History/Rounds/Utility Feed/";
                int smokeIndex = Array.FindIndex(first, entry => entry.Utility == LegacyFpsUtility.Smoke);
                var chosen = first[smokeIndex];
                var smokeRow = root.Find(feedPath + $"Event {smokeIndex + 1}");
                Require(smokeRow.Find("Time").GetComponent<Text>().text == "1 / 00:09.5" &&
                    smokeRow.Find("Item").GetComponent<Text>().text == "烟雾弹" &&
                    smokeRow.Find("Location").GetComponent<Text>().text == $"({chosen.X}, {chosen.Y}) → ({chosen.TargetX}, {chosen.TargetY})" &&
                    smokeRow.Find("Restock") == null && root.Find(feedPath + "Event 6") != null,
                    "Index simultaneous throws separately and preserve both endpoints after reloading V3.");
                click(smokeRow.Find("Locate").GetComponent<Button>());
                Advance(.25f);
                var marker = (RectTransform)map.Find("Utility landing");
                var preview = Landings();
                Require(Frame().RoundTick == 19 && (bool)ReadRegionalCup(spectator, "paused") &&
                    marker.Find("Landing time").GetComponent<Text>().text == "烟雾弹 · 00:09.5" &&
                    marker.Find("Item").GetComponent<Image>().sprite.name == "SmokeGrenade" &&
                    Vector2.Distance(marker.anchoredPosition, new Vector2((chosen.TargetX / 40f - .5f) * map.rect.width,
                        (chosen.TargetY / 40f - .5f) * map.rect.height)) < .01f && AllSilent(),
                    "An exact seek must pause at the chosen smoke with no replayed audio.");
                Require(preview.Length == 1 && preview[0].name == "Smoke landing" && !preview[0].raycastTarget &&
                    Vector2.Distance(preview[0].rectTransform.anchoredPosition, marker.anchoredPosition) < .01f &&
                    LegacyMirageValidation.VisibleParticlePixels(preview[0]) > 12,
                    "Only the selected smoke should be visible at its recorded landing, even on simultaneous throws.");
                OpenThrows();
                click(root.Find(feedPath + "Filter").GetComponent<Button>());
                Require(root.Find(feedPath + "Round").GetComponent<Text>().text.EndsWith(Frame().Players[chosen.Side * 5 + chosen.Slot].Nickname) &&
                    root.Find(feedPath + "Filter/Text").GetComponent<Text>().text == "全部选手",
                    "Locate must pin the original thrower.");
                click(root.Find(feedPath + "Loadouts").GetComponent<Button>());
                var usage = root.Find("FPS Round History/Rounds/Utility Loadouts");
                Require(usage.Find("Round").GetComponent<Text>().text.StartsWith("开局携带 / 实际投出") &&
                    usage.Find("Round 1/Smoke/Text").GetComponent<Text>().text == "1 / 1" &&
                    usage.Find("Smoke icon").GetComponent<Image>().sprite.name == "SmokeGrenade" &&
                    usage.Find("Round 1/Repeat") == null, "A V3 replay must show issued smoke and the actual landing without restocking.");
                click(usage.Find("Log").GetComponent<Button>());
                click(root.Find(feedPath + "Event 1/Watch").GetComponent<Button>());
                Advance(.25f);
                Require(Frame().RoundTick == 11 && !marker.gameObject.activeSelf && Landings().Length == 0,
                    "Lead-in must clear both the paused landing marker and its preview.");
                click(Controller("Btn_LastRound"));
                click(play);
                ToFirstLanding();
                var textures = Landings().Select(image => (RenderTexture)image.texture).ToArray();
                click(root.Find("Btn_Finish").GetComponent<Button>());
                Require(disposed && !root.gameObject.activeSelf && textures.All(texture => !texture.IsCreated()) && AllSilent(),
                    "Replay exit must stop utility audio and release each render texture immediately.");
                Debug.Log("FPS utility presentation passed: six recorded landings, three visible particle types, four simultaneous effects and replay lifecycle.");
            }
            finally
            {
                Dispose();
            }
        }

        private static void ValidateFpsBombStartPresentation(Transform parent, Action<Button> click)
        {
            var (league, result) = LegacyOpeningFpsReplayValidation.RunMatchActions();
            Type viewType = typeof(LegacyOpeningPreview).Assembly.GetType("ESportsClub.Club.LegacyOpeningFpsSpectatorView");
            var spectator = Activator.CreateInstance(viewType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { parent, league, result.Fixture, null, null, result.Seed, result.MapId,
                    null, (Action)(() => { }), result, false, null }, null);
            try
            {
                var root = ((GameObject)ReadRegionalCup(spectator, "root")).transform;
                var sounds = root.Find("FPS Match Sounds");
                Button Controller(string name) => root.Find("GameController/" + name).GetComponent<Button>();
                void Advance() => InvokeRegionalCup(spectator, "Advance", .25f);
                LegacyFpsMatchFrame Frame() => (LegacyFpsMatchFrame)InvokeRegionalCup(spectator, "CaptureFrame");

                var speed = Controller("Btn_PlaySpeed");
                click(speed);
                for (int i = 0; i < result.Replay.FinishedTick && !Frame().WinnerSide.HasValue; i++)
                    Advance();
                Require(Frame().WinnerSide.HasValue && sounds.childCount == 0,
                    "Fast playback must cross every archived bomb action silently.");
                for (int i = 0; i < 3; i++) click(speed);
                click(Controller("Btn_Play"));
                Require(Frame().Round == 1 && !Frame().WinnerSide.HasValue, "Play must restart a finished replay.");
                var expected = new Dictionary<LegacyFpsBombActionKind, (string Voice, string Clip)>
                {
                    [LegacyFpsBombActionKind.Plant] = ("BombPlantStart", "C4_TAKE"),
                    [LegacyFpsBombActionKind.Defuse] = ("BombDefuseStart", "C4_DEFUSE")
                };
                for (int i = 0; i < result.Replay.FinishedTick * 2 && expected.Count > 0; i++)
                {
                    Advance();
                    var frame = Frame();
                    if (frame.BombAction is not { CompletedTicks: 1 } action || !expected.Remove(action.Kind, out var original))
                        continue;
                    var voice = sounds.Find(original.Voice)?.GetComponent<AudioSource>();
                    Require(voice?.clip != null && voice.clip.name == original.Clip,
                        $"The first recorded {action.Kind} tick must use {original.Clip}.");
                    click(Controller("Btn_Play"));
                    Require(!voice.isPlaying, "Pausing must stop the C4 start one-shot.");
                    click(Controller("Btn_Play"));
                    Advance();
                    Require(!voice.isPlaying, "Resuming across C4 progress must not replay the start clip.");
                }
                Require(expected.Count == 0, "Normal playback must reach both C4 start clips in the archived match.");
                click(Controller("Btn_NextRound"));
                Advance();
                Require(sounds.GetComponentsInChildren<AudioSource>().All(voice => !voice.isPlaying),
                    "Seeking must leave all C4 and purchase voices silent.");
                ValidateFpsBombHistory(spectator, root, result, click);
                Debug.Log("FPS C4 audio passed: original plant and defuse clips at tick one, pause, fast playback and seek.");
            }
            finally
            {
                InvokeRegionalCup(spectator, "Dispose");
            }
        }

        private static void ValidateFpsBombHistory(object spectator, Transform root, LegacyOpeningFpsMatchResult result,
            Action<Button> click)
        {
            // RunMatchActions supplies a reloaded V2 recording. It has completions but no start events.
            var reference = result.Replay.CreatePlayback(result.PlayerRounds, result.OpponentRounds);
            var events = new List<(int Round, int Tick, LegacyFpsMatchEvent Entry)>();
            while (reference.ElapsedTicks < result.Replay.FinishedTick)
            {
                reference.AdvanceTick();
                var frame = reference.Capture();
                foreach (var entry in frame.Events)
                    if (entry.Kind is LegacyFpsMatchEventKind.BombPlanted or LegacyFpsMatchEventKind.BombDefused or
                        LegacyFpsMatchEventKind.BombExploded)
                        events.Add((frame.Round, frame.RoundTick, entry));
                if (events.Count > 0 && events[^1].Entry.Kind == LegacyFpsMatchEventKind.BombDefused)
                    break;
            }
            Require(events.Count >= 2 && events[^1].Entry.Kind == LegacyFpsMatchEventKind.BombDefused,
                "The reloaded recording must include a real defusal.");
            var visible = (LegacyOpeningFpsReplayPlayback)ReadRegionalCup(spectator, "playback");
            var historyButton = root.Find("Btn_Setting").GetComponent<Button>();
            void Advance() => InvokeRegionalCup(spectator, "Advance", .25f);
            void FinishSeek()
            {
                for (int step = 0; step < 150 && !historyButton.IsInteractable(); step++)
                    Advance();
                Require(historyButton.IsInteractable(), "C4 seek did not finish.");
            }
            FinishSeek();
            int before = visible.ElapsedTicks;
            click(historyButton);
            var records = root.Find("FPS Round History/Rounds");
            for (int step = 0; step < 150 && records.Find("Page") == null; step++)
                Advance();
            while (records.Find("Page/Previous").GetComponent<Button>().IsInteractable())
                click(records.Find("Page/Previous").GetComponent<Button>());
            click(records.Find("Page/Toggle plans").GetComponent<Button>());
            Require(records.Find("Page/Round 1/First buy").GetComponent<Text>().text == "自定义" &&
                records.Find("Page/Round 1/Second buy").GetComponent<Text>().text == "采购未记录" &&
                records.Find("Page/Round 1/Preview buy") == null && !records.Find("Page/Utility").GetComponent<Button>().IsInteractable(),
                "Preserve the V2 custom command without inventing automatic plans or throw events.");
            click(records.Find("Page/Player spending").GetComponent<Button>());
            click(records.Find("Spending roster/Team 1/Player 1").GetComponent<Button>());
            Require(records.Find("Spending/Round 1/Receipt/Text").GetComponent<Text>().text == "自定义" &&
                records.Find("Spending/Round 2/Receipt") == null, "Only the first round has a saved order.");
            click(records.Find("Spending/Choose player").GetComponent<Button>());
            click(records.Find("Spending roster/TeamSwitch/Bth_Team2").GetComponent<Button>());
            click(records.Find("Spending roster/Team 2/Player 1").GetComponent<Button>());
            var ledger = records.Find("Spending");
            var opening = ledger.Find("Round 1");
            Require(ledger.Find("Orders").GetComponent<Text>().text == "无采购明细" &&
                opening.Find("After buy").GetComponent<Text>().text == "—" && opening.Find("Receipt") == null &&
                opening.Find("Watch").GetComponent<Button>().IsInteractable() && visible.ElapsedTicks == before,
                "A legacy ledger must keep round playback available without fabricating a receipt.");
            click(ledger.Find("Rounds").GetComponent<Button>());
            var open = records.Find("Page/C4").GetComponent<Button>();
            Require(open.GetComponentInChildren<Text>().text == "C4 记录", "Expected the Chinese C4 history entry.");
            click(open);
            Transform Feed() => records.Find("C4 Feed");
            Require(Feed().Find("Round").GetComponent<Text>().text == "C4 记录", "Expected the localized C4 heading.");
            click(Feed().Find("Rounds").GetComponent<Button>());
            Require(open.IsInteractable() && visible.ElapsedTicks == before, "Returning from C4 must preserve the visible replay.");
            const string key = "ESC2027.Language";
            int language = PlayerPrefs.GetInt(key);
            try
            {
                PlayerPrefs.SetInt(key, 1);
                click(open);
                for (int step = 0; step < 150 && Feed().Find("Previous")?.GetComponent<Button>().IsInteractable() == true; step++)
                    click(Feed().Find("Previous").GetComponent<Button>());
                var icon = root.Find("GameScoreBoard/bomb").GetComponent<Image>().sprite;
                for (int i = 0; i < events.Count; i++)
                {
                    if (i > 0 && i % 10 == 0)
                        click(Feed().Find("Next").GetComponent<Button>());
                    var row = Feed().Find($"Event {i % 10 + 1}");
                    var (round, tick, entry) = events[i];
                    var tile = new Vector2Int(entry.X, entry.Y);
                    Require(reference.Battlefield.GetBombSites(true).Contains(tile) || reference.Battlefield.GetBombSites(false).Contains(tile),
                        "The recorded C4 coordinate must belong to an actual bomb site.");
                    string site = reference.Battlefield.GetBombSites(true).Contains(tile) ? "Site A" : "Site B";
                    string action = entry.Kind == LegacyFpsMatchEventKind.BombPlanted ? "Bomb planted" :
                        entry.Kind == LegacyFpsMatchEventKind.BombDefused ? "Bomb defused" : "Bomb exploded";
                    var starter = (entry.Side == 0 ? result.Replay.Input.First : result.Replay.Input.Second)[entry.Slot];
                    string actor = entry.Kind == LegacyFpsMatchEventKind.BombExploded ? "—" :
                        (entry.Kind == LegacyFpsMatchEventKind.BombPlanted ? "T · " : "CT · ") + starter.Nickname;
                    Require(icon != null && row.Find("Bomb").GetComponent<Image>().sprite == icon &&
                        row.Find("Time").GetComponent<Text>().text == $"{round} / {tick / 120:00}:{tick / 2 % 60:00}" &&
                        row.Find("Site").GetComponent<Text>().text == site && row.Find("Action").GetComponent<Text>().text == action &&
                        row.Find("Player").GetComponent<Text>().text == actor && row.Find("Watch/Text").GetComponent<Text>().text == "Watch",
                        "C4 details must match recorded events without synthetic starts or explosion credit.");
                    if (entry.Kind != LegacyFpsMatchEventKind.BombDefused)
                        continue;
                    click(row.Find("Watch").GetComponent<Button>());
                    FinishSeek();
                    visible = (LegacyOpeningFpsReplayPlayback)ReadRegionalCup(spectator, "playback");
                    Advance();
                    Require(visible.Capture().Round == round && visible.Capture().RoundTick == Math.Max(1, tick - 8) &&
                        (bool)ReadRegionalCup(spectator, "paused") &&
                        root.Find($"Player {entry.Side + 1}-{entry.Slot + 1}/selected").gameObject.activeSelf,
                        "Watching a defusal must pause before the event with the defuser pinned.");
                    click(root.Find("GameController/Btn_Play").GetComponent<Button>());
                    for (int step = 0; step < 8 && visible.Capture().RoundTick < tick; step++)
                        Advance();
                    Require(visible.Capture().Events.Any(item => item.Kind == entry.Kind && item.Side == entry.Side && item.Slot == entry.Slot) &&
                        root.Find("GameLogger/Scroll View/Viewport/Content/TextMeshPro Text").GetComponent<TMP_Text>().text
                            .Contains($"{starter.Nickname} · {action} · {site}"),
                        "Playback must reproduce the selected defusal and its localized log.");
                }
            }
            finally
            {
                PlayerPrefs.SetInt(key, language);
            }
        }

        private static void ValidateFpsExplosionTexture(object spectator, Transform effects, LegacyFpsMatchInput input)
        {
            LegacyFpsMatchFrame exploded = null;
            for (int seed = 0; seed < 12 && exploded == null; seed++)
            {
                var source = new LegacyFpsMatchSimulation(new LegacyFpsMatchInput(input.Seed + seed, input.First,
                    input.Second, mapId: input.MapId));
                for (int tick = 0; tick < 9500 && exploded == null; tick++)
                {
                    source.AdvanceTick();
                    var frame = source.Capture();
                    if (frame.Events.Any(entry => entry.Kind == LegacyFpsMatchEventKind.BombExploded))
                        exploded = frame;
                    if (frame.WinnerSide.HasValue)
                        break;
                }
            }
            Require(exploded != null, "A supported FPS replay input must produce an actual explodable C4 fixture.");
            var mapEffects = ReadRegionalCup(spectator, "mapEffects");
            InvokeRegionalCup(mapEffects, "Play", exploded);
            InvokeRegionalCup(mapEffects, "Advance", .18f);
            var c4 = effects.Find("C4 Explosion")?.GetComponent<RawImage>();
            var prefab = Resources.Load<GameObject>("UI/Club/FpsEffects/c4_explosion");
            Require(c4?.texture is RenderTexture && !c4.raycastTarget &&
                prefab.GetComponentsInChildren<ParticleSystem>(true).Length == 5,
                "An actual C4 explosion must use the original five-system particle prefab and its isolated map texture.");
            Require(LegacyMirageValidation.VisibleParticlePixels(c4) > 12,
                "The original explosion must write visible particle pixels into the map overlay.");
            InvokeRegionalCup(mapEffects, "Clear");
            Require(!c4.gameObject.activeSelf, "An FPS seek, skip or match exit must clear the active explosion.");
            Debug.Log("FPS map effects verified original CT/T trajectories and a real C4 explosion GPU texture.");
        }
    }
}
