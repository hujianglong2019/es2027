#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectTrainingMail(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            bool fps = phase == "FpsTrainingMail";
            var game = fps ? LegacyOpeningConfig.Game.FPS : LegacyOpeningConfig.Game.MOBA;
            bool full = Screen.width >= 1920;
            var config = LegacyOpeningConfig.Load("CHN", game, 2,
                full ? LegacyOpeningConfig.Finance.Rich : LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Season Test", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var source = new LegacyOpeningLeague(config, club, full ? 17729 : 1729, 1729);
            source.SelectLeague(config.LeagueId);
            source.Settings.SetEmailEnabled(Email.Welcome, false);
            source.Settings.SetEmailEnabled(Email.PlayerTrainingResult, true);
            source.Settings.SetEmailAutoConfirmed(Email.PlayerTrainingResult, false);
            source.ConfirmTeam();
            if (full)
            {
                var terms = new LegacyOpeningRecruitment.Choice(3, 0, 2, 0, 3);
                for (int i = source.AllPlayerMembers.Count(); i < LegacyOpeningRecruitment.RosterLimit; i++)
                    require(source.Recruitment.Market(source.OpeningDate).Any(candidate =>
                        source.Recruitment.TrySign(candidate, source.OpeningDate, terms)), "Fill the training report from the market.");
                require(source.AllPlayerMembers.Count() == 10, "Expected a full roster.");
            }
            source.ManagerTutorial.SetEnabled(false);
            var start = source.OpeningDate;
            var model = source.Training;
            var plan = model.PlansOn(start).First();
            var team = source.AllPlayerMembers.ToArray();
            var ids = team.Where(m => model.StartBlock(m.Id, plan.Id, false, start).Length == 0)
                .Take(3).Select(m => m.Id).ToArray();
            require(ids.Length == 3 && model.TryStart(ids[0], plan.Id, false, start) &&
                model.TryStart(ids[1], plan.Id, false, start), "Finish two plans on one day.");
            var day = start.AddDays(plan.Days);
            model.AdvanceThrough(start.AddDays(1));
            require(model.TryStart(ids[2], plan.Id, false, start.AddDays(1)), "A third player trains through delivery.");
            source.AdvanceManagementDay(day);
            var report = model.Visible(day).Single();
            require(report.Completions.Count == 2 && report.Players.Count == team.Length &&
                report.Players.Single(row => row.id == ids[2]).training, "Publish the whole team, including active and idle players.");

            var old = source.CaptureCheckpoint(day);
            old.training.reports[0].players = null;
            var archived = old.Restore().League.Training.Visible(day).Single();
            require(archived.Players.Count == 2 && !archived.IsAcknowledged,
                "An older report can only show the two saved finishers.");

            var data = source.CaptureCheckpoint(day);
            // Make both signed changes and an aging component visible without modifying anyone's live abilities.
            var example = data.training.reports[0].completions;
            example[0].before[0] = example[0].after[0] - .21f;
            example[0].before[1] = example[0].after[1] + .15f;
            example[0].facilityBonus = new float[] { .05f, .03f, 0, 0, 0 };
            example[0].agingReduction = new float[] { 0, .15f, 0, 0, 0 };
            string path = Path.Combine(Application.persistentDataPath, $"legacy-opening.{Guid.NewGuid():N}.json");
            File.WriteAllText(path, JsonUtility.ToJson(data));
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league?.GameType == game && home.CurrentDate == day, "Load the team training report.");
            var letter = league.Training.Visible(day).Single();
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(phase + page))) yield return step;
            }
            IEnumerable Open()
            {
                if (button("Close Mailbox") == null)
                {
                    var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(n => n.name == "email");
                    ClickStandalone(nav.GetComponentInChildren<Button>());
                    yield return null;
                }
                var mail = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(item =>
                    item.name == "Training Completion Mail" && item.Row != null && item.Row.gameObject.activeInHierarchy);
                ScrollTo(mail.Row);
                yield return null;
                ClickStandalone(mail.Row.GetComponent<Button>());
                yield return null;
            }
            foreach (var step in Open()) yield return step;
            foreach (var step in Capture("Table")) yield return step;
            int RowFor(int id) => letter.Players.TakeWhile(entry => entry.id != id).Count();
            Transform Row(int index) => button("Training Table Row " + index).transform;
            var first = Row(RowFor(letter.Completions[0].MemberId));
            string Value(string group, int i) => first.Find(group).GetChild(i).GetComponent<Text>().text;
            require(Value("AddValue", 0) == "0.21" && Value("AddValue", 1) == "-0.15" &&
                Value("ReduceValue", 1) == "0.15" && !letter.IsAcknowledged && letter.IsRead &&
                first.Find("AddValueIcon").GetChild(0).Find("up").gameObject.activeInHierarchy &&
                first.Find("ReduceValueIcon").GetChild(1).Find("down").gameObject.activeInHierarchy,
                "Net change and included loss must be separate.");
            var labels = first.parent.parent.Find("title/attributes");
            for (int i = 0; i < 5; ++i)
                require(labels.GetChild(i).GetComponent<Text>().text == LegacyOpeningTrainingView.AbilityNames(league)[i],
                    "Use the right game and language for all five headings.");
            for (int i = 0; i < letter.Players.Count; ++i)
            {
                var player = league.AllPlayerMembers.Single(m => m.Id == letter.Players[i].id);
                require(Row(i).GetComponent<Image>().color.a < .8f,
                    "The original translucent row must keep light text legible.");
                var head = Row(i).Find("Head");
                ScrollTo((RectTransform)head);
                yield return null;
                ClickStandalone(head.GetComponent<Button>());
                foreach (var step in Capture("Player" + i)) yield return step;
                var close = button("Close Letter Sidebar");
                require(close != null && close.transform.parent.Find("Title/Letter Member Name").GetComponent<Text>().text ==
                    LegacyOpeningCommunicationView.MemberName(player) && !letter.IsAcknowledged,
                    "Show each finisher, active trainee and idle player without committing.");
                press("Close Letter Sidebar");
                yield return null;
            }
            int second = RowFor(letter.Completions[1].MemberId);
            ScrollTo((RectTransform)Row(second));
            yield return null;
            press("Training Table Row " + second);
            yield return null;
            press("Previous Training Report Member");
            yield return null;
            press("Next Training Report Member");
            yield return null;
            var scroll = Row(second).GetComponentInParent<ScrollRect>();
            scroll.verticalNormalizedPosition = 0;
            foreach (var step in Capture("Growth")) yield return step;
            press("View Training From Report");
            foreach (var step in Capture("Detail")) yield return step;
            var tabs = button("Recent Training Results").transform.parent;
            var panel = tabs.parent;
            var finished = letter.Completions[1];
            var details = panel.Find("Training History");
            require(!letter.IsAcknowledged && button("Open Training Reports") != null &&
                panel.Find("Bg").gameObject.activeInHierarchy && panel.Find("Title").GetComponent<Image>().sprite != null &&
                !button("Recent Training Results").IsInteractable() && button("Close Club Training").IsInteractable() &&
                details.Find("Training History Title").GetComponent<Text>().text == LegacyOpeningTrainingView.ResultTitle(league, finished),
                "Keep the selected finisher in the original training frame without confirming.");
            var abilityNames = LegacyOpeningTrainingView.AbilityNames(league);
            for (int i = 0; i < 5; i++)
            {
                var row = details.Find($"Completed Training Ability {i}");
                require(row.gameObject.activeInHierarchy && row.Find("name").GetComponent<Text>().text == abilityNames[i] &&
                    row.Find("Slider/Slider (1)").GetComponent<Image>().sprite != null &&
                    row.Find("Slider/num").GetComponent<Text>().text == FormattableString.Invariant($"{finished.Before[i]:0.00}") &&
                    row.Find($"Training Final {i}").GetComponent<Text>().text == FormattableString.Invariant($"{finished.After[i]:0.00}") &&
                    row.Find("Slider/add").GetComponent<Text>().text == FormattableString.Invariant(
                        $"{finished.After[i] - finished.Before[i]:+0.00;-0.00;0.00}"),
                    "Keep all five recorded before, net and after values on the original ability rows.");
            }
            int firstRow = Array.FindIndex(team, m => m.Id == letter.Completions[0].MemberId);
            int secondRow = Array.FindIndex(team, m => m.Id == finished.MemberId);
            require(firstRow / 8 == secondRow / 8, "Expected both finishers on the same roster page.");
            press("Training Member " + firstRow % 8);
            foreach (var step in Capture("Effects")) yield return step;
            var loss = details.Find("Completed Training Ability 1");
            string effect = loss.Find("Training Effects 1").GetComponent<Text>().text;
            require(loss.Find("Slider/add").GetComponent<Text>().text == "-0.15" &&
                effect.Contains("+0.03") && effect.Contains("−0.15") &&
                effect.Contains(LegacyTitleGameSettings.Localize("训练房", "Training room")) &&
                effect.Contains(LegacyTitleGameSettings.Localize("年龄衰退", "Aging")),
                "Aging and facility effects must be itemized without being added to the reported net a second time.");
            press("Training Member " + secondRow % 8);
            yield return null;
            press("Training Ability Changes");
            foreach (var step in Capture("Changes")) yield return step;
            press("Training Period 1");
            yield return null;
            press("Recent Training Results");
            yield return null;
            press("Select Previous Training Plan");
            foreach (var step in Capture("Comparison")) yield return step;
            require(!letter.IsAcknowledged && !button("Show Training Comparison").IsInteractable() &&
                league.Training.GetActive(finished.MemberId) == null, "Reusing a course must only preselect it.");
            press("Compare Training Players");
            foreach (var step in Capture("ComparePlayer")) yield return step;
            press("Cancel Training Player");
            yield return null;
            if (button("Compare Training Coaches").IsInteractable())
            {
                press("Compare Training Coaches");
                foreach (var step in Capture("CompareCoach")) yield return step;
                press("Cancel Training Coach");
                yield return null;
            }
            press("Recent Training Results");
            yield return null;
            press("Open Training Reports");
            foreach (var step in Capture("Return")) yield return step;
            require(!letter.IsAcknowledged && button("Training Table Row " + second) != null,
                "Return to the unconfirmed report.");
            bool openPlan = LegacyTitleGameSettings.English;
            press(openPlan ? "Open Training Plan From Report" : "Acknowledge Training Report");
            foreach (var step in Capture(openPlan ? "Plan" : "Confirmed")) yield return step;
            require(letter.IsAcknowledged && !league.Training.TryAcknowledge(letter) &&
                (openPlan ? button("Close Club Training") != null : button("Acknowledge Training Report") == null),
                "Confirm exactly once, with or without opening training.");
            var restored = recoverySave.Load().Restore().League;
            var saved = restored.Training.Visible(day).Single();
            require(saved.IsAcknowledged && saved.Players.Select(row => row.id).SequenceEqual(team.Select(m => m.Id)) &&
                saved.Players.Single(row => row.id == ids[2]).training && saved.Completions.Count == 2 &&
                restored.Training.GetActive(ids[2]) != null && restored.AllPlayerMembers.All(m =>
                    m.Draft.Abilities.SequenceEqual(source.AllPlayerMembers.Single(p => p.Id == m.Id).Draft.Abilities)),
                "Reload the same roster and course without reapplying growth.");
        }
    }
}
#endif
