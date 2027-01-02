using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningFpsPresentation;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;

namespace ESportsClub.Club
{
    // UIPerGame/CupView is the original shared MOBA and FPS page, including between games.
    internal sealed class LegacyOpeningFpsCupView
    {
        private readonly LegacyOpeningLeague league;
        private readonly Fixture fixture;
        private readonly Action details;
        private readonly Action sponsors;
        private readonly RectTransform[] cards = new RectTransform[LegacyOpeningCupSponsors.SlotCount];
        private Transform section;
        internal GameObject Root { get; private set; }
        internal Action ReleaseClubLinks { get; private set; }

        internal LegacyOpeningFpsCupView(LegacyOpeningLeague league, Fixture fixture, Action sponsors, Action details)
        {
            this.league = league;
            this.fixture = fixture;
            this.sponsors = sponsors;
            this.details = details;
        }

        internal void OpenSponsors() => sponsors();
        internal void OpenDetails() => details();

        internal void Bind(Transform parent, Action changed, Action<LegacyOpeningFpsMatchResult> review)
        {
            BindPage(parent, changed, false);
            var games = league.GetFpsGames(fixture);
            BindRecords(games, league.GetFpsSeriesScore(fixture),
                games.Count == 0 ? Localize("本场战绩 · 尚未开赛", "Series · No maps played")
                    : Localize("本场战绩 · 点击查看战报", "Series · Select a map to view its report"),
                game => ($"Cup Map {game.GameNumber}", game.GameNumber, game.WinnerTeamId,
                    $"{LegacyOpeningFpsResearch.MapName(game.MapId)}\n{game.PlayerRounds} : {game.OpponentRounds}"),
                (game, _) => review(game), changed);
        }

        internal void BindMoba(Transform parent, Action changed, Action<LegacyOpeningMobaResult, Button> review)
        {
            BindPage(parent, changed, true);
            var games = league.GetMobaGames(fixture);
            BindRecords(games, league.GetMobaSeriesScore(fixture),
                games.Count == 0 ? Localize("本场战绩 · 尚未开赛", "Series · No games played")
                    : Localize("本场战绩 · 点击查看战报", "Series · Select a game to view its report"),
                game => ($"Cup Game {game.GameNumber}", game.GameNumber, game.WinnerTeamId,
                    Localize("击杀", "Kills") + $"\n{game.Player.Kills} : {game.Opponent.Kills}"), review, changed);
        }

        private void BindPage(Transform parent, Action changed, bool moba)
        {
            Root = Load("fps_pregame_cup", parent);
            Root.name = moba ? "MOBA Cup" : "FPS Cup";
            LegacyOpeningBusinessView.PrepareCards(Root.transform);
            section = Root.transform.Find("SponsorInfo");
            var heading = Label(section, "Title");
            // UIPerGame keeps the help icon above the lock cover even after the first match.
            var tip = section.Find("Tip").gameObject.AddComponent<Button>();
            tip.name = "Cup Sponsor Help";
            tip.targetGraphic = tip.GetComponent<Image>();
            LegacyOpeningClubTip.Bind(tip, (RectTransform)Root.transform, heading.font, "Match Cup Sponsor")
                .SetText(Localize("选择杯赛赞助", "Cup Sponsorship"),
                    Localize("杯赛赞助选择在杯赛第一场比赛开始前进行，杯赛过程中是无法选择的。",
                        "Choose a sponsor before your first cup match. Your choice is locked once the match starts."));
            // Keep the contract entry reachable when previewing a future match without a start button.
            tip.onClick.AddListener(OpenSponsors);
            heading.rectTransform.sizeDelta = new Vector2(790, 46);
            heading.rectTransform.anchoredPosition = new Vector2(-113, 128);
            var terms = UnityEngine.Object.Instantiate(Root.transform.Find("CupInfo/BtnDetail"), section, false);
            terms.name = moba ? "Open Match Cup Sponsors" : "Cup Sponsor Terms";
            var bounds = (RectTransform)terms;
            bounds.anchoredPosition = new Vector2(383, 128);
            bounds.sizeDelta = new Vector2(158, 30);
            var caption = Label(terms, "Text");
            caption.rectTransform.sizeDelta = bounds.sizeDelta;
            FitCaption(caption, Localize("杯赛赞助", "Cup sponsors"), 18);
            terms.GetComponent<Button>().onClick.AddListener(OpenSponsors);
            BindEdition();
            for (int i = 0; i < cards.Length; i++)
            {
                int slot = i;
                var card = cards[i] = (RectTransform)section.Find($"Sponsor{i + 1}");
                var button = card.Find("BtnSelect").GetComponent<Button>();
                button.onClick.AddListener(() =>
                {
                    if (!card.gameObject.activeInHierarchy || !button.IsInteractable())
                        return;
                    var state = league.CupSponsors;
                    if (!state.TrySelect(fixture, state.Selected(fixture) == slot ? -1 : slot))
                        return;
                    RefreshSponsors();
                    changed?.Invoke();
                });
                var action = UnityEngine.Object.Instantiate(heading, button.transform, false);
                action.name = "Action";
                action.rectTransform.anchorMin = action.rectTransform.anchorMax = action.rectTransform.pivot = Vector2.one * .5f;
                action.rectTransform.sizeDelta = new Vector2(74, 34);
                action.rectTransform.anchoredPosition = new Vector2(0, 63);
                action.raycastTarget = false;
            }
            RefreshSponsors();
        }

