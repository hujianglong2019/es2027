using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using LocalizedCopy = ESportsClub.Club.LegacyOpeningMobaHeroDetail.LocalizedCopy;
using Mode = ESportsClub.Club.LegacyOpeningMobaTactics.BanPickMode;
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
        private LegacyOpeningMobaDraftDetails draftDetails;
        private Button returnToClub;
        private bool matchRunnerAvailable, matchRunning;
        private bool CanStartMatch => matchRunnerAvailable && Fixture != null &&
            LegacyOpeningLeague.SupportsMobaSeries(Fixture.BestOf) && !matchRunning;
        private LegacyOpeningMobaDraftSwap.Session heroSwap;
        private int? advicePosition;
        private float timeRemaining;
        private int shownSeconds = -1;

        internal void Show(LegacyOpeningLeague state, LegacyOpeningMobaDraft activeDraft)
        {
            league = state;
            draft = activeDraft;
            random = new System.Random();
            opposingTeam = state.GetMatchTeam(draft.Fixture.Team2Id);
            BindSide(player, league.PlayerTeam, true);
            BindSide(opponent, opposingTeam, false);
            advice.Bind(ChooseHero, ChooseSkill);
            manual.onClick.AddListener(() => SelectMode(Mode.Hand));
            fullAuto.onClick.AddListener(() => SelectMode(Mode.FullAuto));
            customAuto.onClick.AddListener(() => SelectMode(Mode.CustomAuto));
            pass.onClick.AddListener(PassOrStart);
            restraint.onClick.AddListener(OpenSkillGuide);
            detail.onClick.AddListener(OpenDraftDetails);
            returnToClub = Instantiate(customAuto, customAuto.transform.parent, false);
            returnToClub.name = "Return To Club";
            returnToClub.GetComponentInChildren<Text>(true).text = "返回俱乐部";
            returnToClub.onClick.AddListener(() =>
            {
                if (!matchRunning)
                    ReturnToClub?.Invoke();
            });
            gameObject.SetActive(true);
            BeginTurn();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        }

        internal void SetMatchRunnerAvailable(bool available)
        {
            matchRunnerAvailable = available;
            if (IsComplete)
                pass.interactable = CanStartMatch;
        }

        internal void SetMatchRunning(bool running, bool failed = false)
        {
            matchRunning = running;
            SetBoardInput(!running);
            pass.interactable = CanStartMatch;
            if (running)
                turnTip.text = "比赛进行中";
            else if (failed)
                turnTip.text = "比赛未完成，请重试";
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
                skillGuide.Bind(league.DevelopmentRules, ShowHero, CloseSkillGuide);
            }
            if (skillGuide.gameObject.activeSelf)
                return;

            SetBoardInput(false);
            skillGuide.Show();
        }

        private void CloseSkillGuide()
        {
            skillGuide.gameObject.SetActive(false);
            SetBoardInput(true);
        }

        private void OpenDraftDetails()
        {
            if (matchRunning || (!draft.IsComplete && !draft.RequiresPlayerChoice) || draftDetails?.IsOpen == true ||
                (skillGuide != null && skillGuide.gameObject.activeSelf))
                return;
            draftDetails ??= new LegacyOpeningMobaDraftDetails(transform, turnTip.font, lanes, levelLabels,
                Localize, CloseDraftDetails, ChooseDetailedHero, ApplyDetailedSkill);
            SetBoardInput(false);
            draftDetails.Show(league, draft, opposingTeam);
        }

        private void CloseDraftDetails()
        {
            draftDetails.Close();
            SetBoardInput(true);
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
            if (!enabled)
                heroSwap?.Cancel();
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
                row.Bind(team.Members[i].Draft, lanes[i], league.RatingMagnification,
                    isPlayer ? () => Inspect(position) : null, isPlayer ? league.TeamMoraleAdjustment(team.Members[i].Id) : 0f);
                row.name = i.ToString(CultureInfo.InvariantCulture);
                row.gameObject.SetActive(true);
                side.Rows[i] = row;
            }
            side.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
                side.Rows.Length * (rowHeight + rowGap) - rowGap);
        }

        private void Update()
        {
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
            timeRemaining = draft.IsComplete ? 0f : roundSeconds;
            ShowTime((int)timeRemaining);
            advicePosition = DefaultAdvicePosition();
            Refresh();
            if (draft.IsComplete)
                SelectionCompleted?.Invoke();
        }

        private int? DefaultAdvicePosition() =>
            draft.RequiresPlayerChoice ? draft.CurrentTurn.Value.StarterPosition ?? 0 : null;

        private void SelectMode(Mode mode)
        {
            draft.SetMode(mode);
            advicePosition = DefaultAdvicePosition();
            Refresh();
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
            draft.SetPlayerSkill(position, index);
            Refresh();
            SelectionCompleted?.Invoke();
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

        private void Refresh()
        {
            bool done = draft.IsComplete;
            var turn = draft.CurrentTurn;
            bool isBan = turn is { StarterPosition: null };
            if (turn is { } current)
            {
                SetSideColor(player, current.IsPlayer);
                SetSideColor(opponent, !current.IsPlayer);
                turnTip.text = current.StarterPosition is int lane
                    ? string.Format(CultureInfo.InvariantCulture, Copy(current.IsPlayer ? "BLUEPICK_0S" : "REDPICK_0S")
                        .Replace("{0:S}", "{0}"), lanes[lane])
                    : Copy(current.IsPlayer ? "BLUEBAN" : "REDBAN");
            }
            else
            {
                SetSideColor(player, false);
                SetSideColor(opponent, true);
                turnTip.text = string.Empty;
            }
            player.phase.text = opponent.phase.text = isBan ? "Ban" : "Pick";
            var threat = isBan ? draft.GetBanWarningPositions() : Array.Empty<int>();
            RefreshSide(player, league.PlayerTeam, draft.PlayerBans, draft.PlayerPicks, true, threat);
            RefreshSide(opponent, opposingTeam, draft.OpponentBans, draft.OpponentPicks, false, Array.Empty<int>());
            if (done)
            {
                turnTip.text = "拖动己方英雄头像交换英雄";
                heroSwap ??= new LegacyOpeningMobaDraftSwap.Session((RectTransform)transform,
                    player.Rows.Select(row => row.Hero.Portrait).ToArray(), SwapPlayerHeroes);
            }

            var mode = league.MobaBanPickMode;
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
                advice.ShowSkills(Copy("SUGGESTION_SKILL"), dialogue, expressions[expression + 1],
                    draft.GetPlayerSkillSuggestions(position), ShowSkill);
            }
            else
            {
                advice.ShowHeroes(Copy(isBan ? "SUGGESTION_BAN" : "SUGGESTION_PICK"),
                    Copy(isBan ? "BPDIALOG1" : "BPDIALOG2"), expressions[1], isBan,
                    draft.GetHeroSuggestions(position), ShowHero);
            }
        }

        private void SwapPlayerHeroes(int first, int second)
        {
            if (matchRunning)
                return;
            draft.SwapPlayerHeroes(first, second);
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
                slot.portrait.gameObject.SetActive(i < bans.Count);
                if (i < bans.Count)
                    slot.portrait.sprite = Portrait(bans[i]);
                slot.highlight.SetActive(isBan && acting && i == bans.Count);
            }
            for (int i = 0; i < side.Rows.Length; i++)
            {
                var member = team.Members[i].Draft;
                var row = side.Rows[i];
                var pick = picks[i];
                row.Hero.gameObject.SetActive(pick.HasValue);
                row.Skill.gameObject.SetActive(pick is { SkillIndex: > 0 });
                if (pick is { } entry)
                {
                    ShowHero(row.Hero, entry.HeroId, Mastery(member, entry.HeroId));
                    if (entry.SkillIndex > 0)
                        ShowSkill(row.Skill, member.Development.Skills[entry.SkillIndex - 1]);
                }
                var expression = isPlayer && draft.IsComplete ? expressions[Feedback(i).Expression + 1] : null;
                row.Refresh(acting && turn.Value.StarterPosition == i, isPlayer && isBan, threats.Contains(i),
                    isPlayer && advicePosition == i, expression, pick is { SkillIndex: > 0 },
                    draft.IsComplete || (isBan && draft.RequiresPlayerChoice));
            }
        }

        private int Mastery(Starter member, int id) => league.DevelopmentRules
            .GetHeroSkills(member.Development, league.DevelopmentRules.GetChampion(id))
            .Select(skill => skill.Stars).DefaultIfEmpty().Max();

        private (int Expression, string Dialogue) Feedback(int position)
        {
            var current = draft.PlayerPicks[position].Value;
            var other = draft.OpponentPicks[position].Value;
            var member = league.PlayerTeam.Members[position].Draft;
            var rival = opposingTeam.Members[position].Draft;
            float morale = player.Rows[position].Morale;
            int level = Mathf.Max(0, Mastery(member, current.HeroId) - (morale <= -5 ? 1 : 0));
            int comparison = level.CompareTo(Mastery(rival, other.HeroId));
            string key;
            if (comparison != 0)
                key = comparison > 0 ? "BPDIALOG3" : "BPDIALOG4";
            else if (current.SkillIndex == 0)
                key = "BPDIALOG5";
            else
            {
                string own = morale is > -5 and <= -3 ? "Common" : member.Development.Skills[current.SkillIndex - 1].Type;
                string enemy = other.SkillIndex == 0 ? "NONE" : rival.Development.Skills[other.SkillIndex - 1].Type;
                comparison = SkillCounter(own, enemy);
                key = comparison > 0 ? "BPDIALOG6" : comparison < 0 ? "BPDIALOG7" : "BPDIALOG8";
            }
            string note = morale <= -5 ? Copy("MORALEEFFECT_POOR") + "\n"
                : morale <= -3 ? Copy("MORALEEFFECT_BAD") + "\n" : string.Empty;
            return (comparison, note + Copy(key));
        }

        private static int SkillCounter(string own, string enemy) => own == enemy ? 0 : own switch
        {
            "Dart" => enemy == "MeleeAttack" ? -1 : 1,
            "MeleeAttack" => enemy == "RemotePoke" ? -1 : 1,
            "RemotePoke" => enemy == "Dart" ? -1 : 1,
            "Protect" => enemy is "Common" or "NONE" ? 1 : -1,
            _ => -1
        };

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
            var hero = league.DevelopmentRules.GetChampion(id);
            view.Show(id, LegacyRosterPortraits.ResolveHero(hero.Image), Localize(hero.NameKey),
                levelLabels[level], LegacyOpeningMobaPickSelector.MasteryColor(level));
        }

        private void ShowSkill(LegacyOpeningMobaPickSkill view, LegacyStarterRoster.HeroSkill skill)
        {
            string type = Array.Exists(typeIcons, entry => entry.key == skill.Type) ? skill.Type : "Common";
            var target = skill.HeroId == 0 ? FindIcon(characterIcons, skill.Character) : Portrait(skill.HeroId);
            view.Show(Localize(league.DevelopmentRules.GetSkillNameKey(skill.EffectId)), FindIcon(typeIcons, type),
                target, skill.Stars);
        }

        private static Sprite FindIcon(SkillIcon[] icons, string key) => icons.Single(entry => entry.key == key).sprite;
        private string Copy(string key) => Localize(CopyRoot + key);
        internal string Localize(string key) => LocalizedCopy.Resolve(labels, key);
    }
}
