using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerQualifierPointView
    {
        private static readonly string[] AbilityNames = { "单杀", "团战", "发育", "意识", "判断" };
        private readonly GameObject root;
        private readonly Action refreshCaptions;
        private readonly Text[] statNames = new Text[5];
        private readonly Func<int[], bool> complete;
        private readonly Text remaining;
        private readonly LegacyRosterAbilityPolygon originalAbility, increasedAbility;
        private readonly Text[] statValues = new Text[5], radarLabels = new Text[5];
        private readonly Button[] add = new Button[5], reduce = new Button[5];
        private readonly float[] baseAbility = new float[5];
        private readonly int[] assigned = new int[5];
        private int pointBudget;

        internal LegacyPlayerCareerQualifierPointView(Transform parent, Font font, Func<int[], bool> complete)
        {
            this.complete = complete;
            root = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/Qualifier/allocate", parent,
                "Original Player Career Qualifier Ability Points", font);
            var panel = root.transform;
            if (root.TryGetComponent<CanvasGroup>(out var group))
                group.alpha = 1f;
            panel.Find("Bg/Title").GetComponent<Text>().text = "提升选手比赛能力";
            remaining = Read(panel, "TextPoints", "Player Career Qualifier Remaining Ability Points");

            var chart = panel.Find("AbilityValueNew");
            increasedAbility = chart.GetComponent<LegacyRosterAbilityPolygon>();
            originalAbility = chart.Find("AbilityValue").GetComponent<LegacyRosterAbilityPolygon>();
            originalAbility.raycastTarget = increasedAbility.raycastTarget = false;
            var labels = chart.Find("AbilityValue/AbilityBg/Ability");

            for (int index = 0; index < AbilityNames.Length; index++)
            {
                int stat = index;
                var row = panel.Find($"Ability{index + 1}");
                statNames[index] = Read(row, "AbilityName");
                statValues[index] = Read(row, "Text", $"Player Career Qualifier Ability Value {index}");
                radarLabels[index] = Read(labels, $"txt_abilityName{index + 1}");
                add[index] = Bind(row, "ButtonAdd", $"Add Player Career Qualifier Ability {index}", () => Adjust(stat, 1));
                reduce[index] = Bind(row, "ButtonReduce", $"Reduce Player Career Qualifier Ability {index}", () => Adjust(stat, -1));
            }

            var bottom = panel.Find("BottomBar");
            Bind(bottom, "BtnConfirm", "Confirm Player Career Qualifier Ability Points", () => TryConfirm())
                .GetComponentInChildren<Text>(true).text = "确定";
            Bind(bottom, "BtnBack", "Return Player Career Qualifier Ability Points", () => TryBack())
                .GetComponentInChildren<Text>(true).text = "返回";
            refreshCaptions = LegacyTitleGameSettings.BindCaptions(root);
            Hide();
        }

        internal bool IsOpen => root.activeInHierarchy;

        internal void Show(LegacyPlayerCareer career)
        {
            pointBudget = career.AvailableAbilityPoints;
            for (int index = 0; index < baseAbility.Length; index++)
                baseAbility[index] = career.CareerBattleAbility(index);
            Array.Clear(assigned, 0, assigned.Length);
            root.transform.SetAsLastSibling();
            root.SetActive(true);
            Refresh();
        }

        internal void Hide() => root.SetActive(false);

        internal bool TryBack() => Finish(new int[assigned.Length]);

        internal bool TryConfirm() => Finish((int[])assigned.Clone());

        private bool Finish(int[] allocation)
        {
            if (!IsOpen || !complete(allocation))
                return false;
            Hide();
            return true;
        }

        private void Adjust(int stat, int change)
        {
            if (!IsOpen || (change > 0
                ? assigned.Sum() == pointBudget || (int)baseAbility[stat] + assigned[stat] >= 100
                : assigned[stat] == 0))
                return;
            assigned[stat] += change;
            Refresh();
        }

        private void Refresh()
        {
            int points = pointBudget - assigned.Sum();
            refreshCaptions();
            remaining.text = LegacyTitleGameSettings.Localize($"剩余可分配点数：{points}", $"Points remaining  {points}");
            var names = LegacyTitleGameSettings.English ? LegacyOpeningPlayerAbility.EnglishMoba : AbilityNames;
            for (int index = 0; index < assigned.Length; index++)
            {
                int value = (int)baseAbility[index];
                int adjustment = assigned[index];
                statValues[index].text = adjustment == 0 ? value.ToString() : $"{value}  <color=#497C14>+{adjustment}</color>";
                statNames[index].text = names[index];
                radarLabels[index].text = $"{names[index]}({value + adjustment})";
                add[index].interactable = points > 0 && value + adjustment < 100;
                reduce[index].interactable = adjustment > 0;
            }
            originalAbility.Show(baseAbility.Select(value => 10f * Mathf.Sqrt(value)).ToArray());
            increasedAbility.Show(baseAbility.Select((value, index) => 10f * Mathf.Sqrt(value + assigned[index])).ToArray());
        }

        private static Button Bind(Transform panel, string path, string name, Action action)
        {
            var button = LegacyOpeningCareerMenu.Bind(panel, path, name, action.Invoke);
            button.gameObject.SetActive(true);
            return button;
        }

        private static Text Read(Transform panel, string path, string name = null)
        {
            var label = panel.Find(path).GetComponent<Text>();
            label.raycastTarget = false;
            if (name != null)
                label.name = name;
            return label;
        }
    }
}