        private void BindEdition()
        {
            var info = Root.transform.Find("CupInfo");
            var labels = league.GetCupMatchLabels(fixture);
            var (start, end, rewards) = league.GetCupPreview(fixture);
            Label(info, "CupName").text = labels.Name;
            Label(info, "Round").text = labels.Round;
            Label(info, "CupTime").text = $"{FormatDate(start)} – {FormatDate(end)}";
            string icon = rewards?.Icon;
            var logo = info.GetComponent<Image>();
            logo.sprite = Resources.Load<Sprite>("UI/cuplogo/" + icon);
            logo.enabled = logo.sprite != null;
            var backdrop = Root.transform.Find("CupBg").GetComponent<Image>();
            int suffix = icon?.IndexOf("bg_", StringComparison.Ordinal) ?? -1;
            if (suffix >= 0)
                backdrop.sprite = Resources.LoadAll<Sprite>("UI/cuplogoBg")
                    .FirstOrDefault(sprite => sprite.name == "cup_" + icon.Substring(suffix));
            backdrop.enabled = backdrop.sprite != null;
            // The light event ribbons otherwise erase white edition names and prize amounts.
            backdrop.color = new Color32(142, 155, 177, 255);
            Label(info, "BtnDetail/Text").text = Localize("赛事详情", "Cup details");
            info.Find("BtnDetail").GetComponent<Button>().onClick.AddListener(OpenDetails);

            var prizes = info.Find("Bonus");
            prizes.gameObject.SetActive(rewards != null);
            if (rewards == null)
                return;
            void Rank(int rank, string prefix, string title)
            {
                var row = prizes.Find($"Rank{rank}");
                long amount = rewards.Prize(rank);
                row.gameObject.SetActive(amount > 0);
                Label(row, prefix + "Text").text = title;
                Label(row, prefix + "Bonus").text = FormatMoney(amount);
            }
            Rank(1, "First", Localize("冠军", "1st"));
            Rank(2, "Second", Localize("亚军", "2nd"));
            Rank(3, "Third", rewards.Prize(4) > 0 ? Localize("3–4 名", "3rd–4th") : Localize("季军", "3rd"));
        }

