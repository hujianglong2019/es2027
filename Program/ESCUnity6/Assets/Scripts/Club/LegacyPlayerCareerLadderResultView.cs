using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerLadderResultView
    {
        private readonly GameObject root;
        private readonly Action refreshCaptions;
        private readonly Transform rows, template, rewards;
        private readonly Text heading, score, delta, goalRewards, money, date;
        private int initialScore, finalScore;
        private float scoreTime;
        private readonly List<GameObject> players = new();

        internal LegacyPlayerCareerLadderResultView(Transform parent, Font font, Action confirmed)
        {
            root = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Training/ladder_result", parent,
                "Original Player Career Ladder Result", font);
            heading = At(root.transform, "Bg/Title");
            heading.resizeTextForBestFit = true;
            heading.resizeTextMaxSize = Mathf.Max(heading.fontSize, 18);
            heading.resizeTextMinSize = 14;
            var scroll = root.transform.Find("Content").GetComponent<ScrollRect>();
            rows = scroll.content;
            rows.Find("Money").gameObject.SetActive(false);
            var scores = rows.Find("Score/Content");
            score = At(scores, "Score");
            score.name = "Player Career Ladder Result Score";
            score.verticalOverflow = VerticalWrapMode.Overflow;
            delta = At(scores, "Scorechange");
            delta.name = "Player Career Ladder Result Points";
            delta.supportRichText = false;
            delta.verticalOverflow = VerticalWrapMode.Overflow;
            foreach (var title in scores.GetComponentsInChildren<Text>(true))
                if (title != score && title != delta)
                    title.text = "天梯积分";
            rewards = rows.Find("Rewards");
            goalRewards = At(rewards, "Content/Text");
            LegacyPlayerCareerHeroCatalogView.Fit(goalRewards);
            LegacyPlayerCareerHeroCatalogView.Fit(At(rewards, "Content/Desc"));
            template = rows.Find("Player");
            template.gameObject.SetActive(false);
            var bar = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Practice/receipt_bottom", root.transform,
                "Original Player Career Ladder Result Footer", font);
            money = At(bar.transform, "Content/Money");
            date = At(bar.transform, "Content/Date");
            LegacyPlayerCareerHeroCatalogView.Fit(date);
            var button = bar.GetComponentInChildren<Button>(true);
            button.name = "Confirm Player Career Ladder Result";
            button.gameObject.SetActive(true);
            button.GetComponentInChildren<Text>(true).text = "返回";
            button.onClick.AddListener(confirmed.Invoke);
            refreshCaptions = LegacyTitleGameSettings.BindCaptions(root);
            Hide();
        }

        internal bool IsOpen => root.activeInHierarchy;

        internal void Show(LegacyPlayerCareer career, LegacyPlayerCareer.LadderReceipt receipt)
        {
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            refreshCaptions();
            heading.text = career.PendingLadderRetreat && receipt.Won
                ? LegacyTitleGameSettings.Localize("天梯结算　胜利（对方撤退）", "Ladder · Victory (enemy retreated)")
                : career.PendingLadderRetreat ? LegacyTitleGameSettings.Localize("天梯结算　撤退判负", "Ladder · Defeat (retreat)") :
                receipt.Won ? LegacyTitleGameSettings.Localize("天梯结算　胜利", "Ladder · Victory") :
                LegacyTitleGameSettings.Localize("天梯结算　失败", "Ladder · Defeat");
            money.text = career.Money.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
            date.text = LegacyTitleGameSettings.FormatDate(career.Date) +
                LegacyTitleGameSettings.Localize("    晚上", "    Evening");
            initialScore = career.LadderScore;
            finalScore = Math.Max(0, initialScore + receipt.points);
            score.text = initialScore.ToString();
            scoreTime = 0;
            delta.text = receipt.points.ToString("+0;-0;0");
            delta.color = receipt.Won ? new Color32(115, 214, 23, 255) : new Color32(255, 51, 51, 255);
            score.transform.parent.Find("Add").gameObject.SetActive(receipt.Won);
            score.transform.parent.Find("Reduce").gameObject.SetActive(!receipt.Won);
            rewards.gameObject.SetActive(receipt.goalFlags != 0);
            At(rewards, "Content/Desc").text = LegacyTitleGameSettings.Localize("确认后领取目标奖励", "Confirm to claim rewards");
            // The original rewards area fits three lines. A class goal pays all six classes together.
            var items = LegacyPlayerCareer.RewardsFromFlags(receipt.goalFlags).Select(reward => reward.Description).ToArray();
            int columns = Math.Max(1, (items.Length + 2) / 3);
            var lines = new List<string>();
            for (int i = 0; i < items.Length; i += columns)
                lines.Add(string.Join("    ", items, i, Math.Min(columns, items.Length - i)));
            goalRewards.text = string.Join("\n", lines);
            foreach (var player in players)
            {
                player.SetActive(false);
                Object.Destroy(player);
            }
            players.Clear();
            foreach (var member in career.TeamMembers())
            {
                var row = Object.Instantiate(template, rows, false);
                row.name = $"Player Career Ladder Receipt {member}";
                row.gameObject.SetActive(true);
                players.Add(row.gameObject);
                var panel = row.Find("Content");
                var player = career.PracticeMember(member);
                panel.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(player.portrait);
                LegacyPlayerCareerExperienceBar.Show(panel, career, member, career.LadderReceiptExperience(receipt, member),
                    players.Count + (rewards.gameObject.activeSelf ? 1 : 0));
                panel.Find("Hero").gameObject.SetActive(member == 0 && receipt.understanding > 0);
                panel.Find("Hero/Common").gameObject.SetActive(false);
                var specific = panel.Find("Hero/Specific");
                specific.gameObject.SetActive(true);
                if (member != 0)
                    continue;
                var hero = LegacyPlayerCareer.Training.heroes.Single(candidate => candidate.id == receipt.hero);
                At(specific, "Text").text = LegacyTitleGameSettings.Localize("英雄理解", "Hero knowledge");
                At(specific, "Understand").text = $"+ {career.LadderReceiptUnderstanding(receipt)}";
                At(specific, "Hero/Name").text = hero.DisplayName;
                specific.Find("Hero/Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(hero.portrait);
                LegacyPlayerCareerSettlementView.ShowRewardHero(specific, career, hero.id);
                specific.Find("Hero/UnderstandCount").gameObject.SetActive(false);
                specific.Find("Hero/Bg/Image").gameObject.SetActive(false);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)rows);
            root.transform.Find("Content").GetComponent<ScrollRect>().verticalNormalizedPosition = 1;
        }

        internal void Tick(float elapsed)
        {
            if (!IsOpen || scoreTime >= 2)
                return;
            scoreTime = Mathf.Min(2, scoreTime + elapsed);
            int shown = initialScore + (int)((finalScore - initialScore) * (scoreTime * .5f));
            score.text = shown.ToString();
        }

        internal void Hide() => root.SetActive(false);

        private static Text At(Transform parent, string path) => parent.Find(path).GetComponent<Text>();
    }
}
