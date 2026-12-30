using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningPlayerContractSheet;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningFreeMarketView
    {
        // In UITeamMember a scout reveals individual numbers before the complete radar chart.
        private static void BindScoutedAbilities(RectTransform panel, RectTransform body, Transform roster,
            Font font, LegacyOpeningLeague league, LegacyStarterRoster.Starter draft, int id, float experience,
            LegacyOpeningScouting.Report report)
        {
            var bar = body.Find("experience");
            ContractText(bar, "Text", Localize("经验", "Exp"));
            LegacyRosterExperienceBar.BindOriginal(bar.Find("UISizeBar")).Show(experience, draft.Growth.ExperienceMax);

            var section = body.Find("abilitiesandstates");
            ContractText(section, "Title", Localize("能力", "Abilities"));
            var rating = ContractText(section, "content/rating", Localize("评分", "Rating"));
            var stars = rating.transform.Find("overall");
            bool unknown = report.Knowledge == 0;
            stars.gameObject.SetActive(!unknown);
            if (unknown)
            {
                var label = LegacyOpeningScheduleView.Label("Scouted Rating Unknown", rating.transform, font,
                    Localize("未知", "Unknown"), 18, new Vector2(1, 0), new Vector2(1, 1), TextAnchor.MiddleLeft);
                label.rectTransform.sizeDelta = new Vector2(215, 0);
                label.rectTransform.anchoredPosition = new Vector2(118, 0);
            }
            else
            {
                float scale = league.RatingMagnification;
                LegacyRosterStars.Bind(stars).Show(draft.GetPotentialRating(scale), draft.GetOverallRating(scale));
            }

            var chart = section.Find("content/attribute/ability");
            var values = ScoutedAbilityValues(draft, id, report);
            bool moba = league.GameType == LegacyOpeningConfig.Game.MOBA;
            var labels = !moba ? LegacyOpeningPlayerAbility.FpsLabels : English
                ? LegacyOpeningPlayerAbility.EnglishMoba : new[] { "单杀", "团战", "发育", "意识", "判断" };
            for (int i = 0; i < values.Length; ++i)
            {
                string path = "txt_abilityName" + (i + 1);
                ContractText(chart, path, labels[i]);
                ContractText(chart, path + "/txt_ability" + (i + 1), values[i]);
            }
            if (report.Current >= 1)
                roster.GetComponentInChildren<LegacyRosterAbilityPolygon>(true)
                    .BindOriginal(chart.Find("abilityValue"), draft.Abilities);
            if (!moba)
                return;

            var pool = body.Find("heroPool");
            ContractText(pool, "Title", Localize("英雄池", "Hero pool"));
            ContractText(pool, "HeroPoolDeep/Current", Localize("英雄池深度", "Depth"));
            ContractText(pool, "DetailBtn/Text", Localize("更多", "More"));
            roster.GetComponentInChildren<LegacyOpeningHeroPool>(true).BindScouted(pool, draft.Development, league.DevelopmentRules);
            var more = pool.Find("DetailBtn").GetComponent<Button>();
            more.name = "Inspect Scouted Heroes";
            more.interactable = true;
            more.targetGraphic.raycastTarget = true;
            more.onClick.AddListener(() =>
            {
                if (!more.isActiveAndEnabled || !more.IsInteractable())
                    return;
                var controls = ProfileControls(panel);
                controls.interactable = false;
                var canvas = panel.GetComponentInParent<Canvas>().rootCanvas;
                var view = Object.Instantiate(Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences"),
                    canvas.transform, false);
                view.name = "Scouted Hero Pool";
                view.GetComponent<Image>().raycastTarget = true;
                view.Closed += () =>
                {
                    Object.Destroy(view.gameObject);
                    if (controls != null) controls.interactable = true;
                    if (more != null && more.isActiveAndEnabled) more.Select();
                };
                view.InspectProspect(league, id, draft);
            });
        }
    }
}
