using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerEveningLadderView
    {
        private readonly GameObject root;
        private readonly Transform content, rewardItems, template;
        private readonly Text goal, score;
        private readonly Button close;

        internal LegacyPlayerCareerEveningLadderView(Transform parent, Font font, Action onClose)
        {
            root = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/evening_ladder"), parent, false);
            root.name = "Original Player Career Evening Ladder";
            foreach (var label in root.GetComponentsInChildren<Text>(true))
                label.font = font;
            content = root.transform.Find("Content");
            goal = TextAt("GoalText/Goal");
            score = TextAt("LadderScoreText/LadderScore");
            score.verticalOverflow = VerticalWrapMode.Overflow;
            rewardItems = content.Find("Scroll View/Viewport/Content");
            template = rewardItems.Find("Item");
            template.gameObject.SetActive(false);
            content.Find("Image").GetComponent<Image>().sprite = Resources.Load<Sprite>("PlayerCareer/Practice/player_0");
            close = root.transform.Find("BtnConfirm").GetComponent<Button>();
            close.name = "Close Player Career Ladder Goals";
            close.gameObject.SetActive(true);
            close.GetComponentInChildren<Text>(true).text = "返回";
            close.onClick.AddListener(onClose.Invoke);
            Hide();
        }

        internal void Show(LegacyPlayerCareer career)
        {
            root.SetActive(true);
            root.transform.SetAsLastSibling();
            score.text = LegacyPlayerCareer.Original.ladderScore.ToString(CultureInfo.InvariantCulture);
            TextAt("LadderScoreText").text = "当前天梯分";
            TextAt("StressText").text = "当前压力 / 上限";
            TextAt("StressText/StressLimit").text = $"{career.Stress:0.#}/";
            TextAt("StressText/StressLimit/StressCurrent").text = LegacyPlayerCareer.Training.startingStressLimit.ToString(CultureInfo.InvariantCulture);
            TextAt("StaminaText").text = "当前行动力 / 上限";
            TextAt("StaminaText/StressLimit").text = $"{career.Stamina}/";
            TextAt("StaminaText/StressLimit/StressCurrent").text = LegacyPlayerCareer.Original.startingStamina.ToString(CultureInfo.InvariantCulture);
            TextAt("GoalText").text = "天梯目标";
            TextAt("RewardText").text = "目标奖励";
            TextAt("CostText").text = "天梯对局消耗 10 行动力，增加 10 压力";
            var next = career.ActiveLadderGoal;
            goal.text = next == null ? "无" : $"达到 {next.score} 分";
            content.Find("RewardEmpty").gameObject.SetActive(next == null);
            foreach (Transform item in rewardItems)
            {
                if (item == template)
                    continue;
                item.gameObject.SetActive(false);
                Object.Destroy(item.gameObject);
            }
            if (next != null)
                foreach (var reward in next.rewards)
                {
                    var item = Object.Instantiate(template, rewardItems, false);
                    item.Find("Text").GetComponent<Text>().text = reward.amount > 1 ? $"{reward.name} +{reward.amount}" : reward.name;
                    item.gameObject.SetActive(true);
                }
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)rewardItems);
        }

        internal bool TryClose()
        {
            if (!close.gameObject.activeInHierarchy)
                return false;
            close.onClick.Invoke();
            return true;
        }

        internal void Hide() => root.SetActive(false);

        private Text TextAt(string path) => content.Find(path).GetComponent<Text>();
    }
}
