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
            targetPicker.Open(league, member, chosenHeroes.GetValueOrDefault(id), slot, -Selected.TargetHeroRole, result =>
            {
                chosenHeroes[id] = result;
                Refresh();
            });
        }

        // Duration, level and role choices are authored ToggleGroups. A Selectable
        // cannot share its GameObject with another Selectable, even if disabled.
        internal static Toggle BindChoice(Transform node, string name, Action action)
        {
            var toggle = node.GetComponent<Toggle>();
            toggle.name = name;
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
