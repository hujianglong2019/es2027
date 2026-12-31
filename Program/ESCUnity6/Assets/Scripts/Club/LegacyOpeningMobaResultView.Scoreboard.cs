using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningMobaResultView
    {
        private static Text Field(Transform panel, string path) => panel.Find(path).GetComponent<Text>();

        private Transform PrepareScoreboard(RectTransform content, Font font)
        {
            var prefab = Resources.Load<GameObject>("UI/Club/moba_scoreboard");
            var board = (RectTransform)UnityEngine.Object.Instantiate(prefab, content, false).transform;
            board.name = "MOBA Scoreboard";
            board.anchorMin = Vector2.zero;
            board.anchorMax = Vector2.one;
            board.offsetMin = board.offsetMax = Vector2.zero;
            board.localScale = Vector3.one;
            foreach (var image in board.GetComponentsInChildren<Image>(true))
                image.raycastTarget = false;
            foreach (var text in board.GetComponentsInChildren<Text>(true))
            {
                text.font = font;
                text.supportRichText = false;
                text.raycastTarget = false;
                text.resizeTextMinSize = 12;
                text.resizeTextMaxSize = Mathf.Max(18, text.fontSize);
                text.resizeTextForBestFit = true;
                text.verticalOverflow = VerticalWrapMode.Truncate;
            }

            var common = board.Find("Common");
            var statistics = common.Find("Statistics");
            for (int side = 0; side < 2; side++)
            {
                var name = Field(board, $"GameScoreBoard/clubicon{side + 1}/name");
                name.alignment = side == 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
                name.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 48);
                name.resizeTextMaxSize = name.fontSize = 31;
                Field(statistics, $"clubicon{side + 1}/name").alignment = TextAnchor.MiddleLeft;
                // Share the gap before the hero column with long nicknames. The title starts 3.5 units
                // to the right of each row in the original prefab. Leave a gutter between K/D/A headings.
                var team = statistics.Find($"team{side + 1}");
                Position(team.Find("title"), -3.5f, "Kill", "Death", "A");
                for (int slot = 0; slot < LegacyOpeningMobaTactics.StarterCount; slot++)
                {
                    var row = team.Find($"player{slot + 1}");
                    Position(row, 0, "k", "d", "a");
                    var player = Field(row, "name");
                    player.alignment = TextAnchor.MiddleLeft;
                    player.rectTransform.offsetMax += Vector2.right * 40;
                    BindPlayer(player, side, slot);
                }
            }

            static void Position(Transform row, float offset, params string[] columns)
            {
                for (int i = 0; i < columns.Length; i++)
                {
                    var cell = Field(row, columns[i]).rectTransform;
                    cell.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 46);
                    cell.anchoredPosition = new Vector2(238 + i * 51 + offset, cell.anchoredPosition.y);
                }
            }

            var mvp = common.Find("MVP");
            var button = mvp.gameObject.AddComponent<Button>();
            button.targetGraphic = mvp.GetComponent<Image>();
            button.targetGraphic.raycastTarget = true;
            button.onClick.AddListener(() =>
            {
                var game = games[selectedGame];
                OpenPlayer(game.WinnerSide, game.Statistics.MvpSlot(game.WinnerSide), button);
            });
            // The visible nickname belongs to the portrait. The separate id label is disabled in this prefab.
            var nickname = Field(mvp, "Head/name");
            nickname.gameObject.SetActive(true);
            nickname.alignment = TextAnchor.MiddleLeft;
            mvp.Find("Head/id").gameObject.SetActive(false);
            mvp.Find("id/nickName").gameObject.SetActive(false);
            foreach (Transform badge in mvp.Find("Position/Position"))
                badge.gameObject.SetActive(badge.name == "Position1");
            board.gameObject.SetActive(true);
            return board;
        }

        private void ShowScoreboard(LegacyOpeningMobaResult result)
        {
            var common = tables.transform;
            var header = common.parent.Find("GameScoreBoard");
            var fixture = result.Fixture;
            header.Find("ResultWin").gameObject.SetActive(result.WinnerSide == 0);
            header.Find("ResultLose").gameObject.SetActive(result.WinnerSide != 0);
            for (int side = 0; side < 2; side++)
            {
                var club = result.Club(league, side);
                LegacyClubBadgeView.BindOriginal(header.Find($"clubicon{side + 1}"))
                    .ShowNamedBadge(club.name, club.badge, league.IdentityEditConfig.Colors);
            }

            if (result.Statistics == null)
                return;
            var stats = common.Find("Statistics");
            Field(stats, "dk/MVP").text = Localize("统计", "Statistics");
            ShowPerformance(result, stats);
            ShowWinningPlayer(common, result);
            ShowCompetition(common, fixture);
        }

        private LegacyOpeningLeague.LeagueMember ShowAppearance(Transform head, LegacyOpeningMobaResult result,
            LegacyOpeningMobaResult.PlayerStatistics player, int side, int slot)
        {
            var club = league.GetMatchTeam(side == 0 ? result.Fixture.Team1Id : result.Fixture.Team2Id);
            var member = player.MemberId > 0 ? club.Members?.FirstOrDefault(p => p.Id == player.MemberId) : null;
            // A player can move or change appearance. Prefer the starter captured for this game.
            var input = result.CanReplay ? result.Replay.CreateInput(result) : null;
            var starter = (side == 0 ? input?.Player : input?.Opponent)?.Starters[slot];
            string figure = starter?.Figure ?? member?.Draft.PlayerIdentity.Figure;
            string custom = starter?.CustomFigure ?? member?.Draft.PlayerIdentity.CustomFigure;
            var portrait = head.GetComponent<Image>();
            if (string.IsNullOrEmpty(figure) && string.IsNullOrEmpty(custom))
            {
                // A reused card may also have the two eye layers created by LegacyRosterFaceView.
                foreach (string part in new[] { "head", "hair", "glass", "bread", "Eyebrow", "Eyes" })
                    head.Find(part)?.gameObject.SetActive(false);
                var hero = league.DevelopmentRules.GetChampion(player.HeroId);
                portrait.sprite = LegacyRosterPortraits.ResolveHero(hero.Image);
                portrait.preserveAspect = true;
                portrait.color = Color.white;
                return member;
            }

            if (head.Find("head") == null)
            {
                // The compact cards use the original MVP face layers, fitted to their smaller bounds.
                var source = tables.transform.Find("MVP/Head");
                foreach (string part in new[] { "head", "bread", "hair", "glass" })
                {
                    var image = UnityEngine.Object.Instantiate(source.Find(part).GetComponent<Image>(), head, false);
                    image.name = part;
                    image.preserveAspect = true;
                    image.raycastTarget = false;
                    var rect = image.rectTransform;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = rect.offsetMax = Vector2.zero;
                }
            }
            portrait.sprite = null;
            portrait.color = new Color(1, 1, 1, .06f);
            LegacyRosterFaceView.Bind(head).Show(figure, custom ?? "");
            return member;
        }

        private void ShowWinningPlayer(Transform common, LegacyOpeningMobaResult result)
        {
            int side = result.WinnerSide;
            int slot = result.Statistics.MvpSlot(side);
            var player = (side == 0 ? result.Statistics.Player : result.Statistics.Opponent)[slot];
            var mvp = common.Find("MVP");
            var member = ShowAppearance(mvp.Find("Head"), result, player, side, slot);
            string lane = LegacyMobaEnglish.LaneNames(PositionNames)[slot];
            Field(mvp, "dk/MVP").text = Localize("最有价值选手", "MVP");
            Field(mvp, "Head/name").text = string.IsNullOrWhiteSpace(player.Nickname) ? lane : player.Nickname;
            Field(mvp, "Position/Position/Position1/Text").text = lane;
            Field(mvp, "start/Text").text = Localize("首发", "Starter");

            var flag = mvp.Find("nation/img_nation").GetComponent<Image>();
            flag.gameObject.SetActive(member != null);
            if (member != null)
            {
                var person = member.Draft.PlayerIdentity;
                LegacyRosterPortraits.ShowNationFlag(flag, person.Nation);
                Field(flag.transform, "nationName").text = LegacyRegionLabels.Origin(
                    league.IdentityEditConfig.DisplayNation(person.Nation, person.Nation), person.Nation, person.Region);
            }

            var kda = common.Find("MvpKDA");
            void Line(string key, string label, string value)
            {
                Field(kda, key).text = label;
                Field(kda, key + "/Value").text = value;
            }
            Line("Kill", Localize("击杀", "Kills"), player.Kills.ToString("0.0", CultureInfo.InvariantCulture));
            Line("Assist", Localize("助攻", "Assists"), player.Assists.ToString("0.0", CultureInfo.InvariantCulture));
            Line("Death", Localize("死亡", "Deaths"), player.Deaths.ToString("0.0", CultureInfo.InvariantCulture));
            Line("Rating", Localize("评分", "Rating"), player.Rating.ToString("0.00", CultureInfo.InvariantCulture));
        }

        private void ShowCompetition(Transform common, LegacyOpeningLeague.PlayerFixture fixture)
        {
            var cup = common.Find("CupDetail");
            var division = common.Find("LeagueDetail");
            var friendly = common.Find("FriendlyDetail");
            cup.gameObject.SetActive(fixture.IsCup);
            division.gameObject.SetActive(!fixture.IsCup && !fixture.IsFriendly);
            friendly.gameObject.SetActive(fixture.IsFriendly);

            void Line(Transform panel, string key, string caption, string value)
            {
                Field(panel, key).text = caption;
                Field(panel, key + "/Value").text = value;
            }
            void Event(Transform panel, Sprite art, string title, string name, int teams, long? pool)
            {
                var logo = panel.Find("dk2/leagueIcon").GetComponent<Image>();
                logo.sprite = art;
                logo.preserveAspect = true;
                logo.enabled = art != null;
                Field(logo.transform, title).text = name;
                Line(panel, "Team", Localize("参赛队伍数量", "Teams"), teams > 0 ? teams.ToString(CultureInfo.InvariantCulture) : "—");
                Line(panel, "Pool", Localize("奖金", "Prize pool"), pool.HasValue ? FormatMoney(pool.Value) : "—");
            }

            if (fixture.IsCup)
            {
                var edition = fixture.IsWorldCup ? null :
                    league.GetOpeningCupEdition(fixture.CompetitionId, fixture.SeasonId / 1000000);
                var reward = fixture.IsWorldCup ? league.WorldCupRewards(fixture.CompetitionId) : edition.Rewards;
                var art = string.IsNullOrEmpty(reward?.Icon) ? null : Resources.Load<Sprite>("UI/cuplogo/" + reward.Icon);
                Event(cup, art, "Text", league.GetCupMatchLabels(fixture).Name, edition?.DrawSize ?? reward?.Entrants ?? 0, reward?.TotalPrize);
                Line(cup, "Region", Localize("杯赛等级", "Cup tier"),
                    LegacyOpeningCupView.TierName(fixture.IsWorldCup ? "WORLD" : edition.Definition.Tier));
            }
            else if (fixture.IsFriendly)
            {
                Field(friendly, "dk2/Text").text = Localize("友谊赛", "Friendly");
                Line(friendly, "Team", Localize("对手", "Opponent"), teamNames[1].text);
            }
            else
            {
                var option = league.LeagueOptions.FirstOrDefault(o => o.Id == fixture.CompetitionId);
                var icon = option == null ? null : Resources.LoadAll<Sprite>("UI/league_logos")
                    .FirstOrDefault(sprite => sprite.name == option.Icon);
                Event(division, icon, "name", option?.DisplayName ?? (fixture.IsPromotionPlayoff
                    ? fixture.PlayoffName : Localize("联赛", "League")), option?.ClubCount ?? 0, option?.TotalPrize);
            }
        }
    }
}
