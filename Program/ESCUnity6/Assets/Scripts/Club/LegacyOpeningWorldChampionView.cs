using System;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private GameObject worldFinal;
        internal Action<Action> SaveWorldTitle { get; set; }

        internal void ShowWorldFinal(Action resume)
        {
            if (worldFinal != null)
                return;
            worldFinal = LegacyOpeningCareerMenu.Instantiate("UI/Club/world_final", transform.parent,
                "World Champions", funds.font);
            var panel = worldFinal.transform;
            worldFinal.AddComponent<Image>().color = Color.clear;
            var content = panel.Find("Content").GetComponent<Text>();
            content.supportRichText = true;
            var summary = WorldFinalText(league.PlayerClub.Name, league.StartingLeagueLevel,
                (currentDate - league.OpeningDate).Days);
            content.text = summary;
            LegacyPlayerCareerHeroCatalogView.Fit(content);

            var finish = LegacyOpeningCareerMenu.Bind(panel, "ButtonOver", "Save World Title", () =>
            {
                if (worldFinal == null)
                    return;
                content.text = summary;
                SaveWorldTitle?.Invoke(() => content.text = Localize("存档失败。请重试，或选择继续经营。",
                    "Could not save. Try again or keep managing."));
            });
            finish.gameObject.SetActive(SaveWorldTitle != null);
            finish.GetComponentInChildren<Text>().text = Localize("存档并回标题", "Save and return to title");
            var keep = LegacyOpeningCareerMenu.Bind(panel, "ButtonContinue", "Keep Managing", () =>
            {
                if (worldFinal == null)
                    return;
                CloseWorldFinal();
                resume();
            });
            keep.GetComponentInChildren<Text>().text = Localize("继续经营", "Keep managing");
            LegacyOpeningModalBackdrop.Show(panel, 1f);
        }

        internal static string WorldFinalText(string club, int level, int days)
        {
            string start = level switch
            {
                1 => Localize("业余联赛", "Amateur League"),
                2 => Localize("乙级联赛", "Challenger League"),
                3 => Localize("甲级联赛", "Major League"),
                _ => Localize("超级联赛", "Super League")
            };
            // The original orange highlights use rich text. User names must stay literal.
            string name = club.Replace("<", "＜").Replace(">", "＞");
            string time = days == 1 ? "1 day" : $"{days} days";
            return Localize(
                $"恭喜！从 2017 年 1 月 19 日的 <color=#FFA500>{start}</color> 出发，经过 <color=#FFA500>{days}</color> 天的拼搏，" +
                $"<color=#FFA500>{name}</color> 终于捧起了世界冠军奖杯！",
                $"World champions! You started in the <color=#FFA500>{start}</color> on January 19, 2017. " +
                $"<color=#FFA500>{time}</color> later, <color=#FFA500>{name}</color> lifted the trophy!");
        }

        private void CloseWorldFinal()
        {
            if (worldFinal == null)
                return;
            worldFinal.SetActive(false);
            Destroy(worldFinal);
            worldFinal = null;
        }
    }
}
