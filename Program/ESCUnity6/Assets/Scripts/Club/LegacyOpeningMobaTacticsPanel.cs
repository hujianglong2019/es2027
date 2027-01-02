using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Instruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using static ESportsClub.Club.LegacyTitleGameSettings;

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

        // UITeamTacticMOBA/PlayerSelect._benchColor
        private static readonly Color BenchColor = new(.13235295f, .13235295f, .13235295f, 1f);
        private LegacyOpeningMobaTacticsRow[] rows = new LegacyOpeningMobaTacticsRow[LegacyOpeningMobaTactics.StarterCount];
        private readonly List<Button> choices = new();
        private LegacyOpeningLeague.LeagueMember[] candidates;
        private System.DateTime lineupDay;
        private LegacyOpeningLeague.PlayerFixture fixture;
        private RectTransform comparison;
        private Text assignments, estimate;
        private LegacyOpeningLeague league;
        private int swapSource;
        private Button swapAnchor;
        private RectTransform profile;
        private LegacyOpeningPlayerDetail detail;
        private LegacyOpeningMobaPickSelector heroPool;
        private LegacyOpeningLeague.LeagueMember inspectedMember;
        private CanvasGroup preparationInput;
        private Button moreHeroes;
        private Button startReserve;
        private LegacyOpeningLeague.LeagueMember pendingReserve;
        private Vector3 menuScale;
        private RectTransform profileViewport;
        private Button settingsButton;
        private Text settingsTitle;
        private LegacyOpeningMobaLiveTacticsView settings;
        private bool editingSettings;
        private System.Action refreshProfileCaptions;
        private LegacyOpeningMobaTacticsRow selectedRow;
        private LegacyOpeningTeamConditionHints conditionHints;
        private System.Action refreshCaptions;
        internal event System.Action Changed;
        internal event System.Action EditingChanged;

        private void Awake()
        {
            settingsButton = transform.Find("Attitude/Button").GetComponent<Button>();
            settingsButton.onClick.AddListener(OpenSettings);
            settingsTitle = transform.Find("Attitude/Title").GetComponent<Text>();
            settingsTitle.resizeTextForBestFit = true;
            settingsTitle.resizeTextMinSize = 13;
            settingsTitle.resizeTextMaxSize = settingsTitle.fontSize;
            for (int i = 0; i < instructions.Length; i++)
            {
                var instruction = (Instruction)i;
                instructions[i].onValueChanged.AddListener(value => ChangeInstruction(instruction, value));
            }

            menuScale = swapMenu.localScale;
            var trigger = swapMenu.gameObject.AddComponent<EventTrigger>();
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(data =>
            {
                var hit = (data as PointerEventData)?.pointerCurrentRaycast.gameObject;
                if (hit == null || !hit.transform.IsChildOf(swapMenu))
                    HideSwapMenu();
            });
            trigger.triggers.Add(exit);

            EnsureRows(rows.Length);
        }

        private void EnsureRows(int count)
        {
            if (count > rows.Length)
                System.Array.Resize(ref rows, count);
            for (int i = 0; i < count; i++)
            {
                if (rows[i] != null)
                    continue;
                int index = i;
                var row = Instantiate(rowTemplate, lineup.content, false);
                var rect = (RectTransform)row.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                rect.anchoredPosition = new Vector2(0f, -i * (rect.rect.height + rowGap));
                row.Change.onClick.AddListener(() => OpenSwapMenu(index));
                row.BindProfile(() => OpenProfile(index));
                rows[i] = row;
            }
            lineup.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                Mathf.Max(0, count * (((RectTransform)rowTemplate.transform).rect.height + rowGap) - rowGap));
        }

        internal void Show(LegacyOpeningLeague state) => ShowForDay(state, state.OpeningDate);

        internal void ShowForDay(LegacyOpeningLeague state, System.DateTime date, LegacyOpeningLeague.PlayerFixture match = null)
        {
            DismissSettings();
            league = state;
            lineupDay = date;
            fixture = match;
            gameObject.SetActive(true);
            refreshCaptions ??= LegacyTitleGameSettings.BindCaptions(gameObject);
            refreshCaptions();
            CloseProfile();
            HideSwapMenu();
            RefreshLineup();
            settingsButton.interactable = !league.MobaLineupLocked;
            RefreshSettingsTitle();
            for (int i = 0; i < instructions.Length; i++)
            {
                var instruction = (Instruction)i;
                var options = LegacyTitleGameSettings.English ? LegacyMobaEnglish.InstructionOptions(instruction) :
                    IsGank(instruction) ? gankOptions : laneOptions;
                var labels = new List<string>(options);
                var (minimum, _) = LegacyOpeningMobaTactics.InstructionRange(instruction);
                labels.RemoveRange(0, minimum);
                instructions[i].ClearOptions();
                instructions[i].AddOptions(labels);
                instructions[i].SetValueWithoutNotify(league.PlayerTeam.MobaTactics.GetInstructionOption(instruction));
                ShowDescription(instruction);
            }
            lineup.StopMovement();
            lineup.verticalNormalizedPosition = 1f;
        }

        private void RefreshSettingsTitle()
        {
            var tactics = league.PlayerTeam.MobaTactics;
            string defence = LegacyOpeningMobaLiveTacticsView.DefenceLabel(tactics.GetInstruction(Instruction.DefenceAttitude));
            string routing = tactics.CustomLanes.Enabled ? LegacyTitleGameSettings.Localize("自定义分路", "Custom lanes")
                : LegacyTitleGameSettings.Localize("常规分路", "Standard lanes");
            settingsTitle.text = LegacyTitleGameSettings.Localize($"战术设置\n防守 {defence} · {routing}",
                $"Tactics\nDefense: {defence} · {routing}");
        }

        private int[] CurrentOrders() => Enumerable.Range(0, LegacyOpeningMobaTactics.InstructionCount)
            .Select(i => league.PlayerTeam.MobaTactics.GetInstruction((Instruction)i)).ToArray();

        private void OpenSettings()
        {
            if (editingSettings || !isActiveAndEnabled || league.MobaLineupLocked)
                return;
            BeginSettings(CurrentOrders(), league.PlayerTeam.MobaTactics.CustomLanes, false, false);
            EditingChanged?.Invoke();
        }

        internal void CaptureSettings(ref LegacyOpeningSave.MobaPreparation saved)
        {
            if (!editingSettings)
                return;
            saved.editingStarters = league.PlayerTeam.Members.Select(member => member.Id).ToArray();
            (saved.pendingTactics, saved.pendingDiscardPrompt) = settings.Capture(0);
        }

        internal void ResumeSettings(LegacyOpeningSave.MobaPreparation saved)
        {
            var edit = saved.pendingTactics;
            if (league.MobaLineupLocked || !saved.MatchesTacticsLineup(league.PlayerTeam.Members.Select(member => member.Id)))
            {
                // A bad window snapshot must never replace the team's validated orders.
                settingsTitle.text = Localize("草稿无法恢复\n保留原战术", "Draft unavailable\nPrevious tactics kept");
                return;
            }
            BeginSettings(edit.instructions, new LegacyOpeningMobaTactics.LanePlan(edit.customLanes, edit.laneMask),
                true, saved.pendingDiscardPrompt);
        }

        private void BeginSettings(int[] orders, LegacyOpeningMobaTactics.LanePlan lanes, bool restored, bool discardPrompt)
        {
            HideSwapMenu();
            lineup.StopMovement();
            if (settings == null)
            {
                settings = new LegacyOpeningMobaLiveTacticsView(GetComponentInParent<Canvas>().rootCanvas.transform,
                    FinishSettings, preparation: true);
                settings.Edited += () =>
                {
                    if (editingSettings)
                        EditingChanged?.Invoke();
                };
            }
            var overview = GetComponentInParent<LegacyOpeningMobaOverview>();
            preparationInput = overview?.GetComponent<CanvasGroup>();
            CoverPreparation(true);
            editingSettings = true;
            settings.OpenPreparation(orders, lanes, league.PlayerTeam.Members
                .Select(member => member.Draft.PlayerIdentity.Nickname).ToArray(), restored, discardPrompt, overview?.SaveSettingsAs);
        }

        private void DismissSettings()
        {
            if (!editingSettings)
                return;
            editingSettings = false;
            settings.Dismiss();
            CoverPreparation(false);
        }

        private void CoverPreparation(bool covered)
        {
            // The original settings window replaces the lineup over the blurred club scene.
            if (preparationInput == null)
                return;
            preparationInput.alpha = covered ? 0 : 1;
            preparationInput.interactable = preparationInput.blocksRaycasts = !covered;
        }

        private void FinishSettings(int[] selection, LegacyOpeningMobaTactics.LanePlan lanes)
        {
            if (!editingSettings)
                return;
            DismissSettings();
            if (!isActiveAndEnabled || league.MobaLineupLocked)
                return;
            settingsButton.Select();
            var tactics = league.PlayerTeam.MobaTactics;
            var change = LegacyOpeningMobaTactics.LiveChange.Compare(CurrentOrders(), tactics.CustomLanes, selection, lanes);
            if (change == null)
            {
                // Discard and unchanged Apply both clear the editor from Continue.
                RefreshSettingsTitle();
                EditingChanged?.Invoke();
                return;
            }
            foreach (var (instruction, value) in change.Orders)
            {
                int option = value - LegacyOpeningMobaTactics.InstructionRange(instruction).Min;
                tactics.SetInstructionOption(instruction, option);
                if ((int)instruction < instructions.Length)
                {
                    instructions[(int)instruction].SetValueWithoutNotify(option);
                    ShowDescription(instruction);
                }
            }
            tactics.CustomLanes = lanes;
            RefreshSettingsTitle();
            Changed?.Invoke();
        }

        private void ChangeInstruction(Instruction instruction, int option)
        {
            if (league.PlayerTeam.MobaTactics.GetInstructionOption(instruction) == option)
                return;
            league.PlayerTeam.MobaTactics.SetInstructionOption(instruction, option);
            ShowDescription(instruction);
            Changed?.Invoke();
        }

        private void ShowDescription(Instruction instruction)
        {
            int value = league.PlayerTeam.MobaTactics.GetInstruction(instruction);
            descriptions[(int)instruction].text = LegacyMobaEnglish.InstructionDescription(instruction, value,
                IsGank(instruction) ? gankDescriptions : laneDescriptions);
        }

        private static bool IsGank(Instruction instruction) =>
            instruction is Instruction.JungleGank or Instruction.MidGank;

        internal void RefreshConditions()
        {
            if (isActiveAndEnabled && league != null)
                RefreshLineup();
        }

        private void RefreshLineup()
        {
            conditionHints?.Hide();
            var home = GetComponentInParent<LegacyOpeningHomeView>();
            if (home != null)
                conditionHints ??= new LegacyOpeningTeamConditionHints((RectTransform)home.transform,
                    (RectTransform)transform, settingsTitle.font);
            var members = league.AllPlayerMembers.ToArray();
            EnsureRows(members.Length);
            var lanes = LegacyMobaEnglish.LaneNames(positionLabels);
            bool wrongPosition = false;
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                row.gameObject.SetActive(i < members.Length);
                if (i >= members.Length)
                    continue;
                bool starter = i < league.PlayerTeam.Members.Count;
                row.Change.gameObject.SetActive(starter);
                row.Change.interactable = starter && !league.MobaLineupLocked;
                var member = members[i];
                bool misplaced = starter && LegacyOpeningMobaTactics.PositionIndex(member.Draft.Positions[0]) != i;
                string lane = starter ? lanes[i] : LegacyTitleGameSettings.Localize("替补", "Bench");
                row.Show(member.Draft, lineupDay, league.RatingMagnification, lane,
                    PositionLabel, misplaced, league.TeamMoraleAdjustment(member.Id));
                if (home != null && league.Stage == LegacyOpeningLeague.OpeningStage.Confirmed)
                {
                    var card = row.transform.Find("person");
                    var emotion = league.GetPlayerCardEmotion(member.Id);
                    card.Find("Emotion").GetComponent<Image>().sprite =
                        LegacyOpeningPlayerCardArt.EmotionIcon(emotion.Mood, emotion.Discontent, emotion.Angry);
                    conditionHints.Bind(card, member, league, lineupDay, home.InspectTacticsMood);
                }
                wrongPosition |= misplaced;
            }
            wrongPositionWarning.SetActive(wrongPosition);
        }

        private void OpenProfile(int index, bool keepSwapMenu = false)
        {
            var member = league.AllPlayerMembers.ElementAtOrDefault(index);
            if (member == null)
                return;
            if (!keepSwapMenu) HideSwapMenu();
            lineup.StopMovement();
            if (profile == null)
                CreateProfile();
            selectedRow?.SetSelected(false);
            inspectedMember = member;
            selectedRow = rows[index];
            selectedRow.SetSelected(true);
            profile.SetAsLastSibling();
            profile.gameObject.SetActive(true);
            refreshProfileCaptions();
            profile.Find("Title/Text").GetComponent<Text>().text = member.Draft.PlayerIdentity.Nickname;
            detail.SetVisible(true);
            detail.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(lineupDay)),
                league.IdentityEditConfig.Colors);
            GetComponentInParent<LegacyOpeningMobaOverview>()?.BindProfileContract(profile, detail, row =>
            {
                RefreshLineup();
                if (row < 0) CloseProfile();
                else OpenProfile(row);
            });
            detail.Show(member, league, PositionLabel, lineupDay);
            bool reserve = index >= league.PlayerTeam.Members.Count;
            profileViewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, profile.rect.height - 120f);
            profileViewport.anchoredPosition = new Vector2(0f, 1f);
            bool expired = reserve && !Eligible(member);
            startReserve.interactable = !expired && !league.MobaLineupLocked;
            startReserve.GetComponentInChildren<Text>(true).text = expired
                ? LegacyTitleGameSettings.Localize("合同已到期", "Contract expired")
                : league.MobaLineupLocked ? LegacyTitleGameSettings.Localize("阵容已锁定", "Lineup locked")
                : reserve ? LegacyTitleGameSettings.Localize("选择首发位置", "Choose starting position")
                : LegacyTitleGameSettings.Localize("换人或换位", "Swap players");
            var scroll = detail.GetComponentInParent<ScrollRect>();
            scroll.StopMovement();
            scroll.verticalNormalizedPosition = 1f;
        }

        private void CreateProfile()
        {
            // UITeamMember occupies its own right-hand column beside UIPerGame. Keep orders visible.
            profile = (RectTransform)Instantiate(Resources.Load<GameObject>("UI/Club/fps_lineup_profile_frame"), transform, false).transform;
            profile.name = "MOBA Lineup Profile";
            PlaceMemberProfile(profile, transform);
            refreshProfileCaptions = BindMemberProfile(profile, CloseProfile, OpenHeroPool, OpenProfileSwap,
                out detail, out profileViewport, out moreHeroes, out startReserve);
        }

        internal static void PlaceMemberProfile(RectTransform profile, Transform owner)
        {
            profile.sizeDelta = new Vector2(470, 875);
            // UIPerGame and its content are offset from the club frame. Use the frame's right edge.
            var home = owner.GetComponentInParent<LegacyOpeningHomeView>();
            if (home != null)
            {
                var frame = (RectTransform)home.transform;
                profile.position = frame.TransformPoint(new Vector3(frame.rect.xMax - 246, frame.rect.center.y - 7, 0));
            }
            else
                profile.position = owner.TransformPoint(new Vector3(((RectTransform)owner).rect.xMax + 246, 29, 0));
        }

        internal static System.Action BindMemberProfile(RectTransform profile, UnityEngine.Events.UnityAction close,
            UnityEngine.Events.UnityAction inspect, UnityEngine.Events.UnityAction onAction,
            out LegacyOpeningPlayerDetail detail, out RectTransform profileViewport, out Button moreHeroes, out Button action)
        {
            profile.Find("Btn_Close").GetComponent<Button>().onClick.AddListener(close);
            var title = profile.Find("Title/Text").GetComponent<Text>();
            title.supportRichText = false;
            title.resizeTextForBestFit = true;
            title.resizeTextMinSize = 12;
            title.resizeTextMaxSize = title.fontSize;

            // Keep Detail/Name with Member because the player component references both.
            var roster = Resources.Load<GameObject>("UI/Club/team_init");
            var body = (RectTransform)Instantiate(roster.transform.Find("Detail"), profile, false);
            body.anchorMin = body.anchorMax = new Vector2(.5f, .5f);
            body.anchoredPosition = Vector2.zero;
            body.sizeDelta = profile.sizeDelta;
            var player = (RectTransform)body.Find("Member");
            foreach (Transform section in body)
                section.gameObject.SetActive(section == player);
            player.anchorMin = player.anchorMax = new Vector2(.5f, .5f);
            player.anchoredPosition = Vector2.zero;
            profileViewport = (RectTransform)player.Find("Scroll View");
            profileViewport.anchorMin = profileViewport.anchorMax = profileViewport.pivot = new Vector2(.5f, .5f);
            detail = player.GetComponentInChildren<LegacyOpeningPlayerDetail>(true);
            detail.SetEditVisible(false);
            moreHeroes = detail.GetComponentInChildren<LegacyOpeningHeroPool>(true).transform.Find("DetailBtn").GetComponent<Button>();
            moreHeroes.interactable = true;
            action = Instantiate(moreHeroes, profile, false);
            action.name = "Profile Lineup Action";
            action.gameObject.SetActive(true);
            var rect = (RectTransform)action.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 0f);
            rect.anchoredPosition = new Vector2(0f, 10f);
            rect.sizeDelta = new Vector2(280f, 42f);
            var caption = action.GetComponentInChildren<Text>(true);
            caption.rectTransform.anchorMin = Vector2.zero;
            caption.rectTransform.anchorMax = Vector2.one;
            caption.rectTransform.offsetMin = caption.rectTransform.offsetMax = Vector2.zero;
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 14;
            caption.resizeTextMaxSize = 21;
            action.onClick = new Button.ButtonClickedEvent();
            action.onClick.AddListener(onAction);
            moreHeroes.onClick.AddListener(inspect);
            return LegacyTitleGameSettings.BindCaptions(body.gameObject);
        }

        private void OpenHeroPool()
        {
            HideSwapMenu();
            if (inspectedMember == null || !league.AllPlayerMembers.Contains(inspectedMember))
                return;
            if (heroPool == null)
            {
                var canvas = GetComponentInParent<Canvas>().rootCanvas;
                heroPool = Instantiate(Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences"), canvas.transform, false);
                heroPool.name = "MOBA Lineup Hero Pool";
                heroPool.GetComponent<Image>().raycastTarget = true;
                preparationInput = GetComponentInParent<LegacyOpeningMobaOverview>()?.GetComponent<CanvasGroup>();
                heroPool.Closed += OnHeroPoolClosed;
            }
            heroPool.InspectPool(league, inspectedMember);
            if (preparationInput != null)
                preparationInput.interactable = false;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void OnHeroPoolClosed()
        {
            if (preparationInput != null)
                preparationInput.interactable = true;
            if (moreHeroes != null && moreHeroes.isActiveAndEnabled && EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(moreHeroes.gameObject);
        }

        private void OnDestroy()
        {
            settings?.DestroyWindow();
            if (heroPool != null)
                Destroy(heroPool.gameObject);
        }

        private void CloseProfile()
        {
            HideSwapMenu();
            inspectedMember = null;
            if (heroPool != null)
                heroPool.Close();
            if (profile != null)
                profile.gameObject.SetActive(false);
            selectedRow?.SetSelected(false);
            selectedRow = null;
        }

        internal void OpenStarterSwap(int memberId)
        {
            if (!isActiveAndEnabled || league.MobaLineupLocked)
                return;
            int slot = league.PlayerTeam.Members.ToList().FindIndex(member => member.Id == memberId);
            if (slot < 0)
                return;
            RevealStarter(slot);
            OpenProfile(slot);
            OpenProfileSwap();
        }

        private void OpenProfileSwap()
        {
            if (swapMenu.gameObject.activeSelf)
            {
                HideSwapMenu();
                return;
            }
            if (inspectedMember == null || league.MobaLineupLocked)
                return;
            int starter = league.PlayerTeam.Members.ToList().IndexOf(inspectedMember);
            if (starter >= 0)
            {
                ShowSwapMenu(starter, startReserve);
                return;
            }
            if (!league.Reserves.Contains(inspectedMember) || !Eligible(inspectedMember))
                return;
            pendingReserve = inspectedMember;
            ShowSwapMenu(-1, startReserve);
        }

        private void OpenSwapMenu(int index)
        {
            if (league.MobaLineupLocked || index >= league.PlayerTeam.Members.Count)
                return;
            CloseProfile();
            ShowSwapMenu(index, rows[index].Change);
        }

        private void ShowSwapMenu(int index, Button anchor)
        {
            swapSource = index;
            swapAnchor = anchor;
            candidates = league.AllPlayerMembers.ToArray();
            int count = pendingReserve == null ? candidates.Length : league.PlayerTeam.Members.Count;
            var lanes = LegacyMobaEnglish.LaneNames(positionLabels);
            swapMenu.SetParent(anchor.transform, false);
            swapMenu.localScale = menuScale;
            swapMenu.anchoredPosition = Vector2.zero;
            // Player is a sibling behind the profile. Lift its menu above the active card.
            swapMenu.SetParent(anchor == startReserve ? transform : lineup.transform.parent, true);
            swapMenu.SetAsLastSibling();
            while (choices.Count < count)
            {
                int target = choices.Count;
                var choice = target == 0 ? swapOption : Instantiate(swapOption, swapMenu, false);
                choice.onClick.AddListener(() => SwapWith(target));
                // Later options clone the first one, including its trigger component.
                var trigger = choice.GetComponent<EventTrigger>() ?? choice.gameObject.AddComponent<EventTrigger>();
                trigger.triggers = new List<EventTrigger.Entry>();
                foreach (var type in new[] { EventTriggerType.PointerEnter, EventTriggerType.Select })
                {
                    var entry = new EventTrigger.Entry { eventID = type };
                    entry.callback.AddListener(_ => PreviewSwap(target));
                    trigger.triggers.Add(entry);
                }
                choices.Add(choice);
            }
            for (int i = 0; i < choices.Count; i++)
            {
                choices[i].gameObject.SetActive(i < count);
                if (i >= count)
                    continue;
                bool bench = i >= league.PlayerTeam.Members.Count;
                choices[i].interactable = !bench || Eligible(candidates[i]);
                choices[i].image.color = bench ? BenchColor : starterColor;
                var player = candidates[i].Draft;
                var text = choices[i].GetComponentsInChildren<Text>(true);
                text[0].text = player.PlayerIdentity.Nickname;
                string role = PositionLabel(player.Positions[0]);
                text[1].text = !choices[i].interactable ? LegacyTitleGameSettings.Localize("合同已到期", "Contract expired") :
                    pendingReserve != null ? LegacyTitleGameSettings.Localize("替换 · ", "Replace · ") + lanes[i] :
                    bench ? LegacyTitleGameSettings.Localize("替补 · ", "Bench · ") + role :
                    anchor == startReserve ? lanes[i] : role;
                text[1].resizeTextForBestFit = true;
                text[1].resizeTextMinSize = 12;
                text[1].resizeTextMaxSize = text[1].fontSize;
                text[0].color = text[1].color = i == index ? selectedPlayerColor : Color.white;
            }
            swapMenu.gameObject.SetActive(true);
            // A full ten-player list opened from Support can extend below the canvas.
            LayoutRebuilder.ForceRebuildLayoutImmediate(swapMenu);
            if (anchor == startReserve)
            {
                var rect = (RectTransform)anchor.transform;
                swapMenu.position = rect.TransformPoint(rect.rect.max) +
                    swapMenu.TransformVector(Vector3.up * swapMenu.rect.height);
            }
            var canvas = swapMenu.GetComponentInParent<Canvas>();
            if (canvas != null)
            {
                var root = (RectTransform)canvas.rootCanvas.transform;
                float bottom = root.InverseTransformPoint(swapMenu.TransformPoint(swapMenu.rect.min)).y;
                if (bottom < root.rect.yMin)
                    swapMenu.position += root.TransformVector(Vector3.up * (root.rect.yMin - bottom));
            }
        }

        private void PreviewSwap(int index)
        {
            if (comparison != null)
                comparison.gameObject.SetActive(false);
            if (!swapMenu.gameObject.activeInHierarchy || index == swapSource || !choices[index].isActiveAndEnabled)
                return;
            int slot = pendingReserve == null ? swapSource : index;
            var outgoing = candidates[slot];
            var incoming = pendingReserve ?? candidates[index];
            bool fromBench = pendingReserve != null || index >= league.PlayerTeam.Members.Count;
            if (comparison == null)
            {
                comparison = (RectTransform)Instantiate(Resources.Load<GameObject>("UI/Club/fps_lineup_profile_frame"), transform, false).transform;
                comparison.name = "MOBA Swap Comparison";
                // The 1095-wide tactics page must also fit the 252-wide menu at its center.
                comparison.sizeDelta = new Vector2(400, 310);
                // This tooltip overlays the active starters, including bright stamina bars.
                var backdrop = comparison.Find("Bg").GetComponent<Image>();
                var tint = backdrop.color;
                tint.a = 1;
                backdrop.color = tint;
                comparison.Find("Btn_Close").gameObject.SetActive(false);
                comparison.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
                assignments = LegacyOpeningScheduleView.Label("Assignments", comparison, settingsTitle.font, "", 21,
                    new Vector2(.04f, .53f), new Vector2(.96f, .81f));
                estimate = LegacyOpeningScheduleView.Label("Estimated Bonuses", comparison, settingsTitle.font, "", 20,
                    new Vector2(.04f, .04f), new Vector2(.96f, .52f));
                estimate.color = selectedPlayerColor;
            }
            comparison.SetAsLastSibling();
            comparison.gameObject.SetActive(true);
            comparison.Find("Title/Text").GetComponent<Text>().text = Localize("换人比较", "Compare");
            var parent = (RectTransform)transform;
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(parent, swapMenu);
            float half = comparison.rect.width / 2f;
            float height = comparison.rect.height / 2f;
            float x = bounds.center.x < parent.rect.center.x ? bounds.max.x + half + 6 : bounds.min.x - half - 6;
            float y = parent.InverseTransformPoint(choices[index].transform.position).y;
            comparison.localPosition = new Vector3(Mathf.Clamp(x, parent.rect.xMin + half, parent.rect.xMax - half),
                Mathf.Clamp(y, parent.rect.yMin + height, parent.rect.yMax - height), 0);

            if (league.MobaLineupLocked || !league.AllPlayerMembers.SequenceEqual(candidates))
            {
                assignments.text = Localize("阵容已更改或锁定，请重新选择。", "Lineup changed or locked. Reselect a player.");
                estimate.text = "";
                return;
            }
            var lanes = LegacyMobaEnglish.LaneNames(positionLabels);
            string Assignment(Member member, int lane)
            {
                string name = member.Draft.PlayerIdentity.Nickname;
                if (lane < 0)
                    return name + Localize(" → 替补", " → Bench");
                string penalty = LegacyOpeningMobaTactics.PositionIndex(member.Draft.Positions[0]) == lane ? "" :
                    Localize(" · 错位", " · Off-role") + $" −{(1f - league.MobaMatchRules.PositionDebuff) * 100f:0.##}%";
                return $"{name} → {lanes[lane]}{penalty}";
            }
            assignments.text = Assignment(incoming, slot) + "\n" + Assignment(outgoing, fromBench ? -1 : index);
            if (fromBench && !Eligible(incoming))
                estimate.text = Localize("合同已到期，无法上场。", "Contract expired. Cannot start.");
            else if (fixture == null)
                estimate.text = "";
            else if (!league.Settings.IsEmailEnabled(LegacyOpeningSettings.EmailType.MatchResult))
                estimate.text = Localize("比赛结果邮件已屏蔽，不结算胜场奖金。", "Match result emails are off. No win bonuses will be paid.");
            else if (league.GetMobaGames(fixture).Any(game => game.Statistics == null))
                estimate.text = Localize("缺少前局出场记录，无法估算奖金。", "Past lineups unavailable. Cannot estimate bonuses.");
            else
            {
                var (before, after) = league.ProjectMobaSwap(fixture, outgoing, incoming);
                string note = !fromBench ? Localize("仅互换位置，奖金不变。", "Lane swap only. Bonuses are unchanged.") :
                    league.MobaParticipants(fixture).Contains(outgoing.Id) ?
                        Localize("换下者已出场，仍计入奖金。", "The outgoing player has played and still counts.") :
                        Localize("换下者尚未出场，不计入奖金。", "The outgoing player has yet to play and is excluded.");
                estimate.text = Localize("若获胜，预计奖金支出", "Estimated bonuses if you win") +
                    $"\n{FormatMoney(before)} → {FormatMoney(after)}\n" +
                    note + "\n" + Localize("每人只计一次。", "Each player counts once.");
            }
        }

        private bool Eligible(LegacyOpeningLeague.LeagueMember member) =>
            league.ContractAt(member, lineupDay).EndDate.Date >= lineupDay.Date;

        private void SwapWith(int index)
        {
            if (!swapMenu.gameObject.activeSelf || index < 0 || index >= candidates.Length ||
                index >= choices.Count || !choices[index].isActiveAndEnabled || !choices[index].interactable)
                return;
            bool current = !league.MobaLineupLocked && league.AllPlayerMembers.SequenceEqual(candidates);
            if (current && index == swapSource)
            {
                // UITeamTacticLineupSelect._showDetail opens the selected slot even when
                // both indices match. Keep the list under the pointer without a lineup edit.
                if (comparison != null) comparison.gameObject.SetActive(false);
                if (inspectedMember != candidates[index])
                    OpenProfile(index, keepSwapMenu: true);
                return;
            }
            var reserve = pendingReserve;
            HideSwapMenu();
            bool changed = false;
            if (current)
            {
                if (reserve != null)
                {
                    if (index < league.PlayerTeam.Members.Count && reserve == inspectedMember &&
                        league.Reserves.Contains(reserve) && Eligible(reserve))
                    {
                        swapSource = index;
                        changed = league.TryStartReserve(reserve, index);
                    }
                }
                else if (index < league.PlayerTeam.Members.Count)
                {
                    league.ExchangeMobaStarters(swapSource, index);
                    changed = true;
                }
                else if (index < candidates.Length && Eligible(candidates[index]))
                    changed = league.TryStartReserve(candidates[index], swapSource);
            }
            RefreshLineup();
            if (changed)
            {
                Changed?.Invoke();
                if (isActiveAndEnabled)
                {
                    RevealStarter(swapSource);
                    OpenProfile(swapSource);
                }
            }
            else if (reserve != null)
            {
                startReserve.GetComponentInChildren<Text>(true).text =
                    LegacyTitleGameSettings.Localize("换人失败，请重新选择选手", "Swap failed. Reselect player.");
                startReserve.interactable = false;
            }
        }

        private void RevealStarter(int index)
        {
            lineup.StopMovement();
            var row = (RectTransform)rows[index].transform;
            float overflow = lineup.content.rect.height - lineup.viewport.rect.height;
            if (overflow <= 0f)
                return;
            float top = -row.anchoredPosition.y;
            float offset = (1f - lineup.verticalNormalizedPosition) * overflow;
            float visible = Mathf.Clamp(offset, top + row.rect.height - lineup.viewport.rect.height, top);
            lineup.verticalNormalizedPosition = 1f - Mathf.Clamp01(visible / overflow);
        }

        private void HideSwapMenu()
        {
            if (comparison != null)
                comparison.gameObject.SetActive(false);
            swapAnchor = null;
            pendingReserve = null;
            swapMenu.gameObject.SetActive(false);
        }

        internal bool TryCloseLineupLayer()
        {
            // The open dropdown receives the same Cancel event from uGUI.
            if (instructions.Any(item => item.transform.Find("Dropdown List") != null))
                return true;
            Button origin;
            if (swapMenu.gameObject.activeInHierarchy)
            {
                origin = swapAnchor;
                HideSwapMenu();
            }
            else if (profile != null && profile.gameObject.activeInHierarchy)
            {
                origin = selectedRow != null ? selectedRow.GetComponent<Button>() : null;
                CloseProfile();
            }
            else return false;

            if (origin != null && origin.isActiveAndEnabled && origin.IsInteractable())
                EventSystem.current?.SetSelectedGameObject(origin.gameObject);
            return true;
        }

        private void OnDisable()
        {
            conditionHints?.Hide();
            DismissSettings();
            CloseProfile();
            HideSwapMenu();
            foreach (var instruction in instructions)
                instruction.Hide();
        }

        private string PositionLabel(string position) => LegacyMobaEnglish.LaneNames(positionLabels)[LegacyOpeningMobaTactics.PositionIndex(position)];
    }
}
