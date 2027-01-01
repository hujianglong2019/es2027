using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Season = ESportsClub.Club.LegacyOpeningLeagueResultMail.Season;
using Placement = ESportsClub.Club.LegacyOpeningLeagueResultMail.Placement;
using Honor = ESportsClub.Club.LegacyOpeningLeagueResultMail.Honor;
using Rank = ESportsClub.Club.LegacyOpeningLeagueResultMail.Rank;
using Panel = ESportsClub.Club.LegacyOpeningSocialPanel;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private static string SeasonResultSubject => Localize("\u8d5b\u5b63\u603b\u7ed3", "Season summary");
        private readonly Dictionary<(int Season, int Round), Action> leagueResultOpeners = new();
        private Season[] visibleSeasonResults = Array.Empty<Season>();
        private Season shownSeasonResult;
        private RectTransform seasonLeagueOverlay, seasonLeagueFrame;
        private LegacyOpeningStandingsView seasonLeagueDetails;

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
                string rating = mvp.Kda.ToString("F2", CultureInfo.InvariantCulture);
                string games = mvp.played == 1 ? "1 match" : $"{mvp.played} matches";
                summary += Localize(
                    $"\n\n{mvp.nickname} 当选赛季 MVP，出场 {mvp.played} 次，赛季评分为 {rating}。",
                    $"\n\n{mvp.nickname} was named season MVP with a rating of {rating} across {games}.");
            }
            else
                summary += "\n\n" + unavailable + Localize("\u3002", ".");
            MailResultLabel(content, "DetailMember/seasonReport").text = summary;
            AddSeasonStandingsLink(content, season);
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
                var badge = item.Find("clubicon").GetComponent<LegacyClubBadgeView>();
                badge.ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
                if (badge.ClubNameLabel is TMP_Text clubName)
                    FitSeasonName(clubName);
                BindMailClub(badge, team.Id);
                MailResultLabel(item, "TeamName").text = team.Name;
                MailResultLabel(item, "Rank").text = !English ? $"第 {entry.rank} 名" : entry.rank switch
                { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => $"{entry.rank}th" };
            }
        }

        private void FillSeasonHonor(Transform root, Honor honor, bool visible, bool kills)
        {
            string noStatistics = Localize("\u7f3a\u5c11\u4e2a\u4eba\u6570\u636e", "No player data");
            MailResultLabel(root, "Name").text = visible ? honor.name : kills ? Localize("\u51fb\u6740\u738b", "Most kills") : Localize("\u52a9\u653b\u738b", "Most assists");
            float average = visible ? (float)(kills ? honor.kills : honor.assists) / honor.played : 0f;
            string metric = kills ? Localize("场均击杀", "Kills per match") : Localize("场均助攻", "Assists per match");
            var points = MailResultLabel(root, "points");
            LegacyOpeningExpenseDialog.FitLine(points, 14, 24);
            points.text = visible ? metric + " " + average.ToString("0.0", CultureInfo.InvariantCulture) : noStatistics;
            var head = root.Find("Head");
            head.gameObject.SetActive(visible);
            if (visible)
                FillSeasonHead(head, honor);
        }

        private static void FitSeasonName(TMP_Text label)
        {
            label.richText = false;
            label.fontSizeMax = label.fontSize;
            label.fontSizeMin = 10;
            label.enableAutoSizing = true;
            label.textWrappingMode = TextWrappingModes.NoWrap;
        }

        private void FillSeasonHead(Transform head, Honor honor)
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
            // UITeamMemberHead has two children called "name". Only the TMP link is visible.
            var name = head.GetComponentInChildren<TMP_Text>(true);
            FitSeasonName(name);
            name.text = string.IsNullOrWhiteSpace(honor.nickname) ? honor.name : honor.nickname;
            name.raycastTarget = honor.memberId > 0 && !string.IsNullOrWhiteSpace(name.text) &&
                SeasonPlayerLink(honor.memberId) != null;
            if (!name.raycastTarget) return;
            var link = name.gameObject.AddComponent<Button>();
            link.targetGraphic = name;
            var colors = link.colors;
            colors.highlightedColor = new Color32(136, 224, 255, 255);
            link.colors = colors;
            link.onClick.AddListener(() =>
            {
                if (shownSeasonResult == null || !link.isActiveAndEnabled || !link.IsInteractable() ||
                    !head.IsChildOf(leagueResultScroll.content)) return;
                leagueResultScroll.StopMovement();
                LegacyTitleSettingsView.PlayClick();
                SeasonPlayerLink(honor.memberId)?.Invoke();
            });
        }

        private Action SeasonPlayerLink(int memberId)
        {
            // Keep the season portrait and nickname, but follow the ID to today's club or departure record.
            var open = LetterPlayer(memberId).Open;
            if (open != null) return open;
            // An unchanged AI squad has no transfer timeline and this award has no single match fixture.
            var rival = league.FindScoutingRival(memberId, currentDate);
            return rival == null ? null : () => MatchParticipantRequested?.Invoke(league.GetAiAgedMember(rival, currentDate));
        }

        private LegacyOpeningStandings SeasonMailTable(Season season)
        {
            // 902 is delivered the day after the promotion and relegation results are settled.
            // The reader may already be playing in a different division, split or year.
            if (season.Day > currentDate || season.Day < currentDate.AddDays(-30) ||
                season.Data.standings is not { Length: > 0 } saved)
                return null;
            var settled = season.Day.AddDays(-1);
            var fixtures = league.GetActiveRegularFixtures(settled);
            if (fixtures.Count == 0 || fixtures[0].SeasonId != season.Data.season ||
                league.GetEnrolledLeagueId(settled) != season.CompetitionId)
                return null;
            var table = league.GetStandings(settled);
            return table.SeasonId == season.Data.season && table.SettledMatches == fixtures.Count &&
                table.Rows.Select(row => new Rank(row)).SequenceEqual(saved) ? table : null;
        }

        private void AddSeasonStandingsLink(RectTransform content, Season season)
        {
            var link = content.Find("DetailMember/CompetitionDetail").GetComponent<TMP_Text>();
            if (season.Data.standings is not { Length: > 0 } standings)
            {
                link.gameObject.SetActive(false);
                return;
            }
            if (SeasonMailTable(season) is { } table)
            {
                // Preserve the inline final table alongside the original league:<seasonId> link.
                var quick = Instantiate(link, link.transform.parent, false);
                quick.rectTransform.anchoredPosition += Vector2.left * 172;
                link.text = Localize("<u>联赛详情</u>", "<u>League details</u>");
                link.raycastTarget = true;
                link.name = "Open Season League Details";
                var open = link.gameObject.AddComponent<Button>();
                open.targetGraphic = link;
                open.onClick.AddListener(() =>
                {
                    if (season != shownSeasonResult || leagueResultScroll.content != content || !open.isActiveAndEnabled)
                        return;
                    LegacyTitleSettingsView.PlayClick();
                    ShowSeasonLeagueDetails(table);
                });
                link = quick;
            }
            link.text = Localize("<u>最终积分榜</u>", "<u>Final standings</u>");
            link.raycastTarget = true;
            link.gameObject.name = "Open Season Mail Standings";
            var button = link.gameObject.AddComponent<Button>();
            button.targetGraphic = link;

            var roundPrefab = Resources.Load<GameObject>("UI/Club/mail_content_round_result");
            Transform ranks = Instantiate(roundPrefab.transform.Find("TeamRank"), content, false);
            ranks.name = "Season Mail Standings";
            FillLeagueResultRanks(ranks.Find("RankItem"), standings);
            ranks.gameObject.SetActive(false);
            button.onClick.AddListener(() =>
            {
                ranks.gameObject.SetActive(!ranks.gameObject.activeSelf);
                Canvas.ForceUpdateCanvases();
                if (ranks.gameObject.activeSelf)
                    leagueResultScroll.verticalNormalizedPosition = 0f;
            });
        }

        private void ShowSeasonLeagueDetails(LegacyOpeningStandings table)
        {
            leagueResultScroll.StopMovement();
            var center = Vector2.one * .5f;
            if (seasonLeagueOverlay == null)
            {
                seasonLeagueOverlay = LegacyOpeningScheduleView.Rect("Season League Details", transform, center, center);
                seasonLeagueOverlay.gameObject.AddComponent<Image>().color = new Color(.035f, .05f, .08f, .96f);
                seasonLeagueFrame = LegacyOpeningScheduleView.Rect("Season Competition", seasonLeagueOverlay, center, center);
                seasonLeagueFrame.sizeDelta = new Vector2(1095, 875);
                Panel.Shell(seasonLeagueFrame, sender.font, "", "Season League Title", "Close Season League Details",
                    () => seasonLeagueOverlay.gameObject.SetActive(false));
                var title = Panel.Copy(seasonLeagueFrame, "UICenter/Title/Season League Title");
                Action<LegacyOpeningLeague.PlayerFixture> report = MatchMailStatisticsRequested == null
                    ? null : fixture => MatchMailStatisticsRequested?.Invoke(league.GetLatestMobaGame(fixture));
                seasonLeagueDetails = new LegacyOpeningStandingsView(seasonLeagueFrame, sender.font, table.Rows.Count,
                    title, report, null);
            }
            // The mailbox itself is just the left column. Size the modal against the whole home.
            var host = (RectTransform)transform.parent;
            transform.SetAsLastSibling();
            seasonLeagueOverlay.SetAsLastSibling();
            seasonLeagueOverlay.gameObject.SetActive(true);
            seasonLeagueOverlay.sizeDelta = host.rect.size;
            seasonLeagueOverlay.position = host.TransformPoint(host.rect.center);
            var size = host.rect.size;
            Panel.PlacePanel(seasonLeagueFrame, Vector2.zero, size, Mathf.Min(1, size.x / 1120, size.y / 900));
            seasonLeagueDetails.ShowArchive(league, table);
        }
    }
}
