using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Staff = ESportsClub.Club.LegacyOpeningStaff;
using static ESportsClub.Club.LegacyOpeningCareerMenu;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStaffCenterView
    {
        private RectTransform specialties, specialtyInfo;
        private ScrollRect specialtyScroll;
        private Transform specialtyRows;
        private bool specialtiesExpanded;
        private LegacyOpeningObserverArea scoutingArea;
        private Text scoutingAbilities;
        private System.Action refreshAreaCaptions;

        private void CreateCoachSpecialties(Transform profile)
        {
            var viewport = new GameObject("Coach Specialties Viewport", typeof(RectTransform), typeof(RectMask2D),
                typeof(Image), typeof(ScrollRect));
            var bounds = (RectTransform)viewport.transform;
            bounds.SetParent(profile, false);
            bounds.anchorMin = new Vector2(0.5f, 0);
            bounds.anchorMax = new Vector2(0.5f, 1);
            bounds.offsetMin = new Vector2(-227.5f, 16);
            bounds.offsetMax = new Vector2(227.5f, -410);
            viewport.GetComponent<Image>().color = Color.clear;
            specialties = (RectTransform)Instantiate("UI/Club/staff_coach_specialties", bounds,
                "Original Coach Specialties", font).transform;
            specialties.anchorMin = specialties.anchorMax = specialties.pivot = new Vector2(0, 1);
            specialties.anchoredPosition = Vector2.zero;
            LegacyTitleGameSettings.FitCaption(specialties.Find("Title").GetComponent<Text>());
            specialtyRows = specialties.Find("content");
            specialtyScroll = viewport.GetComponent<ScrollRect>();
            specialtyScroll.viewport = bounds;
            specialtyScroll.content = specialties;
            specialtyScroll.horizontal = false;
            specialtyScroll.movementType = ScrollRect.MovementType.Clamped;
            specialtyScroll.scrollSensitivity = 32;
            ClearOriginalAction(specialties.Find("Title/Button").GetComponent<Button>(), () =>
            {
                specialtiesExpanded = !specialtiesExpanded;
                ArrangeSpecialties();
            });

            specialtyInfo = (RectTransform)Instantiate("UI/Club/staff_coach_activity_info", profile,
                "Original Coach Specialty Details", font).transform;
            var tooltip = specialtyInfo.gameObject.AddComponent<CanvasGroup>();
            tooltip.blocksRaycasts = tooltip.interactable = false;
            specialtyInfo.gameObject.SetActive(false);
        }

        private void ShowStaffSpecialties(Staff person, bool coach)
        {
            specialtyInfo.gameObject.SetActive(false);
            specialties.gameObject.SetActive(coach);
            var viewport = specialtyScroll.viewport;
            viewport.offsetMax = new Vector2(viewport.offsetMax.x, coach ? -410 : -458);
            if (!coach && scoutingArea == null)
            {
                var source = Resources.Load<GameObject>("UI/Club/team_init").GetComponentInChildren<LegacyOpeningObserverArea>(true);
                scoutingArea = Object.Instantiate(source, viewport, false);
                scoutingArea.name = "Staff Scouting Areas";
                foreach (var label in scoutingArea.GetComponentsInChildren<Text>(true))
                    label.font = font;
                refreshAreaCaptions = LegacyTitleGameSettings.BindCaptions(scoutingArea.gameObject);
                scoutingAbilities = LegacyOpeningScheduleView.Label("Staff Scouting Abilities", viewport.parent, font,
                    "", 18, new Vector2(.5f, 1), new Vector2(.5f, 1));
                scoutingAbilities.rectTransform.sizeDelta = new Vector2(440, 42);
                scoutingAbilities.rectTransform.anchoredPosition = new Vector2(0, -433);
            }
            if (scoutingArea != null)
            {
                scoutingArea.gameObject.SetActive(!coach);
                scoutingAbilities.gameObject.SetActive(!coach);
            }
            if (coach)
            {
                specialtyScroll.content = specialties;
                ShowCoachSpecialties(person);
                return;
            }

            refreshAreaCaptions();
            scoutingArea.Show(person.ScoutingAreas);
            scoutingAbilities.text = LegacyTitleGameSettings.Localize(
                $"考察当前状态 {person.Abilities[0]:0.#}    考察未来潜力 {person.Abilities[1]:0.#}",
                $"Scout current ability {person.Abilities[0]:0.#}    Scout potential {person.Abilities[1]:0.#}");
            specialtyScroll.content = (RectTransform)scoutingArea.transform;
            specialtyScroll.StopMovement();
            specialtyScroll.content.anchoredPosition = Vector2.zero;
        }

        private void ShowCoachSpecialties(Staff coach)
        {
            var authored = specialtyRows.GetChild(1);
            for (int index = 0; index < coach.TeamActivities.Count; index++)
            {
                int child = index + 1;
                var row = child < specialtyRows.childCount ? specialtyRows.GetChild(child) :
                    Object.Instantiate(authored.gameObject, specialtyRows, false).transform;
                var item = coach.TeamActivities[index];
                row.name = "Coach Specialty " + item.Id;
                var rect = (RectTransform)row;
                rect.anchoredPosition = new Vector2(0, -108 * index);
                row.gameObject.SetActive(true);
                LegacyOpeningTeamActivityCard.Show(row, item, true);
                var info = (RectTransform)row.Find("i");
                var trigger = info.GetComponent<EventTrigger>() ?? info.gameObject.AddComponent<EventTrigger>();
                trigger.triggers.Clear();
                AddPointer(trigger, EventTriggerType.PointerEnter, () =>
                {
                    LegacyOpeningTeamActivityCard.Show(specialtyInfo.Find("Activity"), item);
                    ShowSpecialtyInfo(info);
                });
                AddPointer(trigger, EventTriggerType.PointerExit, () => specialtyInfo.gameObject.SetActive(false));
            }

            for (int index = coach.TeamActivities.Count + 1; index < specialtyRows.childCount; index++)
                specialtyRows.GetChild(index).gameObject.SetActive(false);
            specialtiesExpanded = true;
            ArrangeSpecialties();
            specialties.anchoredPosition = Vector2.zero;
            specialtyScroll.StopMovement();
        }

        private static void ClearOriginalAction(Button button, UnityEngine.Events.UnityAction action)
        {
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(action);
        }

        private static void AddPointer(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        private void ArrangeSpecialties()
        {
            specialtyInfo.gameObject.SetActive(false);
            int count = 0;
            for (int index = 1; index < specialtyRows.childCount; index++)
                if (specialtyRows.GetChild(index).gameObject.activeSelf)
                    count++;
            specialtyRows.gameObject.SetActive(specialtiesExpanded);
            var rows = (RectTransform)specialtyRows;
            rows.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 108 * count);
            specialties.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 37 + (specialtiesExpanded ? 108 * count : 0));
        }

        private void ShowSpecialtyInfo(RectTransform target)
        {
            var canvas = target.GetComponentInParent<Canvas>();
            Camera camera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            Vector3 upperRight = target.TransformPoint(new Vector3(target.rect.xMax, target.rect.yMax));
            bool aboveMidpoint = RectTransformUtility.WorldToScreenPoint(camera, upperRight).y > Screen.height / 2f;
            var targetEdge = new Vector3(target.rect.xMax, aboveMidpoint ? target.rect.yMax : target.rect.yMin);
            specialtyInfo.pivot = aboveMidpoint ? Vector2.one : Vector2.right;
            specialtyInfo.position = target.TransformPoint(targetEdge);
            specialtyInfo.gameObject.SetActive(true);
        }
    }
}
