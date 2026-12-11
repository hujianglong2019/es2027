using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyRosterCard : MonoBehaviour
    {
        [SerializeField] private Text displayName, age;
        [SerializeField] private Image nationFlag;
        [SerializeField] private LegacyRosterStars stars;
        [SerializeField] private LegacyRosterFaceView face;
        [SerializeField] private Text[] positions;
        [SerializeField] private Image portrait;
        [SerializeField] private Button selectPlayer;

        internal Button SelectionButton => selectPlayer;
        internal void BindSelection(UnityEngine.Events.UnityAction select) => selectPlayer.onClick.AddListener(select);

        internal void Show(LegacyStarterRoster.Starter member, DateTime date, float magnification, Func<string, string> positionLabel)
        {
            var person = member.PlayerIdentity;
            face.Show(person.Figure, person.CustomFigure);
            SetIdentity(person.Nickname, date.Year - person.BirthDate.Year, person.Nation, hideAbsentFlag: false);
            stars.Show(member.GetPotentialRating(magnification), member.GetOverallRating(magnification));
            for (int i = 0; i < positions.Length; i++)
            {
                bool show = i < member.Positions.Count;
                positions[i].transform.parent.gameObject.SetActive(show);
                if (show)
                    positions[i].text = positionLabel(member.Positions[i]);
            }
        }

        internal void Show(LegacyOpeningStaff staff, DateTime date, DateTime? birthDate = null)
        {
            portrait.sprite = LegacyRosterPortraits.ResolveStaff(staff.Portrait);
            SetIdentity(staff.Name, date.Year - (birthDate ?? staff.BirthDate).Year, staff.Nation, hideAbsentFlag: true);
            float rating = staff.Abilities.Average();
            stars.Show(rating, rating);
        }

        private void SetIdentity(string label, int years, string nation, bool hideAbsentFlag)
        {
            displayName.text = label;
            age.text = years.ToString(CultureInfo.InvariantCulture);
            bool found = LegacyRosterPortraits.TryFindNationFlag(nation, out var flag);
            nationFlag.sprite = flag;
            if (hideAbsentFlag)
                nationFlag.gameObject.SetActive(found);
        }
    }
}
