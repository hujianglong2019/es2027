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
        private readonly Transform rows, template, rewards;
        private readonly Text heading, score, delta, goalRewards;
        private readonly List<GameObject> players = new();

        internal LegacyPlayerCareerLadderResultView(Transform parent, Font font, Action confirmed)
        {
            root = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Training/ladder_result", parent,
                "Original Player Career Ladder Result", font);
            heading = At(root.transform, "Bg/Title");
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
            template = rows.Find("Player");
            template.gameObject.SetActive(false);
            var bar = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Practice/receipt_bottom", root.transform,
                "Original Player Career Ladder Result Footer", font);
            bar.transform.Find("Content/Money").gameObject.SetActive(false);
            bar.transform.Find("Content/Date").gameObject.SetActive(false);
            var button = bar.GetComponentInChildren<Button>(true);
            button.name = "Confirm Player Career Ladder Result";
            button.gameObject.SetActive(true);
            button.GetComponentInChildren<Text>(true).text = "确定";
            button.onClick.AddListener(confirmed.Invoke);
            Hide();
        }

        internal bool IsOpen => root.activeInHierarchy;

        internal void Show(LegacyPlayerCareer career, LegacyPlayerCareer.LadderReceipt receipt)
        {
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            heading.text = receipt.Won ? "天梯结算　胜利" : "天梯结算　失败";
            score.text = Math.Max(0, career.LadderScore + receipt.points).ToString();
            delta.text = receipt.points.ToString("+0;-0;0");
            delta.color = receipt.Won ? new Color32(115, 214, 23, 255) : new Color32(255, 51, 51, 255);
            score.transform.parent.Find("Add").gameObject.SetActive(receipt.Won);
            score.transform.parent.Find("Reduce").gameObject.SetActive(!receipt.Won);
            rewards.gameObject.SetActive(receipt.goalFlags != 0);
            goalRewards.text = string.Join("\n", LegacyPlayerCareer.RewardsFromFlags(receipt.goalFlags).Select(reward => reward.name));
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
                var (level, experience) = career.LadderMemberProgress(member);
                var playerLevel = At(panel, "Level");
                playerLevel.text = $"Lv.{level}";
                playerLevel.verticalOverflow = VerticalWrapMode.Overflow;
                playerLevel.gameObject.SetActive(true);
                playerLevel.enabled = true;
                playerLevel.color = new Color32(255, 207, 57, 255);
                panel.Find("Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(player.portrait);
                LegacyPlayerCareerSettlementView.BindExperience(panel.Find("EXP"), level, experience, career.LadderReceiptExperience(receipt, member));
                At(panel, "EXP/Text").verticalOverflow = VerticalWrapMode.Overflow;
                At(panel, "EXP/ExpText").verticalOverflow = VerticalWrapMode.Overflow;
                panel.Find("Hero").gameObject.SetActive(member == 0 && receipt.understanding > 0);
                panel.Find("Hero/Common").gameObject.SetActive(false);
                var specific = panel.Find("Hero/Specific");
                specific.gameObject.SetActive(true);
                if (member != 0)
                    continue;
                var hero = LegacyPlayerCareer.Training.heroes.Single(candidate => candidate.id == receipt.hero);
                At(specific, "Text").text = "英雄理解";
                At(specific, "Understand").text = $"+ {career.LadderReceiptUnderstanding(receipt)}";
                At(specific, "Hero/Name").text = hero.name;
                specific.Find("Hero/Icon").GetComponent<Image>().sprite = Resources.Load<Sprite>(hero.portrait);
                foreach (var part in new[] { "Level", "UnderstandCount", "Select" })
                    specific.Find("Hero/" + part).gameObject.SetActive(false);
            }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)rows);
            root.transform.Find("Content").GetComponent<ScrollRect>().verticalNormalizedPosition = 1;
        }

        internal void Hide() => root.SetActive(false);

        private static Text At(Transform parent, string path) => parent.Find(path).GetComponent<Text>();
    }
}
