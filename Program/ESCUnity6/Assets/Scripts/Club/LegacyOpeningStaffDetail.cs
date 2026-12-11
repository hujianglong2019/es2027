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
        [SerializeField] private LegacyOpeningObserverArea observerArea;
        [SerializeField] private Button observerAbilityTab, observerTaskTab;
        [SerializeField] private GameObject[] observerAbilitySections, observerTaskSections;
        [SerializeField] private float sectionGap;
        [SerializeField] private NationLabel[] nationLabels;
        [SerializeField] private string valueLabel, salaryFormat;

        private void Awake()
        {
            observerAbilityTab.onClick.AddListener(() => SelectObserverTab(false));
            observerTaskTab.onClick.AddListener(() => SelectObserverTab(true));
        }

        private void SelectObserverTab(bool tasks)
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

        internal void Show(LegacyOpeningStaff.Appointment appointment, DateTime date, bool isCoach, DateTime? birthDate = null)
        {
            var view = isCoach ? coach : observer;
            var staff = appointment.Staff;
            if (staff.Abilities.Count != view.abilityValues.Length || staff.Abilities.Count != view.abilitySliders.Length)
                throw new InvalidOperationException($"Staff {staff.Id} does not match the detail panel's ability slots.");

            int nation = Array.FindIndex(nationLabels, item => item.code == staff.Nation);
            if (nation < 0)
                throw new InvalidOperationException($"Missing original staff nation label '{staff.Nation}'.");

            gameObject.SetActive(true);
            coach.scroll.gameObject.SetActive(isCoach);
            observer.scroll.gameObject.SetActive(!isCoach);
            heading.text = view.displayName.text = staff.Name;
            DateTime birth = birthDate ?? staff.BirthDate;
            view.age.text = (date.Year - birth.Year).ToString(CultureInfo.InvariantCulture);
            view.birth.text = birth.ToString("yyyy.M.d", CultureInfo.InvariantCulture);
            view.portrait.sprite = LegacyRosterPortraits.ResolveStaff(staff.Portrait);
            view.nation.text = nationLabels[nation].label;
            bool foundFlag = LegacyRosterPortraits.TryFindNationFlag(staff.Nation, out var flag);
            view.flag.sprite = flag;
            view.flag.gameObject.SetActive(foundFlag);

            view.value.text = valueLabel + FormattableString.Invariant($" {LegacyTitleGameSettings.FormatMoney(staff.Value)}");
            view.salary.text = string.Format(CultureInfo.InvariantCulture, salaryFormat,
                LegacyTitleGameSettings.FormatMoney(appointment.MonthlySalary), LegacyTitleGameSettings.FormatDate(appointment.EndDate));
            view.expiringSoon.SetActive((appointment.EndDate - date).Days <= 90);

            float rating = staff.Abilities.Average();
            view.rating.Show(rating, rating);
            for (int i = 0; i < staff.Abilities.Count; i++)
            {
                float ability = staff.Abilities[i];
                view.abilityValues[i].text = ability.ToString("G7", CultureInfo.InvariantCulture);
                view.abilitySliders[i].localScale = new Vector3(ability / 100f, 1, 1);
            }
            if (isCoach)
                coachOptions.Show(staff);
            else
                observerArea.Show(staff.ScoutingAreas);
            LegacyRosterPanelLayout.Arrange(view.scroll.content, sectionGap);
        }

        private void LateUpdate()
        {
            var scroll = coach.scroll.gameObject.activeSelf ? coach.scroll : observer.scroll;
            LegacyRosterPanelLayout.Arrange(scroll.content, sectionGap);
        }
    }
}
