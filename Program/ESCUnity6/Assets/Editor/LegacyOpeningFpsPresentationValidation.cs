using System;
using System.Collections;
using System.IO;
using System.Linq;
using ESportsClub.Club;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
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
                var previewMap = preview.Find("Map/maps/Scroll View/Viewport/Content/MapItem/Map").GetComponent<Image>().sprite;
                Require(previewMap?.name == "fps_train", "The original Train map must resolve in the pregame view.");
                Click(prep.Find("Btn_StartMatch").GetComponent<Button>());
                yield return null;

                var spectator = View("FPS Spectator");
                Require(spectator != null && spectator.Find("Train").GetComponent<Image>().sprite == previewMap,
                    "The real FPS observer must use the same source map.");
                Require(spectator.Find("GameScoreBoard/clubicon1/logo").GetComponent<Image>().sprite != null,
                    "The original FPS scoreboard must bind the active club badge.");
                var play = spectator.Find("GameController/Btn_Play").GetComponent<Button>();
                Click(play);
                Require(play.image.sprite.name == "btn_play", "Pausing must show the original play sprite.");
                var speed = spectator.Find("GameController/Btn_PlaySpeed").GetComponent<Button>();
                Click(speed);
                Require(speed.GetComponentInChildren<Text>().text == "X2", "Playback uses the original speed steps.");
                var firstRow = spectator.Find("Player 1-1");
                var secondRow = spectator.Find("Player 2-1");
                Require(firstRow.gameObject.activeSelf && secondRow.gameObject.activeSelf,
                    "The original spectator presents both five-slot player panels.");
                Click(secondRow.GetComponent<Button>());
                Require(secondRow.Find("selected").gameObject.activeSelf, "A roster selection highlights its original row.");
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
                Click(page.Find("Btn_Finish").GetComponent<Button>());
                Click(Menu("Return to Career Menu"));
                yield return null;
                Click(Menu("Continue Latest Career"));
                var restored = League();
                var fixtures = (System.Collections.Generic.IEnumerable<LegacyOpeningLeague.PlayerFixture>)
                    InvokeRegionalCup(restored, "GetScheduledPlayerFixtures", fixture.Date);
                var resumedFixture = fixtures.Single(item => item.Team2Id == fixture.Team2Id);
                var resumed = restored.GetFpsMatchResult(resumedFixture);
                Require(resumed != null && resumed.Seed == result.Seed &&
                    resumed.PlayerRounds == result.PlayerRounds && resumed.OpponentRounds == result.OpponentRounds,
                    "Continuing the FPS slot must restore the settled fixture and original round score.");
            }
            finally
            {
                Object.DestroyImmediate(host.gameObject);
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
