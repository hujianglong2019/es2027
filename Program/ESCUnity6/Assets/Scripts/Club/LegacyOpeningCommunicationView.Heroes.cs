using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningCommunicationView
    {
        private LegacyOpeningTrainingTargets targetPicker;
        private void SetupHeroes() => targetPicker = new LegacyOpeningTrainingTargets(root, font, TargetName, false);
        private Sprite TargetIcon(int target) => targetPicker.Icon(league, target);

        private void OpenHeroSelection(int id, int slot)
        {
            var member = System.Array.Find(Roster(), item => item.Id == id);
            if (member == null || !participants.Contains(id) || Blocked(id).Length != 0) return;
            panel.gameObject.SetActive(false);
            targetPicker.Open(league, member, chosenHeroes.GetValueOrDefault(id), slot, -Selected.TargetHeroRole, result =>
            {
                chosenHeroes[id] = result;
                panel.gameObject.SetActive(true);
                Refresh();
            }, () => panel.gameObject.SetActive(true));
        }

        // Duration, level and role choices are authored ToggleGroups. A Selectable
        // cannot share its GameObject with another Selectable, even if disabled.
        internal static Toggle BindChoice(Transform node, string name, Action action)
        {
            var toggle = node.GetComponent<Toggle>();
            toggle.name = name;
            // The original label spans the choice but runtime captions ignore raycasts.
            // Keep the full toggle rect clickable, including the area beside the checkmark.
            if (!node.TryGetComponent<Image>(out var area))
            {
                area = node.gameObject.AddComponent<Image>();
                area.color = Color.clear;
            }
            area.raycastTarget = true;
            toggle.targetGraphic.raycastTarget = true;
            foreach (var inner in node.GetComponentsInChildren<Button>(true))
                inner.enabled = false;
            toggle.onValueChanged.AddListener(selected =>
            {
                if (!selected || !toggle.isActiveAndEnabled || !toggle.IsInteractable())
                    return;
                LegacyTitleSettingsView.PlayClick();
                action();
            });
            return toggle;
        }
    }
}
