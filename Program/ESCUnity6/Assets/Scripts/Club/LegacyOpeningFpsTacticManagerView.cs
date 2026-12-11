using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using static ESportsClub.Club.LegacyOpeningFpsPresentation;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsTacticManagerView
    {
        private readonly LegacyOpeningLeague league;
        private readonly Action changed, lineupChanged;
        private readonly DateTime viewDay;
        private readonly Transform panel, profileParent;
        private GameObject profileFrame;
        private LegacyOpeningPlayerDetail playerDetail;
        private readonly Transform[] starters;
        private readonly RectTransform candidates, candidateTemplate, selectedFrame;
        private readonly GameObject roleWarning;
        private readonly List<Button> candidateButtons = new();
        private int selectedSlot;
        private readonly Transform[] maps;
        private readonly Transform[][] tacticRows;
        private int selectedMap = 1;

        internal GameObject Root { get; }

        internal LegacyOpeningFpsTacticManagerView(Transform parent, LegacyOpeningLeague league, Action changed,
            Action lineupChanged, DateTime viewDay)
        {
            this.league = league;
            this.changed = changed;
            this.lineupChanged = lineupChanged;
            this.viewDay = viewDay;
            profileParent = parent.parent;
            Root = Load("fps_tactic_manager", parent);
            Root.name = "FPS Tactic Manager";
            Root.transform.localPosition = Vector3.zero;
            panel = Root.transform.Find("Tactic");
            SetText(panel, "title", "地图战术");
            SetText(panel, "TacticExp/Title", "战术经验");
            SetText(panel, "CT_Overall/Name", "反恐精英战术总评");
            SetText(panel, "T_Overall/Name", "恐怖分子战术总评");
            panel.Find("btnAddCT").gameObject.SetActive(false);
            panel.Find("btnAddT").gameObject.SetActive(false);

            var mapScroll = panel.Find("Map/Scroll View");
            maps = LegacyOpeningFpsTacticControls.CreateRows(mapScroll, "MapItem", LegacyFpsBattlefield.AvailableMaps.Count);
            for (int index = 0; index < maps.Length; index++)
            {
                var definition = LegacyFpsBattlefield.AvailableMaps[index];
                var row = maps[index];
                row.name = "Tactic Map " + definition.MapId;
                row.Find("Map").GetComponent<Image>().sprite = Resources.Load<Sprite>(definition.TextureResourcePath);
                SetText(row, "Name", MapName(definition.MapId));
                row.GetComponent<Button>().onClick.AddListener(() =>
                {
                    selectedMap = definition.MapId;
                    Refresh();
                });
            }

            tacticRows = new[]
            {
                LegacyOpeningFpsTacticControls.CreateRows(panel.Find("TacticsCT"), "Item", 5),
                LegacyOpeningFpsTacticControls.CreateRows(panel.Find("TacticsT"), "Item", 5)
            };
            var lineup = Root.transform.Find("LineUp");
            SetText(lineup, "title", "首发阵容");
            roleWarning = lineup.Find("positionDebuffer").gameObject;
            var scroll = lineup.Find("Scroll View");
            candidates = (RectTransform)scroll.Find("playerSelect");
            candidateTemplate = (RectTransform)candidates.Find("nickname");
            candidateTemplate.gameObject.SetActive(false);
            var events = candidates.gameObject.AddComponent<EventTrigger>();
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => CloseLineup());
            events.triggers.Add(exit);
            var cancel = new EventTrigger.Entry { eventID = EventTriggerType.Cancel };
            cancel.callback.AddListener(_ => CloseLineup());
            events.triggers.Add(cancel);
            CloseLineup();

            selectedFrame = (RectTransform)scroll.Find("Viewport/Select");
            selectedFrame.GetComponent<Image>().raycastTarget = false;
            starters = LegacyOpeningFpsTacticControls.CreateRows(scroll, "0", LegacyStarterRoster.FpsSlots.Length);
            for (int index = 0; index < starters.Length; index++)
            {
                int slot = index;
                var row = starters[index];
                var swap = row.Find("0").GetComponent<Button>();
                swap.name = $"Fps Lineup Slot {slot}";
                swap.onClick.AddListener(() => OpenLineup(slot, swap.transform));
                var portrait = row.Find("Head").gameObject.AddComponent<Button>();
                portrait.transition = Selectable.Transition.None;
                portrait.onClick.AddListener(() =>
                {
                    selectedSlot = slot;
                    CloseLineup();
                    RefreshLineup();
                    OpenProfile();
                });
                SetText(swap.transform, "position", RoleLabel(LegacyStarterRoster.FpsSlots[slot]));
                SetText(row, "t1/index", (slot + 1).ToString(CultureInfo.InvariantCulture));
                row.Find("t1").GetComponent<Image>().color = new Color32(241, 138, 47, 255);
            }
            Refresh();
        }

        internal void Refresh()
        {
            RefreshLineup();
            int exp = league.FpsTactics.Experience(selectedMap);
            SetText(panel, "TacticExp/text_value", exp.ToString(CultureInfo.InvariantCulture) + "EXP");
            LegacyOpeningFpsTacticControls.Scale(panel.Find("TacticExp/EXP/CurrentExp"), Mathf.Min(1f, exp / 10000f));
            for (int index = 0; index < maps.Length; index++)
                maps[index].GetComponent<Button>().interactable = LegacyFpsBattlefield.AvailableMaps[index].MapId != selectedMap;

            for (int side = 0; side < tacticRows.Length; side++)
            {
                bool defense = side == 0;
                var options = LegacyOpeningFpsTactics.ForMap(selectedMap).Where(tactic => tactic.IsDefense == defense).ToArray();
                float total = 0;
                for (int index = 0; index < tacticRows[side].Length; index++)
                {
                    var row = tacticRows[side][index];
                    row.gameObject.SetActive(index < options.Length);
                    if (index >= options.Length)
                        continue;
                    var option = options[index];
                    row.name = "Tactic Rating " + option.Id;
                    float power = league.FpsTacticPower(league.PlayerTeam, selectedMap, option.Id);
                    total += power;
                    SetText(row, "Name", option.Name);
                    SetText(row, "Image/Text", LegacyOpeningFpsTacticControls.Points(power));
                    LegacyOpeningFpsTacticControls.Scale(row.Find("Image/power"), power);
                    var upgrade = row.Find("Btn_Levelup").GetComponent<Button>();
                    int cost = LegacyOpeningFpsTactics.NextPointCost(power);
                    SetText(row, "Btn_Levelup/Text", "提升");
                    SetText(row, "Btn_Levelup/Text_NeedExp", cost.ToString(CultureInfo.InvariantCulture) + "EXP");
                    upgrade.interactable = exp > cost;
                    upgrade.onClick.RemoveAllListeners();
                    upgrade.onClick.AddListener(() =>
                    {
                        if (!league.ImproveFpsTactic(selectedMap, option.Id))
                            return;
                        Refresh();
                        changed?.Invoke();
                    });
                }
                var overall = panel.Find(defense ? "CT_Overall/Image" : "T_Overall/Image");
                SetText(overall, "Text", ((int)(total * 100)).ToString(CultureInfo.InvariantCulture));
                LegacyOpeningFpsTacticControls.Scale(overall.Find("power"), total / options.Length);
            }
        }

        private void CloseLineup() => candidates.gameObject.SetActive(false);

        internal void HideOverlays()
        {
            CloseLineup();
            if (profileFrame != null)
                profileFrame.SetActive(false);
        }

        private void OpenProfile()
        {
            if (profileFrame == null)
            {
                profileFrame = Load("fps_lineup_profile_frame", profileParent);
                profileFrame.name = "FPS Lineup Profile";
                var frame = (RectTransform)profileFrame.transform;
                frame.anchorMin = frame.anchorMax = new Vector2(1, .5f);
                frame.anchoredPosition = new Vector2(242.5f, 1f);
                frame.Find("Btn_Close").GetComponent<Button>().onClick.AddListener(() => profileFrame.SetActive(false));
                var roster = Resources.Load<GameObject>("UI/Club/team_init");
                var details = (RectTransform)Object.Instantiate(roster.transform.Find("Detail"), frame, false);
                details.anchorMin = details.anchorMax = new Vector2(.5f, .5f);
                details.anchoredPosition = Vector2.zero;
                details.sizeDelta = frame.sizeDelta;
                var player = (RectTransform)details.Find("Member");
                foreach (Transform section in details)
                    section.gameObject.SetActive(section == player);
                player.anchorMin = player.anchorMax = new Vector2(.5f, .5f);
                player.anchoredPosition = Vector2.zero;
                playerDetail = player.GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
                playerDetail.SetEditVisible(false);
            }

            var member = league.PlayerTeam.Members[selectedSlot];
            var competition = league.GetDomesticLeagueName(league.GetEnrolledLeagueId(viewDay));
            SetText(profileFrame.transform, "Title/Text", member.Draft.PlayerIdentity.Nickname);
            profileFrame.SetActive(true);
            playerDetail.SetVisible(true);
            playerDetail.SetClubAndLeague(league.PlayerClub, competition, league.IdentityEditConfig.Colors);
            playerDetail.Show(member, league, RoleLabel, viewDay);
        }

        private void OpenLineup(int slot, Transform anchor)
        {
            selectedSlot = slot;
            RefreshLineup();
            candidates.SetParent(anchor, false);
            candidates.anchoredPosition = Vector2.zero;
            candidates.SetAsLastSibling();
            var members = league.AllPlayerMembers.ToArray();
            while (candidateButtons.Count < members.Length)
            {
                int index = candidateButtons.Count;
                var row = (RectTransform)Object.Instantiate(candidateTemplate, candidates, false);
                row.anchoredPosition = candidateTemplate.anchoredPosition - new Vector2(0, candidateTemplate.sizeDelta.y * index);
                var button = row.GetComponent<Button>();
                button.name = $"Fps Lineup Candidate {index}";
                button.onClick.AddListener(() => SelectMember(index));
                candidateButtons.Add(button);
            }
            for (int index = 0; index < candidateButtons.Count; index++)
            {
                var button = candidateButtons[index];
                button.gameObject.SetActive(index < members.Length);
                if (index >= members.Length)
                    continue;
                var draft = members[index].Draft;
                button.image.color = index < league.PlayerTeam.Members.Count ? new Color32(23, 127, 114, 255) : new Color32(34, 34, 34, 255);
                var nickname = Label(button.transform, "nickname");
                var position = Label(button.transform, "position");
                nickname.text = draft.PlayerIdentity.Nickname;
                position.text = RoleLabel(draft.Positions[0]);
                nickname.color = position.color = index == slot ? new Color32(166, 240, 101, 255) : Color.white;
            }
            candidates.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, candidateTemplate.sizeDelta.y * members.Length);
            candidates.gameObject.SetActive(true);
            OpenProfile();
        }

        private void SelectMember(int index)
        {
            if (selectedSlot != index)
            {
                int starterCount = league.PlayerTeam.Members.Count;
                if (index < starterCount)
                    league.ExchangeMobaStarters(selectedSlot, index);
                else if (!league.TryStartReserve(league.Reserves[index - starterCount], selectedSlot))
                    return;
                lineupChanged?.Invoke();
                changed?.Invoke();
            }
            OpenLineup(selectedSlot, candidates.parent);
        }

        private void RefreshLineup()
        {
            var members = league.PlayerTeam.Members;
            bool hasOffRole = false;
            for (int index = 0; index < starters.Length; index++)
            {
                var row = starters[index];
                row.gameObject.SetActive(index < members.Count);
                if (index >= members.Count)
                    continue;
                var member = members[index];
                bool offRole = !LegacyOpeningLeague.MatchesFpsRole(member, index);
                hasOffRole |= offRole;
                row.Find("positionDebuffer").gameObject.SetActive(offRole);
                row.Find("selected").gameObject.SetActive(index == selectedSlot);
                SetText(row, "name/nickName", member.Draft.PlayerIdentity.Nickname);
                BindPortrait(row.Find("Head"), member);
            }
            roleWarning.SetActive(hasOffRole);
            bool showSelection = selectedSlot < members.Count;
            selectedFrame.gameObject.SetActive(showSelection);
            if (showSelection && selectedFrame.parent != starters[selectedSlot])
            {
                selectedFrame.SetParent(starters[selectedSlot], false);
                selectedFrame.anchorMin = selectedFrame.anchorMax = new Vector2(.5f, .5f);
                selectedFrame.anchoredPosition = Vector2.zero;
                selectedFrame.SetAsFirstSibling();
            }
        }

        private static void BindPortrait(Transform head, LegacyOpeningLeague.LeagueMember member)
        {
            var identity = member.Draft.PlayerIdentity;
            bool custom = !string.IsNullOrEmpty(identity.CustomFigure);
            var face = custom ? default : LegacyRosterPortraits.ResolveFace(identity.Figure);
            SetImage("head", custom ? LegacyRosterPortraits.ResolvePlayer(identity.CustomFigure) : face.Head);
            SetImage("hair", custom ? null : face.Hair);
            SetImage("glass", custom ? null : face.Glasses);
            SetImage("bread", custom ? null : face.Beard);
            AddEyeLayer("Eyebrow", face.Brows, 2);
            AddEyeLayer("Eyes", face.Eyes, 3);

            void AddEyeLayer(string layer, Sprite sprite, int sibling)
            {
                if (head.Find(layer) == null)
                {
                    var image = Object.Instantiate(head.Find("glass").GetComponent<Image>(), head, false);
                    image.name = layer;
                    image.rectTransform.localScale = Vector3.one;
                    image.transform.SetSiblingIndex(sibling);
                }
                SetImage(layer, sprite);
            }

            void SetImage(string layer, Sprite sprite)
            {
                var image = head.Find(layer).GetComponent<Image>();
                image.sprite = sprite;
                image.enabled = sprite != null;
            }
        }

        private static string MapName(int map) => map switch
        {
            1 => "Dust2", 2 => "Cache", 3 => "Mirage", 4 => "Train", _ => "Inferno"
        };

        private static void SetText(Transform parent, string path, string value) => Label(parent, path).text = value;
    }

    internal static class LegacyOpeningFpsTacticControls
    {
        internal static Transform[] CreateRows(Transform scroll, string templateName, int count)
        {
            var content = scroll.Find("Viewport/Content");
            var template = content.Find(templateName);
            template.gameObject.SetActive(false);
            var rows = new Transform[count];
            for (int index = 0; index < count; index++)
            {
                var row = Object.Instantiate(template, content, false);
                row.gameObject.SetActive(true);
                rows[index] = row;
            }
            return rows;
        }

        internal static string Points(float power) => (power * 100).ToString("F0", CultureInfo.InvariantCulture);

        internal static void Scale(Transform bar, float power) => bar.localScale = new Vector3(power, 1, 1);

        internal static void ShowEffect(Transform effect, bool defense, float total, float current)
        {
            Scale(effect.Find("TotalValue"), total);
            var bar = effect.Find("CurrentValue").GetComponent<Image>();
            Scale(bar.transform, current);
            bar.color = defense ? new Color32(82, 125, 202, 255) : new Color32(214, 83, 71, 255);
            Label(effect, "Text").text = Points(current);
        }
    }

    internal static class LegacyOpeningFpsTacticComparison
    {
        internal static void Show(Transform parent, LegacyOpeningLeague league, Team first, Team second,
            LegacyFpsMatchSimulation simulation, Action closed) =>
            Show(parent, league, first, second, simulation.Battlefield.MapId,
                simulation.IsNextRoundDefense, simulation.GetCurrentTacticPower, closed);

        internal static GameObject ShowBeforeMatch(Transform parent, LegacyOpeningLeague league, Team first, Team second,
            int mapId, bool firstOnDefense, Action closed) =>
            Show(parent, league, first, second, mapId, side => (side == 0) == firstOnDefense, (_, _) => null, closed);

        private static GameObject Show(Transform parent, LegacyOpeningLeague league, Team first, Team second,
            int mapId, Func<int, bool> isDefense, Func<int, int, float?> currentPower, Action closed)
        {
            var root = Load("fps_tactic_comparison", parent);
            root.name = "FPS Tactic Comparison";
            root.transform.SetAsLastSibling();
            var panel = root.transform;
            var options = LegacyOpeningFpsTactics.ForMap(mapId);
            var teams = new[] { first, second };
            string[] summary = { "TacticOverAll", "TacticOverAll (1)", "TacticOverAll (2)" };
            for (int index = 0; index < teams.Length; index++)
            {
                int side = index;
                int number = side + 1;
                var header = panel.Find($"GameScoreBoard/Team{number}");
                Badge(header, "clubicon1", teams[side], league, named: false);
                Label(header, "name").text = teams[side].Name;
                var rows = LegacyOpeningFpsTacticControls.CreateRows(panel.Find($"TacticScroll View {number}"), "Item_Tactic", 5);
                string suffix = number == 1 ? "" : "2";
                var ct = panel.Find("Button_CT" + suffix).GetComponent<Button>();
                var t = panel.Find("Button_T" + suffix).GetComponent<Button>();
                ct.onClick.AddListener(() => FillRows(true));
                t.onClick.AddListener(() => FillRows(false));
                FillRows(isDefense(side));

                for (int group = 0; group < summary.Length; group++)
                {
                    var scoped = options.Where(option => group == 0 || option.IsDefense == ((group == 1) == (side == 0))).ToArray();
                    var bar = panel.Find(summary[group]);
                    float total = scoped.Sum(option => Power(option.Id));
                    float current = scoped.Sum(option => Current(option.Id));
                    LegacyOpeningFpsTacticControls.Scale(bar.Find($"team{number}_all"), total / 10f);
                    LegacyOpeningFpsTacticControls.Scale(bar.Find($"team{number}"), current / 10f);
                    Label(bar, $"team{number}_value").text = ((int)(current * 100)).ToString(CultureInfo.InvariantCulture);
                }

                float Power(int tactic) => league.FpsTacticPower(teams[side], mapId, tactic);
                float Current(int tactic) => currentPower(side, tactic) ?? Power(tactic);

                void FillRows(bool defense)
                {
                    ct.interactable = !defense;
                    t.interactable = defense;
                    var sideOptions = options.Where(option => option.IsDefense == defense).ToArray();
                    for (int rowIndex = 0; rowIndex < rows.Length; rowIndex++)
                    {
                        var row = rows[rowIndex];
                        row.gameObject.SetActive(rowIndex < sideOptions.Length);
                        if (rowIndex >= sideOptions.Length)
                            continue;
                        var option = sideOptions[rowIndex];
                        Label(row, "Text").text = option.Name;
                        LegacyOpeningFpsTacticControls.ShowEffect(row.Find("Effect"), defense, Power(option.Id), Current(option.Id));
                    }
                }
            }

            Label(panel, "Btn_Finish/Text").text = "确定";
            panel.Find("Btn_Finish").GetComponent<Button>().onClick.AddListener(() =>
            {
                root.SetActive(false);
                Object.Destroy(root);
                closed();
            });
            return root;
        }
    }
}
