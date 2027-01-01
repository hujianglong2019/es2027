using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Cup = ESportsClub.Club.LegacyOpeningLeague.OpeningCup;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningCupView
    {
        private readonly Transform ratings;
        private System.Action closeEntrant;

        private void OpenEntrant(Button source, int teamId)
        {
            if (closeEntrant != null || !source.isActiveAndEnabled || !source.IsInteractable()) return;
            closeEntrant = OpenClubLink(source, shell, "Cup Team", league, today, teamId, onRegistered, () => closeEntrant = null);
            if (closeEntrant == null)
                overviewStatus.text = Localize("该战队当前未注册。", "This team is not currently registered.");
        }

        // UIClubIcon's ai_club link always resolves today's roster, even in a past draw or league table.
        internal static System.Action OpenClubLink(Button source, Transform panel, string layerName,
            LegacyOpeningLeague league, System.DateTime fallback, int teamId, System.Action changed, System.Action closed,
            Font fallbackFont = null, Transform host = null, CanvasGroup keepOpen = null)
        {
            var home = panel.GetComponentInParent<LegacyOpeningHomeView>();
            var day = home != null && home.CurrentDate >= league.OpeningDate ? home.CurrentDate : fallback;
            if (day < league.OpeningDate) return null;
            var layer = LegacyOpeningScheduleView.Rect(layerName, host ?? panel.parent, Vector2.zero, Vector2.one);
            LegacyOpeningTeamHomeView team = null;
            // UIEmail must stay open for the page history, the facility camera and pending replies.
            float alpha = keepOpen != null ? keepOpen.alpha : 1f;
            bool interactive = keepOpen == null || keepOpen.interactable;
            bool blocks = keepOpen == null || keepOpen.blocksRaycasts;
            void SetSourceVisible(bool visible)
            {
                if (keepOpen == null)
                    panel.gameObject.SetActive(visible);
                else
                {
                    keepOpen.alpha = visible ? alpha : 0f;
                    keepOpen.interactable = visible && interactive;
                    keepOpen.blocksRaycasts = visible && blocks;
                }
            }
            void Back()
            {
                if (layer == null || !layer.gameObject.activeSelf) return;
                closed();
                team.Close();
                layer.gameObject.SetActive(false);
                Object.Destroy(layer.gameObject);
                SetSourceVisible(true);
            }
            team = new LegacyOpeningTeamHomeView(layer, source.GetComponent<Text>()?.font ?? fallbackFont, null, null, null, null,
                Back, changed ?? (() => home?.SavePlayerIdentity()));
            if (!team.ShowCupEntrant(league, day, teamId))
            {
                layer.gameObject.SetActive(false);
                Object.Destroy(layer.gameObject);
                return null;
            }
            source.GetComponentInParent<ScrollRect>()?.StopMovement();
            SetSourceVisible(false);
            return Back;
        }

        private void PrepareRatings()
        {
            foreach (var text in ratings.GetComponentsInChildren<Text>(true))
            {
                text.raycastTarget = false;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 13;
                text.resizeTextMaxSize = Mathf.Clamp(text.fontSize, 18, 22);
            }
            foreach (var image in ratings.GetComponentsInChildren<Image>(true))
                image.raycastTarget = false;
            foreach (string metric in new[] { "Bonus", "Challenge", "Fans" })
            {
                var stars = ratings.Find(metric + "/Star");
                foreach (string path in new[] { "bg/bgStar", "starMask/star" })
                {
                    var first = (RectTransform)stars.Find(path);
                    for (int i = 1; i < 5; i++)
                    {
                        var copy = Object.Instantiate(first, first.parent, false);
                        copy.anchoredPosition += new Vector2(first.sizeDelta.x * i, 0);
                    }
                }
            }
        }

        internal static string TierName(string tier) => tier switch
        {
            "AREA" => Localize("地区级", "Regional"),
            "IC" => Localize("洲际级", "Intercontinental"),
            "WORLD" => Localize("世界级", "World"),
            _ => Localize("城市级", "City")
        };
        private void BindRatings(string tier, float bonus, float challenge, float fans)
        {
            var value = ratings.Find("Value");
            value.GetComponent<Text>().text = Localize("等级", "Tier");
            value.Find("Text").GetComponent<Text>().text = TierName(tier);
            var icon = value.Find("Icon").GetComponent<Image>();
            string spriteName = "cup_" + tier.ToLowerInvariant();
            icon.sprite = Resources.LoadAll<Sprite>("UI/cup").FirstOrDefault(sprite => sprite.name == spriteName);
            icon.enabled = icon.sprite != null;

            void Meter(string name, string caption, float level)
            {
                var row = ratings.Find(name);
                row.GetComponent<Text>().text = caption;
                // The original UIOverallStar reveals a continuous fraction of the five sprites.
                var mask = (RectTransform)row.Find("Star/starMask");
                float width = ((RectTransform)mask.GetChild(0)).sizeDelta.x;
                mask.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width * Mathf.Clamp(level, 0, 5));
            }
            Meter("Bonus", Localize("奖金", "Prize money"), bonus);
            Meter("Challenge", Localize("挑战性", "Difficulty"), challenge);
            Meter("Fans", Localize("影响力", "Prestige"), fans);
        }

        private static string CompetitionRules(Cup cup)
        {
            // The two games share several text keys. Use the actual draw, even before registration.
            var setup = cup.Definition;
            if (setup.ReseedSemifinals)
                return Localize("8 支队伍单败淘汰。资格赛胜者按评分重新排定半决赛对阵。",
                    "Eight teams play single elimination. Qualifying winners are reseeded by rating for the semifinals.");
            if (setup.GroupStage == null)
                return Localize($"{cup.DrawSize} 支队伍单败淘汰，决赛胜者夺冠。",
                    $"{cup.DrawSize} teams play single elimination. The winner of the final takes the title.");
            var groups = setup.GroupStage.Groups;
            if (groups.Length == 1)
                return Localize($"{cup.DrawSize} 支队伍进行单循环赛，每胜一场得 1 分。积分第一的队伍夺冠。",
                    $"{cup.DrawSize} teams play each other once. Each win earns one point. The team that finishes first wins the cup.");
            int advance = groups[0].Promotion;
            return Localize($"{cup.DrawSize} 支队伍分为 {groups.Length} 组，组内单循环，每胜一场得 1 分。各组前 {advance} 名晋级淘汰赛。",
                $"{groups.Length} groups of {groups[0].Count} play a single round robin. One point per win. The top {advance} in each group advance to the knockout stage.");
        }
    }
}
