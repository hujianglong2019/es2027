using System;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Season = ESportsClub.Club.LegacyOpeningLeagueResultMail.Season;
using Placement = ESportsClub.Club.LegacyOpeningLeagueResultMail.Placement;
using Honor = ESportsClub.Club.LegacyOpeningLeagueResultMail.Honor;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private static string SeasonResultSubject => Localize("\u8d5b\u5b63\u603b\u7ed3", "Season summary");
        private readonly Dictionary<(int Season, int Round), Action> leagueResultOpeners = new();
        private Season[] visibleSeasonResults = Array.Empty<Season>();
        private Season shownSeasonResult;

        private void OpenLeagueSeasonMail(Season season)
        {
            PrepareLeagueResultPaper();
            shownSeasonResult = season;
            bool changed = season.MarkRead();
            RenderLeagueSeasonMail(season);
            ShowLeagueResultPaper(season.Id, changed);
        }

        private void RenderLeagueSeasonMail(Season season)
        {
            var prefab = Resources.Load<GameObject>("UI/Club/mail_content_season_result");
            var content = (RectTransform)Instantiate(prefab, leagueResultScroll.viewport, false).transform;
            content.name = "Content_ThisSeasonResult";
            leagueResultScroll.content = content;
            var (name, logo) = LeagueResultCompetition(season.CompetitionId);
            var leagueIcon = content.Find("SeasonResult/leagueIcon");
            leagueIcon.GetComponent<Image>().sprite = logo;
            leagueIcon.Find("name").GetComponent<TMP_Text>().text = name;
            MailResultLabel(content, "SeasonResult/value").text = Localize($"{name}\u8d5b\u5b63\u5df2\u7ecf\u7ed3\u675f", $"The {name} season has ended.");
            var data = season.Data;
            FillSeasonPlacements(content.Find("Promoted"), data.promoted, Localize("\u664b\u7ea7\u961f\u4f0d", "Promoted teams"), Localize("\u6ca1\u6709\u664b\u7ea7\u961f\u4f0d", "No teams promoted"));
            FillSeasonPlacements(content.Find("Relegated"), data.relegated, Localize("\u964d\u7ea7\u961f\u4f0d", "Relegated teams"), Localize("\u6ca1\u6709\u964d\u7ea7\u961f\u4f0d", "No teams relegated"));

            string unavailable = Localize("\u5386\u53f2\u6218\u62a5\u7f3a\u5c11\u9009\u624b\u6280\u672f\u7edf\u8ba1", "Individual statistics are unavailable for this season");
            bool hasHonors = data.bestFive is { Length: > 0 };
            MailResultLabel(content, "SeasonStars/Stars").text = Localize("\u8d5b\u5b63\u4e4b\u661f", "Season stars");
            FillSeasonHonor(content.Find("SeasonStars/bg/P1"), data.killLeader, hasHonors, kills: true);
            FillSeasonHonor(content.Find("SeasonStars/bg/P1 (1)"), data.assistLeader, hasHonors, kills: false);
            var best = MailResultLabel(content, "bestof5/bestof5");
            best.text = hasHonors ? Localize("\u672c\u8d5b\u5b63\u6700\u4f73\u4e94\u4eba", "Team of the season") :
                Localize($"\u672c\u8d5b\u5b63\u6700\u4f73\u4e94\u4eba\uff08{unavailable}\uff09", $"Team of the season ({unavailable})");
            for (int index = 0; index < 5; index++)
            {
                Transform head = content.Find($"bestof5/bg/{index}");
                head.gameObject.SetActive(hasHonors);
                if (hasHonors)
                    FillSeasonHead(head, data.bestFive[index]);
            }

            MailResultLabel(content, "DetailMember/Report").text = Localize("\u8d5b\u5b63\u62a5\u544a", "Season report");
            string summary = Localize($"\u672c\u8d5b\u5b63\uff0c\u6211\u4eec\u603b\u5171\u8fdb\u884c\u4e86{data.played}\u573a\u6bd4\u8d5b\uff0c\u53d6\u5f97\u4e86{data.wins}\u573a\u80dc\u5229\u3002", $"We won {data.wins} of our {data.played} matches this season.");
            if (hasHonors)
            {
                var mvp = data.bestFive[0];
                summary += English ? FormattableString.Invariant(
                    $"\n\n{mvp.nickname} was named season MVP with an average rating of {mvp.Kda:F2} across {mvp.played} matches.") :
                    FormattableString.Invariant(
                    $"\n\n{mvp.nickname}\u88ab\u8bc4\u9009\u4e3a\u672c\u8d5b\u5b63\u7684MVP\uff0c\u4ed6\u5728{mvp.played}\u573a\u6bd4\u8d5b\u4e2d\u53d6\u5f97\u4e86{mvp.Kda:F2}\u7684\u573a\u5747Rating\u3002");
            }
            else
                summary += "\n\n" + unavailable + Localize("\u3002", ".");
            MailResultLabel(content, "DetailMember/seasonReport").text = summary;
            AddSeasonStandingsLink(content, data.standings);
        }

        private void FillSeasonPlacements(Transform section, Placement[] placements, string sectionTitle, string emptyTitle)
        {
            MailResultLabel(section, "title").text = sectionTitle;
            var items = section.Find("bg");
            var empty = MailResultLabel(items, "empty");
            empty.gameObject.SetActive(placements.Length == 0);
            empty.text = emptyTitle;
            for (int index = 0; index < placements.Length; index++)
            {
                var entry = placements[index];
                var item = items.Find("Team" + (index + 1).ToString(CultureInfo.InvariantCulture));
                var team = league.GetMatchTeam(entry.teamId);
                item.gameObject.SetActive(true);
                var badge = item.Find("clubicon");
                badge.GetComponent<LegacyClubBadgeView>().ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
                MailResultLabel(item, "TeamName").text = team.Name;
                MailResultLabel(item, "Rank").text = entry.rank switch
                { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => $"{entry.rank}th" };
            }
        }

        private static void FillSeasonHonor(Transform root, Honor honor, bool visible, bool kills)
        {
            string noStatistics = Localize("\u7f3a\u5c11\u4e2a\u4eba\u6570\u636e", "No player data");
            MailResultLabel(root, "Name").text = visible ? honor.name : kills ? Localize("\u51fb\u6740\u738b", "Most kills") : Localize("\u52a9\u653b\u738b", "Most assists");
            float average = visible ? (float)(kills ? honor.kills : honor.assists) / honor.played : 0f;
            MailResultLabel(root, "points").text = visible ? FormattableString.Invariant(
                $"{average:0.0} {(kills ? "Kills" : "Assists")}/{Localize("\u573a", "match")}") : noStatistics;
            var head = root.Find("Head");
            head.gameObject.SetActive(visible);
            if (visible)
                FillSeasonHead(head, honor);
        }

        private static void FillSeasonHead(Transform head, Honor honor)
        {
            bool hasPortrait = !string.IsNullOrWhiteSpace(honor.figure);
            var face = head.GetComponent<LegacyRosterFaceView>();
            if (hasPortrait)
                face.Show(honor.figure, honor.customFigure ?? "");
            else
            {
                foreach (var layer in new[] { "head", "hair", "bread", "glass" })
                    head.Find(layer).gameObject.SetActive(false);
            }
            MailResultLabel(head, "name").text = honor.nickname;
        }

        private void AddSeasonStandingsLink(RectTransform content, IReadOnlyList<LegacyOpeningLeagueResultMail.Rank> standings)
        {
            var link = content.Find("DetailMember/CompetitionDetail").GetComponent<TMP_Text>();
            link.text = Localize("<u>\u8054\u8d5b\u8be6\u60c5</u>", "<u>League standings</u>");
            link.raycastTarget = true;
            link.gameObject.name = "Open Season Mail Standings";
            var button = link.gameObject.AddComponent<Button>();
            button.targetGraphic = link;

            var roundPrefab = Resources.Load<GameObject>("UI/Club/mail_content_round_result");
            Transform table = Instantiate(roundPrefab.transform.Find("TeamRank"), content, false);
            table.name = "Season Mail Standings";
            FillLeagueResultRanks(table.Find("RankItem"), standings);
            table.gameObject.SetActive(false);
            button.onClick.AddListener(() =>
            {
                table.gameObject.SetActive(!table.gameObject.activeSelf);
                Canvas.ForceUpdateCanvases();
                if (table.gameObject.activeSelf)
                    leagueResultScroll.verticalNormalizedPosition = 0f;
            });
        }
    }
}
