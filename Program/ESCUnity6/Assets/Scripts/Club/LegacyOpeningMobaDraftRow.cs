using System;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaDraftRow : MonoBehaviour
    {
        [SerializeField] private Text nickname, position;
        [SerializeField] private LegacyRosterFaceView face;
        [SerializeField] private LegacyRosterStars stars;
        [SerializeField] private LegacyOpeningPlayerStatus status;
        [SerializeField] private LegacyOpeningMobaDraftHero hero;
        [SerializeField] private LegacyOpeningMobaPickSkill skill;
        [SerializeField] private GameObject activePick, activeAdvice, skillDown;
        [SerializeField] private Button adviceButton, rowButton;
        [SerializeField] private GameObject warning, highWarning;
        [SerializeField] private Image feedbackFace;

        private LegacyStarterRoster.Starter member;
        private float moraleAdjustment;

        internal void Bind(LegacyStarterRoster.Starter starter, string lane, float magnification,
            Action showAdvice, float adjustment)
        {
            nickname.supportRichText = false;
            nickname.resizeTextForBestFit = true;
            nickname.resizeTextMaxSize = nickname.fontSize;
            nickname.resizeTextMinSize = Mathf.Min(11, nickname.fontSize);
            RefreshStarter(starter, lane, adjustment, magnification);
            if (adviceButton != null)
            {
                adviceButton.onClick.AddListener(() => showAdvice());
                rowButton.onClick.AddListener(() => showAdvice());
            }
        }

        internal void RefreshStarter(LegacyStarterRoster.Starter starter, string lane, float adjustment, float magnification)
        {
            member = starter;
            moraleAdjustment = adjustment;
            nickname.text = starter.PlayerIdentity.Nickname;
            face.Show(starter.PlayerIdentity.Figure, starter.PlayerIdentity.CustomFigure);
            stars.Show(starter.GetPotentialRating(magnification), starter.GetOverallRating(magnification));
            position.text = lane;
            status.ShowMorale(starter, adjustment);
        }

        internal float Morale => status.GetMorale(member, moraleAdjustment);

        internal void BindMorale(LegacyOpeningTeamConditionHints hints, LegacyOpeningLeague league, int memberId,
            DateTime day, bool own, Func<bool> available)
        {
            var icon = transform.Find("Member/Head/Morale").GetComponent<Image>();
            Image hit = null;
            if (own)
            {
                // The blue row's advice button covers the original morale arrow. Keep clicks
                // on the button while forwarding just the arrow's hover to UIMoraleDetail.
                hit = new GameObject("Morale", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                hit.transform.SetParent(rowButton.transform, false);
                hit.rectTransform.sizeDelta = icon.rectTransform.rect.size;
                hit.transform.position = icon.transform.position;
                hit.color = Color.clear;
                hit.canvasRenderer.cullTransparentMesh = false;
            }
            hints.BindMorale(icon, memberId, league, day, own ? null : () => Morale, hit, available);
        }

        internal LegacyOpeningMobaDraftHero Hero => hero;
        internal LegacyOpeningMobaPickSkill Skill => skill;

        internal void Refresh(bool picking, bool showWarnings, bool highThreat, bool isAdviceTarget,
            Sprite feedback, bool hasSkill, bool canRequestAdvice)
        {
            activePick.SetActive(picking);
            if (skillDown != null)
                skillDown.SetActive(hasSkill && Morale <= -3);
            if (adviceButton == null)
                return;
            activeAdvice.SetActive(isAdviceTarget);
            adviceButton.gameObject.SetActive(!isAdviceTarget && (showWarnings || feedback != null));
            adviceButton.interactable = rowButton.interactable = canRequestAdvice;
            warning.SetActive(showWarnings && !highThreat);
            highWarning.SetActive(showWarnings && highThreat);
            feedbackFace.gameObject.SetActive(feedback != null);
            feedbackFace.sprite = feedback;
        }
    }
}
