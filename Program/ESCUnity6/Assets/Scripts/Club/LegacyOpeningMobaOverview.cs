using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Preparation = ESportsClub.Club.LegacyOpeningSave.MobaPreparation;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaOverview : MonoBehaviour
    {
        [Serializable]
        private sealed class Side
        {
            public LegacyClubBadgeView badge;
            public Text title, rank;
            public Text[] mapNames;
            public ScrollRect lineup;
            public LegacyOpeningMobaLineupRow template;
            public float rowGap;

            private LegacyOpeningMobaLineupRow[] rows;
            private LegacyOpeningLeague.LeagueTeam displayed;

            public void Show(LegacyOpeningLeague.LeagueTeam team, LegacyOpeningMobaOverview owner,
                string[] lanes, string rankText, Color rankColor, bool showEndurance)
            {
                displayed = team;
                var state = owner.league;
                badge.ShowNamedBadge(team.Name, team.BadgeFigure, state.IdentityEditConfig.Colors);
                title.text = team.Name;
                rank.text = rankText;
                rank.color = rankColor;
                rows ??= new LegacyOpeningMobaLineupRow[lanes.Length];
                int count = Math.Min(lanes.Length, team.Members.Count);
                float height = ((RectTransform)template.transform).rect.height;
                for (int i = 0; i < lanes.Length; i++)
                {
                    if (i < count && rows[i] == null)
                    {
                        rows[i] = Instantiate(template, lineup.content, false);
                        PlaceRow((RectTransform)rows[i].transform, i * (height + rowGap));
                        int slot = i;
                        rows[i].BindProfile((showEndurance ? "MOBA Own Starter " : "MOBA Rival Starter ") + i, () =>
                        {
                            lineup.StopMovement();
                            if (slot < displayed.Members.Count)
                                owner.InspectStarter(displayed.Members[slot], showEndurance);
                        });
                    }
                    if (rows[i] != null)
                        rows[i].gameObject.SetActive(i < count);
                    if (i < count)
                    {
                        var member = team.Members[i];
                        bool injured = showEndurance && state.Injuries.GetHealth(member.Id).InjuryId != 0;
                        float morale = showEndurance ? state.TeamMoraleAdjustment(member.Id) : 0f;
                        bool known = showEndurance || state.Scouting.GetSpectatorReport(member.Id, owner.lineupDay).Knowledge > 0;
                        rows[i].Show(member.Draft, lanes[i], state.RatingMagnification, showEndurance, injured, morale, known);
                    }
                    mapNames[i].text = i < count ? team.Members[i].Draft.PlayerIdentity.Nickname : string.Empty;
                    // The 35 px role discs have their own labels above the hidden nickname strips.
                    // BindCaptions restores the original text on a switch back to Chinese.
                    if (LegacyTitleGameSettings.English && i is 1 or 4)
                    {
                        var marker = mapNames[i].transform.parent.parent;
                        marker.Find("Text").GetComponent<Text>().text = i == 1 ? "JGL" : "SUP";
                    }
                }
                lineup.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                    count == 0 ? 0f : count * (height + rowGap) - rowGap);
                ResetScroll(lineup);
            }
        }

        [Serializable]
        private struct LocalizedCopy
        {
            public string key, text;
        }

        [SerializeField] private Button close, startMatch, overviewTab, tacticsTab, bpTab, adjust;
        [SerializeField] private RectTransform body, mediaItem, selectedTab;
        [SerializeField] private LegacyOpeningMobaTacticsPanel tacticsPrefab;
        [SerializeField] private LegacyOpeningMobaBpPanel bpPrefab;
        [SerializeField] private Text noMatch, competition, phase, round, format, gameCount, date, kickoff, score;
        [SerializeField] private Text mediaName, mediaContent;
        [SerializeField] private ScrollRect mediaList, pastRecords;
        [SerializeField] private Side player, opponent;
        [SerializeField] private string[] lanes;
        [SerializeField] private Color[] topRankColors;
        [SerializeField] private string gameCountFormat, friendlyName, regularPhase;
        [SerializeField] private LocalizedCopy[] copy;

        private Action refreshCaptions;
        private LegacyOpeningLeague league;
        private LegacyOpeningLeague.PlayerFixture currentFixture;
        private DateTime lineupDay;
        private LegacyOpeningMobaTacticsPanel tactics;
        private LegacyOpeningMobaBpPanel bp;
        private CanvasGroup interactionGroup;
        private bool inspectingRelations;
        private Action requestDraft;
        private Button sponsorButton, reportOrigin, cupTab;
        private LegacyOpeningFpsCupView cup;
        private Action releaseClubLinks;
        private RectTransform starterProfile;
        private LegacyOpeningMobaPickSelector starterPool;
        private LegacyOpeningContractMarketView contracts;
        private RectTransform contractHost;
        private Action returnFromContract;
        internal event Action<LegacyOpeningLeague.PlayerFixture> CupDetailsRequested;
        private int matchDayStep;

        private LegacyOpeningMobaResult[] reports = Array.Empty<LegacyOpeningMobaResult>();
        internal event Action<LegacyOpeningMobaResult> ReportRequested;
        internal event Action Closed;
        internal event Action PreparationChanged;
        internal event Action ContractChanged;
        internal event Action PlayerReleased;
        internal Action<Action> SaveSettingsAs => requestDraft == null ? null :
            GetComponentInParent<LegacyOpeningHomeView>()?.SavePreparationAs;
        internal event Action<LegacyOpeningLeague.PlayerFixture> CupSponsorsRequested;

        private void Awake()
        {
            interactionGroup = gameObject.AddComponent<CanvasGroup>();
            close.onClick.AddListener(Close);
            startMatch.onClick.AddListener(AdvanceMatchPreparation);
            LegacyOpeningCareerMenu.PrepareTab(overviewTab);
            LegacyOpeningCareerMenu.PrepareTab(tacticsTab);
            LegacyOpeningCareerMenu.PrepareTab(bpTab);
            overviewTab.onClick.AddListener(() => Visit(Preparation.Page.Overview));
            tacticsTab.onClick.AddListener(() => Visit(Preparation.Page.Tactics));
            bpTab.onClick.AddListener(() => Visit(Preparation.Page.Preferences));
            adjust.onClick.AddListener(() => Visit(Preparation.Page.Tactics));
            mediaItem.SetParent(mediaList.content, false);
            PlaceRow(mediaItem, 0);
            mediaList.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, mediaItem.rect.height);
            // Reuse this page's original adjustment control for the extra sponsor shortcut.
            sponsorButton = Instantiate(adjust, body, false);
            sponsorButton.name = "Open Match Cup Sponsors";
            var bounds = (RectTransform)sponsorButton.transform;
            bounds.anchorMin = new Vector2(.765f, .012f);
            bounds.anchorMax = new Vector2(.955f, .057f);
            bounds.offsetMin = bounds.offsetMax = Vector2.zero;
            sponsorButton.onClick = new Button.ButtonClickedEvent();
            sponsorButton.onClick.AddListener(() => CupSponsorsRequested?.Invoke(currentFixture));
            sponsorButton.gameObject.SetActive(false);
        }

        public void Show(LegacyOpeningLeague state, LegacyOpeningLeague.PlayerFixture fixture) =>
            ShowOn(state, fixture, fixture?.Date ?? state?.OpeningDate ?? default);

        internal bool TryShowMatchDay(LegacyOpeningLeague state, DateTime currentDate,
            Predicate<LegacyOpeningLeague.PlayerFixture> isFinished, Action<LegacyOpeningMobaDraft> openDraft)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (openDraft == null)
                throw new ArgumentNullException(nameof(openDraft));
            var fixture = state.GetDuePlayerFixture(currentDate, isFinished);
            if (fixture == null)
                return false;
            state.AdvanceAiMatchesThrough(currentDate);
            ShowOn(state, fixture, currentDate, () => openDraft(state.CreateDueMobaDraft(currentDate, isFinished)));
            return true;
        }

        private void RefreshOverviewCaptions()
        {
            // BindCaptions captures the original labels and applies the first language immediately.
            if (refreshCaptions == null)
                refreshCaptions = LegacyTitleGameSettings.BindCaptions(gameObject);
            else
                refreshCaptions();
        }

        internal void ShowOn(LegacyOpeningLeague state, LegacyOpeningLeague.PlayerFixture fixture,
            DateTime day, Action startDraft = null)
        {
            if (state == null)
                throw new ArgumentNullException(nameof(state));
            if (state.Stage != LegacyOpeningLeague.OpeningStage.Confirmed)
                throw new InvalidOperationException("Confirm the lineup before displaying the original pregame overview.");

            releaseClubLinks?.Invoke();
            releaseClubLinks = null;
            RefreshOverviewCaptions();
            league = state;
            currentFixture = fixture;
            lineupDay = day.Date;
            requestDraft = startDraft;
            matchDayStep = 0;
            startMatch.gameObject.SetActive(startDraft != null);
            if (startDraft != null)
                UpdatePreparationAction();
            if (cup != null)
            {
                cup.Root.SetActive(false);
                Destroy(cup.Root);
                cup = null;
            }
            OpenOverview();
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (fixture != null)
                releaseClubLinks = LegacyOpeningFpsPresentation.BindPregameClubs(body, competition.font, league,
                    fixture, lineupDay, () => PreparationChanged?.Invoke());
            if (fixture is { IsCup: true })
            {
                if (cupTab == null)
                {
                    cupTab = Instantiate(overviewTab, overviewTab.transform.parent, false);
                    cupTab.name = "MOBA Cup Tab";
                    cupTab.transform.SetSiblingIndex(overviewTab.transform.GetSiblingIndex());
                    LegacyOpeningCareerMenu.PrepareTab(cupTab);
                    cupTab.onClick = new Button.ButtonClickedEvent();
                    cupTab.onClick.AddListener(() => Visit(Preparation.Page.Cup));
                }
                LegacyOpeningFpsPresentation.FitCaption(cupTab.GetComponentInChildren<Text>(true),
                    LegacyTitleGameSettings.Localize("杯赛", "Cup"), 21);
                cup = new LegacyOpeningFpsCupView(state, fixture, () => CupSponsorsRequested?.Invoke(fixture),
                    () => CupDetailsRequested?.Invoke(fixture));
                cup.BindMoba(body.parent, () => PreparationChanged?.Invoke(), (game, button) =>
                {
                    if (!button.isActiveAndEnabled || !button.IsInteractable())
                        return;
                    reportOrigin = button;
                    button.GetComponentInParent<ScrollRect>()?.StopMovement();
                    ReportRequested?.Invoke(game);
                });
                releaseClubLinks += cup.ReleaseClubLinks;
            }
            if (cupTab != null)
                cupTab.gameObject.SetActive(cup != null);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)overviewTab.transform.parent);
            if (cup != null)
                OpenCup();
            else
                SelectTab(overviewTab);
        }

        internal void RefreshCupSponsors()
        {
            if (isActiveAndEnabled)
                cup?.RefreshSponsors();
        }

        private void OpenCup()
        {
            if (cup == null)
                return;
            if (tactics != null)
                tactics.gameObject.SetActive(false);
            if (bp != null)
                bp.gameObject.SetActive(false);
            body.gameObject.SetActive(false);
            cup.RefreshSponsors();
            cup.Root.SetActive(true);
            SelectTab(cupTab);
        }

        private Preparation.Page CurrentPage =>
            cup != null && cup.Root.activeSelf ? Preparation.Page.Cup :
            tactics != null && tactics.isActiveAndEnabled ? Preparation.Page.Tactics :
            bp != null && bp.isActiveAndEnabled ? Preparation.Page.Preferences : Preparation.Page.Overview;

        internal bool TryCloseLineupLayer() => isActiveAndEnabled && interactionGroup.interactable &&
            interactionGroup.blocksRaycasts && CurrentPage == Preparation.Page.Tactics && tactics.TryCloseLineupLayer();

        private void Visit(Preparation.Page page)
        {
            if (page == CurrentPage || !interactionGroup.interactable)
                return;
            if (page == Preparation.Page.Cup)
                OpenCup();
            else if (page == Preparation.Page.Tactics)
                OpenTactics();
            else if (page == Preparation.Page.Preferences)
                OpenBpSettings();
            else
                OpenOverview();
            // Only explicit navigation during a due match changes the resume destination.
            if (requestDraft != null)
                PreparationChanged?.Invoke();
        }

        internal Preparation CapturePreparation()
        {
            if (!isActiveAndEnabled || requestDraft == null || currentFixture == null)
                return default;
            var saved = new Preparation
            {
                fixtureTicks = currentFixture.Date.Ticks, opponent = currentFixture.Team2Id,
                seasonId = currentFixture.SeasonId, matchId = currentFixture.MatchId,
                gameNumber = league.GetNextMobaGameNumber(currentFixture), step = matchDayStep,
                page = CurrentPage
            };
            if (saved.page == Preparation.Page.Tactics)
                tactics.CaptureSettings(ref saved);
            return saved;
        }

        internal void ResumePreparation(Preparation saved)
        {
            // Inspecting a tab never advances the match-day action.
            matchDayStep = saved.step;
            if (saved.page == Preparation.Page.Tactics)
            {
                OpenTactics();
                if (saved.HasTacticsEdit)
                    tactics.ResumeSettings(saved);
            }
            else if (saved.page == Preparation.Page.Preferences)
                OpenBpSettings();
            else if (saved.page == Preparation.Page.Overview && cup != null)
                OpenOverview();
            UpdatePreparationAction();
            var label = startMatch.GetComponentInChildren<Text>(true);
            label.text = LegacyTitleGameSettings.Localize("已恢复 · ", "Resumed · ") + label.text;
        }

        private void UpdatePreparationAction()
        {
            // As in UIPerGame.StartMatch, inspecting a tab does not advance the sequence.
            var label = startMatch.GetComponentInChildren<Text>(true);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = label.fontSize;
            label.text = matchDayStep switch
            {
                0 => LegacyTitleGameSettings.Localize("调整战术", "Tactics"),
                1 => LegacyTitleGameSettings.Localize("选禁设置", "BP settings"),
                _ => LegacyTitleGameSettings.Localize("进入选禁", "Start draft")
            };
        }

        private void AdvanceMatchPreparation()
        {
            if (requestDraft == null || !interactionGroup.interactable)
                return;
            switch (matchDayStep)
            {
                case 0:
                    matchDayStep++;
                    OpenTactics();
                    break;
                case 1:
                    matchDayStep++;
                    OpenBpSettings();
                    break;
                default:
                    var open = requestDraft;
                    requestDraft = null;
                    startMatch.gameObject.SetActive(false);
                    open();
                    return;
            }
            UpdatePreparationAction();
            PreparationChanged?.Invoke();
        }

        private void OpenOverview()
        {
            cup?.Root.SetActive(false);
            if (tactics != null)
                tactics.gameObject.SetActive(false);
            if (bp != null)
                bp.gameObject.SetActive(false);
            body.gameObject.SetActive(true);
            if (currentFixture != null)
                ShowFixture(league, currentFixture);
            foreach (Transform child in body)
                child.gameObject.SetActive(currentFixture != null && child != noMatch.transform);
            noMatch.gameObject.SetActive(currentFixture == null);
            sponsorButton.gameObject.SetActive(currentFixture is { IsCup: true });
            if (sponsorButton.gameObject.activeSelf)
                LegacyOpeningFpsPresentation.FitCaption(sponsorButton.GetComponentInChildren<Text>(true),
                    LegacyTitleGameSettings.Localize("杯赛赞助", "Cup sponsors"), 20);
            SelectTab(overviewTab);
        }

        private void OpenTactics()
        {
            cup?.Root.SetActive(false);
            if (tactics == null)
            {
                tactics = Instantiate(tacticsPrefab, body.parent, false);
                tactics.Changed += () => PreparationChanged?.Invoke();
                tactics.EditingChanged += () =>
                {
                    if (requestDraft != null)
                        PreparationChanged?.Invoke();
                };
                tactics.transform.localPosition = Vector3.zero;
            }
            body.gameObject.SetActive(false);
            if (bp != null)
                bp.gameObject.SetActive(false);
            tactics.ShowForDay(league, lineupDay, currentFixture);
            SelectTab(tacticsTab);
        }

        private void OpenBpSettings()
        {
            cup?.Root.SetActive(false);
            if (bp == null)
            {
                bp = Instantiate(bpPrefab, body.parent, false);
                bp.Changed += () => PreparationChanged?.Invoke();
                bp.transform.localPosition = Vector3.zero;
            }
            body.gameObject.SetActive(false);
            if (tactics != null)
                tactics.gameObject.SetActive(false);
            bp.Show(league, interactionGroup, lineupDay);
            SelectTab(bpTab);
        }

        private void SelectTab(Button tab)
        {
            CloseStarter();
            var rect = (RectTransform)tab.transform;
            selectedTab.anchoredPosition = rect.anchoredPosition;
            selectedTab.sizeDelta = rect.sizeDelta;
        }

        private void OnDisable()
        {
            if (returnFromContract != null)
            {
                contracts.Close();
                ReturnFromContract();
            }
            CloseStarter();
        }

        // UIPerGame opens UITeamMember from all three preparation pages. The BP profile
        // lives on a separate selector layer while the underlying page is already locked.
        internal void BindProfileContract(RectTransform frame, LegacyOpeningPlayerDetail detail, Action<int> restore)
        {
            detail.BindPregameContracts(league.MobaLineupLocked ? null : OpenContract);

            void OpenContract(Member player, PlayerContractAction action)
            {
                if (!isActiveAndEnabled || !frame.gameObject.activeInHierarchy || returnFromContract != null ||
                    league.MobaLineupLocked || player == null || !league.AllPlayerMembers.Contains(player) ||
                    (action == PlayerContractAction.Listing && league.OutgoingListingBlock(player, lineupDay).Length != 0))
                    return;
                var layer = frame.IsChildOf(transform) ? transform : frame.parent;
                var input = layer.GetComponent<CanvasGroup>() ?? layer.gameObject.AddComponent<CanvasGroup>();
                if (!input.interactable) return;
                if (contracts == null)
                {
                    contractHost = new GameObject("MOBA Pregame Contracts", typeof(RectTransform),
                        typeof(CanvasGroup)).GetComponent<RectTransform>();
                    contractHost.GetComponent<CanvasGroup>().ignoreParentGroups = true;
                    contractHost.SetParent(transform, false);
                    contracts = new LegacyOpeningContractMarketView(contractHost, competition.font,
                        () => ContractChanged?.Invoke(), ReturnFromContract);
                }
                var canvas = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
                contractHost.SetParent(layer, false);
                contractHost.sizeDelta = canvas.rect.size;
                contractHost.position = canvas.TransformPoint(canvas.rect.center);
                contractHost.SetAsLastSibling();
                var scroll = detail.GetComponentInParent<ScrollRect>();
                float position = scroll.verticalNormalizedPosition;
                var selected = EventSystem.current?.currentSelectedGameObject;
                input.interactable = false;
                returnFromContract = () =>
                {
                    if (input != null) input.interactable = true;
                    if (!isActiveAndEnabled || frame == null || !frame.gameObject.activeInHierarchy) return;
                    int row = Array.FindIndex(league.AllPlayerMembers.ToArray(), m => m.Id == player.Id);
                    if (row < 0 && action == PlayerContractAction.Termination)
                    {
                        PlayerReleased?.Invoke();
                        return;
                    }
                    restore(row);
                    if (row >= 0 && scroll != null && scroll.isActiveAndEnabled)
                        scroll.verticalNormalizedPosition = position;
                    if (selected != null && selected.activeInHierarchy && selected.transform.IsChildOf(frame))
                        EventSystem.current?.SetSelectedGameObject(selected);
                };
                contracts.Show(league, lineupDay, true);
                contracts.OpenFromProfile(player, action);
            }
        }

        private void ReturnFromContract()
        {
            var restore = returnFromContract;
            returnFromContract = null;
            if (isActiveAndEnabled && contractHost.parent != transform) contractHost.SetParent(transform, false);
            restore?.Invoke();
        }

        private void CloseStarter()
        {
            if (starterPool != null) starterPool.Close();
            if (starterProfile == null) return;
            starterProfile.gameObject.SetActive(false);
            Destroy(starterProfile.gameObject);
            starterProfile = null;
        }

        private void InspectStarter(Member member, bool own)
        {
            if (!isActiveAndEnabled || currentFixture == null || !interactionGroup.interactable ||
                CurrentPage != Preparation.Page.Overview)
                return;
            CloseStarter();
            if (own)
            {
                int id = member.Id;
                member = league.PlayerTeam.Members.FirstOrDefault(current => current.Id == id);
                if (member == null) return;
            }
            var font = competition.font;
            string source = own ? "fps_lineup_profile_frame" : "player_side";
            var frame = starterProfile = (RectTransform)LegacyOpeningCareerMenu.Instantiate("UI/Club/" + source,
                transform, own ? "MOBA Overview Profile" : "MOBA Opponent Profile", font).transform;
            LegacyOpeningMobaTacticsPanel.PlaceMemberProfile(frame, body);
            if (!own)
            {
                // Use the match roster and the manager's knowledge on the viewing day, even across divisions.
                var report = league.Scouting.GetSpectatorReport(member.Id, lineupDay);
                var sheet = LegacyOpeningPlayerContractSheet.PrepareProfile(frame, font, league, lineupDay, member.Draft,
                    LegacyOpeningCoachView.TrainingPositionName(member.Draft.Positions[0]), opponent.title.text, out var scroll);
                LegacyOpeningFreeMarketView.BindScoutingSide((RectTransform)transform, font, league, lineupDay, sheet, scroll,
                    member.Draft, member.Id, report, member, null, null, preview: true);
                LegacyOpeningCareerMenu.Bind(frame, "Btn_Close", "Close MOBA Opponent Profile", CloseStarter);
                return;
            }

            void Swap()
            {
                if (frame != starterProfile || league.MobaLineupLocked || !interactionGroup.interactable ||
                    !league.PlayerTeam.Members.Any(current => current.Id == member.Id)) return;
                Visit(Preparation.Page.Tactics);
                tactics.OpenStarterSwap(member.Id);
            }
            var refresh = LegacyOpeningMobaTacticsPanel.BindMemberProfile(frame, CloseStarter, () =>
            {
                if (frame != starterProfile || starterPool != null || !interactionGroup.interactable) return;
                var canvas = GetComponentInParent<Canvas>().rootCanvas;
                var pool = starterPool = Instantiate(Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences"),
                    canvas.transform, false);
                pool.name = "MOBA Overview Hero Pool";
                pool.GetComponent<Image>().raycastTarget = true;
                interactionGroup.interactable = false;
                pool.Closed += () =>
                {
                    starterPool = null;
                    interactionGroup.interactable = true;
                    Destroy(pool.gameObject);
                };
                pool.InspectPool(league, member);
            }, Swap, out var detail, out var viewport, out _, out var swap);
            var starters = league.PlayerTeam.Members.Select(m => m.Id).ToArray();
            BindProfileContract(frame, detail, row =>
            {
                // Managing a signed deal can change the lineup while the overview is covered.
                var current = league.PlayerTeam.Members.Select(m => m.Id).ToArray();
                if (!starters.SequenceEqual(current))
                {
                    starters = current;
                    ShowFixture(league, currentFixture);
                }
                if (row < 0 || row >= league.PlayerTeam.Members.Count)
                {
                    CloseStarter();
                    return;
                }
                member = league.PlayerTeam.Members[row];
                detail.Show(member, league, LegacyOpeningCoachView.TrainingPositionName, lineupDay);
            });
            refresh();
            frame.Find("Title/Text").GetComponent<Text>().text = member.Draft.PlayerIdentity.Nickname;
            detail.SetVisible(true);
            detail.SetClubAndLeague(league.PlayerClub, league.GetDomesticLeagueName(league.GetEnrolledLeagueId(lineupDay)),
                league.IdentityEditConfig.Colors);
            detail.Show(member, league, LegacyOpeningCoachView.TrainingPositionName, lineupDay);
            detail.ShowOverview();
            swap.interactable = !league.MobaLineupLocked;
            swap.GetComponentInChildren<Text>(true).text = swap.interactable
                ? LegacyTitleGameSettings.Localize("换人或换位", "Swap players")
                : LegacyTitleGameSettings.Localize("阵容已锁定", "Lineup locked");
            var health = league.Injuries.GetHealth(member.Id);
            bool injured = health.InjuryId != 0;
            viewport.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, frame.rect.height - (injured ? 158f : 120f));
            viewport.anchoredPosition = new Vector2(0, injured ? 20 : 1);
            if (injured)
            {
                var injury = LegacyOpeningScheduleView.Label("Starter Injury", frame, font,
                    health.InjuryName + LegacyTitleGameSettings.Localize($" · 训练效率 {health.TrainingFactor:P0}",
                        $" · Training {health.TrainingFactor:P0}"), 18,
                    new Vector2(.03f, .063f), new Vector2(.97f, .113f));
                injury.resizeTextForBestFit = true;
                injury.resizeTextMinSize = 13;
                injury.resizeTextMaxSize = 18;
            }
        }

        // The original relations page covers the whole pregame. Keep the lineup and
        // preparation step alive so returning never restarts the series.
        internal void InspectRelations(bool open)
        {
            if (inspectingRelations == open || open && (!isActiveAndEnabled || CurrentPage != Preparation.Page.Tactics))
                return;
            inspectingRelations = open;
            interactionGroup.alpha = open ? 0 : 1;
            interactionGroup.interactable = interactionGroup.blocksRaycasts = !open;
            if (!open)
                tactics.RefreshConditions();
        }

        internal void Close() => HidePreparation(true);

        internal void CloseForDraft() => HidePreparation(false);

        private void HidePreparation(bool save)
        {
            if (!gameObject.activeSelf)
                return;
            releaseClubLinks?.Invoke();
            releaseClubLinks = null;
            InspectRelations(false);
            requestDraft = null;
            reportOrigin = null;
            startMatch.gameObject.SetActive(false);
            gameObject.SetActive(false);
            Closed?.Invoke();
            if (save)
                PreparationChanged?.Invoke();
        }

        private void ShowFixture(LegacyOpeningLeague state, LegacyOpeningLeague.PlayerFixture fixture)
        {
            var prediction = state.GetMobaMediaPrediction(fixture);
            var laneNames = LegacyMobaEnglish.LaneNames(lanes);
            string countFormat = LegacyTitleGameSettings.Localize(gameCountFormat.Replace("场", "局"), "Game {0:S}");
            var first = state.GetMatchTeam(fixture.Team1Id);
            var second = state.GetAiAgedTeam(state.GetMatchTeam(fixture.Team2Id), fixture.Date);
            int playerRank = -1, opponentRank = -1;
            if (fixture.IsCup)
            {
                var (name, roundName) = state.GetCupMatchLabels(fixture);
                competition.text = name;
                phase.text = roundName;
                round.text = string.Empty;
            }
            else if (fixture.RegularFixture is { } regular)
            {
                var ranks = state.GetStandings(fixture.Date).Rows;
                playerRank = ranks.Single(row => row.TeamId == first.Id).Rank - 1;
                opponentRank = ranks.Single(row => row.TeamId == second.Id).Rank - 1;
                competition.text = state.GetDomesticLeagueName(fixture.CompetitionId);
                phase.text = LegacyTitleGameSettings.Localize(regularPhase, "Regular Season");
                round.text = LegacyTitleGameSettings.Localize($"第{regular.RoundIndex + 1}轮", $"Round {regular.RoundIndex + 1}");
            }
            else if (fixture.IsPromotionPlayoff)
            {
                competition.text = state.GetDomesticLeagueName(fixture.CompetitionId);
                phase.text = fixture.PlayoffName;
                round.text = LegacyTitleGameSettings.Localize("第1轮", "Round 1");
            }
            else
            {
                competition.text = LegacyTitleGameSettings.Localize(friendlyName, "Friendly Match");
                phase.text = round.text = string.Empty;
            }
            string RankLabel(int rank) => rank switch
            {
                -1 => string.Empty, 0 => "1st", 1 => "2nd", 2 => "3rd",
                _ => FormattableString.Invariant($"{rank + 1}th")
            };
            Color RankColor(int rank) => rank >= 0 && rank < topRankColors.Length ? topRankColors[rank] : Color.white;

            player.Show(first, this, laneNames, RankLabel(playerRank), RankColor(playerRank), showEndurance: true);
            opponent.Show(second, this, laneNames, RankLabel(opponentRank), RankColor(opponentRank), showEndurance: false);
            format.text = FormattableString.Invariant($"BO{fixture.BestOf}");
            int nextGame = state.GetNextMobaGameNumber(fixture);
            gameCount.text = ApplyFormat(countFormat, FormattableString.Invariant($"{nextGame}/{fixture.BestOf}"));
            date.text = LegacyTitleGameSettings.FormatDate(fixture.Date);
            kickoff.text = fixture.Date.ToString("tt h:mm", CultureInfo.InvariantCulture);
            var (blue, red) = state.GetMobaSeriesScore(fixture);
            score.text = FormattableString.Invariant($"{blue} : {red}");

            mediaName.text = Localize(prediction.MediaKey);
            mediaContent.text = ApplyFormat(Localize(prediction.DescriptionKey),
                prediction.PrefersPlayer ? first.Name : second.Name,
                prediction.PrefersPlayer ? second.Name : first.Name);
            mediaItem.gameObject.SetActive(true);
            ResetScroll(mediaList);
            ShowReports(fixture);
        }

        private void ShowReports(LegacyOpeningLeague.PlayerFixture fixture)
        {
            reports = league.GetMobaPregameReports(fixture).ToArray();
            var content = pastRecords.content;
            float height = 0;
            for (int i = 0; i < reports.Length; i++)
            {
                int index = i;
                Button button;
                if (i < content.childCount)
                    button = content.GetChild(i).GetComponent<Button>();
                else
                {
                    var item = LegacyOpeningCareerMenu.Instantiate("UI/Club/moba_pregame_history", content,
                        "Pregame Report " + i, competition.font);
                    var link = Instantiate(item.transform.Find("cp").GetComponent<Text>(), item.transform, false);
                    link.name = "View Report";
                    link.alignment = TextAnchor.MiddleRight;
                    link.color = new Color32(255, 210, 104, 255);
                    item.AddComponent<Image>().color = Color.clear;
                    button = item.AddComponent<Button>();
                    button.targetGraphic = link;
                    button.onClick.AddListener(() => OpenReport(index));
                }
                var row = (RectTransform)button.transform;
                PlaceRow(row, height);
                height += row.rect.height;
                var game = reports[i];
                var match = game.Fixture;
                var (blue, red) = league.GetMobaScoreThrough(match, game.GameNumber);
                string context = match == fixture
                    ? LegacyTitleGameSettings.Localize($"本场第{game.GameNumber}局", $"This series · Game {game.GameNumber}")
                    : league.GetDomesticLeagueName(match.CompetitionId);
                string outcome = game.WinnerSide == 0 ? LegacyTitleGameSettings.Localize("胜", "Win") :
                    LegacyTitleGameSettings.Localize("负", "Loss");
                string tally = match == fixture ? LegacyTitleGameSettings.Localize("总比分 ", "Series ") : $"BO{match.BestOf} ";
                // Keep the two original lines. Share the header with the report link, and leave
                // the score enough room to distinguish the ongoing series from this game's result.
                Cell("date", 6, 108, LegacyTitleGameSettings.FormatDate(match.Date));
                Cell("cp", 120, 255, $"{context} · {outcome}");
                Cell("View Report", 381, 105, LegacyTitleGameSettings.Localize("查看战报", "View report"));
                Cell("t1", 0, 182, league.GetMatchTeam(match.Team1Id).Name);
                Cell("vs", 187, 111, $"{tally}{blue} : {red}");
                Cell("t2", 303, 191, league.GetMatchTeam(match.Team2Id).Name);

                void Cell(string path, float left, float width, string text)
                {
                    var label = row.Find(path).GetComponent<Text>();
                    label.rectTransform.SetInsetAndSizeFromParentEdge(RectTransform.Edge.Left, left, width);
                    label.raycastTarget = false;
                    LegacyOpeningFpsPresentation.FitRosterName(label, text, 18);
                }
                button.interactable = ReportRequested != null;
                button.gameObject.SetActive(true);
            }
            for (int i = reports.Length; i < content.childCount; i++)
                content.GetChild(i).gameObject.SetActive(false);
            content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
            ResetScroll(pastRecords);
        }

        private void OpenReport(int index)
        {
            if (!body.gameObject.activeInHierarchy || (uint)index >= reports.Length)
                return;
            var button = pastRecords.content.GetChild(index).GetComponent<Button>();
            if (!button.IsInteractable())
                return;
            reportOrigin = button;
            pastRecords.StopMovement();
            ReportRequested?.Invoke(reports[index]);
        }

        internal void RestoreReportFocus()
        {
            if (reportOrigin != null && reportOrigin.isActiveAndEnabled && reportOrigin.IsInteractable())
                reportOrigin.Select();
            reportOrigin = null;
        }

        private string Localize(string key) => LegacyMobaEnglish.Resolve(key, copy.Single(entry => entry.key == key).text);

        private static string ApplyFormat(string text, params string[] arguments) =>
            string.Format(CultureInfo.InvariantCulture, text, arguments);

        private static void PlaceRow(RectTransform rect, float offset)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(0, -offset);
        }

        private static void ResetScroll(ScrollRect list)
        {
            list.StopMovement();
            list.verticalNormalizedPosition = 1f;
        }
    }
}
