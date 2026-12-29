using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Tactic = ESportsClub.Club.LegacyPlayerCareer.PracticeTactic;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerPreparationView
    {
        // Shared controls, separate persistence. Preparation edits are saved immediately. Live edits are staged.
        internal sealed class TacticEditor
        {
            private readonly Wording text = ReadWording();
            private readonly Transform commonLanes, customLanes;
            private readonly Dropdown[] tacticOptions;
            private readonly (Tactic Field, int Offset, string[] Details, Text Description)[] tacticBindings;
            private readonly (Tactic Field, Toggle[] Options, Text Description, string[] Details)[] pairs;
            private readonly Toggle[,] laneOptions = new Toggle[3, 5];
            private IReadOnlyList<int> plan;

            internal TacticEditor(Transform tactics, Func<Tactic, int, bool> change, Func<int, int, bool> changeLane)
            {
                if (English)
                {
                    void Caption(Transform section, string path, string value)
                    {
                        var label = TextAt(section, path);
                        label.text = value;
                        FitCaption(label);
                    }
                    var panel = tactics.Find("TacticSetting");
                    Caption(panel, "Key", "Match focus");
                    Caption(panel, "Control", "Control mode");
                    Caption(panel, "Early", "Laning phase");
                    Caption(panel, "Early/Gank/Title", "Roaming and ganks");
                    Caption(panel, "Early/Lane/Title", "Lane approach");
                    Caption(panel, "Early/Lane/AdcAndSupport", "Duo lane");
                    Caption(panel, "Late", "Mid to late game");
                    Caption(panel, "Late/Attack/Title", "Lane assignments");
                    Caption(panel, "Late/Attack/CommonPanel/Text", "Players switch lanes automatically as the match develops.");
                    Caption(panel, "Late/Attack/CustomPanel/Top", "Top");
                    Caption(panel, "Late/Attack/CustomPanel/Mid", "Mid");
                    Caption(panel, "Late/Attack/CustomPanel/Bot", "Bottom");
                    Caption(panel, "Late/Defense/Title", "Defense");
                    Caption(panel, "Late/Defense/Strategy", "Defensive approach");
                }
                var setting = tactics.Find("TacticSetting");
                pairs = new[]
                {
                    Pair(Tactic.KeyPeriod, "Key/Toggles/Early", "Key/Toggles/Mid", text.keyOptions, "Key/Desc", text.keyDetails),
                    Pair(Tactic.Control, "Control/Toggles/Single", "Control/Toggles/Team", text.controlOptions, "Control/Desc", text.controlDetails),
                    Pair(Tactic.CustomLane, "Late/Attack/Toggles/Common", "Late/Attack/Toggles/Custom", text.laneMode, null, null)
                };
                TextAt(setting, "Early/Gank/Jungle").text = Positions[1];
                TextAt(setting, "Early/Gank/Mid").text = Positions[2];
                TextAt(setting, "Early/Lane/Top").text = Positions[0];
                TextAt(setting, "Early/Lane/Mid").text = Positions[2];
                tacticOptions = new Dropdown[6];
                tacticBindings = new[]
                {
                    Choice(Tactic.JungleRoam, 0, "Early/Gank/Jungle", text.gankOptions, text.gankDetails, 0),
                    Choice(Tactic.MidRoam, 1, "Early/Gank/Mid", text.gankOptions, text.gankDetails, 1),
                    Choice(Tactic.TopAttitude, 0, "Early/Lane/Top", text.laneOptions, text.laneDetails, 2),
                    Choice(Tactic.MidAttitude, 0, "Early/Lane/Mid", text.laneOptions, text.laneDetails, 3),
                    Choice(Tactic.BottomAttitude, 0, "Early/Lane/AdcAndSupport", text.laneOptions, text.laneDetails, 4),
                    Choice(Tactic.Defense, 0, "Late/Defense", text.defenseOptions, text.defenseDetails, 5)
                };

                commonLanes = setting.Find("Late/Attack/CommonPanel");
                customLanes = setting.Find("Late/Attack/CustomPanel");
                string[] lanes = { "Top", "Mid", "Bot" };
                for (int index = 0; index < lanes.Length; index++)
                {
                    int lane = index;
                    var buttons = Expand(customLanes.Find(lanes[index] + "/Positions/0"));
                    for (int j = 0; j < buttons.Length; j++)
                    {
                        int position = j;
                        var option = ToggleAt(buttons[j], $"Player Career Custom Lane {lane} {position}", Positions[position]);
                        laneOptions[lane, position] = option;
                        option.onValueChanged.AddListener(value => changeLane(position, value ? lane : -1));
                    }
                }

                (Tactic, Toggle[], Text, string[]) Pair(Tactic field, string first, string second, string[] options,
                    string detailsPath, string[] details)
                {
                    var buttons = new[] { ToggleAt(setting.Find(first), $"Player Career Tactic {field} 0", options[0]),
                        ToggleAt(setting.Find(second), $"Player Career Tactic {field} 1", options[1]) };
                    for (int i = 0; i < buttons.Length; i++)
                    {
                        int choice = i;
                        var button = buttons[i];
                        button.onValueChanged.AddListener(value =>
                        {
                            if (!value || !change(field, choice))
                                button.SetIsOnWithoutNotify(plan[(int)field] == choice);
                        });
                    }
                    return (field, buttons, detailsPath == null ? null : TextAt(setting, detailsPath), details);
                }

                (Tactic, int, string[], Text) Choice(Tactic field, int offset, string path, string[] options,
                    string[] details, int index)
                {
                    var dropdown = DropdownAt(setting, path + "/Dropdown", "Player Career Tactic " + field, options.Skip(offset));
                    tacticOptions[index] = dropdown;
                    dropdown.onValueChanged.AddListener(value =>
                    {
                        if (!change(field, value + offset))
                            dropdown.SetValueWithoutNotify(plan[(int)field] - offset);
                    });
                    return (field, offset, details, TextAt(setting, path + "/Desc"));
                }
            }

            internal bool DropdownOpen => tacticOptions.Any(item => item.transform.Find("Dropdown List") != null);

            internal void Render(IReadOnlyList<int> instructions, IReadOnlyList<int> lanes)
            {
                plan = instructions;
                foreach (var pair in pairs)
                {
                    int value = plan[(int)pair.Field];
                    for (int i = 0; i < pair.Options.Length; i++)
                        pair.Options[i].SetIsOnWithoutNotify(i == value);
                    if (pair.Description != null)
                        pair.Description.text = pair.Details[value];
                }
                for (int i = 0; i < tacticBindings.Length; i++)
                {
                    var binding = tacticBindings[i];
                    int value = plan[(int)binding.Field];
                    tacticOptions[i].SetValueWithoutNotify(value - binding.Offset);
                    binding.Description.text = binding.Details[value];
                }
                bool custom = plan[(int)Tactic.CustomLane] == 1;
                commonLanes.gameObject.SetActive(!custom);
                customLanes.gameObject.SetActive(custom);
                var missing = Enumerable.Range(0, 5).Where(position => lanes[position] < 0)
                    .Select(position => Positions[position]).ToArray();
                TextAt(customLanes, "Warning").text = missing.Length == 0 ? "" :
                    string.Format(text.missingLane, "<color=red>" + string.Join(Localize("、", ", "), missing) + "</color>");
                for (int lane = 0; lane < 3; lane++)
                    for (int position = 0; position < 5; position++)
                        laneOptions[lane, position].SetIsOnWithoutNotify(lanes[position] == lane);
            }
        }
    }
}
