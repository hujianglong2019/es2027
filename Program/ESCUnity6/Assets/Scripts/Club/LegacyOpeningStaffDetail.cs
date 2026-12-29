using System;
using System.Globalization;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningStaffDetail : MonoBehaviour
    {
        [Serializable]
        private struct NationLabel
        {
            public string code, label;
        }

        [Serializable]
        private struct RoleView
        {
            public ScrollRect scroll;
            public Text displayName, age, birth, nation, value, salary;
            public Image portrait, flag;
            public LegacyClubBadgeView badge;
            public LegacyRosterStars rating;
            public Button edit;
            public GameObject expiringSoon;
            public Text[] abilityValues;
            public RectTransform[] abilitySliders;
        }

        [SerializeField] private TMP_Text heading;
        [SerializeField] private RoleView coach, observer;
        [SerializeField] private LegacyOpeningCoachView coachOptions;
        [SerializeField] private Text[] coachAbilityLabels;
        [SerializeField] private LegacyOpeningObserverArea observerArea;
        [SerializeField] private Button observerAbilityTab, observerTaskTab;
        [SerializeField] private GameObject[] observerAbilitySections, observerTaskSections;
        [SerializeField] private float sectionGap;
        [SerializeField] private NationLabel[] nationLabels;
        [SerializeField] private string valueLabel, salaryFormat;
        private string[] mobaCoachAbilityLabels;
        private static readonly string[] EnglishMobaCoachLabels =
            { "Top Training Ability", "Jungler Training Ability", "Mid Training Ability", "ADC Training Ability", "Support Training Ability" };
        private static readonly string[] EnglishFpsCoachLabels =
            { "Entryfragger Training Ability", "Support Training Ability", "Lurker Training Ability", "IGL Training Ability", "Sniper Training Ability" };
        private static readonly string[] FpsCoachAbilityLabels =
            { "突击手训练能力", "辅助训练能力", "自由人训练能力", "指挥训练能力", "狙击手训练能力" };

        private void Awake()
        {
            observerAbilityTab.onClick.AddListener(() => SelectObserverTab(false));
            observerTaskTab.onClick.AddListener(() => SelectObserverTab(true));
        }

        internal void SelectObserverTab(bool tasks)
        {
            observerAbilityTab.interactable = tasks;
            observerTaskTab.interactable = !tasks;
            foreach (var section in observerAbilitySections)
                section.SetActive(!tasks);
            foreach (var section in observerTaskSections)
                section.SetActive(tasks);
            LegacyRosterPanelLayout.Arrange(observer.scroll.content, sectionGap);
        }

        internal void BindEdit(Action<LegacyOpeningStaff.Role> open)
        {
            coach.edit.onClick.AddListener(() => open(LegacyOpeningStaff.Role.Coach));
            observer.edit.onClick.AddListener(() => open(LegacyOpeningStaff.Role.Observer));
        }

        internal void SetClub(LegacyOpeningLeague.ClubIdentity club, Color[] badgePalette)
        {
            coach.badge.ShowNamedBadge(club.Name, club.BadgeFigure, badgePalette);
            observer.badge.ShowNamedBadge(club.Name, club.BadgeFigure, badgePalette);
        }

        internal void SetEditVisible(bool visible)
        {
            coach.edit.gameObject.SetActive(visible);
            observer.edit.gameObject.SetActive(visible);
        }

        internal void Show(LegacyOpeningStaff.Appointment appointment, DateTime date, bool isCoach, bool isFps,
            DateTime? birthDate = null, LegacyCreateClubConfig config = null) =>
            ShowPerson(appointment.Staff, appointment, date, isCoach, isFps, birthDate, config);

        internal void ShowPerson(LegacyOpeningStaff staff, LegacyOpeningStaff.Appointment? terms, DateTime date,
            bool isCoach, bool isFps, DateTime? birthDate, LegacyCreateClubConfig config)
        {
            var view = isCoach ? coach : observer;
            if (staff.Abilities.Count != view.abilityValues.Length || staff.Abilities.Count != view.abilitySliders.Length)
                throw new InvalidOperationException($"Staff {staff.Id} does not match the detail panel's ability slots.");

            int nation = Array.FindIndex(nationLabels, item => item.code == staff.Nation);
            if (nation < 0)
                throw new InvalidOperationException($"Missing original staff nation label '{staff.Nation}'.");

            gameObject.SetActive(true);
            coach.scroll.gameObject.SetActive(isCoach);
            observer.scroll.gameObject.SetActive(!isCoach);
            // The career sidebar uses the original staff subtree without the team setup heading.
            if (heading != null && heading.transform.IsChildOf(transform.root))
                heading.text = staff.Name;
            view.displayName.supportRichText = false;
            view.displayName.text = staff.Name;
            DateTime birth = birthDate ?? staff.BirthDate;
            view.age.text = (date.Year - birth.Year).ToString(CultureInfo.InvariantCulture);
            view.birth.text = LegacyTitleGameSettings.FormatDate(birth);
            view.portrait.sprite = LegacyRosterPortraits.ResolveStaff(staff.Portrait);
            view.nation.text = config?.NationLabel(staff.Nation, nationLabels[nation].label) ?? nationLabels[nation].label;
            LegacyRosterPortraits.ShowNationFlag(view.flag, staff.Nation);

            view.value.text = LegacyTitleGameSettings.Localize(valueLabel, "Value") + " " + LegacyTitleGameSettings.FormatMoney(staff.Value);
            view.salary.text = terms is { } appointment ? string.Format(CultureInfo.InvariantCulture, LegacyTitleGameSettings.Localize(salaryFormat, "{0} per month\nExpires {1}"),
                LegacyTitleGameSettings.FormatMoney(appointment.MonthlySalary), LegacyTitleGameSettings.FormatDate(appointment.EndDate)) : "";
            view.expiringSoon.SetActive(terms.HasValue && (terms.Value.EndDate - date).Days <= 90);

            float rating = staff.Abilities.Average();
            view.rating.Show(rating, rating);
            for (int i = 0; i < staff.Abilities.Count; i++)
            {
                float ability = staff.Abilities[i];
                view.abilityValues[i].text = ability.ToString("G7", CultureInfo.InvariantCulture);
                view.abilitySliders[i].localScale = new Vector3(ability / 100f, 1, 1);
            }
            if (isCoach)
            {
                mobaCoachAbilityLabels ??= coachAbilityLabels.Select(label => label.text).ToArray();
                var names = LegacyTitleGameSettings.English ? (isFps ? EnglishFpsCoachLabels : EnglishMobaCoachLabels) :
                    isFps ? FpsCoachAbilityLabels : mobaCoachAbilityLabels;
                for (int i = 0; i < coachAbilityLabels.Length; i++)
                {
                    var label = coachAbilityLabels[i];
                    label.text = names[i];
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 12;
                    label.resizeTextMaxSize = 18;
                    label.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 25);
                }
                coachOptions.Show(staff, isFps);
            }
            else
                observerArea.Show(staff.ScoutingAreas);
            // The original 30-pixel header can be shorter than a single localized line at native scale.
            foreach (Transform section in view.scroll.content)
            {
                var title = section.Find("Title");
                if (title != null && title.TryGetComponent<Text>(out var label))
                    LegacyOpeningExpenseDialog.FitLine(label, 14, 22);
            }
            LegacyRosterPanelLayout.Arrange(view.scroll.content, sectionGap);
        }

        private void LateUpdate()
        {
            var scroll = coach.scroll.gameObject.activeSelf ? coach.scroll : observer.scroll;
            LegacyRosterPanelLayout.Arrange(scroll.content, sectionGap);
        }
    }
}
