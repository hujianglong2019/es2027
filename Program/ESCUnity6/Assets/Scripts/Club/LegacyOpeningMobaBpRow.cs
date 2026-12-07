using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaBpRow : MonoBehaviour
    {
        [SerializeField] private LegacyRosterFaceView face;
        [SerializeField] private LegacyRosterStars stars;
        [SerializeField] private Image nationFlag;
        [SerializeField] private Text nickname, lineupPosition;
        [SerializeField] private Text[] positions;
        [SerializeField] private LegacyOpeningMobaBpPanel.Preference[] picks;
        [SerializeField] private Button[] pickEdits;

        internal void BindPickEditor(UnityAction open)
        {
            foreach (var button in pickEdits)
                button.onClick.AddListener(open);
        }

        internal void SetPickEditable(bool editable)
        {
            foreach (var button in pickEdits)
                button.interactable = editable;
        }

        internal void Show(LegacyStarterRoster.Starter member, float magnification, string slot,
            string[] positionLabels, IReadOnlyList<int> preferences,
            Func<int, (Sprite Portrait, string Label)> resolveHero)
        {
            var identity = member.PlayerIdentity;
            face.Show(identity.Figure, identity.CustomFigure);
            nickname.text = identity.Nickname;
            LegacyRosterPortraits.TryFindNationFlag(identity.Nation, out var flag);
            nationFlag.sprite = flag;
            stars.Show(member.GetPotentialRating(magnification), member.GetOverallRating(magnification));
            lineupPosition.text = slot;
            for (int i = 0; i < positions.Length; i++)
            {
                bool show = i < member.Positions.Count;
                positions[i].transform.parent.gameObject.SetActive(show);
                if (show)
                    positions[i].text = positionLabels[LegacyOpeningMobaTactics.PositionIndex(member.Positions[i])];
            }
            for (int i = 0; i < picks.Length; i++)
                picks[i].Show(preferences[i], resolveHero);
        }
    }
}
