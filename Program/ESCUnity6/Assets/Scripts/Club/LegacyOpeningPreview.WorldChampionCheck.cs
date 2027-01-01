#if ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningPreview
    {
        private IEnumerator InspectWorldChampion(string phase, Action<string> press, Func<string, Button> button,
            Func<string, string> snapshot, Action<bool, string> require)
        {
            string sample = Path.Combine(Application.dataPath, "..", "Samples", phase + ".json");
            string path = Path.Combine(Application.persistentDataPath, "legacy-opening." +
                Guid.NewGuid().ToString("N") + ".json");
            File.Copy(sample, path);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            while (button("Enter Career Game") == null) yield return null;
            yield return null;
            press("Enter Career Game");
            yield return null;
            press("Open Career Manager Mode");
            yield return null;
            press("Continue Latest Career");
            yield return null;
            while (loadingProfile) yield return null;
            require(home != null && league != null && save != null && save.FileName == Path.GetFileName(path),
                "The world final did not load through the title.");

            bool fps = phase.StartsWith("Fps", StringComparison.Ordinal);
            int cup = fps ? LegacyOpeningWorldCup.FpsGlobalFinals : LegacyOpeningWorldCup.GlobalFinals;
            int mid = fps ? LegacyOpeningWorldCup.FpsMidSeason : LegacyOpeningWorldCup.MidSeason;
            var initial = league.GetWorldCupStatus(cup, home.CurrentDate);
            DateTime day = initial.Definition.KnockoutDates[^1].Date.AddDays(1);
            int player = league.PlayerTeam.Id;
            require(home.CurrentDate == day.AddDays(-1) && initial.ChampionTeamId == player &&
                !league.WonGlobalFinalsOn(home.CurrentDate) && league.WonGlobalFinalsOn(day) &&
                !league.WonGlobalFinalsOn(day.AddDays(1)) && !league.WonGlobalFinalsOn(
                    league.GetWorldCupStatus(mid, home.CurrentDate).Definition.KnockoutDates[^1].Date.AddDays(1)),
                "The terminal title match qualifies once. Midseason and adjacent days do not.");
            void Advance() => ClickStandalone(home.GetComponentsInChildren<Button>().Single(b => b.name == "Btn_Next"));
            string Mail() => string.Join(", ", home.GetComponentsInChildren<Button>().Where(b =>
                b.IsInteractable() && (b.name.StartsWith("Confirm ") || b.name.StartsWith("Decline "))).Select(b => b.name));
            IEnumerable OtherLetters()
            {
                for (int i = 0; i < 5 && button("Confirm Cup Reward") == null; i++)
                {
                    var action = new[] { "Confirm Cup Notice", "Decline Champion Award" }
                        .FirstOrDefault(key => button(key)?.IsInteractable() == true);
                    if (action == null)
                        break;
                    press(action);
                    yield return null;
                    if (button("Close Mailbox") != null)
                        press("Close Mailbox");
                    yield return null;
                    if (!league.MandatoryClubMailPending)
                        break;
                    Advance();
                    yield return null;
                }
            }
            foreach (var step in OtherLetters()) yield return step;
            if (button("Close Mailbox") != null)
                press("Close Mailbox");
            yield return null;
            bool automatic = fps && phase.EndsWith("Keep", StringComparison.Ordinal);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.CupSecretaryEnd, automatic);
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.CupOfficialEnd, true);
            foreach (var step in WaitForScreen(snapshot("FinalDay"))) yield return step;
            Advance();
            float deadline = Time.realtimeSinceStartup + 12;
            while (button("Keep Managing") == null && Time.realtimeSinceStartup < deadline) yield return null;
            require(home.CurrentDate == day && button("Save World Title") != null && button("Keep Managing") != null &&
                button("Confirm Cup Reward") == null, $"Calendar must pause before the prize. Day={home.CurrentDate}, mail={Mail()}");
            for (int i = 0; i < 6; i++) yield return null;
            var root = button("Keep Managing").transform.parent;
            var text = root.Find("Content").GetComponent<Text>();
            require(root.Find("CG").GetComponent<Image>().sprite != null &&
                text.text.Contains(league.PlayerClub.Name) && text.text.Contains((day - league.OpeningDate).Days.ToString()) &&
                !home.TogglePauseFromKeyboard() && !home.PauseOpen, "Show the actual illustrated career summary and block pause.");
            foreach (var step in WaitForScreen(snapshot("WorldChampion"))) yield return step;
            long balance = league.Balance;
            int points = league.CupPoints;
            var entries = careerLibrary.Entries().Select(row => row.FileName).ToArray();
            if (phase.EndsWith("Title", StringComparison.Ordinal))
            {
                var saveTitle = home.SaveWorldTitle;
                home.SaveWorldTitle = failed => SaveWithProgress(() => false, _ => failed());
                press("Save World Title");
                while (savingProfile) yield return null;
                require(home != null && root.gameObject.activeInHierarchy && text.text.Contains(
                    LegacyTitleGameSettings.Localize("存档失败", "Could not save")) &&
                    careerLibrary.Entries().All(row => entries.Contains(row.FileName)), "Failure must keep both actions available.");
                foreach (var step in WaitForScreen(snapshot("RetryTitle"))) yield return step;
                home.SaveWorldTitle = saveTitle;
                string name = DefaultSaveName();
                press("Save World Title");
                foreach (var step in InspectSaving(snapshot, phase + "Saving", require)) yield return step;
                var created = careerLibrary.Entries().Single(row => !entries.Contains(row.FileName) && !row.Automatic);
                require(home == null && button("Enter Career Game") != null && created.Day == day &&
                    created.DisplayName == name && File.Exists(path), "Return to the title only after writing a new named slot.");
                foreach (var step in WaitForScreen(snapshot("WorldTitle"))) yield return step;
                press("Enter Career Game");
                yield return null;
                press("Open Career Manager Mode");
                yield return null;
                press("Continue Latest Career");
                yield return null;
                while (loadingProfile) yield return null;
                require(home != null && save.FileName == created.FileName && home.CurrentDate == day &&
                    league.GetWorldCupStatus(cup, day).ChampionTeamId == player, "Reload the new championship slot.");
            }
            else
            {
                press("Keep Managing");
                yield return null;
                require(home.CurrentDate == day && careerLibrary.Entries().All(row => entries.Contains(row.FileName)),
                    "Keep managing without creating a new slot.");
            }
            foreach (var step in WaitForScreen(snapshot("WorldMail"))) yield return step;
            if (!automatic)
                foreach (var step in OtherLetters()) yield return step;
            var reward = league.CupRewards.ForEdition(cup, day);
            require(button("Keep Managing") == null && reward?.Rank == 1 && reward.IsClaimed == automatic &&
                (button("Confirm Cup Reward") != null) == !automatic,
                $"Respect automatic receipt selection. Rank={reward?.Rank} paid={reward?.IsClaimed} mail={Mail()}");
            if (!automatic)
            {
                foreach (var step in WaitForScreen(snapshot("WorldPrize"))) yield return step;
                press("Confirm Cup Reward");
                yield return null;
            }
            require(reward.IsClaimed && !league.CupRewards.TryClaim(reward) &&
                league.Balance == balance + reward.Cash && league.CupPoints == points + reward.Points &&
                button("Keep Managing") == null, "Exactly one world championship payment.");
            foreach (var step in WaitForScreen(snapshot("WorldPaid"))) yield return step;
            if (button("Close Mailbox") == null)
            {
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(item => item.name == "email");
                ClickStandalone(nav.GetComponentInChildren<Button>());
                yield return null;
            }
            var letter = league.VisibleCupNotices(day).Single(item => item.Ended && item.cupId == cup && item.Day == day);
            var group = home.GetComponentsInChildren<LegacyOpeningMailGroup>(true).Single(item =>
                item.name == "Cup CupOfficialEnd " + cup && item.Row != null && item.Row.gameObject.activeInHierarchy);
            ScrollTo(group.Row);
            yield return null;
            ClickStandalone(group.Row.GetComponent<Button>());
            yield return null;
            var podium = home.GetComponentsInChildren<Transform>().Single(item => item.name == "CupItems" &&
                item.childCount == 3 && item.GetChild(0).Find("clubicon/name") != null);
            var mailbox = podium.GetComponentInParent<LegacyOpeningMailbox>();
            var scroll = podium.GetComponentInParent<ScrollRect>();
            var ranked = league.CupNoticePodium(letter);
            int unread = league.UnreadMailCount;
            bool pending = letter.Pending;
            IEnumerable Capture(string page)
            {
                yield return null;
                Canvas.ForceUpdateCanvases();
                foreach (var step in WaitForScreen(snapshot(page))) yield return step;
            }
            require(ranked.Length == 3 && ranked[0].Id == player && ranked.Select(team => team.Id).Distinct().Count() == 3,
                "Resolve three clubs from the championship edition.");
            foreach (int i in new[] { 0, 1, 2 })
            {
                var name = podium.GetChild(i).Find("clubicon/name").GetComponent<Text>();
                ScrollTo(name.rectTransform);
                yield return null;
                float position = scroll.verticalNormalizedPosition;
                if (i == 0)
                    foreach (var step in Capture("WorldPodium")) yield return step;
                require(name.text == letter.names[i], "Keep the name from the published announcement.");
                foreach (var step in InspectClubLink(name, ranked[i].Id, press, button, Capture, require,
                    "WorldPlace" + (i + 1), mailbox)) yield return step;
                require(name.GetComponent<Button>().IsInteractable() && Mathf.Abs(position - scroll.verticalNormalizedPosition) < .01f &&
                    letter.read && letter.Pending == pending && league.UnreadMailCount == unread &&
                    league.Balance == balance + reward.Cash && league.CupPoints == points + reward.Points,
                    "Keep the same article, read state and single championship payment.");
            }
            foreach (var step in Capture("WorldPodiumBack")) yield return step;
            press("Close Mailbox");
            yield return null;
            ClickStandalone(home.transform.Find("Btn_Date/bg").GetComponent<Button>());
            yield return null;
            press("Open World Cups");
            foreach (var step in Capture("WorldCalendarFinals")) yield return step;
            var calendar = button("World Cup Finals").transform.parent;
            var completed = league.GetWorldCupStatus(cup, home.CurrentDate);
            var opening = completed.GetGroupStandings(0);
            var firstGame = completed.KnockoutMatches[0];
            var names = completed.Groups.SelectMany(items => items).ToDictionary(item => item.Id);
            Transform Match(int i) => calendar.Find($"World Cup Match {i + 1}");
            Transform Row(int i) => calendar.Find($"World Cup Standing {i + 1}");
            require(!button("World Cup Finals").IsInteractable() && completed.ChampionTeamId == player &&
                Enumerable.Range(0, opening.Count).All(i =>
                    Row(i).Find("ClubIcon/name").GetComponent<Text>().text == names[opening[i].TeamId].Name &&
                    Row(i).Find("Record").GetComponent<Text>().text == opening[i].Played.ToString() &&
                    Row(i).Find("Point").GetComponent<Text>().text == opening[i].Points.ToString()) &&
                Enumerable.Range(0, completed.KnockoutMatches.Count).All(i =>
                    Match(i).Find("Score").GetComponent<Text>().text.Contains(" - ") &&
                    Match(i).Find("Club1Icon/name").GetComponent<Text>().text == names[completed.KnockoutMatches[i].FirstTeamId].Name &&
                    Match(i).Find("Club2Icon/name").GetComponent<Text>().text == names[completed.KnockoutMatches[i].SecondTeamId].Name),
                "Keep the official order, points and completed bracket in the calendar.");
            foreach (var step in InspectClubLink(Match(0).Find("Club1Icon/name").GetComponent<Text>(),
                firstGame.FirstTeamId, press, button, Capture, require, "CalendarPlayoffClub")) yield return step;
            press("Next World Cup Group");
            foreach (var step in Capture("WorldCalendarGroupB")) yield return step;
            int top = completed.GetGroupStandings(1)[0].TeamId;
            foreach (var step in InspectClubLink(Row(0).Find("ClubIcon/name").GetComponent<Text>(),
                top, press, button, Capture, require, "CalendarRankClub")) yield return step;
            require(Row(0).Find("ClubIcon/name").GetComponent<Text>().text == names[top].Name &&
                calendar.Find("World Cup Group").GetComponent<Text>().text.EndsWith(" B", StringComparison.Ordinal),
                "Closing the team must keep the selected group.");
            press("World Cup Midseason");
            foreach (var step in Capture("WorldCalendarMidseason")) yield return step;
            require(!button("World Cup Midseason").IsInteractable() &&
                league.Balance == balance + reward.Cash && league.CupPoints == points + reward.Points,
                "Reviewing both tournaments cannot change the payment.");
            press("Toggle Standings");
            yield return null;
            require(!calendar.gameObject.activeSelf, "Return to the calendar.");
            press("Close Schedule");
            yield return null;
            Debug.Log($"World title validated {cup} {day:yyyy-MM-dd} level={league.StartingLeagueLevel} award={reward.Cash} points={reward.Points}.");
        }
    }
}
#endif