        internal void RefreshSponsors()
        {
            if (section == null)
                return;
            var state = league.CupSponsors;
            bool editable = state.CanSelect(fixture);
            int selected = state.Selected(fixture);
            int tier = state.CupTier(fixture);
            int count = 0;
            string summary = Localize("未选用", "None selected");
            for (int slot = 0; slot < cards.Length; slot++)
            {
                var card = cards[slot];
                var contract = state.Active(slot);
                card.gameObject.SetActive(contract.Offer != null);
                if (contract.Offer == null)
                    continue;
                card.anchoredPosition = new Vector2(0, count++ == 0 ? 44.7f : -133);
                bool active = selected == slot;
                if (active)
                {
                    var (rank, cash) = state.Terms(contract.Offer, fixture);
                    string target = rank > 0 && cash > 0
                        ? $"{LegacyOpeningBusinessView.Target(rank)} · {FormatMoney(cash)}"
                        : Localize("本届无赞助奖金", "No bonus for this cup");
                    summary = $"{contract.Offer.DisplayName} · {target}";
                }
                var item = card.Find("item");
                LegacyOpeningBusinessView.BindCupCard(item, contract.Offer, contract.Remaining, true, active, tier);
                item.GetComponent<Image>().color = active ? new Color32(39, 63, 84, 255) : new Color32(41, 50, 70, 255);
                var button = card.Find("BtnSelect").GetComponent<Button>();
                button.interactable = editable;
                button.GetComponent<Image>().color = active ? new Color32(30, 52, 71, 255) : new Color32(36, 43, 61, 255);
                button.transform.Find("Image").gameObject.SetActive(active);
                card.Find("Lock").gameObject.SetActive(!editable);
                FitCaption(Label(button.transform, "Action"), editable
                    ? active ? Localize("取消", "Deselect") : Localize("选用", "Use")
                    : active ? Localize("已选用", "Selected") : Localize("锁定", "Locked"), 18);
            }
            section.Find("Cover").gameObject.SetActive(!editable);
            var empty = Label(section, "Noavaliablesponsor");
            empty.gameObject.SetActive(count == 0);
            empty.text = editable ? Localize("暂无合同，点击「杯赛赞助」查看报价。", "No contracts. Open Cup sponsors to see offers.")
                : Localize("本届未选用赞助商。", "No sponsor for this cup.");
            Label(section, "Title").text = editable ? Localize($"本届赞助 · {summary}", $"Cup sponsor · {summary}")
                : Localize($"本届赞助已锁定 · {summary}", $"Cup sponsor locked · {summary}");
        }

        private void BindRecords<T>(IReadOnlyList<T> games, (int first, int second) score,
            string title, Func<T, (string name, int number, int winner, string caption)> describe, Action<T, Button> review,
            Action changed)
        {
            var records = Root.transform.Find("RecordInfo");
            var (first, second) = score;
            Label(records, "Title").text = title;
            Label(records, "Score").text = $"{first} - {second}";
            var list = records.Find("Scroll View").GetComponent<ScrollRect>();
            var template = (RectTransform)records.Find("Item");
            float height = template.rect.height;
            list.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height * games.Count);
            for (int i = 0; i < games.Count; i++)
            {
                var game = games[i];
                var row = UnityEngine.Object.Instantiate(template, list.content, false);
                var entry = describe(game);
                row.name = entry.name;
                row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                row.anchoredPosition = new Vector2(0, -height * i);
                Label(row, "Index").text = entry.number.ToString();
                FitCaption(Label(row, "Text"), entry.caption, 19);
                ((RectTransform)row.Find("Text")).sizeDelta = new Vector2(166, 53);
                for (int side = 1; side <= 2; side++)
                {
                    var team = league.GetMatchTeam(side == 1 ? fixture.Team1Id : fixture.Team2Id);
                    LegacyClubBadgeView.BindOriginal(row.Find($"Team{side}"))
                        .ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
                    var win = Label(row, $"Team{side}Win");
                    win.text = Localize("胜", "WIN");
                    win.gameObject.SetActive(entry.winner == (side == 1 ? fixture.Team1Id : fixture.Team2Id));
                }
                var background = row.gameObject.AddComponent<Image>();
                background.color = new Color(1, 1, 1, .04f);
                var button = row.gameObject.AddComponent<Button>();
                button.targetGraphic = background;
                button.onClick.AddListener(() => review(game, button));
                row.gameObject.SetActive(true);
                var firstName = Label(row, "Team1/name");
                ReleaseClubLinks += BindPregameClubs(Root.transform.parent, firstName, Label(row, "Team2/name"),
                    firstName.font, league, fixture, fixture.Date, changed);
            }
        }
    }
}
