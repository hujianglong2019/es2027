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
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static IEnumerator ValidateFpsPresentation()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            string directory = Path.Combine(Path.GetTempPath(), "es2027-fps-presentation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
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
                var preview = prep.Find("content/FPS Overview");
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
                PointerClick(PregameButton("FPS Tactic Tab"));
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
                Click(prep.Find("Btn_StartMatch").GetComponent<Button>());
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
                foreach (int knifeSeed in new[] { 3, 1, 6 })
                {
                    bool? assignedCt = null;
                    var trial = Activator.CreateInstance(knifeType, BindingFlags.Instance | BindingFlags.NonPublic, null,
                        new object[] { draft.parent, league, fixture, knifeSeed, picked.MapId,
                            (Action<bool, bool>)((defense, setup) => assignedCt = defense) }, null);
                    AdvanceToSideChoice(trial, View("FPS Knife Round"));
                    yield return null;
                    var options = View("FPS Knife Round").Find("ChooseSidePanel");
                    var trialCt = options.Find("CT").GetComponent<Button>();
                    var trialT = options.Find("T").GetComponent<Button>();
                    if (knifeSeed == 3)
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
                        PointerClick(comparison.Find("Btn_Finish").GetComponent<Button>());
                        yield return null;
                        PointerClick(options.Find("Start").GetComponent<Button>());
                        InvokeRegionalCup(trial, "Advance", .9f);
                    }
                    else if (knifeSeed == 1)
                    {
                        Require(options.Find("Lose").gameObject.activeSelf && options.Find("Cover").gameObject.activeSelf &&
                            !trialCt.IsInteractable() && !trialT.IsInteractable(), "The AI winner's side selection must be locked.");
                        InvokeRegionalCup(trial, "Advance", 11f);
                    }
                    else
                        InvokeRegionalCup(trial, "Advance", 11f);
                    Require(assignedCt == (knifeSeed == 6), "Manual T, locked AI side and the player default CT must launch their actual sides.");
                    InvokeRegionalCup(trial, "Dispose");
                    yield return null;
                }
                Click(draft.Find("BtnContinue").GetComponent<Button>());
                yield return null;
                var knife = View("FPS Knife Round");
                Require(knife != null && View("FPS Spectator") == null, "The picked map must enter the original knife screen before FPS play.");
                Require(Resources.Load<AudioClip>("Audio/knife_hit1") != null &&
                    Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Any(listener => listener.isActiveAndEnabled),
                    "The original knife audio must have a clip and an active listener.");
                var liveKnife = ReadRegionalCup(home, "fpsKnife");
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
                Require(liveInput.Rules == LegacyFpsRulesVersion.V4 && !actionLabel.gameObject.activeSelf && !actionLabel.raycastTarget,
                    "The current rules must start with an inactive C4 HUD that permits clicks on the map.");
                var opening = spectator.Find("FPS Round Tactics");
                AdvanceSpectator(1f);
                Require(opening != null && opening.Find("GameScoreBoard/txt_roundTip").GetComponent<Text>().text.Contains(" 1 ") &&
                    simulation.ElapsedTicks == 0 && simulation.Capture().FirstOnDefense == chosenCt &&
                    simulation.Capture().Players[0].SecondaryWeapon == (chosenCt ? "USP" : "Glock18") &&
                    !opening.Find("Btn_Back").gameObject.activeSelf,
                    "Checking the original option must freeze the actual pistol round and display its own tactics.");
                PointerClick(opening.Find("BuyTendency_Setting/Custom").GetComponent<Button>());
                yield return null;
                var openingShop = spectator.Find("FPS Custom Equipment");
                var openingWallet = openingShop.Find("Panel/Player/Player1/money/money").GetComponent<Text>();
                Require(openingWallet.text == "$800", "The first-round store must start with the original $800 wallet.");
                var openingP250 = openingShop.Find("Panel/Store/Scroll View/Viewport/Content/Store P250");
                ExecuteEvents.Execute(openingP250.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
                    ExecuteEvents.pointerClickHandler);
                Require(openingWallet.text == "$500" && simulation.Capture().Players[0].Money == 800,
                    "Buying a pistol must update the planned wallet while keeping the running simulation frozen.");
                PointerClick(openingShop.Find("Panel/BtnConfirm").GetComponent<Button>());
                PointerClick(opening.Find("Btn_Finish").GetComponent<Button>());
                AdvanceSpectator(.25f);
                var firstFrame = simulation.Capture();
                Require(firstFrame.Round == 1 && firstFrame.Players[0].SecondaryWeapon == "P250" &&
                    firstFrame.Players[0].RoundSpend == 300 && simulation.TacticCommands.Single().Round == 1,
                    "The purchased pistol must replace the default gun before any ordinary round gameplay.");
                var purchase = firstFrame.Events.Single(entry => entry.Kind == LegacyFpsMatchEventKind.WeaponPurchased);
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
                var tacticButton = spectator.Find("Btn_Setting").GetComponent<Button>();
                PointerClick(tacticButton);
                yield return null;
                var tactics = spectator.Find("FPS Round Tactics");
                Require(tactics != null && !play.IsInteractable(), "The original tactics panel must pause spectator controls.");
                PointerClick(tactics.Find("Btn_Back").GetComponent<Button>());
                Click(play);
                yield return null;

                var mapEffects = spectator.Find("Battlefield/FPS Map Effects");
                bool sawDefense = false, sawAttack = false, sawHit = false, sawMiss = false;
                for (int step = 0; step < 300 && spectator.Find("FPS Round Review") == null; step++)
                {
                    AdvanceSpectator(.25f);
                    var live = simulation.Capture();
                    Require(actionLabel.gameObject.activeSelf == live.BombAction.HasValue &&
                        (live.BombAction is not { } action || actionLabel.text.EndsWith(
                            $"{action.CompletedTicks * 100 / action.RequiredTicks}%", StringComparison.Ordinal)),
                        "The C4 HUD must track the current simulation frame.");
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
                Require(reviewNext.GetComponentInChildren<Text>().text == "开始下一局(5)" && !play.IsInteractable(),
                    "Opening the review must start its five-second timer and pause the match.");
                PointerClick(review.Find("btn_pause").GetComponent<Button>());
                AdvanceSpectator(6f);
                Require(review.gameObject.activeSelf && simulation.Capture().Round == 1 &&
                    reviewNext.GetComponentInChildren<Text>().text == "开始下一局",
                    "Stopping automatic progression must hold the completed round.");
                PointerClick(review.Find("Btn_Setting").GetComponent<Button>());
                yield return null;
                tactics = spectator.Find("FPS Round Tactics");
                PointerClick(tactics.Find("Btn_Back").GetComponent<Button>());
                Require(review.gameObject.activeSelf && simulation.Capture().Round == 1,
                    "Returning from tactics must restore the paused round review.");
                yield return null;

                PointerClick(review.Find("Btn_Setting").GetComponent<Button>());
                yield return null;
                tactics = spectator.Find("FPS Round Tactics");
                var choiceList = tactics.Find("My_Tactic/Scroll View/Viewport/Content");
                var choice = choiceList.GetComponentsInChildren<Button>().First(button =>
                    button.name.StartsWith("Tactic ", StringComparison.Ordinal) &&
                    !button.transform.Find("select").gameObject.activeSelf);
                PointerClick(choice);
                int chosenTactic = int.Parse(choice.name.Substring("Tactic ".Length));
                string chosenName = choice.transform.Find("Text").GetComponent<Text>().text;
                PointerClick(tactics.Find("BuyTendency_Setting/Custom").GetComponent<Button>());
                yield return null;
                var equipment = spectator.Find("FPS Custom Equipment");
                var wallet = equipment.Find("Panel/Player/Player1/money/money").GetComponent<Text>();
                var p250 = equipment.Find("Panel/Store/Scroll View/Viewport/Content/Store P250");
                int roundWallet = int.Parse(wallet.text.Substring(1));
                ExecuteEvents.Execute(p250.gameObject, new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left },
                    ExecuteEvents.pointerClickHandler);
                Require(int.Parse(wallet.text.Substring(1)) == roundWallet - 300 &&
                    equipment.Find("Panel/Player/Player1/Other/Secondary/Weapon").GetComponent<Image>().sprite.name == "P250" &&
                    simulation.Rounds.Count == 1,
                    "The original buy prefab must update the chosen player's planned loadout and wallet while the match is frozen.");
                PointerClick(equipment.Find("Panel/BtnConfirm").GetComponent<Button>());
                PointerClick(tactics.Find("BuyTendency_Setting/ECO").GetComponent<Button>());
                PointerClick(tactics.Find("Btn_Finish").GetComponent<Button>());
                Require(!tactics.gameObject.activeSelf && !review.gameObject.activeSelf &&
                    !roundBackground.gameObject.activeSelf && play.IsInteractable(),
                    "Confirming next-round tactics must dismiss the review and restore playback.");
                yield return null;
                for (int step = 0; step < 50 && spectator.Find("FPS Round Review") == null; step++)
                    AdvanceSpectator(3f);
                var autoReview = spectator.Find("FPS Round Review");
                Require(autoReview != null && simulation.Rounds.Count == 2,
                    "The following round must stop for its own review.");
                AdvanceSpectator(5f);
                Require(!autoReview.gameObject.activeSelf && simulation.Rounds.Count == 2,
                    "The five-second review should continue automatically without advancing two rounds at once.");
                Click(speed);
                Require(matchSounds.GetComponentsInChildren<AudioSource>().All(voice => !voice.isPlaying),
                    "Accelerated playback must stop match sounds.");
                var beforeDevelopment = PlayerMembers(league).ToDictionary(member => member.Id);
                Click(spectator.Find("Btn_Finish").GetComponent<Button>());
                Require(spectator.Find("UIFinishMatch") != null, "The original finish panel must show the quick simulation.");
                deadline = Time.realtimeSinceStartup + 15;
                while (View("FPS Match Result") == null && Time.realtimeSinceStartup < deadline)
                    yield return null;
                var result = league.GetFpsMatchResult(fixture);
                var page = View("FPS Match Result");
                Require(page != null && result != null && result.PlayerRounds != result.OpponentRounds &&
                    page.Find("Score1").GetComponent<Text>().text == result.PlayerRounds.ToString(),
                    "Skipping must complete the same live simulation, persist its round score and show the original result.");
                ValidateFpsDevelopment(league, result, beforeDevelopment);
                var instruction = result.Replay?.Commands.Single(item => item.Round == 2);
                Require(result.MapId == picked.MapId && instruction?.TacticId == chosenTactic &&
                    instruction.BuyMode == LegacyFpsBuyMode.Eco &&
                    result.Replay.Input.IncludesKnifeRound && result.Replay.Input.FirstOnDefense == chosenCt &&
                    result.Replay.Commands.Single(item => item.Round == 1).BuyMode == LegacyFpsBuyMode.Custom,
                    "The result must archive the map, original pistol-round purchase and the actual next-round tactic.");
                PointerClick(page.Find("Watch FPS Replay").GetComponent<Button>());
                yield return null;
                var replay = View("FPS Replay");
                Require(replay != null && !page.gameObject.activeSelf && !replay.Find("Btn_Setting").gameObject.activeSelf,
                    "Replay must reuse the selected map HUD and expose only playback controls.");
                var replaySounds = replay.Find("FPS Match Sounds");
                var replayEffects = replay.Find("Battlefield/FPS Map Effects");
                var replaySpectator = ReadRegionalCup(home, "fpsSpectator");
                LegacyFpsMatchFrame ReplayFrame() =>
                    (LegacyFpsMatchFrame)InvokeRegionalCup(replaySpectator, "CaptureFrame");
                void AdvanceToEffect()
                {
                    bool HasTrajectory() => replayEffects.GetComponentsInChildren<Image>()
                        .Any(image => image.isActiveAndEnabled && image.sprite.name == "trajectory");
                    for (int tick = 0; tick < 160 && !HasTrajectory(); tick++)
                        InvokeRegionalCup(replaySpectator, "Advance", .25f);
                    Require(HasTrajectory() && replaySounds.GetComponentsInChildren<AudioSource>().Any(voice => voice.clip != null),
                        "Normal replay playback must show the recorded trajectory with its audio clip.");
                }
                // Start with populated pools so the result does not depend on the first editor frame's duration.
                AdvanceToEffect();
                int soundsBeforeSeek = replaySounds.childCount, effectsBeforeSeek = replayEffects.childCount;
                PointerClick(replay.Find("GameController/Btn_NextRound").GetComponent<Button>());
                deadline = Time.realtimeSinceStartup + 5;
                while (ReplayFrame().Round < instruction.Round && Time.realtimeSinceStartup < deadline)
                    yield return null;
                Require(ReplayFrame().Round == instruction.Round && ReplayFrame().FirstTactic == chosenName,
                    "Seeking to the next round must reproduce the recorded tactic.");
                Require(replaySounds.childCount == soundsBeforeSeek && replayEffects.childCount == effectsBeforeSeek &&
                    replaySounds.GetComponentsInChildren<AudioSource>().All(voice => !voice.isPlaying) &&
                    !replayEffects.GetComponentsInChildren<Graphic>().Any(graphic => graphic.isActiveAndEnabled),
                    "Seeking through older frames must suppress their sound and map effects.");
                PointerClick(replay.Find("GameController/Btn_LastRound").GetComponent<Button>());
                Require(ReplayFrame().Round == 1, "Previous round must restart the earlier round without a live match.");
                Click(replay.Find("GameController/Btn_Play").GetComponent<Button>());
                AdvanceToEffect();
                InvokeRegionalCup(ReadRegionalCup(replaySpectator, "mapEffects"), "Advance", .05f);
                Require(replayEffects.GetComponentsInChildren<Image>().Length == 0,
                    "The original 0.05-second trajectory must expire after the shot.");
                ValidateFpsExplosionTexture(replaySpectator, replayEffects, result.Replay.Input);
                Click(replay.Find("Btn_Finish").GetComponent<Button>());
                Require(page.gameObject.activeSelf && ReferenceEquals(result, league.GetFpsMatchResult(fixture)),
                    "Exiting the replay must return to the same result without another settlement.");
                ValidateFpsUtilityPresentation(page.parent, Click);
                ValidateFpsBombStartPresentation(page.parent, Click);
                Click(page.Find("Btn_Finish").GetComponent<Button>());
                Click(BoundButton(home, "continueButton"));
                yield return null;
                Click(Menu("GameVideo"));
                var fromVideo = View("FPS Replay");
                Require(fromVideo != null, "The original 801 video button must open the archived FPS replay.");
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
                Require(result.Statistics.Players.Count == 10 && savedRow.gameObject.activeInHierarchy &&
                    savedRow.Find("name").GetComponent<TMP_Text>().text == archivedPlayer.Nickname &&
                    savedRow.Find("k").GetComponent<Text>().text == archivedPlayer.Kills.ToString() &&
                    fromMail.Find("Common/MVP").gameObject.activeInHierarchy,
                    "The original 801 statistics link must reopen the full earned scorecard and MVP.");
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
                    resumed.Replay.Commands.Single(item => item.Round == 2).TacticId == chosenTactic,
                    "Continuing the FPS slot must restore the settled fixture and original round score.");
                var rematch = restored.RegularFixtures.Where(item => item.Date > fixture.Date)
                    .Select(item => item.Date.Date).Distinct()
                    .SelectMany(date => (System.Collections.Generic.IEnumerable<LegacyOpeningLeague.PlayerFixture>)
                        InvokeRegionalCup(restored, "GetScheduledPlayerFixtures", date))
                    .First(item => item.Team2Id == fixture.Team2Id);
                home = host.GetComponentInChildren<LegacyOpeningHomeView>();
                InvokeRegionalCup(home, "ShowFpsPregame", rematch, null);
                var history = home.transform.Find("FPS Match Preparation/content/FPS Overview/PastRecords/PastRecord/Viewport/Content");
                Require(history.GetComponentsInChildren<Text>().Any(label => label.name == "vs" &&
                    label.text == (resumed.WinnerTeamId == fixture.Team1Id ? "1 : 0" : "0 : 1")),
                    "A later meeting must show the earlier settled BO1 using original series notation.");
            }
            finally
            {
                Object.DestroyImmediate(host.gameObject);
                Directory.Delete(directory, recursive: true);
            }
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
                void ToFirstLanding()
                {
                    for (int i = 0; i < 30 && !Frame().Events.Any(e => e.Kind == LegacyFpsMatchEventKind.UtilityLanded); i++)
                        Advance(.25f);
                    Require(Frame().Round == 1 && Frame().RoundTick == 19, "Replay must reach the recorded Train opening throw tick.");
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
                click(Controller("Btn_LastRound"));
                click(play);
                for (int i = 0; i < 12; i++) Advance(.25f);
                Require(Frame().RoundTick >= 21 && Landings().Length == 0 && AllSilent(),
                    "Fast playback must cross the same throw events silently and without particles.");
                for (int speedStep = 0; speedStep < 3; speedStep++) click(speed);
                Require(speed.GetComponentInChildren<Text>().text == "X1", "Playback must return to normal speed.");
                click(Controller("Btn_LastRound"));
                click(play);
                ToFirstLanding();
                Require(Landings().Length == 4, "A subsequent normal replay must render a single set of four landings.");
                click(Controller("Btn_NextRound"));
                Advance(.25f);
                Require(Landings().Length == 0 && AllSilent(),
                    "Jumping across the rest of the utility events must clear the effects and audio.");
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
                Debug.Log("FPS C4 audio passed: original plant and defuse clips at tick one, pause, fast playback and seek.");
            }
            finally
            {
                InvokeRegionalCup(spectator, "Dispose");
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
            Require(!c4.gameObject.activeSelf, "An FPS seek, acceleration or match exit must clear the active explosion.");
            Debug.Log("FPS map effects verified original CT/T trajectories and a real C4 explosion GPU texture.");
        }
    }
}
