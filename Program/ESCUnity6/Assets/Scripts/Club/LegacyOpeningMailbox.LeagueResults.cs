using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Round = ESportsClub.Club.LegacyOpeningLeagueResultMail.Round;
using Season = ESportsClub.Club.LegacyOpeningLeagueResultMail.Season;
using Rank = ESportsClub.Club.LegacyOpeningLeagueResultMail.Rank;
using TeamSeason = ESportsClub.Club.LegacyOpeningLeagueResultMail.TeamSeason;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private static string RoundResultSubject => Localize("\u672c\u8f6e\u6bd4\u8d5b\u7ed3\u679c", "Round results");
        // Original CfgCompetition WinType -> STRINGS.UI.EMAIL.ROUNDRESULT.MOBAMATCHRESULT.
        private static readonly string[] RoundResultDescriptions =
        {
            null, "{0}\u5b8c\u5168\u652f\u914d\u4e86{1}\u3002", "{0}\u53d6\u5f97\u4e86\u80dc\u5229\u3002",
            "{0}\u8f7b\u6613\u5730\u51fb\u8d25\u4e86{1}\u3002", null,
            "{0}\u9762\u5bf9\u5de8\u5927\u7684\u5931\u8d25\uff0c\u7c89\u4e1d\u4eec\u5b8c\u5168\u4e27\u5931\u4e86\u4fe1\u5fc3\u3002",
            "{0}\u4e0d\u5e78\u5931\u8d25\u4e86\u3002", "{0}\u88ab\u8f7b\u677e\u51fb\u8d25\u3002"
        };
        private static readonly string[] EnglishRoundDescriptions =
        {
            null, "{0} dominated {1}.", "{0} won.", "{0} comfortably beat {1}.", null,
            "Fans lost faith in {0} after a heavy defeat.", "{0} lost the match.", "{0} were easily beaten."
        };
        private readonly Dictionary<(int Season, int Round), LegacyOpeningMailGroup> leagueResultGroups = new();
        private Round[] visibleLeagueResults = Array.Empty<Round>();
        private Round shownLeagueResult;
        private RectTransform leagueResultPaper;
        private ScrollRect leagueResultScroll;
        private Dictionary<string, Sprite> leagueResultLogos, leagueResultFlags;

        internal event Action LeagueResultMailChanged;

        private void RefreshLeagueResultGroups()
        {
            HideLeagueResultMail();
            foreach (var group in leagueResultGroups.Values)
                group.gameObject.SetActive(false);
            var active = league.LeagueResultMail.Visible(currentDate).ToArray();
            var activeSeasons = league.LeagueResultMail.VisibleSeasons(currentDate).ToArray();
            var activeTeamSeasons = league.LeagueResultMail.VisibleTeamSeasons(currentDate).ToArray();
            var activeIds = active.Select(item => item.Id).Concat(activeSeasons.Select(item => item.Id))
                .Concat(activeTeamSeasons.Select(item => item.Id));
            foreach (var id in leagueResultGroups.Keys.Except(activeIds).ToArray())
            {
                var group = leagueResultGroups[id];
                if (group.Row.parent != group.transform)
                    Destroy(group.Row.gameObject);
                Destroy(group.gameObject);
                leagueResultGroups.Remove(id);
                leagueResultOpeners.Remove(id);
            }
            visibleLeagueResults = category.value is 0 or CupCompetitionCategory ? active : Array.Empty<Round>();
            visibleSeasonResults = category.value is 0 or CupCompetitionCategory ? activeSeasons : Array.Empty<Season>();
            visibleTeamSeasonResults = category.value is 0 or TeamCategory ? activeTeamSeasons : Array.Empty<TeamSeason>();
            foreach (var round in visibleLeagueResults)
                AddGroup(round.Id, round.CompetitionId, round.Day, RoundResultSubject, round.IsRead,
                    () => OpenLeagueResultMail(round), CupCompetitionCategory);
            foreach (var season in visibleSeasonResults)
                AddGroup(season.Id, season.CompetitionId, season.Day, SeasonResultSubject, season.Data.read,
                    () => OpenLeagueSeasonMail(season), CupCompetitionCategory);
            foreach (var season in visibleTeamSeasonResults)
                AddGroup(season.Id, season.CompetitionId, season.Day, TeamSeasonSubject(season), season.Data.read,
                    () => OpenTeamSeasonMail(season), TeamCategory);

            void AddGroup((int Season, int Round) id, int competition, DateTime day, string subject, bool read, Action open,
                int mailCategory)
            {
                if (!leagueResultGroups.TryGetValue(id, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    var rect = (RectTransform)group.transform;
                    rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
                    group.Initialize(category.options[mailCategory].text,
                        () => leagueResultOpeners[id]());
                    leagueResultGroups.Add(id, group);
                }
                leagueResultOpeners[id] = open;
                group.SetCategoryLabel(category.options[mailCategory].text);
                group.gameObject.SetActive(true);
                string date = day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate.Date - day).Days);
                if (mailCategory == TeamCategory)
                    group.Show(true, date, subject, SecretaryName, SecretaryPortrait);
                else
                {
                    var (name, logo) = LeagueResultCompetition(competition);
                    group.Show(true, date, subject, name, logo);
                }
                group.SetReadState(read, selected: false);
            }
        }

        private (string Name, Sprite Logo) LeagueResultCompetition(int competitionId)
        {
            leagueResultLogos ??= Resources.LoadAll<Sprite>("UI/league_logos").ToDictionary(sprite => sprite.name);
            var option = league.LeagueOptions.Single(item => item.Id == competitionId);
            return (option.DisplayName, leagueResultLogos[option.Icon]);
        }

        private void HideLeagueResultMail()
        {
            seasonLeagueOverlay?.gameObject.SetActive(false);
            if (shownLeagueResult != null)
                leagueResultGroups[shownLeagueResult.Id].SetReadState(shownLeagueResult.IsRead, selected: false);
            if (shownSeasonResult != null)
                leagueResultGroups[shownSeasonResult.Id].SetReadState(shownSeasonResult.Data.read, selected: false);
            if (shownTeamSeasonResult != null)
                leagueResultGroups[shownTeamSeasonResult.Id].SetReadState(shownTeamSeasonResult.Data.read, selected: false);
            shownTeamSeasonResult = null;
            shownLeagueResult = null;
            shownSeasonResult = null;
            if (leagueResultPaper != null)
                leagueResultPaper.gameObject.SetActive(false);
        }

        private void OpenLeagueResultMail(Round round)
        {
            if (round == null)
                return;
            PrepareLeagueResultPaper();
            shownLeagueResult = round;
            bool changed = round.MarkRead();
            RenderLeagueResultMail(round);
            ShowLeagueResultPaper(round.Id, changed);
        }

        private void PrepareLeagueResultPaper()
        {
            HidePlayerReports();
            HideSponsor();
            HideWinterTransfer();
            HideRegistration();
            HideCupReward();
            HidePayroll();
            HideMemberEvent();
            HideLeagueResultMail();
            message.SetActive(false);
            if (welcomeGroup >= 0)
                groups[welcomeGroup].SetReadState(league.WelcomeMail.IsRead, selected: false);
            if (leagueResultPaper == null)
                CreateLeagueResultPaper();
            if (teamPrizeFooter != null)
            {
                teamPrizeFooter.SetActive(false);
                if (Application.isPlaying) Destroy(teamPrizeFooter);
                else DestroyImmediate(teamPrizeFooter);
                teamPrizeFooter = null;
            }
            if (leagueResultScroll.content != null)
            {
                var previous = leagueResultScroll.content.gameObject;
                leagueResultScroll.content = null;
                previous.SetActive(false);
                if (Application.isPlaying)
                    Destroy(previous);
                else
                    DestroyImmediate(previous);
            }

            leagueResultPaper.gameObject.SetActive(true);
        }

        private void ShowLeagueResultPaper((int Season, int Round) id, bool changed)
        {
            leagueResultGroups[id].SetReadState(read: true, selected: true);
            Canvas.ForceUpdateCanvases();
            leagueResultScroll.StopMovement();
            leagueResultScroll.verticalNormalizedPosition = 1f;
            RefreshUnreadCount();
            if (changed)
                LeagueResultMailChanged?.Invoke();
        }

        private void CreateLeagueResultPaper()
        {
            leagueResultPaper = CreateMailPaper("Original League Round Mail");
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            viewport.SetParent(leagueResultPaper, false);
            FitBody(viewport);
            // Catch the wheel over the gutters as well as links in the letter.
            viewport.gameObject.AddComponent<Image>().color = Color.clear;
            leagueResultScroll = leagueResultPaper.gameObject.AddComponent<ScrollRect>();
            leagueResultScroll.viewport = viewport;
            leagueResultScroll.horizontal = false;
            leagueResultScroll.movementType = ScrollRect.MovementType.Clamped;
            // Use UIEmail's body settings, keeping the welcome letter's handle independent.
            leagueResultScroll.scrollSensitivity = messageScroll.scrollSensitivity;
            var bar = Instantiate(messageScroll.verticalScrollbar, leagueResultPaper, false);
            // UIEmail's 8-unit thumb is under four pixels wide at 854x480. Scrollbar tests
            // handleRect itself on press and drag, so raycast padding alone would jump the page.
            // Retain the original invisible track and let a short press page the letter
            // when the thumb is too small to drag precisely in a window.
            var track = bar.GetComponent<Image>();
            track.color = Color.clear;
            track.raycastTarget = true;
            track.raycastPadding = new Vector4(-8, 0, -8, 0);
            track.enabled = true;
            var artwork = bar.handleRect;
            var grip = new GameObject("Mail Scroll Grip", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            grip.SetParent(artwork.parent, false);
            grip.GetComponent<Image>().color = Color.clear;
            grip.sizeDelta = new Vector2(16, 0);
            bar.handleRect = grip;
            artwork.SetParent(grip, false);
            FitBody(artwork);
            artwork.sizeDelta = new Vector2(-16, 0);
            leagueResultScroll.verticalScrollbar = bar;
            leagueResultScroll.verticalScrollbarVisibility = messageScroll.verticalScrollbarVisibility;
        }

        private void RenderLeagueResultMail(Round round)
        {
            var prefab = Resources.Load<GameObject>("UI/Club/mail_content_round_result");
            var content = (RectTransform)Instantiate(prefab, leagueResultScroll.viewport, false).transform;
            content.name = "Content_ThisRoundResult";
            leagueResultScroll.content = content;
            var (name, logo) = LeagueResultCompetition(round.CompetitionId);
            var leagueIcon = content.Find("league/leagueIcon");
            leagueIcon.GetComponent<Image>().sprite = logo;
            leagueIcon.Find("name").GetComponent<TMP_Text>().text = name;
            FillLeagueResultRanks(content.Find("TeamRank/RankItem"), round.Standings);

            string roundName = English ? $"Round {round.RoundIndex + 1}" : $"\u7b2c{round.RoundIndex + 1}\u8f6e";
            MailResultLabel(content, "Matchs/Time_Round/Time_Round (1)").text = roundName;
            var summary = new StringBuilder(roundName + Localize("\u6bd4\u8d5b\u4e2d\uff0c\u6218\u51b5\u5341\u5206\u6fc0\u70c8\u3002", " was fiercely contested."));
            Transform prototype = content.Find("Matchs/MatchItem");
            foreach (var score in round.Scores)
            {
                var first = league.GetMatchTeam(score.team1);
                var second = league.GetMatchTeam(score.team2);
                var row = Instantiate(prototype, prototype.parent, false);
                row.name = "MatchItem";
                row.gameObject.SetActive(true);
                MailResultLabel(row, "Text").text = first.Name;
                MailResultLabel(row, "Text (1)").text = $"{score.blue} : {score.red}";
                MailResultLabel(row, "Text (2)").text = second.Name;
                row.GetComponent<Image>().color = first.Id == league.PlayerTeam.Id || second.Id == league.PlayerTeam.Id ?
                    new Color32(52, 122, 144, 97) : Color.clear;
                string description = (English ? EnglishRoundDescriptions : RoundResultDescriptions)[score.commentary];
                string recap = description == null ? $"{first.Name} {score.blue} : {score.red} {second.Name}" :
                    string.Format(CultureInfo.InvariantCulture, description, first.Name, second.Name);
                summary.AppendLine().Append(FormattableString.Invariant($"{LegacyTitleGameSettings.FormatDate(score.Date, true)}  {recap}"));
            }
            MailResultLabel(content, "Text").text = summary.ToString();
        }

        private void FillLeagueResultRanks(Transform prototype, IReadOnlyList<Rank> standings)
        {
            leagueResultFlags ??= Resources.LoadAll<Sprite>("UI/nation").ToDictionary(sprite => sprite.name);
            for (int index = 0; index < standings.Count; index++)
            {
                var rank = standings[index];
                var team = league.GetMatchTeam(rank.teamId);
                var row = Instantiate(prototype, prototype.parent, false);
                row.name = "RankItem";
                row.gameObject.SetActive(true);
                row.GetComponent<Image>().color = index % 2 == 0 ?
                    new Color32(105, 159, 171, 64) : new Color32(78, 105, 127, 64);
                var badge = row.Find("clubicon").GetComponent<LegacyClubBadgeView>();
                badge.ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
                BindMailClub(badge, team.Id);
                var flag = row.Find("nation").GetComponent<Image>();
                flag.enabled = leagueResultFlags.TryGetValue(team.Nation.ToLowerInvariant(), out var sprite);
                flag.sprite = sprite;

                Color text = team.Id == league.PlayerTeam.Id ? new Color32(111, 255, 243, 255) : Color.white;
                SetStat("rank", index switch { 0 => "1st", 1 => "2nd", 2 => "3rd", _ => $"{index + 1}th" });
                SetStat("w", rank.wins.ToString(CultureInfo.InvariantCulture));
                SetStat("l", rank.losses.ToString(CultureInfo.InvariantCulture));
                SetStat("p", rank.Points.ToString(CultureInfo.InvariantCulture));
                MailResultLabel(row, "d").text = rank.draws.ToString(CultureInfo.InvariantCulture);
                int decided = rank.wins + rank.losses;
                MailResultLabel(row, "wpct").text = $"{(decided == 0 ? 0 : 100 * rank.wins / decided)}%";

                void SetStat(string path, string value)
                {
                    var label = MailResultLabel(row, path);
                    label.text = value;
                    label.color = text;
                }
            }
        }

        private static Text MailResultLabel(Transform parent, string path)
        {
            var label = parent.Find(path).GetComponent<Text>();
            label.supportRichText = false;
            return label;
        }
    }
}
