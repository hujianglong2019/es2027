using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using LocalizedCopy = ESportsClub.Club.LegacyOpeningMobaHeroDetail.LocalizedCopy;
using Mode = ESportsClub.Club.LegacyOpeningMobaTactics.BanPickMode;
using Morale = ESportsClub.Club.LegacyOpeningTeamRelations.MoraleState;
using Pick = ESportsClub.Club.LegacyOpeningMobaDraft.Pick;
using Starter = ESportsClub.Club.LegacyStarterRoster.Starter;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaDraftBoard : MonoBehaviour
    {
        private const string CopyRoot = "STRINGS.UI.MOBA_BP.";

        [Serializable]
        private struct BanSlot
        {
            public Image portrait;
            public GameObject highlight;
            public Button Control => portrait.transform.parent.GetComponent<Button>();
        }

        [Serializable]
        private sealed class Side
        {
            public LegacyClubBadgeView badge;
            public Text phase;
            public Image highlight;
            public RectTransform content;
            public LegacyOpeningMobaDraftRow template;
            public BanSlot[] bans;
            public LegacyOpeningMobaDraftRow[] Rows { get; set; }
        }

        [Serializable]
        private struct SkillIcon
        {
            public string key;
            public Sprite sprite;
        }

        [SerializeField] private Side player, opponent;
        [SerializeField] private Text timer, turnTip, passLabel;
        [SerializeField] private Button manual, fullAuto, customAuto, pass, restraint, detail;
        [SerializeField] private CanvasGroup boardInput;
        [SerializeField] private LegacyOpeningMobaSkillGuide skillGuidePrefab;
        [SerializeField] private LegacyOpeningMobaDraftAdvice advice;
        [SerializeField] private string[] lanes, levelLabels;
        [SerializeField] private Sprite[] expressions;
        [SerializeField] private int roundSeconds;
        [SerializeField] private float rowGap;
        [SerializeField] private SkillIcon[] typeIcons, characterIcons;
        [SerializeField] private LocalizedCopy[] labels;

        private LegacyOpeningLeague league;
        private LegacyOpeningMobaDraft draft;
        internal event System.Action SelectionCompleted;
        internal event System.Action ReturnToClub;
        internal event System.Action<LegacyOpeningMobaDraft> StartMatch;
        internal bool IsComplete => draft?.IsComplete == true;
        internal LegacyOpeningLeague.PlayerFixture Fixture => draft?.Fixture;
        internal LegacyOpeningSave.CompletedDraft CaptureCompletedDraft() => draft.CaptureCompleted();
        private Team opposingTeam;
        private System.Random random;
        private LegacyOpeningMobaSkillGuide skillGuide;
        private LegacyOpeningMobaSkillHint.Panel skillHint;
        private LegacyOpeningMobaDraftHeroHint.Panel heroHint;
        private LegacyOpeningTeamConditionHints conditionHints;
        private LegacyOpeningMobaDraftDetails draftDetails;
        private Button detailsSource;
        private Button returnToClub;
        private Text returnLabel;
        private bool matchRunnerAvailable, matchRunning;
        private bool CanStartMatch => matchRunnerAvailable && Fixture != null &&
            LegacyOpeningLeague.SupportsMobaSeries(Fixture.BestOf) && !matchRunning;
        [SerializeField] private Sprite swapIcon;
        [SerializeField] private Sprite lineupArrow, lineupFrame;
        private LegacyOpeningMobaDraftSwap.Session heroSwap;
        private RectTransform swapMenu;
        private LegacyOpeningMobaDraftHero[] swapChoices;
        private int swapSource = -1;
        private int? advicePosition;
        private float timeRemaining;
        private int shownSeconds = -1;
        private Action refreshCaptions;

        internal void Show(LegacyOpeningLeague state, LegacyOpeningMobaDraft activeDraft)
        {
            refreshCaptions = LegacyTitleGameSettings.BindCaptions(gameObject);
            turnTip.resizeTextForBestFit = passLabel.resizeTextForBestFit = true;
            turnTip.resizeTextMinSize = passLabel.resizeTextMinSize = 14;
            turnTip.resizeTextMaxSize = turnTip.fontSize;
            passLabel.resizeTextMaxSize = passLabel.fontSize;
            league = state;
            draft = activeDraft;
            skillHint = new LegacyOpeningMobaSkillHint.Panel((RectTransform)transform, turnTip.font, league.DevelopmentRules,
                Localize, type => FindIcon(typeIcons, type), SkillTarget);
            league.PreparedMobaDraft = draft;
            random = new System.Random();
            opposingTeam = state.GetMatchTeam(draft.Fixture.Team2Id);
            conditionHints = new LegacyOpeningTeamConditionHints((RectTransform)transform,
                (RectTransform)transform.Find("UIBanPickNew"), turnTip.font);
            BindSide(player, league.PlayerTeam, true);
            BindSide(opponent, opposingTeam, false);
            foreach (var slot in player.bans)
                slot.Control.onClick.AddListener(CycleBanAdvice);
            advice.Bind(ChooseHero, ChooseSkill, OpenDraftDetails);
            manual.onClick.AddListener(() => SelectMode(Mode.Hand));
            fullAuto.onClick.AddListener(() => SelectMode(Mode.FullAuto));
            customAuto.onClick.AddListener(() => SelectMode(Mode.CustomAuto));
            pass.onClick.AddListener(PassOrStart);
            restraint.onClick.AddListener(OpenSkillGuide);
            detail.onClick.AddListener(() => OpenDraftDetails(detail));
            returnToClub = Instantiate(customAuto, customAuto.transform.parent, false);
            returnToClub.name = "Return To Club";
            returnLabel = returnToClub.GetComponentInChildren<Text>(true);
            returnLabel.resizeTextForBestFit = true;
            returnLabel.resizeTextMinSize = 12;
            returnLabel.resizeTextMaxSize = returnLabel.fontSize;
            returnToClub.onClick.AddListener(() =>
            {
                if (!matchRunning)
                    ReturnToClub?.Invoke();
            });
            gameObject.SetActive(true);
            DisplayTurn();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        internal void RefreshAfterClub()
        {
            // Editing names and portraits is still allowed while this lineup is parked.
            // Refresh the same board without replacing its picks, seed or input handlers.
            refreshCaptions();
            player.badge.ShowNamedBadge(league.PlayerTeam.Name, league.PlayerTeam.BadgeFigure, league.IdentityEditConfig.Colors);
            opponent.badge.ShowNamedBadge(opposingTeam.Name, opposingTeam.BadgeFigure, league.IdentityEditConfig.Colors);
            var names = LegacyMobaEnglish.LaneNames(lanes);
            for (int slot = 0; slot < player.Rows.Length; slot++)
            {
                var member = league.PlayerTeam.Members[slot];
                player.Rows[slot].RefreshStarter(member.Draft, names[slot],
                    league.TeamMoraleAdjustment(member.Id), league.RatingMagnification);
                opponent.Rows[slot].RefreshStarter(opposingTeam.Members[slot].Draft, names[slot], 0f, league.RatingMagnification);
            }
            Refresh();
        }

        internal void ReleaseLineup()
        {
            if (league != null && league.PreparedMobaDraft == draft)
                league.PreparedMobaDraft = null;
        }

        private void OnDisable()
        {
            CloseHeroOverlays();
            skillHint?.Hide();
        }

        private void LateUpdate() => heroHint?.Follow();

        private void OnDestroy() => ReleaseLineup();

        internal void SetMatchRunnerAvailable(bool available)
        {
            matchRunnerAvailable = available;
            if (IsComplete)
                pass.interactable = CanStartMatch;
        }

        internal void SetMatchRunning(bool running, bool failed = false)
        {
            matchRunning = running;
            // A live scoreboard can change length on every update.
            turnTip.fontSize = turnTip.resizeTextMaxSize;
            turnTip.resizeTextForBestFit = true;
            SetBoardInput(!running);
            pass.interactable = CanStartMatch;
            if (running)
                turnTip.text = LegacyTitleGameSettings.Localize("比赛进行中", "Match in progress");
            else if (failed)
                turnTip.text = LegacyTitleGameSettings.Localize("比赛未完成，请重试", "Match incomplete. Try again.");
        }

        internal void UpdateMatchStatus(int gameSeconds, LegacyOpeningMobaResult.TeamTotals player,
            LegacyOpeningMobaResult.TeamTotals opponent)
        {
            if (matchRunning)
                LegacyOpeningMobaMatchStatus.Show(turnTip, gameSeconds, player, opponent);
        }

        private void OpenSkillGuide()
        {
            if (matchRunning)
                return;
            if (skillGuide == null)
            {
                skillGuide = Instantiate(skillGuidePrefab, transform, false);
                skillGuide.Bind(league.DevelopmentRules,
                    (view, id, level) => ShowGuideHero(league, view, id, level), CloseSkillGuide);
            }
            if (skillGuide.gameObject.activeSelf)
                return;

            SetBoardInput(false);
            skillGuide.Show();
            LegacyOpeningModalBackdrop.Show(skillGuide.transform, .68f);
        }

        private void CloseSkillGuide()
        {
            skillGuide.gameObject.SetActive(false);
            SetBoardInput(true);
        }

        private void OpenDraftDetails(Button source)
        {
            if (matchRunning || (!draft.IsComplete && !draft.RequiresPlayerChoice) || draftDetails?.IsOpen == true ||
                (skillGuide != null && skillGuide.gameObject.activeSelf))
                return;
            draftDetails ??= new LegacyOpeningMobaDraftDetails(transform, turnTip.font, lanes, levelLabels,
                Localize, CloseDraftDetails, ChooseDetailedHero, ApplyDetailedSkill, skillHint,
                player.Rows, opponent.Rows);
            detailsSource = source;
            SetBoardInput(false);
            draftDetails.Show(league, draft, opposingTeam, advicePosition ?? 0);
        }

        // UIHeroBanPick opens BPDetial and HeroSkillRestraint on CanvasType.top.
        // Leave the current turn and its timer alone when returning to the board.
        internal bool TryDismissDraftOverlay()
        {
            if (!isActiveAndEnabled || matchRunning)
                return false;
            Button source;
            if (skillGuide != null && skillGuide.gameObject.activeSelf)
            {
                CloseSkillGuide();
                source = restraint;
            }
            else if (draftDetails?.IsOpen == true)
            {
                if (draftDetails.DismissPicker())
                    return true;
                CloseDraftDetails();
                source = detailsSource;
            }
            else
                return false;
            if (source != null && source.isActiveAndEnabled && source.IsInteractable() && EventSystem.current != null)
                source.Select();
            return true;
        }

        private void CloseDraftDetails()
        {
            draftDetails.Close();
            SetBoardInput(true);
            if (draft.IsComplete && advicePosition.HasValue && advicePosition != draftDetails.PlayerLane)
                Inspect(draftDetails.PlayerLane);
        }

        private void ChooseDetailedHero(int hero)
        {
            if (!draft.RequiresPlayerChoice || !draft.IsAvailable(hero))
                return;
            CloseDraftDetails();
            ChooseHero(hero);
        }

        private void SetBoardInput(bool enabled)
        {
            skillHint.Hide();
            if (!enabled)
            {
                CloseHeroOverlays();
                heroSwap?.Cancel();
            }
            boardInput.interactable = enabled;
            boardInput.blocksRaycasts = enabled || matchRunning;
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        private void BindSide(Side side, Team team, bool isPlayer)
        {
            side.badge.ShowNamedBadge(team.Name, team.BadgeFigure, league.IdentityEditConfig.Colors);
            side.Rows = new LegacyOpeningMobaDraftRow[lanes.Length];
            float rowHeight = ((RectTransform)side.template.transform).sizeDelta.y;
            for (int i = 0; i < side.Rows.Length; i++)
            {
                int position = i;
                var row = Instantiate(side.template, side.content, false);
                var rect = (RectTransform)row.transform;
                rect.anchoredPosition = Vector2.down * (i * (rowHeight + rowGap));
                row.Bind(team.Members[i].Draft, LegacyMobaEnglish.LaneNames(lanes)[i], league.RatingMagnification,
                    isPlayer ? () => Inspect(position) : null, isPlayer ? league.TeamMoraleAdjustment(team.Members[i].Id) : 0f);
                row.name = i.ToString(CultureInfo.InvariantCulture);
                row.gameObject.SetActive(true);
                row.BindMorale(conditionHints, league, team.Members[i].Id, draft.Fixture.Date.Date,
                    isPlayer, () => !matchRunning && boardInput.interactable && boardInput.blocksRaycasts);
                side.Rows[i] = row;
            }
            side.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                side.Rows.Length * (rowHeight + rowGap) - rowGap);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                TryDismissDraftOverlay();
            if (Input.GetMouseButtonDown(1))
            {
                draftDetails?.CloseLineup();
                CloseHeroOverlays();
            }
            if (draft == null || draft.IsComplete || draft.RequiresPlayerChoice)
                return;
            timeRemaining -= Time.deltaTime;
            if (timeRemaining <= 0f)
            {
                draft.AdvanceAutomatic(random);
                BeginTurn();
            }
            else
                ShowTime(Mathf.CeilToInt(timeRemaining));
        }

        private void BeginTurn()
        {
            DisplayTurn();
            SelectionCompleted?.Invoke();
        }

        private void DisplayTurn()
        {
            timeRemaining = draft.IsComplete ? 0f : roundSeconds;
            ShowTime((int)timeRemaining);
            advicePosition = DefaultAdvicePosition();
            Refresh();
        }

        private int? DefaultAdvicePosition() =>
            draft.RequiresPlayerChoice ? draft.CurrentTurn.Value.StarterPosition ?? 0 : null;

        private void SelectMode(Mode mode)
        {
            draft.SetMode(mode);
            advicePosition = DefaultAdvicePosition();
            Refresh();
            SelectionCompleted?.Invoke();
        }

        private void PassOrStart()
        {
            if (matchRunning || !boardInput.interactable)
                return;
            if (draft.IsComplete)
            {
                if (CanStartMatch)
                    StartMatch?.Invoke(draft);
                return;
            }
            draft.PassRemainingTurns();
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            BeginTurn();
        }

        private void ChooseHero(int heroId)
        {
            if (!draft.RequiresPlayerChoice)
                return; // A closing advice panel can still be visible during its exit animation.
            draft.ChooseHero(heroId);
            BeginTurn();
        }

        private void ChooseSkill(int index)
        {
            if (draft.IsComplete && advicePosition is int position)
                ApplyDetailedSkill(position, index);
        }

        private void ApplyDetailedSkill(int position, int index)
        {
            if (matchRunning)
                return;
            if (draft.PlayerPicks[position]?.SkillIndex == index)
                return;
            draft.SetPlayerSkill(position, index);
            advicePosition = position;
            Refresh();
            SelectionCompleted?.Invoke();
        }

        private void CycleBanAdvice()
        {
            if (!boardInput.interactable || !draft.RequiresPlayerChoice ||
                draft.CurrentTurn is not { StarterPosition: null } || advicePosition is not int position)
                return;
            Inspect((position + 1) % player.Rows.Length);
        }

        private void Inspect(int position)
        {
            if (matchRunning)
                return;
            if (draft.IsComplete || draft.RequiresPlayerChoice && draft.CurrentTurn.Value.StarterPosition == null)
            {
                advicePosition = position;
                Refresh();
            }
        }

        private void FitTurnTip()
        {
            // The original strip sits between the ban icons and the first two picks.
            // Unity best fit can wrap the last word onto the portraits instead of shrinking.
            turnTip.resizeTextForBestFit = false;
            int maximum = turnTip.resizeTextMaxSize;
            turnTip.fontSize = maximum;
            float available = turnTip.rectTransform.rect.width - 4;
            float width = turnTip.preferredWidth;
            if (width > available && available > 0)
            {
                turnTip.fontSize = Mathf.Max(1, Mathf.FloorToInt(maximum * available / width));
                while (turnTip.fontSize > 1 && turnTip.preferredWidth > available)
                    turnTip.fontSize--;
            }
        }

        private void Refresh()
        {
            skillHint.Hide();
            CloseHeroOverlays();
            bool done = draft.IsComplete;
            var turn = draft.CurrentTurn;
            bool isBan = turn is { StarterPosition: null };
            if (turn is { } current)
            {
                SetSideColor(player, current.IsPlayer);
                SetSideColor(opponent, !current.IsPlayer);
                turnTip.text = current.StarterPosition is int lane
                    ? string.Format(CultureInfo.InvariantCulture, Copy(current.IsPlayer ? "BLUEPICK_0S" : "REDPICK_0S")
                        .Replace("{0:S}", "{0}"), LegacyMobaEnglish.LaneNames(lanes)[lane])
                    : Copy(current.IsPlayer ? "BLUEBAN" : "REDBAN");
                if (isBan && draft.RequiresPlayerChoice && advicePosition is int target)
                {
                    string role = LegacyMobaEnglish.LaneNames(lanes)[target];
                    turnTip.text = LegacyTitleGameSettings.Localize(
                        $"禁用英雄 · 对方{role} · 点空槽切换位置",
                        $"Ban · Enemy {role} · Click a blank slot to switch");
                }
                if (draft.ResumedTurn)
                    turnTip.text = LegacyTitleGameSettings.Localize(
                        $"已恢复第{draft.GameNumber}局 · {turnTip.text}",
                        $"Game {draft.GameNumber} resumed · {turnTip.text}");
            }
            else
            {
                SetSideColor(player, false);
                SetSideColor(opponent, true);
                turnTip.text = string.Empty;
            }
            player.phase.text = opponent.phase.text = isBan ? LegacyTitleGameSettings.Localize("禁用", "Ban")
                : LegacyTitleGameSettings.Localize("选用", "Pick");
            var threat = isBan ? draft.GetBanWarningPositions() : Array.Empty<int>();
            RefreshSide(player, league.PlayerTeam, draft.PlayerBans, draft.PlayerPicks, true, threat);
            RefreshSide(opponent, opposingTeam, draft.OpponentBans, draft.OpponentPicks, false, Array.Empty<int>());
            if (done)
            {
                returnLabel.text = LegacyTitleGameSettings.Localize("返回俱乐部", "Back to club");
                turnTip.text = LegacyTitleGameSettings.Localize("点击或拖动己方英雄头像交换英雄", "Click or drag a hero portrait to swap heroes.");
                if (draft.Fixture.BestOf > 1)
                {
                    var (blue, red) = league.GetMobaSeriesScore(draft.Fixture);
                    turnTip.text = LegacyTitleGameSettings.Localize(
                        $"第{draft.GameNumber}局 · {blue}:{red} · 点击或拖动头像交换英雄",
                        $"Game {draft.GameNumber} · {blue}:{red} · Click or drag to swap heroes");
                }
                if (heroSwap == null)
                    BindHeroSwap();
            }

            var mode = league.MobaBanPickMode;
            FitTurnTip();
            SetModeButton(manual, !done, mode != Mode.Hand);
            SetModeButton(fullAuto, !done, mode != Mode.FullAuto);
            SetModeButton(customAuto, !done, mode != Mode.CustomAuto);
            SetModeButton(returnToClub, done, true);
            passLabel.text = Copy(done ? "STARTMATCH" : "PASS");
            pass.interactable = !done || CanStartMatch;
            detail.interactable = done || draft.RequiresPlayerChoice;

            if (advicePosition is not int position)
                advice.Hide(immediate: done || draft.HasPassed);
            else if (done)
            {
                var (expression, dialogue) = Feedback(position);
                var options = draft.GetPlayerSkillSuggestions(position);
                string title = options.Count == 0 ? LegacyTitleGameSettings.Localize("无适用技巧", "No eligible skills")
                    : Copy("SUGGESTION_SKILL");
                advice.ShowSkills(title, dialogue, expressions[expression + 1],
                    draft.PlayerPicks[position].Value.SkillIndex, options,
                    (card, skill) => ShowSkill(card, skill, true, position, draft.PlayerPicks[position].Value.HeroId));
            }
            else
            {
                advice.ShowHeroes(Copy(isBan ? "SUGGESTION_BAN" : "SUGGESTION_PICK"),
                    Copy(isBan ? "BPDIALOG1" : "BPDIALOG2"), expressions[1], isBan,
                    draft.GetHeroSuggestions(position), ShowHero);
            }
        }

        private void BindHeroSwap()
        {
            heroSwap = new LegacyOpeningMobaDraftSwap.Session((RectTransform)transform,
                player.Rows.Select(row => row.Hero.Portrait).ToArray(),
                (first, second) => SwapPlayerHeroes(first, second), OpenSwapMenu, CloseHeroOverlays);
            foreach (var row in player.Rows)
            {
                var change = new GameObject("Change", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                change.transform.SetParent(row.transform.Find("Member"), false);
                change.sprite = swapIcon;
                change.raycastTarget = false;
                change.rectTransform.sizeDelta = new Vector2(29f, 21f);
                change.rectTransform.anchoredPosition = new Vector2(191.2f, -30.8f);
            }

            swapMenu = (RectTransform)player.content.parent.parent.Find("HeroSelect");
            swapChoices = new LegacyOpeningMobaDraftHero[player.Rows.Length - 1];
            for (int i = 0; i < swapChoices.Length; i++)
            {
                int choice = i;
                var item = swapMenu.GetChild(i);
                var view = swapChoices[i] = LegacyOpeningMobaDraftHero.BindSwapChoice(item);
                var button = item.GetComponent<Button>();
                button.targetGraphic = view.Portrait;
                button.transition = Selectable.Transition.ColorTint;
                button.interactable = true;
                button.onClick.AddListener(() =>
                {
                    if (swapSource < 0 || !boardInput.interactable || matchRunning)
                        return;
                    int source = swapSource;
                    CloseHeroOverlays();
                    SwapPlayerHeroes(source, choice < source ? choice : choice + 1, preserveSkills: true);
                });
            }
            var exit = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
            exit.callback.AddListener(_ => CloseHeroOverlays());
            swapMenu.gameObject.AddComponent<EventTrigger>().triggers.Add(exit);
        }

        private void OpenSwapMenu(int position)
        {
            bool repeat = swapSource == position;
            CloseHeroOverlays();
            if (repeat || matchRunning || !boardInput.interactable || !draft.IsComplete)
                return;

            swapSource = position;
            var member = league.PlayerTeam.Members[position].Draft;
            player.Rows[position].Hero.transform.Find("select").gameObject.SetActive(true);
            int choice = 0;
            for (int i = 0; i < player.Rows.Length; i++)
            {
                if (i == position)
                    continue;
                int hero = draft.PlayerPicks[i].Value.HeroId;
                ShowHero(swapChoices[choice++], hero, Mastery(member, hero));
            }
            var row = (RectTransform)player.Rows[position].transform;
            swapMenu.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(swapMenu);
            // UIHeroBanPickChange opens below every lane, including support.
            swapMenu.anchoredPosition = new Vector2(0f, row.anchoredPosition.y - 88f);
            var frame = (RectTransform)transform;
            var bottom = swapMenu.TransformPoint(new Vector3(0, swapMenu.rect.yMin));
            float overflow = frame.rect.yMin - frame.InverseTransformPoint(bottom).y;
            if (overflow > 0)
                swapMenu.position += frame.TransformVector(Vector3.up * overflow);
        }

        private void CloseHeroOverlays()
        {
            heroHint?.Hide();
            conditionHints?.Hide();
            if (swapSource < 0)
                return;
            player.Rows[swapSource].Hero.transform.Find("select").gameObject.SetActive(false);
            swapSource = -1;
            swapMenu.gameObject.SetActive(false);
        }

        private void SwapPlayerHeroes(int first, int second, bool preserveSkills = false)
        {
            if (matchRunning)
                return;
            draft.ExchangeHeroes(first, second, preserveSkills);
            Refresh();
            SelectionCompleted?.Invoke();
        }

        private void RefreshSide(Side side, Team team, IReadOnlyList<int> bans, IReadOnlyList<Pick?> picks, bool isPlayer,
            IReadOnlyList<int> threats)
        {
            var turn = draft.CurrentTurn;
            bool isBan = turn is { StarterPosition: null };
            bool acting = turn is { } current && current.IsPlayer == isPlayer;
            for (int i = 0; i < side.bans.Length; i++)
            {
                var slot = side.bans[i];
                if (isPlayer)
                    slot.Control.interactable = isBan && draft.RequiresPlayerChoice && i >= bans.Count;
                slot.portrait.gameObject.SetActive(i < bans.Count);
                if (i < bans.Count)
                {
                    slot.portrait.sprite = Portrait(bans[i]);
                    // The ban mark sits above the portrait and receives pointer events too.
                    LegacyOpeningMobaDraftHeroHint.Bind(slot.portrait.transform.parent, this, bans[i]);
                }
                slot.highlight.SetActive(isBan && acting && i == bans.Count);
            }
            for (int i = 0; i < side.Rows.Length; i++)
            {
                var member = team.Members[i].Draft;
                var row = side.Rows[i];
                var pick = picks[i];
                row.Hero.gameObject.SetActive(pick.HasValue);
                bool showSkill = pick is { SkillIndex: > 0 } equipped &&
                    (isPlayer || member.Development.Skills[equipped.SkillIndex - 1].HiddenUses <= 0);
                row.Skill.gameObject.SetActive(showSkill);
                // UIBanPickNew's own Skill/Hide includes the original eye icon and overlay.
                if (isPlayer)
                    row.Skill.transform.Find("Hide").gameObject.SetActive(showSkill &&
                        member.Development.Skills[pick.Value.SkillIndex - 1].HiddenUses > 0);
                if (pick is { } entry)
                {
                    ShowHero(row.Hero, entry.HeroId, Mastery(member, entry.HeroId, isPlayer));
                    if (showSkill)
                        ShowSkill(row.Skill, member.Development.Skills[entry.SkillIndex - 1], isPlayer, i, entry.HeroId);
                }
                var expression = isPlayer && draft.IsComplete ? expressions[Feedback(i).Expression + 1] : null;
                row.Refresh(acting && turn.Value.StarterPosition == i, isPlayer && isBan, threats.Contains(i),
                    isPlayer && advicePosition == i, expression, showSkill,
                    draft.IsComplete || (isBan && draft.RequiresPlayerChoice));
            }
        }

        private int Mastery(Starter member, int id, bool own = true) => league.DevelopmentRules
            .GetHeroSkills(member.Development, league.DevelopmentRules.GetChampion(id))
            .Where(skill => own || skill.HiddenUses <= 0)
            .Select(skill => skill.Stars).DefaultIfEmpty().Max();

        private (int Expression, string Dialogue) Feedback(int position)
        {
            var current = draft.PlayerPicks[position].Value;
            var morale = LegacyOpeningTeamRelations.ClassifyMorale(player.Rows[position].Morale);
            var own = draft.PreviewSkill(true, position, current.HeroId, current.SkillEffectId);
            // UIHeroBanPickMemberDialog.Show prepends the warning to the lane assessment.
            string note = morale switch
            {
                Morale.Bad => Copy("MORALEEFFECT_BAD") + "\n",
                Morale.Poor => Copy("MORALEEFFECT_POOR") + "\n",
                _ => string.Empty
            };
            if (draft.OpposingSkill(position) is not { } enemy)
                return (0, note + LegacyTitleGameSettings.Localize("对面的技巧还没公开，我暂时看不出谁克制谁。",
                    "They haven't revealed their skill yet. I can't tell who has the edge."));
            int comparison = own.Level.CompareTo(enemy.Level);
            string key;
            if (comparison != 0)
                key = comparison > 0 ? "BPDIALOG3" : "BPDIALOG4";
            else if (current.SkillIndex == 0)
                key = "BPDIALOG5";
            else
            {
                // The original advice compares a disabled skill as Common. Its match effect stays off.
                if (morale == Morale.Bad)
                    comparison = enemy.Type is "Common" or "NONE" ? 0 : -1;
                else
                    comparison = league.DevelopmentRules.Counters(own.Type, enemy.Type) ? 1 :
                        league.DevelopmentRules.Counters(enemy.Type, own.Type) ? -1 : 0;
                key = comparison > 0 ? "BPDIALOG6" : comparison < 0 ? "BPDIALOG7" : "BPDIALOG8";
            }
            return (comparison, note + Copy(key));
        }

        private void ShowTime(int seconds)
        {
            if (shownSeconds == seconds)
                return;
            shownSeconds = seconds;
            timer.text = seconds.ToString(CultureInfo.InvariantCulture);
        }

        private static void SetModeButton(Button button, bool visible, bool interactable)
        {
            button.gameObject.SetActive(visible);
            button.interactable = interactable;
        }

        private static void SetSideColor(Side side, bool active)
        {
            float alpha = active ? 1f : 0.3f;
            side.phase.color = WithAlpha(side.phase.color, alpha);
            side.highlight.color = WithAlpha(side.highlight.color, alpha);
        }

        private static Color WithAlpha(Color color, float alpha) => new(color.r, color.g, color.b, alpha);
        private Sprite Portrait(int id) => LegacyRosterPortraits.ResolveHero(league.DevelopmentRules.GetChampion(id).Image);

        private void ShowHero(LegacyOpeningMobaDraftHero view, int id, int level)
        {
            ShowGuideHero(league, view, id, level);
            LegacyOpeningMobaDraftHeroHint.BindCard(view.transform, this, id);
        }

        internal void ShowHeroHint(RectTransform source, int id)
        {
            if (matchRunning || !boardInput.interactable || !boardInput.blocksRaycasts)
                return;
            bool suggestion = source.IsChildOf(advice.transform);
            if (suggestion && !draft.RequiresPlayerChoice)
                return;
            skillHint.Hide();
            var anchor = suggestion ? (RectTransform)advice.transform :
                swapMenu != null && source.IsChildOf(swapMenu) ? swapMenu : source;
            heroHint ??= new LegacyOpeningMobaDraftHeroHint.Panel((RectTransform)transform, turnTip.font);
            heroHint.Show(source, anchor, league.DevelopmentRules, id);
        }

        internal void HideHeroHint(RectTransform source) => heroHint?.Hide(source);

        internal void ShowGuideHero(LegacyOpeningLeague state, LegacyOpeningMobaDraftHero view, int id, int level)
        {
            var hero = state.DevelopmentRules.GetChampion(id);
            view.Show(id, LegacyRosterPortraits.ResolveHero(hero.Image), Localize(hero.NameKey),
                MasteryName(level), LegacyOpeningMobaPickSelector.MasteryColor(level));
        }

        internal Sprite SkillTarget(LegacyStarterRoster.HeroSkill skill) =>
            skill.HeroId == 0 ? FindIcon(characterIcons, skill.Character) : Portrait(skill.HeroId);

        private void ShowSkill(LegacyOpeningMobaPickSkill view, LegacyStarterRoster.HeroSkill skill,
            bool own, int position, int hero)
        {
            string type = league.DevelopmentRules.LaneSkill(skill.EffectId).Type;
            view.Show(Localize(league.DevelopmentRules.GetSkillNameKey(skill.EffectId)), FindIcon(typeIcons, type),
                SkillTarget(skill), skill.Stars);
            view.EnableHint();
            LegacyOpeningMobaSkillHint.Bind(view, skillHint, skill, draft.PreviewSkill(own, position, hero, skill.EffectId));
        }

        private static Sprite FindIcon(SkillIcon[] icons, string key) => icons.Single(entry => entry.key == key).sprite;
        internal Sprite SkillTypeIcon(string type) => FindIcon(typeIcons, type);
        internal Sprite SkillClassIcon(string character) => FindIcon(characterIcons, character);
        private string Copy(string key) => Localize(CopyRoot + key);
        internal string Localize(string key) => LocalizedCopy.Resolve(labels, key);
        internal string MasteryName(int level) => LegacyMobaEnglish.LevelNames(levelLabels)[level];
    }
}
