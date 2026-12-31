using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Fixture = ESportsClub.Club.LegacyOpeningLeague.PlayerFixture;
using Development = ESportsClub.Club.LegacyOpeningMatchDevelopment;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        // UIEmailContentGameResult uses the live Email_Content child, not the loose prefab of the same name.
        private readonly List<RectTransform> receiptRows = new();
        private static readonly Color32 ReceiptGain = new(167, 236, 104, 255);
        private static readonly Color32 ReceiptLoss = new(229, 86, 87, 255);

        private static void ReceiptRect(Transform node, float x, float y, float width, float height)
        {
            var rect = (RectTransform)node;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private RectTransform ReceiptRow(Transform template, Transform parent, string name, float y, float height = 40)
        {
            var row = (RectTransform)Instantiate(template, parent, false);
            row.name = name;
            ReceiptRect(row, 0, y, 1030, height);
            receiptRows.Add(row);
            row.gameObject.SetActive(true);
            return row;
        }

        private static Text ReceiptText(Transform row, string path, string caption, float left, float width,
            TextAnchor alignment = TextAnchor.MiddleLeft, float height = 40)
        {
            var label = ClubLetterText(row, path, caption, 12);
            ReceiptRect(label.transform, left, 0, width, height);
            label.alignment = alignment;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.raycastTarget = false;
            return label;
        }

        internal event Action<LegacyOpeningLeague.LeagueMember> MatchParticipantRequested;
        private readonly Dictionary<int, Action> receiptLinks = new();
        private LegacyOpeningTrainingSidebar matchSidebar;

        private void CloseMatchParticipant()
        {
            if (matchSidebar == null) return;
            matchSidebar.ClosePool();
            matchSidebar.Show(league, currentDate, null);
        }

        private Action MatchParticipantLink(int id)
        {
            // A substitute may have played only one map. Resolve the recorded ID, never a lineup slot or nickname.
            var (club, member) = league.CurrentMatchParticipant(league.MatchMail.FindFixture(shownMatchMail), id, currentDate);
            if (member == null)
            {
                var retired = league.RetiredPlayers.FirstOrDefault(item => item.Member.Id == id && item.Day <= currentDate.Date);
                return retired == null ? null : () => RetiredProfileRequested?.Invoke(retired);
            }
            if (club != league.PlayerTeam)
                return () => MatchParticipantRequested?.Invoke(member);
            return () =>
            {
                matchSidebar ??= CreateMailSidebar("Match", () => MatchMailChanged?.Invoke());
                matchSidebar.Show(league, currentDate, member);
            };
        }

        private void BindReceiptPlayer(Text label, int id)
        {
            label.supportRichText = false;
            if (!receiptLinks.TryGetValue(id, out var open))
                receiptLinks[id] = open = MatchParticipantLink(id);

            // FansChange reuses its text rows when a different result is opened.
            var button = label.GetComponent<Button>() ?? label.gameObject.AddComponent<Button>();
            button.onClick.RemoveAllListeners();
            button.targetGraphic = label;
            button.enabled = label.raycastTarget = open != null;
            if (open == null) return;
            var colors = button.colors;
            colors.highlightedColor = new Color32(136, 224, 255, 255);
            button.colors = colors;
            button.onClick.AddListener(() => open());
        }

        private void ShowReceipt(Fixture match, int games)
        {
            receiptLinks.Clear();
            foreach (var row in receiptRows)
            {
                row.gameObject.SetActive(false);
                row.name = "Retired Receipt Row";
                Destroy(row.gameObject);
            }
            receiptRows.Clear();
            var parts = new List<(RectTransform Panel, RectTransform Body, float Height)>();
            void Arrange()
            {
                float top = 0;
                foreach (var part in parts)
                {
                    float height = 36 + (part.Body.gameObject.activeSelf ? part.Height : 0);
                    ReceiptRect(part.Panel, 0, top, 1030, height);
                    top += height + 5;
                }
                ResizeMatchMailScroll(top);
            }

            void Add(string name, string heading, float height)
            {
                var panel = (RectTransform)matchMailResult.Find(name);
                panel.gameObject.SetActive(height > 0);
                if (height <= 0) return;
                var title = panel.GetChild(0);
                var body = (RectTransform)panel.GetChild(1);
                ClubLetterText(title, "Text", heading);
                var toggle = title.Find("Button").GetComponent<Button>();
                toggle.onClick.RemoveAllListeners();
                toggle.onClick.AddListener(() =>
                {
                    body.gameObject.SetActive(!body.gameObject.activeSelf);
                    toggle.transform.localEulerAngles = Vector3.forward * (body.gameObject.activeSelf ? 0 : 180);
                    Arrange();
                });
                toggle.transform.localEulerAngles = Vector3.zero;
                body.gameObject.SetActive(true);
                ReceiptRect(body, 0, 36, 1030, height);
                parts.Add((panel, body, height));
            }

            Add("GameResult", Localize("比赛结果", "Result"), games * 42 + Math.Max(0, games - 1) * 5);
            var players = ReceiptPlayers(match);
            var growth = players.Where(p => p.Games.Count != 0).ToArray();
            Add("Endurance", Localize("耐力消耗", "Stamina used"), 40 * growth.Length);
            Add("Exp", Localize("比赛经验成长", "Match experience"), 40 * growth.Length);
            ShowMatchGrowth(growth);
            bool fps = league.GameType == LegacyOpeningConfig.Game.FPS;
            string knowledgeTitle = Localize("个人理解增长", "Individual knowledge gained");
            if (!fps)
            {
                knowledgeTitle = Localize("英雄理解增长", "Hero knowledge gained");
                int recorded = league.GetMobaGames(match).Count(game => game.Development.Any(d => d.ExperienceLimit > 0));
                if (recorded != games)
                    knowledgeTitle += Localize($" · 已记录 {recorded}/{games} 局", $" · {recorded} of {games} games recorded");
            }
            Add("SkillItem", knowledgeTitle, 60 * players.Length);
            ShowMatchKnowledge(players, fps);
            var morale = fps ? league.GetFpsMatchResult(match)?.MatchMorale : league.GetMobaResult(match)?.MatchMorale;
            bool mood = morale is { Length: > 0 } && morale[0].hasMood;
            Add("Morale", Localize("基础士气变化（已结算）", "Base morale changes (applied)") +
                (mood ? Localize(" · 赛后情绪", " · Post-match mood") : ""), 40 * (morale?.Length ?? 0));
            if (morale is { Length: > 0 })
                ShowReceiptMood(players, morale, fps);
            int followers = shownMatchMail.followers?.Length ?? 0;
            Add("FansChange", "", 40 * followers);
            if (followers > 0)
                ShowMatchFollowers();
            var bill = shownMatchMail.finance;
            Add("Credit", Localize("信用币", "Credits"), bill == null ? 0 : 60);
            if (bill != null)
                ClubLetterText(matchMailResult, "Credit/Content/Text", "× " + bill.credit);
            Add("Account", Localize("比赛收支", "Match finances") +
                (bill is { hasMobaBonuses: true } or { hasFpsBonuses: true }
                    ? Localize(" · 出场选手胜场奖金（每人一次）", " · One win bonus per participant") : ""),
                bill == null ? 0 : ShowReceiptPayment(match, bill));
            Arrange();
        }

        private sealed class ReceiptPlayer
        {
            internal int Id, First;
            internal string Name;
            internal readonly List<Development> Games = new();
            internal readonly Dictionary<int, int> Knowledge = new();
            internal bool HasKnowledge;
        }

        private ReceiptPlayer[] ReceiptPlayers(Fixture match)
        {
            // A name, rating and skill gain belong to the lineup recorded at the time, including substitutes.
            var entries = new List<ReceiptPlayer>();
            void Record(int number, int id, string nickname, int hero, IReadOnlyList<Development> changes)
            {
                var entry = entries.Find(p => p.Id == id);
                if (entry == null)
                    entries.Add(entry = new ReceiptPlayer { Id = id, Name = nickname, First = number });
                foreach (var change in changes)
                {
                    if (change.MemberId != id) continue;
                    entry.Games.Add(change);
                    if (hero <= 0 || change.ExperienceLimit == 0) continue;
                    entry.HasKnowledge = true;
                    Add(hero, change.HeroGain);
                    Add(change.RoleTarget, change.RoleGain);
                }

                void Add(int target, int count)
                {
                    if (count > 0)
                        entry.Knowledge[target] = entry.Knowledge.GetValueOrDefault(target) + count;
                }
            }

            if (league.GameType == LegacyOpeningConfig.Game.FPS)
            {
                foreach (var game in league.GetFpsGames(match))
                    if (game.Statistics != null)
                        foreach (var line in game.Statistics.Players.Where(p => p.Side == 0))
                            Record(game.GameNumber, line.MemberId, line.Nickname, 0, game.Development);
            }
            else
            {
                foreach (var game in league.GetMobaGames(match))
                    if (game.Statistics != null)
                        foreach (var line in game.Statistics.Player)
                            Record(game.GameNumber, line.MemberId, line.Nickname, line.HeroId, game.Development);
            }
            return entries.ToArray();
        }

        private void ShowMatchGrowth(ReceiptPlayer[] players)
        {
            var stamina = matchMailResult.Find("Endurance/Mask0");
            var xp = matchMailResult.Find("Exp/Mask0");
            foreach (var block in new[] { stamina, xp })
                foreach (Transform template in block)
                    template.gameObject.SetActive(false);
            for (int i = 0; i < players.Length; i++)
            {
                var player = players[i];
                var first = player.Games[0];
                var last = player.Games[^1];
                var cost = ReceiptRow(stamina.Find("Item"), stamina, "Match Stamina " + player.Id, 40 * i);
                BindReceiptPlayer(ReceiptText(cost, "name (1)", player.Name, 51, 315), player.Id);
                var amount = Instantiate(cost.Find("name (1)"), cost, false);
                amount.name = "Change";
                ReceiptText(cost, "Change", $"{first.EnduranceBefore} → {last.EnduranceAfter}", 374, 185,
                    TextAnchor.MiddleRight);
                var energy = cost.Find("UISizeBar");
                energy.gameObject.SetActive(last.EnduranceLimit > 0);
                cost.Find("Icon").gameObject.SetActive(last.EnduranceLimit > 0);
                if (last.EnduranceLimit > 0)
                {
                    int cells = Math.Min(30, last.EnduranceLimit);
                    float scale = cells / (float)last.EnduranceLimit;
                    LegacyRosterExperienceBar.BindOriginal(energy).Show(first.EnduranceBefore * scale, cells);
                    int index = 0;
                    foreach (Transform cell in energy.Find("UIbarFront"))
                        cell.GetComponent<Image>().color = index++ < last.EnduranceAfter * scale ? ReceiptGain : ReceiptLoss;
                }

                var exp = ReceiptRow(xp.Find("Item"), xp, "Match XP " + player.Id, 40 * i);
                BindReceiptPlayer(ReceiptText(exp, "name", player.Name, 51, 315), player.Id);
                ReceiptText(exp, "tip", FormattableString.Invariant($"{first.ExperienceBefore:0.##} → {last.ExperienceAfter:0.##}"),
                    374, 185, TextAnchor.MiddleRight);
                var bar = exp.Find("UISizeBar");
                bar.gameObject.SetActive(last.ExperienceLimit > 0);
                if (last.ExperienceLimit > 0)
                {
                    ClubLetterText(bar, "expBar", Localize("经验", "XP"));
                    int cells = Math.Min(30, last.ExperienceLimit);
                    float scale = cells / (float)last.ExperienceLimit;
                    LegacyRosterExperienceBar.BindOriginal(bar).ShowGain(last.ExperienceAfter * scale,
                        cells, (last.ExperienceAfter - first.ExperienceBefore) * scale);
                }
            }
        }

        private void ShowMatchKnowledge(ReceiptPlayer[] players, bool fps)
        {
            var skill = matchMailResult.Find("SkillItem/Mask0");
            foreach (Transform template in skill)
                template.gameObject.SetActive(false);
            for (int i = 0; i < players.Length; i++)
            {
                // The original FPS player grants team map XP. Its personal knowledge roll was editor-only.
                var player = players[i];
                var row = ReceiptRow(skill.Find("Item"), skill, "Match Knowledge " + player.Id, i * 60, 60);
                BindReceiptPlayer(ReceiptText(row, "name", player.Name, 51, 300, height: 60), player.Id);
                var sample = row.Find("Hero");
                sample.gameObject.SetActive(false);
                ReceiptText(row, "None", fps || player.HasKnowledge ? Localize("无", "None") : Localize("未记录", "Not recorded"),
                    762, 214, TextAnchor.MiddleRight, 60).gameObject.SetActive(player.Knowledge.Count == 0);
                int count = player.Knowledge.Count;
                float width = Mathf.Min(187, 654f / Math.Max(1, count));
                foreach (var pair in player.Knowledge)
                {
                    var token = (RectTransform)Instantiate(sample, row, false);
                    token.name = "Match Knowledge Gain " + pair.Key;
                    token.anchoredPosition = new Vector2(485 - width * (--count + .5f), 0);
                    token.localScale = Vector3.one * Mathf.Min(1, width / 182);
                    token.gameObject.SetActive(true);
                    int target = pair.Key;
                    mailKnowledge.Bind(token, KnowledgeLayer, league.DevelopmentRules, target);
                    var icon = token.Find("Hero").GetComponent<Image>();
                    icon.sprite = target < 0
                        ? ResearchArt?.SkillClassIcon(LegacyOpeningCommunication.TrainingRole(-target))
                        : league.DevelopmentRules.ContainsChampion(target)
                            ? LegacyRosterPortraits.ResolveHero(league.DevelopmentRules.GetChampion(target).Image) : null;
                    icon.enabled = icon.sprite != null;
                    string name = target < 0 ? LegacyOpeningMobaResearchView.RoleName(target) : CampHeroName(target);
                    ClubLetterText(token, "Text", name, 11);
                    ClubLetterText(token, "Number", "+" + pair.Value);
                }
            }
        }

        private void ShowReceiptMood(ReceiptPlayer[] players, LegacyOpeningMobaResult.MoraleEntry[] changes, bool fps)
        {
            var body = matchMailResult.Find("Morale/MoraleMask");
            int index = 0;
            foreach (var player in players)
            {
                var change = Array.Find(changes, c => c.memberId == player.Id);
                if (change.memberId != player.Id) continue;
                var row = ReceiptRow(matchMailResult.Find("MoraleItem"), body, "Match Morale " + player.Id, index++ * 40);
                BindReceiptPlayer(ReceiptText(row, "name (2)", player.Name, 51, 307), player.Id);
                string source = fps ? Localize($"第{player.First}图", $"Map {player.First}")
                    : Localize($"第{player.First}局", $"Game {player.First}");
                var value = change.amount.ToString("+0.00;-0.00;0", CultureInfo.InvariantCulture);
                var note = ReceiptText(row, "tip", $"{source}    {value}", 365, 213, TextAnchor.MiddleRight);
                if (change.amount != 0) note.color = change.amount > 0 ? ReceiptGain : ReceiptLoss;
                var faces = row.Find("morale");
                faces.gameObject.SetActive(change.hasMood);
                if (!change.hasMood) continue;
                faces.GetComponent<Image>().sprite = LegacyOpeningPlayerCardArt.EmotionIcon(change.afterMood, false, false);
                faces.Find("Org").GetComponent<Image>().sprite = LegacyOpeningPlayerCardArt.EmotionIcon(change.beforeMood, false, false);
                SetMood("EmotionOrg", change.beforeMood);
                SetMood("EmotionNow", change.afterMood);

                void SetMood(string path, LegacyOpeningTeamRelations.EmotionState state)
                {
                    var label = faces.Find(path);
                    label.gameObject.SetActive(true);
                    ClubLetterText(label, "Type", LegacyOpeningTeamRelations.MoodName(state));
                    label.Find("Bg").GetComponent<Image>().color = state switch
                    {
                        LegacyOpeningTeamRelations.EmotionState.Excited => new Color32(56, 130, 97, 255),
                        LegacyOpeningTeamRelations.EmotionState.Calm => new Color32(129, 106, 60, 255),
                        _ => new Color32(156, 73, 66, 255)
                    };
                }
            }
        }

        private readonly List<(Text Name, Text Value)> fanChanges = new();

        private void ShowMatchFollowers()
        {
            if (shownMatchMail.followers is not { Length: > 0 } changes) return;
            var panel = matchMailResult.Find("FansChange");
            string total = league.ClubFollowers(currentDate).ToString("N0", CultureInfo.InvariantCulture);
            ClubLetterText(panel, "title2/Text", Localize($"选手粉丝变化 · 战队粉丝 {total}",
                $"Player fan changes · Club fans {total}"));
            var body = panel.Find("Mask2");
            static string Signed(int number) => number.ToString("+#,0;-#,0;0", CultureInfo.InvariantCulture);
            for (int i = 0; i < changes.Length; i++)
            {
                var change = changes[i];
                if (i >= fanChanges.Count)
                {
                    var name = body.Find("name (2)").GetComponent<Text>();
                    var value = body.Find("Value").GetComponent<Text>();
                    fanChanges.Add(i == 0 ? (name, value) : (Instantiate(name, body, false), Instantiate(value, body, false)));
                }
                var labels = fanChanges[i];
                ReceiptRect(labels.Name.transform, 51, 40 * i, 340, 40);
                ReceiptRect(labels.Value.transform, 400, 40 * i, 578, 40);
                labels.Name.alignment = TextAnchor.MiddleLeft;
                labels.Value.alignment = TextAnchor.MiddleRight;
                labels.Name.text = change.name;
                BindReceiptPlayer(labels.Name, change.memberId);
                int number = shownMatchMail.acknowledged ? change.applied : change.Quoted;
                string bonus = change.audienceAmount == 0 ? "" :
                    $"    {Localize("观众好感", "Audience approval")} {Signed(change.audienceAmount)}";
                labels.Value.text = Signed(number) + bonus;
                labels.Value.color = number >= 0 ? ReceiptGain : ReceiptLoss;
            }
            for (int i = 0; i < fanChanges.Count; i++)
            {
                fanChanges[i].Name.gameObject.SetActive(i < changes.Length);
                fanChanges[i].Value.gameObject.SetActive(i < changes.Length);
            }
        }

        private float ShowReceiptPayment(Fixture match, LegacyOpeningMatchMail.FinanceSettlement bill)
        {
            var body = matchMailResult.Find("Account/Mask1/Root");
            float top = 2;
            RectTransform MoneyLine(string title, string name, long value, bool total = false)
            {
                var item = ReceiptRow(matchMailResult.Find(total ? "TotalItem" : "Item"), body, title, top);
                var player = ReceiptText(item, "name", name, 51, 426);
                player.name = "Player";
                var price = ReceiptText(item, "fee", FormatMoney(value, true), 726, 255, TextAnchor.MiddleRight);
                price.name = "Cost";
                price.color = value >= 0 ? ReceiptGain : ReceiptLoss;
                top += 40;
                return item;
            }
            MoneyLine("Match Revenue", Localize("比赛收入", "Match revenue"), bill.revenue);
            if (bill.fpsBonuses is { Length: > 0 } fps)
            {
                var first = league.FpsFirstAppearances(match);
                foreach (var fee in fps.OrderBy(entry => first[entry.memberId].GameNumber))
                {
                    var game = first[fee.memberId];
                    var row = MoneyLine($"FPS Bonus {fee.memberId}", fee.name, -fee.amount);
                    var link = Instantiate(row.Find("Player"), row, false);
                    link.name = "Map";
                    ReceiptText(row, "Map", Localize($"查看第 {game.GameNumber} 图", $"View map {game.GameNumber}"),
                        490, 225, TextAnchor.MiddleCenter).color = new Color32(118, 209, 255, 255);
                    var hit = row.GetComponent<Image>() ?? row.gameObject.AddComponent<Image>();
                    hit.color = new Color32(35, 85, 118, 46);
                    hit.raycastTarget = true;
                    var open = row.gameObject.AddComponent<Button>();
                    open.targetGraphic = hit;
                    open.onClick.AddListener(() => MatchMailFpsResultRequested?.Invoke(game));
                }
            }
            else if (bill.mobaBonuses is { Length: > 0 } moba)
            {
                foreach (var fee in moba)
                    MoneyLine($"MOBA Bonus {fee.memberId}", fee.name, -fee.amount);
            }
            else if (bill.bonus != 0)
                MoneyLine("Match Bonuses", Localize("胜场奖金支出", "Win bonus cost"), -bill.bonus);
            top += 24;
            MoneyLine("Match Total", Localize("合计", "Net total"), bill.Net, true);
            ReceiptRect(body, 0, 0, 1030, top);
            return top + 4;
        }
    }
}
