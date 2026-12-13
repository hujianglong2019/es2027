using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using TeamSeason = ESportsClub.Club.LegacyOpeningLeagueResultMail.TeamSeason;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private TeamSeason[] visibleTeamSeasonResults = Array.Empty<TeamSeason>();
        private TeamSeason shownTeamSeasonResult;

        private static string TeamSeasonSubject(TeamSeason season) => season.Data.rank switch
        {
            1 => "战队赛季结果 · 冠军",
            2 => "战队赛季结果 · 亚军",
            3 => "战队赛季结果 · 季军",
            _ => "战队赛季结果"
        };

        private void OpenTeamSeasonMail(TeamSeason season)
        {
            PrepareLeagueResultPaper();
            shownTeamSeasonResult = season;
            bool changed = season.MarkRead();
            if (league.Settings.IsEmailAutoConfirmed(Email.LeagueSeasonResultTeam))
                changed |= league.LeagueResultMail.TryClaim(season, currentDate);
            RenderTeamSeasonMail(season);
            ShowLeagueResultPaper(season.Id, changed);
        }

        private void RenderTeamSeasonMail(TeamSeason season)
        {
            var content = new GameObject("Content_ThisSeasonResultTeam", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(leagueResultScroll.viewport, false);
            content.anchorMin = Vector2.up;
            content.anchorMax = Vector2.one;
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0, 420);
            content.anchoredPosition = Vector2.zero;
            leagueResultScroll.content = content;

            var data = season.Data;
            var (leagueName, _) = LeagueResultCompetition(season.CompetitionId);
            string movement = data.promoted ? " · 晋级" : data.relegated ? " · 降级" : "";
            AddLine("Team Season Rank", $"{leagueName} · 第 {data.rank} 名{movement}", 24, 16);
            float winRate = data.played == 0 ? 0f : 100f * data.wins / data.played;
            AddLine("Team Season Matches", $"本赛季 {data.played} 场，胜 {data.wins} 场，胜率 {winRate:0.0}%", 18, 58);
            AddLine("Team Season Prize", $"联赛奖金  {LegacyTitleGameSettings.FormatMoney(data.prize)}", 22, 102);
            var division = league.LeagueOptions.Single(option => option.Id == season.CompetitionId);
            for (int i = 0; i < data.podium.Length; i++)
            {
                var club = league.GetMatchTeam(data.podium[i]);
                AddLine($"Team Season Podium {i + 1}",
                    $"第 {i + 1} 名    {club.Name}    {LegacyTitleGameSettings.FormatMoney(division.RankPrize(i + 1))}", 18, 155 + i * 36);
            }
            var status = AddLine("Team Season Claim Status", season.Pending ? "待领取" : "已确认", 18, 276);
            var button = new GameObject("Confirm Season Team Prize", typeof(RectTransform), typeof(Image), typeof(Button));
            var rect = (RectTransform)button.transform;
            rect.SetParent(content, false);
            rect.anchorMin = rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(-162, -314);
            rect.offsetMax = new Vector2(-26, -276);
            var image = button.GetComponent<Image>();
            image.color = new Color(0.14f, 0.39f, 0.44f);
            var confirm = button.GetComponent<Button>();
            confirm.targetGraphic = image;
            PayrollLabel(rect, "Confirm Label", "确认领取", 18, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            confirm.interactable = season.Pending;
            confirm.onClick.AddListener(() =>
            {
                if (!league.LeagueResultMail.TryClaim(season, currentDate))
                    return;
                status.text = "已确认";
                confirm.interactable = false;
                leagueResultGroups[season.Id].SetPending(false);
                LeagueResultMailChanged?.Invoke();
            });

            Text AddLine(string name, string text, int fontSize, int top) =>
                PayrollLabel(content, name, text, fontSize, TextAnchor.MiddleLeft, Vector2.up, Vector2.one,
                    new Vector2(26, -top - 36), new Vector2(-26, -top));
        }
    }
}
