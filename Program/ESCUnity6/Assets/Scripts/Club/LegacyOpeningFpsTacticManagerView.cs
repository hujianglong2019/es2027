using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;
using Object = UnityEngine.Object;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;
using static ESportsClub.Club.LegacyOpeningFpsPresentation;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsTacticManagerView
    {
        private readonly LegacyOpeningLeague league;
        private readonly Action changed, lineupChanged;
        private readonly Action<Member, PlayerContractAction, Action> openContract;
        private readonly DateTime viewDay;
        private readonly LegacyOpeningLeague.PlayerFixture fixture;
        private readonly Transform panel, profileParent;
        private GameObject profileFrame;
        private Button editProfileSlot;
        private LegacyOpeningPlayerDetail playerDetail;
        private LegacyOpeningRosterEditor profileEditor;
        private RectTransform editorHost;
        private readonly Transform[] starters;
        private readonly RectTransform candidates, candidateTemplate, selectedFrame;
        private readonly Text roleWarning;
        private readonly List<Button> candidateButtons = new();
        private Member[] lineupSnapshot = Array.Empty<Member>();
        private int selectedSlot;
        private readonly Transform[] maps;
        private readonly Transform[][] tacticRows;
        private int selectedMap = 1;

        internal GameObject Root { get; }
        internal int SelectedMap => selectedMap;

        internal LegacyOpeningFpsTacticManagerView(Transform parent, LegacyOpeningLeague league, Action changed,
            Action lineupChanged, DateTime viewDay, LegacyOpeningLeague.PlayerFixture fixture, Action<Member, PlayerContractAction, Action> openContract)
        {
            this.league = league;
            this.changed = changed;
            this.lineupChanged = lineupChanged;
            this.openContract = openContract;
            this.viewDay = viewDay;
            this.fixture = fixture;
            profileParent = parent.parent;
            Root = Load("fps_tactic_manager", parent);
            Root.name = "FPS Tactic Manager";
            Root.transform.localPosition = Vector3.zero;
            panel = Root.transform.Find("Tactic");
            SetText(panel, "TacticExp/Title", Localize("战术经验", "Tactic XP"));
            SetText(panel, "CT_Overall/Name", Localize("反恐精英战术总评", "CT tactic rating"));
            SetText(panel, "T_Overall/Name", Localize("恐怖分子战术总评", "T tactic rating"));
            panel.Find("btnAddCT").gameObject.SetActive(false);
            panel.Find("btnAddT").gameObject.SetActive(false);

            var mapScroll = panel.Find("Map/Scroll View");
            maps = LegacyOpeningFpsTacticControls.CreateRows(mapScroll, "MapItem", LegacyFpsBattlefield.AvailableMaps.Count);
            for (int index = 0; index < maps.Length; index++)
            {
                var definition = LegacyFpsBattlefield.AvailableMaps[index];
                var row = maps[index];
                row.name = "Tactic Map " + definition.MapId;
                row.GetComponent<Button>().transition = Selectable.Transition.None;
                row.Find("Map").GetComponent<Image>().sprite = Resources.Load<Sprite>(definition.TextureResourcePath);
                SetText(row, "Name", MapName(definition.MapId));
                row.GetComponent<Button>().onClick.AddListener(() => SelectMap(definition.MapId));
            }

            tacticRows = new[]
            {
                LegacyOpeningFpsTacticControls.CreateRows(panel.Find("TacticsCT"), "Item", 5),
                LegacyOpeningFpsTacticControls.CreateRows(panel.Find("TacticsT"), "Item", 5)
            };
            var lineup = Root.transform.Find("LineUp");
            SetText(lineup, "title", Localize("首发阵容", "Starting lineup"));
            roleWarning = Label(lineup, "positionDebuffer");
            roleWarning.rectTransform.anchorMin = roleWarning.rectTransform.anchorMax = new Vector2(.5f, 1);
            roleWarning.rectTransform.anchoredPosition = new Vector2(-335, -20.7f);
            var scroll = lineup.Find("Scroll View");
            candidates = (RectTransform)scroll.Find("playerSelect");
            candidateTemplate = (RectTransform)candidates.Find("nickname");
            candidateTemplate.gameObject.SetActive(false);
            var events = candidates.gameObject.AddComponent<EventTrigger>();
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => CancelPreview());
            events.triggers.Add(exit);
            var cancel = new EventTrigger.Entry { eventID = EventTriggerType.Cancel };
            cancel.callback.AddListener(_ => CancelPreview());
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
                swap.onClick.AddListener(() => EditStarter(slot));
                // UITeamTacticFPSLineup binds the whole card. The position button handles its own clicks.
                var card = row.gameObject.AddComponent<Button>();
                card.name = $"FPS Starter Card {slot}";
                card.targetGraphic = row.Find("bg").GetComponent<Image>();
                card.transition = Selectable.Transition.None;
                card.onClick.AddListener(() =>
                {
                    selectedSlot = slot;
                    CloseLineup();
                    RefreshLineup();
                    OpenProfile();
                });
                SetText(swap.transform, "position", RoleLabel(LegacyStarterRoster.FpsSlots[slot]));
                SetPoints(row, "t1/index", (slot + 1).ToString(CultureInfo.InvariantCulture));
                row.Find("t1").GetComponent<Image>().color = new Color32(241, 138, 47, 255);
            }
            Refresh();
        }

        internal void SelectMap(int mapId)
        {
            selectedMap = mapId;
            Refresh();
        }

        internal void Refresh()
        {
            RefreshLineup();
            int exp = league.FpsTactics.Experience(selectedMap);
            string name = MapName(selectedMap);
            FitCaption(Label(panel, "title"), Localize($"{name} 战术", $"{name} tactics"), 24);
            string unit = Localize(" 经验", " XP");
            SetText(panel, "TacticExp/text_value", exp.ToString(CultureInfo.InvariantCulture) + unit);
            LegacyOpeningFpsTacticControls.Scale(panel.Find("TacticExp/EXP/CurrentExp"), Mathf.Min(1f, exp / 10000f));
            for (int index = 0; index < maps.Length; index++)
            {
                bool current = LegacyFpsBattlefield.AvailableMaps[index].MapId == selectedMap;
                maps[index].GetComponent<Button>().interactable = !current;
                maps[index].GetComponent<Image>().color = current
                    ? new Color32(36, 46, 86, 255) : new Color32(79, 85, 113, 46);
            }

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
                    SetPoints(row, "Image/Text", LegacyOpeningFpsTacticControls.Points(power));
                    var bar = row.Find("Image/power");
                    LegacyOpeningFpsTacticControls.Scale(bar, power);
                    bar.GetComponent<Image>().color = panel.Find(defense ? "CT_Overall/Image/power" :
                        "T_Overall/Image/power").GetComponent<Image>().color;
                    var upgrade = row.Find("Btn_Levelup").GetComponent<Button>();
                    int cost = LegacyOpeningFpsTactics.NextPointCost(power);
                    SetPoints(row, "Btn_Levelup/Text", "+1");
                    FitCaption(Label(row, "Btn_Levelup/Text_NeedExp"), cost.ToString(CultureInfo.InvariantCulture) + unit, 18);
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
                SetPoints(overall, "Text", ((int)(total * 100)).ToString(CultureInfo.InvariantCulture));
                LegacyOpeningFpsTacticControls.Scale(overall.Find("power"), total / options.Length);
            }
        }

        private void CloseLineup()
        {
            candidates.gameObject.SetActive(false);
            SetText(Root.transform, "LineUp/title", Localize("首发阵容", "Starting lineup"));
        }

        private void CancelPreview()
        {
            if (!candidates.gameObject.activeSelf)
                return;
            CloseLineup();
            RefreshLineup();
            if (profileFrame != null && profileFrame.activeSelf && selectedSlot < league.PlayerTeam.Members.Count)
                OpenProfile();
        }

        internal void HideOverlays()
        {
            profileEditor?.Close();
            CloseLineup();
            if (profileFrame != null)
                profileFrame.SetActive(false);
        }

        internal static LegacyOpeningPlayerDetail CreateProfile(Transform parent, out GameObject root)
        {
            var profile = Load("fps_lineup_profile_frame", parent);
            root = profile;
            var frame = (RectTransform)profile.transform;
            frame.Find("Btn_Close").GetComponent<Button>().onClick.AddListener(() => profile.SetActive(false));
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
            var playerDetail = player.GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
            playerDetail.SetEditVisible(false);
            return playerDetail;
        }

        internal static Button CreateLineupButton(RectTransform frame, out Text caption)
        {
            var close = frame.Find("Btn_Close");
            close.SetAsLastSibling();
            var edit = Object.Instantiate(close.GetComponent<Button>(), frame, false);
            edit.name = "Edit Starting Slot";
            var rect = (RectTransform)edit.transform;
            rect.anchoredPosition = new Vector2(-162, -32);
            rect.sizeDelta = new Vector2(136, 42);
            rect.Find("Image").gameObject.SetActive(false);
            caption = Object.Instantiate(Label(frame, "Title/Text"), rect, false);
            caption.rectTransform.anchorMin = Vector2.zero;
            caption.rectTransform.anchorMax = Vector2.one;
            caption.rectTransform.offsetMin = caption.rectTransform.offsetMax = Vector2.zero;
            return edit;
        }

        private void OpenProfile(Member preview = null)
        {
            if (profileFrame == null)
            {
                playerDetail = CreateProfile(profileParent, out profileFrame);
                profileFrame.name = "FPS Lineup Profile";
                var frame = (RectTransform)profileFrame.transform;
                frame.anchorMin = frame.anchorMax = new Vector2(1, .5f);
                frame.anchoredPosition = new Vector2(242.5f, 1f);
                editProfileSlot = CreateLineupButton(frame, out var caption);
                FitCaption(caption, Localize("调整首发", "Edit lineup"), 19);
                editProfileSlot.onClick.AddListener(() => EditStarter(selectedSlot));
                playerDetail.BindEdit(EditPlayer);
                frame.Find("Btn_Close").GetComponent<Button>().onClick.AddListener(CancelPreview);
            }

            var member = preview ?? league.PlayerTeam.Members[selectedSlot];
            var competition = fixture == null ? league.GetDomesticLeagueName(league.GetEnrolledLeagueId(viewDay))
                : CompetitionName(league, fixture);
            bool canManage = !candidates.gameObject.activeSelf;
            editProfileSlot.gameObject.SetActive(canManage);
            playerDetail.SetEditVisible(canManage);
            playerDetail.BindPregameContracts(canManage ? OpenStarterContract : null);
            FitCaption(Label(profileFrame.transform, "Title/Text"), member.Draft.PlayerIdentity.Nickname, 20);
            profileFrame.SetActive(true);
            playerDetail.SetVisible(true);
            playerDetail.SetClubAndLeague(league.PlayerClub, competition, league.IdentityEditConfig.Colors);
            playerDetail.Show(member, league, RoleLabel, viewDay);
        }

        private void OpenStarterContract(Member player, PlayerContractAction action) => openContract(player, action, () =>
        {
            int slot = league.PlayerTeam.Members.ToList().FindIndex(member => member.Id == player.Id);
            if (slot >= 0)
                selectedSlot = slot;
            RefreshLineup();
            if (slot < 0)
            {
                profileFrame.SetActive(false);
                return;
            }
            OpenProfile();
        });

        private void EditPlayer()
        {
            if (!profileFrame.activeInHierarchy || candidates.gameObject.activeSelf ||
                selectedSlot >= league.PlayerTeam.Members.Count)
                return;

            if (profileEditor == null)
            {
                // Keep the modal with this preparation page, but cover the whole home screen like UITeamMemberEdit.
                editorHost = new GameObject("FPS Lineup Editor", typeof(RectTransform)).GetComponent<RectTransform>();
                editorHost.SetParent(profileParent, false);
                var inputs = LegacyOpeningFreeMarketView.ProfileControls((RectTransform)profileFrame.transform);
                profileEditor = new LegacyOpeningRosterEditor(editorHost, inputs, _ =>
                {
                    // Applying an identity replaces the member object and can edit other slots on the same page.
                    RefreshLineup();
                    OpenProfile();
                    lineupChanged?.Invoke();
                    changed?.Invoke();
                });
            }
            var home = (RectTransform)profileParent.parent;
            editorHost.sizeDelta = home.rect.size;
            editorHost.position = home.TransformPoint(home.rect.center);
            editorHost.SetAsLastSibling();
            profileEditor.Open(league, league.PlayerTeam.Members[selectedSlot].Id);
        }

        internal void EditStarter(int slot) => OpenLineup(slot, starters[slot].Find($"Fps Lineup Slot {slot}"));

        private void OpenLineup(int slot, Transform anchor)
        {
            selectedSlot = slot;
            SetText(Root.transform, "LineUp/title", Localize("首发阵容", "Starting lineup"));
            RefreshLineup();
            candidates.SetParent(anchor, false);
            candidates.anchoredPosition = Vector2.zero;
            candidates.SetAsLastSibling();
            var members = lineupSnapshot = league.AllPlayerMembers.ToArray();
            while (candidateButtons.Count < members.Length)
            {
                int index = candidateButtons.Count;
                var row = (RectTransform)Object.Instantiate(candidateTemplate, candidates, false);
                row.anchoredPosition = candidateTemplate.anchoredPosition - new Vector2(0, candidateTemplate.sizeDelta.y * index);
                var button = row.GetComponent<Button>();
                button.name = $"Fps Lineup Candidate {index}";
                var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
                enter.callback.AddListener(_ =>
                {
                    if (button.isActiveAndEnabled && index < lineupSnapshot.Length && league.AllPlayerMembers.SequenceEqual(lineupSnapshot))
                        PreviewMember(index, button.interactable);
                });
                row.gameObject.AddComponent<EventTrigger>().triggers.Add(enter);
                button.onClick.AddListener(() => SelectMember(index));
                candidateButtons.Add(button);
            }
            // The original 102-wide column fits short nicknames. Let long entries
            // expand the pop-up to the left without pushing the role or penalty off screen.
            var measure = Label(candidateTemplate, "nickname");
            measure.fontSize = 16;
            measure.supportRichText = false;
            float nameWidth = 102;
            foreach (var member in members)
            {
                measure.text = member.Draft.PlayerIdentity.Nickname;
                nameWidth = Mathf.Max(nameWidth, Mathf.Ceil(measure.preferredWidth) + 4);
            }
            nameWidth = Mathf.Min(228, nameWidth);
            candidates.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, nameWidth + 160);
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
                button.GetComponent<LayoutElement>().preferredWidth = nameWidth + 150;
                nickname.rectTransform.anchorMax = new Vector2(0, 1);
                nickname.rectTransform.offsetMin = new Vector2(5, 0);
                nickname.rectTransform.offsetMax = new Vector2(nameWidth + 5, 0);
                position.rectTransform.offsetMin = new Vector2(nameWidth + 17, 0);
                position.rectTransform.offsetMax = new Vector2(-5, 0);
                bool bench = index >= league.PlayerTeam.Members.Count;
                button.interactable = !bench || league.HasFpsReserveContract(members[index], viewDay);
                FitRosterName(nickname, draft.PlayerIdentity.Nickname, 18);
                string role = RoleLabel(draft.Positions[0]);
                if (!LegacyOpeningLeague.MatchesFpsRole(members[index], slot))
                    role += " −10%";
                FitCaption(position, button.interactable ? role : Localize("合同已到期", "Expired"), 18);
                nickname.color = position.color = index == slot ? new Color32(166, 240, 101, 255) : Color.white;
            }
            candidates.gameObject.SetActive(true);
            // The original layout group includes padding and spacing in addition to row heights.
            LayoutRebuilder.ForceRebuildLayoutImmediate(candidates);
            var canvas = candidates.GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                var bounds = (RectTransform)canvas.rootCanvas.transform;
                var min = bounds.InverseTransformPoint(candidates.TransformPoint(candidates.rect.min));
                var max = bounds.InverseTransformPoint(candidates.TransformPoint(candidates.rect.max));
                candidates.position += bounds.TransformVector(new Vector3(
                    Mathf.Max(0, bounds.rect.xMin - min.x) + Mathf.Min(0, bounds.rect.xMax - max.x),
                    Mathf.Max(0, bounds.rect.yMin - min.y) + Mathf.Min(0, bounds.rect.yMax - max.y), 0));
            }
            OpenProfile();
        }

        private void PreviewMember(int index, bool available)
        {
            var member = lineupSnapshot[index];
            OpenProfile(member);
            ShowRoleImpact(available && index != selectedSlot ? index : -1);
            var title = Label(Root.transform, "LineUp/title");
            if (!available)
                FitCaption(title, Localize("合同已到期", "Contract expired"), 20);
            else if (fixture == null || index == selectedSlot)
                FitCaption(title, Localize("首发阵容", "Starting lineup"), 20);
            else if (!league.Settings.IsEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult))
                FitCaption(title, Localize("不结算胜场奖金", "No win bonuses paid"), 20);
            else
            {
                // Swapping starters keeps both eligible. A reserve may already have played a map.
                long delta = 0;
                if (index >= league.PlayerTeam.Members.Count)
                {
                    long Total(Member outgoing, Member incoming) => league.ProjectFpsBonuses(fixture, outgoing, incoming)
                        .Where(row => row.Starts || row.FirstMap > 0).Sum(row => row.Bonus);
                    delta = Total(lineupSnapshot[selectedSlot], member) - Total(null, null);
                }
                string amount = FormatMoney(delta, true);
                FitCaption(title, Localize($"预计胜场奖金支出变化 {amount}", $"Est. win bonus cost change {amount}"), 20);
            }
        }

        private void SelectMember(int index)
        {
            if (!candidates.gameObject.activeInHierarchy || index >= lineupSnapshot.Length ||
                !candidateButtons[index].interactable)
                return;
            if (!league.AllPlayerMembers.SequenceEqual(lineupSnapshot) ||
                (selectedSlot != index && !league.TryChangeFpsLineupOn(viewDay, selectedSlot,
                    lineupSnapshot[selectedSlot], lineupSnapshot[index])))
            {
                CloseLineup();
                RefreshLineup();
                if (selectedSlot < league.PlayerTeam.Members.Count)
                    OpenProfile();
                FitCaption(Label(Root.transform, "LineUp/title"),
                    Localize("阵容未变，请重新选择", "Lineup unchanged. Select again."), 20);
                return;
            }
            if (selectedSlot != index)
            {
                lineupChanged?.Invoke();
                changed?.Invoke();
            }
            OpenLineup(selectedSlot, candidates.parent);
        }

        private void ShowRoleImpact(int incoming = -1)
        {
            // A starter swap can put both players out of position. A reserve replaces only one.
            var members = league.PlayerTeam.Members;
            var affected = new List<int>();
            for (int slot = 0; slot < starters.Length && slot < members.Count; slot++)
            {
                var member = incoming >= 0 && slot == selectedSlot ? lineupSnapshot[incoming]
                    : slot == incoming ? lineupSnapshot[selectedSlot] : members[slot];
                if (!LegacyOpeningLeague.MatchesFpsRole(member, slot))
                    affected.Add(slot + 1);
            }
            roleWarning.gameObject.SetActive(incoming >= 0 || affected.Count != 0);
            if (!roleWarning.gameObject.activeSelf)
                return;
            string slots = string.Join(", ", affected.Select(number => $"#{number}"));
            string message = incoming < 0 ? Localize($"非擅长位置 {slots} · 比赛能力 −10%", $"Off role: {slots} · Match abilities −10%")
                : affected.Count == 0 ? Localize("调整后全员位置匹配", "After change: all roles match")
                : Localize($"调整后非擅长位 {slots} · 能力 −10%", $"After change: {slots} · Abilities −10%");
            FitCaption(roleWarning, message, 16);
        }

        private void RefreshLineup()
        {
            var members = league.PlayerTeam.Members;
            for (int index = 0; index < starters.Length; index++)
            {
                var row = starters[index];
                row.gameObject.SetActive(index < members.Count);
                if (index >= members.Count)
                    continue;
                var member = members[index];
                bool offRole = !LegacyOpeningLeague.MatchesFpsRole(member, index);
                row.Find("positionDebuffer").gameObject.SetActive(offRole);
                row.Find("selected").gameObject.SetActive(index == selectedSlot);
                var nickname = Label(row, "name/nickName");
                nickname.rectTransform.sizeDelta = new Vector2(20, 0);
                FitRosterName(nickname, member.Draft.PlayerIdentity.Nickname, 18);
                BindPortrait(row.Find("Head"), member);
            }
            ShowRoleImpact();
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

        internal static void BindPortrait(Transform head, LegacyOpeningLeague.LeagueMember member)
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
                // Eye layers inherit the inactive glasses template in the original lineup.
                image.gameObject.SetActive(sprite != null);
                image.enabled = sprite != null;
            }
        }

        private static string MapName(int map) => map switch
        {
            1 => "Dust2", 2 => "Cache", 3 => "Mirage", 4 => "Train", _ => "Inferno"
        };

        private static void SetPoints(Transform parent, string path, string value)
        {
            // The replacement font's line height exceeds the original 21–25 px boxes.
            var text = Label(parent, path);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = value;
        }

        private static void SetText(Transform parent, string path, string value)
        {
            var text = Label(parent, path);
            text.resizeTextForBestFit = true;
            text.resizeTextMaxSize = text.fontSize;
            text.resizeTextMinSize = Math.Min(14, text.fontSize);
            text.text = value;
        }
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
            LegacyFpsMatchSimulation simulation, bool openingRound, IReadOnlyList<LegacyFpsTacticOption> available,
            int selected, bool automatic, Action<int?> closed, int? opponentId = null) =>
            Show(parent, league, first, second, simulation.Battlefield.MapId,
                side => simulation.IsRoundDefense(side, openingRound),
                (side, id) => simulation.PlanningPower(side, id, openingRound), closed,
                available.Select((option, index) => (option.Id, index)).ToDictionary(pair => pair.Id, pair => pair.index), selected, opponentId, automatic);

        internal static GameObject ShowBeforeMatch(Transform parent, LegacyOpeningLeague league, Team first, Team second,
            int mapId, bool firstOnDefense, Action closed) =>
            Show(parent, league, first, second, mapId, side => (side == 0) == firstOnDefense, (_, _) => null, _ => closed());

        internal static void ShowOpeningChoice(Transform parent, LegacyOpeningLeague league, Team first, Team second,
            int mapId, bool firstOnDefense, int? selectedId, Action<LegacyFpsTacticOption> closed)
        {
            var options = LegacyOpeningFpsTactics.ForMap(mapId).Where(option => option.IsDefense == firstOnDefense).ToArray();
            Show(parent, league, first, second, mapId, side => (side == 0) == firstOnDefense, (_, _) => null,
                index => closed(index.HasValue ? options[index.Value] : null),
                options.Select((option, index) => (option.Id, index)).ToDictionary(pair => pair.Id, pair => pair.index),
                Array.FindIndex(options, option => option.Id == selectedId));
        }

        private static GameObject Show(Transform parent, LegacyOpeningLeague league, Team first, Team second,
            int mapId, Func<int, bool> isDefense, Func<int, int, float?> currentPower, Action<int?> closed,
            IReadOnlyDictionary<int, int> available = null, int selected = -1, int? opponentId = null, bool automatic = false)
        {
            var root = Load("fps_tactic_comparison", parent);
            root.name = "FPS Tactic Comparison";
            root.transform.SetAsLastSibling();
            var panel = root.transform;
            LegacyOpeningModalBackdrop.Show(panel, .9f);
            var options = LegacyOpeningFpsTactics.ForMap(mapId);
            var teams = new[] { first, second };
            string[] summary = { "TacticOverAll", "TacticOverAll (1)", "TacticOverAll (2)" };
            panel.Find(summary[0]).GetComponent<Text>().text = Localize("战术总评", "Tactic rating");
            panel.Find(summary[1]).GetComponent<Text>().text = Localize("反恐精英 VS 恐怖分子", "CT vs T");
            panel.Find(summary[2]).GetComponent<Text>().text = Localize("恐怖分子 VS 反恐精英", "T vs CT");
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
                Label(ct.transform, "Text").text = SideName(true);
                Label(t.transform, "Text").text = SideName(false);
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
                    bool inspecting = side == 1 && opponentId.HasValue && defense == isDefense(side);
                    var sideOptions = options.Where(option => option.IsDefense == defense)
                        .OrderByDescending(option => inspecting && option.Id == opponentId).ToArray();
                    for (int rowIndex = 0; rowIndex < rows.Length; rowIndex++)
                    {
                        var row = rows[rowIndex];
                        row.gameObject.SetActive(rowIndex < sideOptions.Length);
                        if (rowIndex >= sideOptions.Length)
                            continue;
                        var option = sideOptions[rowIndex];
                        row.name = $"Tactic {option.Id}";
                        var label = Label(row, "Text");
                        label.text = option.Name;
                        label.resizeTextForBestFit = true;
                        label.resizeTextMinSize = 13;
                        label.resizeTextMaxSize = 20;
                        var button = row.GetComponent<Button>();
                        button.onClick.RemoveAllListeners();
                        button.interactable = false;
                        button.image.enabled = false;
                        if (inspecting && option.Id == opponentId)
                        {
                            label.text = Localize("对手 · ", "Opponent · ") + option.Name;
                            button.image.enabled = true;
                            button.image.color = LegacyOpeningFpsRoundTacticsView.RowSelected;
                        }
                        // Recycled rows can represent either side. Only bind IDs from the open round draft.
                        if (side == 0 && defense == isDefense(0) && available != null &&
                            available.TryGetValue(option.Id, out int draftIndex))
                        {
                            bool active = draftIndex == selected;
                            label.text = (active && automatic ? Localize("自动 · 点击锁定 · ", "Auto · Click to pin · ") :
                                active ? Localize("已选 · ", "Selected · ") : Localize("选用 · ", "Pick · ")) + option.Name;
                            button.image.enabled = true;
                            button.image.color = active ? LegacyOpeningFpsRoundTacticsView.RowSelected :
                                LegacyOpeningFpsRoundTacticsView.RowNormal;
                            button.interactable = true;
                            button.onClick.AddListener(() => Close(draftIndex));
                        }
                        LegacyOpeningFpsTacticControls.ShowEffect(row.Find("Effect"), defense, Power(option.Id), Current(option.Id));
                    }
                }
            }

            Label(panel, "Btn_Finish/Text").text = Localize("返回", "Back");
            panel.Find("Btn_Finish").GetComponent<Button>().onClick.AddListener(() => Close(null));
            return root;

            void Close(int? index)
            {
                if (!root.activeSelf)
                    return;
                root.SetActive(false);
                Object.Destroy(root);
                closed(index);
            }
        }
    }
}
