using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Cup = ESportsClub.Club.LegacyOpeningLeague.OpeningCup;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningCupView
    {
        private void ShowTable(Transform page, Cup cup)
        {
            var ranks = page.Find("Ranking");
            var games = page.Find("Record");
            var header = ranks.Find("Bg");
            string team = Localize("战队", "Team");
            ScheduleText(header, "RankText", Localize("排名", "Rank"));
            ScheduleText(header, "TeamText", team);
            ScheduleText(header, "RecordText", Localize("战绩", "W–L"));
            ScheduleText(header, "PointText", Localize("积分", "Points"));
            ScheduleText(header, "ResultText", Localize("最终成绩", "Result"));
            header = games.Find("Bg");
            ScheduleText(header, "TeamText", team);
            ScheduleText(header, "TeamText (1)", team);
            ScheduleText(header, "RecordText", Localize("比分", "Score"));
            ScheduleText(header, "SystemText", Localize("赛制", "Format"));
            ScheduleText(header, "ResultText", Localize("时间", "Date"));
            var setup = cup.Definition.GroupStage.Groups[group];
            var standings = cup.GetGroupStandings(group);
            var rankContent = ResetTable(ranks, setup.Count, 50);
            bool finished = standings.Count == setup.Count && standings.All(row => row.Played == setup.Count - 1);
            int paid = cup.Rewards?.Prize(3) > 0 ? 3 : 2;
            for (int i = 0; i < setup.Count; i++)
            {
                int rank = i + 1;
                var row = TableRow(ranks.Find("RankingItem"), rankContent, i, $"Cup Standing {rank}");
                var entry = i < standings.Count ? standings[i] : null;
                var club = entry?.Team;
                row.Find("IsPlayer").gameObject.SetActive(club?.Id == league.PlayerTeam.Id);
                ScheduleText(row, "Rank", rank.ToString());
                ShowSide(row, club, "ClubIcon", "No");
                ScheduleText(row, "Record", entry == null ? "" : $"{entry.Wins}-{entry.Losses}");
                ScheduleText(row, "Point", entry?.Wins.ToString() ?? "");
                bool promoted = setup.Promotion == 0 || rank <= setup.Promotion;
                var result = row.Find("Result").GetComponent<Text>();
                row.Find("Tag").GetComponent<Image>().color = promoted
                    ? new Color32(63, 123, 145, 255) : new Color32(130, 75, 86, 255);
                result.color = promoted ? new Color32(167, 227, 63, 255) : new Color32(244, 139, 134, 255);
                if (setup.Promotion == 0)
                    result.text = rank > paid ? "" : rank == 1 ? "1st" : rank == 2 ? "2nd" : "3rd";
                else if (promoted)
                    result.text = finished ? Localize("晋级", "Qualified") : Localize("晋级区", "In contention");
                else
                    result.text = finished ? Localize("淘汰", "Eliminated") : Localize("淘汰区", "At risk");

                var link = row.GetComponent<Button>() ?? row.gameObject.AddComponent<Button>();
                var hit = row.GetComponent<Image>() ?? row.gameObject.AddComponent<Image>();
                hit.color = Color.clear;
                link.targetGraphic = hit;
                link.onClick.RemoveAllListeners();
                link.interactable = club != null;
                if (club != null) link.onClick.AddListener(() => SelectSchedule(ScheduleMode.Club, group, club));
            }

            var matches = cup.Matches.Where(m => m.GroupIndex == group).OrderBy(m => m.Fixture.MatchId).ToArray();
            // Preview the same fixture offsets without generating clubs or consuming draw randomness.
            var pairings = LegacyOpeningCupGroupDefinition.Pairings(setup.Count).ToArray();
            var gameContent = ResetTable(games, pairings.Length, 48);
            games.Find("NoRecord").gameObject.SetActive(false);
            for (int i = 0; i < pairings.Length; i++)
            {
                var row = TableRow(games.Find("RecordItem"), gameContent, i, $"Cup Pool Match {i + 1}");
                var match = i < matches.Length ? matches[i] : null;
                var date = match?.Fixture.Date ?? cup.FirstDay.AddDays(setup.Days[pairings[i].Round]);
                var score = Score(match, out var report);
                ShowSide(row, match?.First, "Club1Icon", "No1");
                ShowSide(row, match?.Second, "Club2Icon", "No2");
                ScheduleText(row, "Score", $"{score.First}-{score.Second}");
                ScheduleText(row, "Time", FormatDate(date));
                ScheduleText(row, "System", $"BO{setup.Format}");
                row.Find("Kuang").gameObject.SetActive(match?.Player != null);
                var stripe = row.Find("Image").GetComponent<Image>();
                stripe.color = i % 2 == 0 ? new Color32(105, 159, 171, 64) : new Color32(78, 105, 127, 64);
                var button = row.GetComponent<Button>() ?? row.gameObject.AddComponent<Button>();
                stripe.raycastTarget = true;
                button.targetGraphic = stripe;
                button.onClick.RemoveAllListeners();
                button.interactable = report != null && OpenReport != null;
                if (button.interactable) button.onClick.AddListener(() => OpenReport(report));
            }
        }

        private static RectTransform ResetTable(Transform section, int count, int step)
        {
            var scroll = section.Find("ScrollView").GetComponent<ScrollRect>();
            var content = scroll.content;
            scroll.StopMovement();
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, count * step);
            content.anchoredPosition = Vector2.zero;
            HideRows(content, count);
            return content;
        }

        private static RectTransform TableRow(Transform template, RectTransform content, int index, string name)
        {
            var row = ScheduleRow(content, template, index, name);
            row.anchorMin = row.anchorMax = new Vector2(0, 1);
            row.anchoredPosition = new Vector2(row.sizeDelta.x * .5f, -(index + .5f) * row.sizeDelta.y);
            return row;
        }
    }
}
