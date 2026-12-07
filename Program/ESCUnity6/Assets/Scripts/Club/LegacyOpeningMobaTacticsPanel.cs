using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Instruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaTacticsPanel : MonoBehaviour
    {
        [SerializeField] private ScrollRect lineup;
        [SerializeField] private LegacyOpeningMobaTacticsRow rowTemplate;
        [SerializeField] private RectTransform swapMenu;
        [SerializeField] private Button swapOption;
        [SerializeField] private GameObject wrongPositionWarning;
        [SerializeField] private Color selectedPlayerColor, starterColor;
        [SerializeField] private float rowGap;
        [SerializeField] private Dropdown[] instructions;
        [SerializeField] private Text[] descriptions;
        [SerializeField] private string[] gankOptions, gankDescriptions, laneOptions, laneDescriptions;
        [SerializeField] private string[] positionLabels;

        private readonly LegacyOpeningMobaTacticsRow[] rows = new LegacyOpeningMobaTacticsRow[LegacyOpeningMobaTactics.StarterCount];
        private readonly Button[] choices = new Button[LegacyOpeningMobaTactics.StarterCount];
        private LegacyOpeningLeague league;
        private int swapSource;

        private void Awake()
        {
            for (int i = 0; i < instructions.Length; i++)
            {
                var instruction = (Instruction)i;
                var options = IsGank(instruction) ? gankOptions : laneOptions;
                var dropdown = instructions[i];
                dropdown.ClearOptions();
                var labels = new List<string>(options);
                if (instruction == Instruction.MidGank)
                    labels.RemoveAt(0);
                dropdown.AddOptions(labels);
                dropdown.onValueChanged.AddListener(value => ChangeInstruction(instruction, value));
            }

            var trigger = swapMenu.gameObject.AddComponent<EventTrigger>();
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => HideSwapMenu());
            trigger.triggers.Add(exit);

            for (int i = 0; i < rows.Length; i++)
            {
                int index = i;
                var row = Instantiate(rowTemplate, lineup.content, false);
                var rect = (RectTransform)row.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -i * (rect.rect.height + rowGap));
                row.Change.onClick.AddListener(() => OpenSwapMenu(index));
                row.gameObject.SetActive(true);
                rows[i] = row;

                var choice = i == 0 ? swapOption : Instantiate(swapOption, swapMenu, false);
                choice.image.color = starterColor;
                choice.onClick.AddListener(() => SwapWith(index));
                choices[i] = choice;
            }
            lineup.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                rows.Length * (((RectTransform)rowTemplate.transform).rect.height + rowGap) - rowGap);
        }

        internal void Show(LegacyOpeningLeague state)
        {
            league = state;
            gameObject.SetActive(true);
            HideSwapMenu();
            RefreshLineup();
            for (int i = 0; i < instructions.Length; i++)
            {
                var instruction = (Instruction)i;
                instructions[i].SetValueWithoutNotify(league.PlayerTeam.MobaTactics.GetInstructionOption(instruction));
                ShowDescription(instruction);
            }
            lineup.StopMovement();
            lineup.verticalNormalizedPosition = 1f;
        }

        private void ChangeInstruction(Instruction instruction, int option)
        {
            league.PlayerTeam.MobaTactics.SetInstructionOption(instruction, option);
            ShowDescription(instruction);
        }

        private void ShowDescription(Instruction instruction)
        {
            int value = league.PlayerTeam.MobaTactics.GetInstruction(instruction);
            descriptions[(int)instruction].text = (IsGank(instruction) ? gankDescriptions : laneDescriptions)[value];
        }

        private static bool IsGank(Instruction instruction) =>
            instruction is Instruction.JungleGank or Instruction.MidGank;

        private void RefreshLineup()
        {
            bool wrongPosition = false;
            for (int i = 0; i < rows.Length; i++)
            {
                var member = league.PlayerTeam.Members[i].Draft;
                bool misplaced = PositionIndex(member.Positions[0]) != i;
                rows[i].Show(member, league, positionLabels[i], PositionLabel, misplaced);
                wrongPosition |= misplaced;
            }
            wrongPositionWarning.SetActive(wrongPosition);
        }

        private void OpenSwapMenu(int index)
        {
            swapSource = index;
            swapMenu.SetParent(rows[index].Change.transform, false);
            swapMenu.anchoredPosition = Vector2.zero;
            swapMenu.SetParent(lineup.transform.parent, true);
            swapMenu.SetAsLastSibling();
            for (int i = 0; i < choices.Length; i++)
            {
                var player = league.PlayerTeam.Members[i].Draft;
                var text = choices[i].GetComponentsInChildren<Text>(true);
                text[0].text = player.PlayerIdentity.Nickname;
                text[1].text = PositionLabel(player.Positions[0]);
                text[0].color = text[1].color = i == index ? selectedPlayerColor : Color.white;
            }
            swapMenu.gameObject.SetActive(true);
        }

        private void SwapWith(int index)
        {
            league.ExchangeMobaStarters(swapSource, index);
            HideSwapMenu();
            RefreshLineup();
        }

        private void HideSwapMenu() => swapMenu.gameObject.SetActive(false);
        private void OnDisable()
        {
            HideSwapMenu();
            foreach (var instruction in instructions)
                instruction.Hide();
        }

        private string PositionLabel(string position) => positionLabels[PositionIndex(position)];

        private static int PositionIndex(string position) => position switch
        {
            "Top" => 0, "Jungle" => 1, "Mid" => 2, "Adc" => 3, "Support" => 4,
            _ => throw new ArgumentOutOfRangeException(nameof(position), position, "Unknown opening MOBA position.")
        };
    }
}
