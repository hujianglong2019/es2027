using System;
using static ESportsClub.Club.LegacyTitleGameSettings;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using Entry = ESportsClub.Club.LegacyOpeningLeague.WorldCupEntry;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningWorldCupView
    {
        private readonly RectTransform root;
        private readonly Button midSeason, globalFinals, previousGroup, nextGroup, previousYear, nextYear;
        private readonly Text dates, status, groupTitle, seasonYear, knockoutTitle;
        private readonly Transform artwork;
        private readonly Transform[] standings = new Transform[10], knockoutMatches = new Transform[7];
        private readonly Text played, points;
        private Action closeTeam;
        private LegacyOpeningLeague league;
        private DateTime currentDate, viewedDate;
        private int selection, group, midSeasonId, globalFinalsId;
        private bool IsFps => league.GameType == LegacyOpeningConfig.Game.FPS;
        internal bool IsOpen => root.gameObject.activeSelf;

        internal LegacyOpeningWorldCupView(Transform parent, Font font, Action<DateTime, int> openDetails)
        {
            root = Rect("World Cup Calendar", parent, new Vector2(.025f, .045f), new Vector2(.975f, .892f));
            // UICalender routes into a cup. This calendar overview also supports comparing
            // earlier seasons, so use the original cup rows without replacing the calendar.
            var overview = LegacyOpeningCareerMenu.Instantiate("UI/Club/cup_overview", root, "World Overview", font);
            overview.SetActive(false);
            var draw = LegacyOpeningCareerMenu.Instantiate("UI/Club/cup_schedule", root, "World Schedule", font);
            draw.SetActive(false);
            var top = (RectTransform)UnityEngine.Object.Instantiate(overview.transform.Find("CupDetail/Top"), root, false);
            artwork = top;
            top.name = "World Cup Artwork";
            top.anchorMin = top.anchorMax = new Vector2(.137f, .925f);
            top.anchoredPosition = Vector2.zero;
            top.localScale = Vector3.one * .59f;
            top.Find("Name").gameObject.SetActive(false);
            top.Find("Time").gameObject.SetActive(false);
            DisableHits(top);

            midSeason = Tab("World Cup Midseason", .287f, .493f, () => Select(midSeasonId));
            globalFinals = Tab("World Cup Finals", .501f, .722f, () => Select(globalFinalsId));
            Tab("World Cup Details", .742f, .991f, () => openDetails(viewedDate, selection))
                .GetComponentInChildren<Text>().text = Localize("赛事详情", "Cup details");
            previousYear = Arrow("Previous World Cup Year", true, .77f, .814f, () => MoveYear(-1));
            nextYear = Arrow("Next World Cup Year", false, .961f, .814f, () => MoveYear(1));
            seasonYear = Label("World Cup Year", root, font, "", 22, new Vector2(.805f, .785f), new Vector2(.925f, .844f));
            dates = Label("World Cup Dates", root, font, "", 18, new Vector2(.287f, .813f), new Vector2(.733f, .877f));
            status = Label("World Cup Qualification", root, font, "", 19, new Vector2(.287f, .752f), new Vector2(.733f, .812f));
            status.color = new Color32(243, 207, 129, 255);

            Header(.003f, .464f);
            Header(.477f, .997f);
            previousGroup = Arrow("Previous World Cup Group", true, .034f, .681f, () => MoveGroup(-1));
            nextGroup = Arrow("Next World Cup Group", false, .256f, .681f, () => MoveGroup(1));
            groupTitle = Label("World Cup Group", root, font, "", 20, new Vector2(.067f, .649f), new Vector2(.222f, .713f));
            played = Label("World Cup Played", root, font, "", 18, new Vector2(.285f, .649f), new Vector2(.382f, .713f));
            points = Label("World Cup Points", root, font, "", 18, new Vector2(.383f, .649f), new Vector2(.464f, .713f));
            knockoutTitle = Label("World Cup Knockout", root, font, "", 20, new Vector2(.477f, .649f), new Vector2(.997f, .713f));

            var ranking = draw.transform.Find("RoundRobin/Ranking/RankingItem");
            for (int i = 0; i < standings.Length; i++)
            {
                float y = .635f - .0625f * i;
                var row = Copy(ranking, $"World Cup Standing {i + 1}", .003f, .464f, y - .061f, y);
                standings[i] = row;
                row.Find("Tag").gameObject.SetActive(false);
                row.Find("Result").gameObject.SetActive(false);
                Place(row, "Rank", 23, 42);
                Place(row, "No", 183, 224);
                Place(row, "Record", 344, 92);
                Place(row, "Point", 437, 77);
                PlaceBadge(row, "ClubIcon", 68, 207);
            }
            var record = draw.transform.Find("RoundRobin/Record/RecordItem");
            for (int i = 0; i < knockoutMatches.Length; i++)
            {
                float y = .633f - .089f * i;
                var row = Copy(record, $"World Cup Match {i + 1}", .477f, .997f, y - .083f, y);
                knockoutMatches[i] = row;
                row.Find("System").gameObject.SetActive(false);
                row.Find("No1").gameObject.SetActive(false);
                row.Find("No2").gameObject.SetActive(false);
                PlaceBadge(row, "Club1Icon", 24, 131);
                Place(row, "Score", 220, 80);
                PlaceBadge(row, "Club2Icon", 282, 134);
                Place(row, "Time", 487, 91);
            }
            UnityEngine.Object.Destroy(overview);
            UnityEngine.Object.Destroy(draw);
            Close();

            RectTransform Copy(Transform source, string name, float left, float right, float bottom, float upper)
            {
                var clone = (RectTransform)UnityEngine.Object.Instantiate(source, root, false);
                clone.name = name;
                clone.anchorMin = new Vector2(left, bottom);
                clone.anchorMax = new Vector2(right, upper);
                clone.offsetMin = clone.offsetMax = Vector2.zero;
                clone.gameObject.SetActive(true);
                DisableHits(clone);
                return clone;
            }

            void Header(float left, float right) =>
                Copy(overview.transform.Find("Teams/Bg"), "World Cup Heading", left, right, .649f, .713f);

            Button Tab(string name, float left, float right, Action click)
            {
                var rect = Rect(name, root, new Vector2(left, .897f), new Vector2(right, .98f));
                var bg = rect.gameObject.AddComponent<Image>();
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = bg;
                var colors = button.colors;
                colors.normalColor = new Color32(55, 68, 89, 255);
                colors.highlightedColor = new Color32(78, 105, 127, 255);
                colors.pressedColor = colors.disabledColor = new Color32(51, 114, 131, 255);
                colors.fadeDuration = 0;
                button.colors = colors;
                button.onClick.AddListener(() => click());
                Label("Label", rect, font, "", 21, new Vector2(.03f, 0), new Vector2(.97f, 1));
                return button;
            }

            Button Arrow(string name, bool previous, float x, float y, Action click)
            {
                var rect = (RectTransform)UnityEngine.Object.Instantiate(
                    parent.Find(previous ? "Previous Month" : "Next Month"), root, false);
                rect.name = name;
                rect.pivot = new Vector2(.5f, .5f);
                rect.anchorMin = rect.anchorMax = new Vector2(x, y);
                rect.anchoredPosition = Vector2.zero;
                rect.gameObject.SetActive(true);
                var button = rect.GetComponent<Button>();
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => click());
                return button;
            }
        }

        private static void DisableHits(Transform parent)
        {
            foreach (var graphic in parent.GetComponentsInChildren<Graphic>(true))
            {
                graphic.raycastTarget = false;
                if (graphic is not Text caption) continue;
                caption.supportRichText = false;
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = 12;
                caption.resizeTextMaxSize = 19;
            }
        }

        private static RectTransform Place(Transform row, string path, float center, float width)
        {
            var rect = (RectTransform)row.Find(path);
            rect.anchorMin = rect.anchorMax = new Vector2(0, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(center, 0);
            rect.sizeDelta = new Vector2(width, 35);
            if (rect.TryGetComponent<Text>(out var text)) text.alignment = TextAnchor.MiddleCenter;
            return rect;
        }

        private static void PlaceBadge(Transform row, string key, float center, float nameWidth)
        {
            var icon = Place(row, key, center, 35);
            var label = Place(icon, "name", 39 + nameWidth * .5f, nameWidth);
            label.GetComponent<Text>().alignment = TextAnchor.MiddleLeft;
        }

        internal void Show(LegacyOpeningLeague state, DateTime day) => ShowEdition(state, day, null);

        internal void ShowEdition(LegacyOpeningLeague state, DateTime day, int? competition)
        {
            league = state;
            midSeasonId = IsFps ? LegacyOpeningWorldCup.FpsMidSeason : LegacyOpeningWorldCup.MidSeason;
            globalFinalsId = IsFps ? LegacyOpeningWorldCup.FpsGlobalFinals : LegacyOpeningWorldCup.GlobalFinals;
            currentDate = viewedDate = day.Date;
            Select(competition ?? (viewedDate >= league.GetWorldCupStatus(globalFinalsId, viewedDate).Definition.QualificationDate
                ? globalFinalsId : midSeasonId));
            root.gameObject.SetActive(true);
        }

        internal void Close()
        {
            closeTeam?.Invoke();
            root.gameObject.SetActive(false);
        }

        private void Select(int cup)
        {
            selection = cup;
            group = 0;
            Refresh();
        }

        private void MoveYear(int direction)
        {
            int year = viewedDate.Year + direction;
            if (year < league.OpeningDate.Year || year > currentDate.Year)
                return;
            viewedDate = year == currentDate.Year ? currentDate : new DateTime(year, 12, 31);
            Select(selection);
        }

        private void MoveGroup(int direction)
        {
            group += direction;
            Refresh();
        }

        private void Refresh()
        {
            var edition = league.GetWorldCupStatus(selection, viewedDate);
            var definition = edition.Definition;
            midSeason.GetComponentInChildren<Text>(true).text = LegacyOpeningCupDefinition.DisplayName("季中冠军赛");
            globalFinals.GetComponentInChildren<Text>(true).text = LegacyOpeningCupDefinition.DisplayName("全球总冠军赛");
            seasonYear.text = viewedDate.Year + Localize(" 年", "");
            previousYear.interactable = viewedDate.Year > league.OpeningDate.Year;
            nextYear.interactable = viewedDate.Year < currentDate.Year;
            midSeason.interactable = selection != midSeasonId;
            globalFinals.interactable = selection != globalFinalsId;
            int rank = definition.RequiredLeagueRanks.Values.Max();
            string regionCount = IsFps ? Localize("四", "4") : Localize("五", "5");
            string wildcard = definition.HasWildcard ? Localize("，另设 1 个外卡席位", ", plus one wildcard") : "";
            knockoutTitle.text = Localize("淘汰赛 BO", "Knockout BO") + definition.KnockoutBestOf;
            dates.text = English
                ? $"Qualification {FormatDate(definition.QualificationDate)}    Matches {FormatShortDate(definition.FirstMatch)}–{FormatShortDate(definition.KnockoutDates[^1])}"
                : FormattableString.Invariant(
                $"{definition.QualificationDate:yyyy年 M月d日} 确定资格    {definition.FirstMatch:M月d日}–{definition.KnockoutDates[^1]:M月d日} 比赛");
            status.text = edition.Entry switch
            {
                Entry.BeforeQualification => Localize($"{regionCount}赛区各取前 {rank} 名{wildcard}", $"Top {rank} from each of {regionCount} regions{wildcard}"),
                Entry.BeforeSaveMigration => Localize("本届资格确定于存档升级前", "Qualification predates this save upgrade"),
                Entry.AwaitingStandings => Localize("等待资格榜结算", "Awaiting final standings"),
                Entry.PlayerQualified => Localize("本队获得参赛资格", "Your team qualified"),
                _ => Localize("参赛名单已公布 · 本队未入围", "Field announced · Your team did not qualify")
            };
            var teams = edition.Groups.SelectMany(entrants => entrants).ToDictionary(team => team.Id);
            int count = edition.Groups.Count;
            groupTitle.text = count <= 1 ? Localize("小组积分榜", "Group standings") : Localize("小组 ", "Group ") + (char)('A' + group);
            previousGroup.gameObject.SetActive(count > 1);
            nextGroup.gameObject.SetActive(count > 1);
            previousGroup.interactable = group > 0;
            nextGroup.interactable = group + 1 < count;
            played.text = Localize("场次", "Played");
            points.text = Localize("积分", "Points");
            LegacyOpeningCupView.BindCupLogo(artwork, league.WorldCupRewards(selection)?.Icon);
            var ranks = edition.GetGroupStandings(group);
            int size = count == 0 ? definition.PoolSize(0) : ranks.Count;
            for (int i = 0; i < standings.Length; i++)
            {
                var row = standings[i];
                row.gameObject.SetActive(i < size);
                if (i >= size) continue;
                var entry = i < ranks.Count ? ranks[i] : default;
                var team = i < ranks.Count ? teams[entry.TeamId] : null;
                row.Find("Rank").GetComponent<Text>().text = (i + 1).ToString();
                row.Find("IsPlayer").gameObject.SetActive(team?.Id == league.PlayerTeam.Id);
                row.Find("No").gameObject.SetActive(team == null);
                row.Find("No").GetComponent<Text>().text = Localize("待定", "TBD");
                ShowTeam(row.Find("ClubIcon"), team);
                row.Find("Record").GetComponent<Text>().text = team == null ? "–" : entry.Played.ToString();
                row.Find("Point").GetComponent<Text>().text = team == null ? "–" : entry.Points.ToString();
            }

            var fixtures = edition.KnockoutMatches;
            var scores = edition.SettledAiMatches.ToDictionary(result => result.Fixture.MatchId);
            for (int i = 0; i < knockoutMatches.Length; i++)
            {
                bool announced = fixtures.Count > 0;
                var row = knockoutMatches[i];
                bool visible = i < (announced ? fixtures.Count : definition.KnockoutDates.Count);
                row.gameObject.SetActive(visible);
                if (!visible) continue;
                var match = announced ? fixtures[i] : default;
                var first = announced ? teams[match.FirstTeamId] : null;
                var second = announced ? teams[match.SecondTeamId] : null;
                ShowTeam(row.Find("Club1Icon"), first);
                ShowTeam(row.Find("Club2Icon"), second);
                bool ours = first?.Id == league.PlayerTeam.Id || second?.Id == league.PlayerTeam.Id;
                row.Find("Kuang").gameObject.SetActive(ours);
                row.Find("Image").GetComponent<Image>().color = ours
                    ? new Color32(105, 159, 171, 78) : new Color32(78, 105, 127, 64);
                row.Find("Time").GetComponent<Text>().text = FormatShortDate(announced ? match.Date : definition.KnockoutDates[i], true);
                var score = Place(row, "Score", 220, announced ? 80 : 412).GetComponent<Text>();
                score.text = announced ? GetMatchScore(match, scores.GetValueOrDefault(match.Id)) :
                    Localize("等待晋级队伍", "Awaiting teams");
            }
        }

        private void ShowTeam(Transform icon, LegacyOpeningLeague.LeagueTeam team)
        {
            icon.gameObject.SetActive(team != null);
            var name = icon.Find("name").GetComponent<Text>();
            var link = name.GetComponent<Button>();
            if (link != null) link.onClick.RemoveAllListeners();
            if (team == null)
            {
                name.text = "";
                return;
            }
            LegacyClubBadgeView.BindOriginal(icon).ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
            if (link == null) link = name.gameObject.AddComponent<Button>();
            name.raycastTarget = true;
            link.targetGraphic = name;
            link.onClick.AddListener(() =>
            {
                if (closeTeam != null || !link.isActiveAndEnabled || !link.IsInteractable()) return;
                LegacyTitleSettingsView.PlayClick();
                // A past score still links to today's team, just like UIClubIcon in the draw.
                closeTeam = LegacyOpeningCupView.OpenClubLink(link, root.parent, "World Cup Team", league,
                    currentDate, team.Id, null, () => closeTeam = null);
                if (closeTeam == null) status.text = Localize("该战队当前未注册。", "This team is not currently registered.");
            });
        }

        private string GetMatchScore(LegacyOpeningWorldCup.Match match, LegacyOpeningAiMatchResult played)
        {
            if (played != null)
            {
                int wins = match.BestOf / 2 + 1;
                return played.WinnerSide == 0 ? FormattableString.Invariant($"{wins} - {played.LosingWins}") :
                    FormattableString.Invariant($"{played.LosingWins} - {wins}");
            }

            int seasonId = match.Date.Year * 1000000 + selection;
            if ((match.FirstTeamId == league.PlayerTeam.Id || match.SecondTeamId == league.PlayerTeam.Id) &&
                league.FindScheduledPlayerFixture(match.Date, seasonId, match.Id) is { } playerMatch &&
                (IsFps ? league.GetFpsGames(playerMatch).Count > 0 : league.GetLatestMobaGame(playerMatch) != null))
            {
                var (player, opponent) = IsFps ? league.GetFpsSeriesScore(playerMatch) : league.GetMobaSeriesScore(playerMatch);
                return league.WorldCupPlayerOnOriginalFirst(playerMatch) ? FormattableString.Invariant($"{player} - {opponent}") :
                    FormattableString.Invariant($"{opponent} - {player}");
            }
            return Localize("待赛", "Upcoming");
        }
    }
}
