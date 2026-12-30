using System;
using System.Collections.Generic;
using System.Linq;
using Catalog = ESportsClub.Club.LegacyStarterDevelopmentRules.Catalog;
using Mode = ESportsClub.Club.LegacyOpeningMobaTactics.BanPickMode;
using Team = ESportsClub.Club.LegacyOpeningLeague.LeagueTeam;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaDraft
    {
        public readonly struct Turn
        {
            public readonly bool IsPlayer;
            public readonly int? StarterPosition;

            internal Turn(bool isPlayer, int? starterPosition = null) =>
                (IsPlayer, StarterPosition) = (isPlayer, starterPosition);
        }

        public readonly struct Pick
        {
            public readonly int MemberId, HeroId, SkillIndex, SkillEffectId;

            internal Pick(int memberId, int heroId, int skillIndex, int skillEffectId) =>
                (MemberId, HeroId, SkillIndex, SkillEffectId) = (memberId, heroId, skillIndex, skillEffectId);
        }

        private static readonly Turn[] Turns =
        {
            new(true), new(false), new(true), new(false), new(true), new(false),
            new(true, 0), new(false, 0), new(false, 1), new(true, 1), new(true, 2),
            new(false, 2), new(false, 3), new(true, 3), new(true, 4), new(false, 4)
        };

        private readonly LegacyOpeningLeague league;
        private readonly Team opponent;
        private Team player;
        private readonly List<int> playerBans = new(), opponentBans = new();
        private readonly Pick?[] playerPicks = new Pick?[LegacyOpeningMobaTactics.StarterCount];
        private readonly Pick?[] opponentPicks = new Pick?[LegacyOpeningMobaTactics.StarterCount];
        private readonly HashSet<int> used = new();
        private readonly HashSet<int> banWarningPositions = new();
        private int turnIndex;
        private int? simulationSeed;
        private Mode mode;
        internal int LiveTick { get; set; }
        internal (int Speed, int Player, bool HeroTab, LegacyOpeningSave.SpectatorCharts Charts) LiveView { get; set; }
        internal LegacyOpeningMobaReplay.Order[] LiveOrders { get; set; } = Array.Empty<LegacyOpeningMobaReplay.Order>();
        internal bool ManualBattles { get; set; }
        internal bool ReviewingBattle { get; set; }
        internal int PausedBattleHit { get; set; }
        internal int PinnedBattlePlayer { get; set; }
        internal LegacyOpeningSave.BattleEffect PinnedBattleEffect { get; set; }
        internal LegacyOpeningMobaReplay.Decision PendingBattle { get; set; }
        internal LegacyOpeningMobaReplay.Decision[] Battles { get; set; } = Array.Empty<LegacyOpeningMobaReplay.Decision>();
        internal (LegacyOpeningMobaReplay.Order Edit, bool DiscardPrompt) PendingTactics { get; set; }

        private int[] LiveStarters() => playerPicks.Concat(opponentPicks).Select(pick => pick.Value.MemberId).ToArray();

        internal LegacyOpeningMobaDraft(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture)
        {
            this.league = league;
            Fixture = fixture;
            GameNumber = league.GetNextMobaGameNumber(fixture);
            player = league.PlayerTeam;
            opponent = league.GetAiAgedTeam(league.GetMatchTeam(fixture.Team2Id), fixture.Date);
            mode = league.MobaBanPickMode;
            PlayerBans = playerBans.AsReadOnly();
            OpponentBans = opponentBans.AsReadOnly();
            PlayerPicks = Array.AsReadOnly(playerPicks);
            OpponentPicks = Array.AsReadOnly(opponentPicks);
            UpdateBanWarnings();
        }

        public LegacyOpeningLeague.PlayerFixture Fixture { get; }
        public int GameNumber { get; }
        public IReadOnlyList<int> PlayerBans { get; }
        public IReadOnlyList<int> OpponentBans { get; }
        public IReadOnlyList<Pick?> PlayerPicks { get; }
        public IReadOnlyList<Pick?> OpponentPicks { get; }
        public bool IsComplete => turnIndex == Turns.Length;
        internal bool ResumedTurn { get; private set; }
        public Turn? CurrentTurn => IsComplete ? null : Turns[turnIndex];
        public bool HasPassed { get; private set; }
        public bool RequiresPlayerChoice =>
            CurrentTurn is { IsPlayer: true } && !HasPassed && mode == Mode.Hand;

        internal int GetSimulationSeed()
        {
            simulationSeed ??= Guid.NewGuid().GetHashCode();
            return simulationSeed.Value;
        }

        public LegacyOpeningMobaMatchInput CreateMatchInput(int seed)
        {
            if (!IsComplete || !LegacyOpeningLeague.SupportsMobaSeries(Fixture.BestOf) || GameNumber > Fixture.BestOf)
                throw new InvalidOperationException("Match input requires a completed draft for a pending game.");

            var rules = league.MobaMatchRules;
            var blue = new LegacyOpeningMobaMatchInput.Side(league.PlayerTeam, 0, PlayerPicks,
                (position, hero) => HeroMastery(league.PlayerTeam, position, hero), rules,
                memberId => league.Injuries.GetHealth(memberId).MatchAbilityFactor, league.TeamMoraleAdjustment);
            var red = new LegacyOpeningMobaMatchInput.Side(opponent, 1, OpponentPicks,
                (position, hero) => HeroMastery(opponent, position, hero), rules);
            return new LegacyOpeningMobaMatchInput(Fixture, seed, blue, red, GameNumber);
        }

        private int HeroMastery(Team team, int position, int heroId) =>
            league.DevelopmentRules.GetHeroSkills(team.Members[position].Draft.Development,
                league.DevelopmentRules.GetChampion(heroId)).Select(skill => skill.Stars).DefaultIfEmpty().Max();

        // Use the match's morale rules. Never infer a rival's undisclosed skill from the counter list.
        internal (int Level, string Type) PreviewSkill(bool own, int position, int hero, int effect)
        {
            var member = (own ? player : opponent).Members[position];
            return PreviewMemberSkill(league, member, own, hero, effect);
        }

        internal static (int Level, string Type) PreviewMemberSkill(LegacyOpeningLeague league,
            LegacyOpeningLeague.LeagueMember member, bool own, int hero, int effect)
        {
            return PreviewPlayerSkill(league, member.Draft, member.Id, own, hero, effect);
        }

        internal static (int Level, string Type) PreviewPlayerSkill(LegacyOpeningLeague league,
            LegacyStarterRoster.Starter draft, int id, bool own, int hero, int effect)
        {
            var rules = league.DevelopmentRules;
            var skills = rules.GetHeroSkills(draft.Development, rules.GetChampion(hero));
            int mastery = skills.Where(skill => own || skill.HiddenUses <= 0)
                .Select(skill => skill.Stars).DefaultIfEmpty().Max();
            var morale = league.MobaMatchRules.GetMorale(draft.Endurance, own ? league.TeamMoraleAdjustment(id) : 0f);
            var state = LegacyOpeningMobaMatchInput.Rules.SkillState(morale, mastery, effect);
            return (state.Level, state.Effect == 0 ? "NONE" : rules.LaneSkill(state.Effect).Type);
        }

        internal (int Level, string Type)? OpposingSkill(int position)
        {
            if (opponentPicks[position] is not { } pick || pick.SkillIndex > 0 &&
                opponent.Members[position].Draft.Development.Skills[pick.SkillIndex - 1].HiddenUses > 0)
                return null;
            return PreviewSkill(false, position, pick.HeroId, pick.SkillEffectId);
        }

        private void RequireEditablePicks()
        {
            if (!IsComplete)
                throw new InvalidOperationException("Finish drafting all heroes before changing them.");
            if (league.RunningMobaDraft == this)
                throw new InvalidOperationException("The completed draft is locked during the match.");
        }

        internal LegacyOpeningSave.CompletedDraft CaptureCompleted()
        {
            return new LegacyOpeningSave.CompletedDraft
            {
                awaitingFirstBan = turnIndex == 0,
                pendingTurn = IsComplete ? 0 : turnIndex,
                pendingStarters = !IsComplete ? player.Members.Select(member => member.Id).ToArray() :
                    LiveTick != 0 ? LiveStarters() : null,
                liveTick = LiveTick, liveOrderCount = LiveOrders.Length, liveOrders = LiveOrders,
                manualBattles = ManualBattles, reviewingBattle = ReviewingBattle, pausedBattleHit = PausedBattleHit,
                pinnedBattlePlayer = PinnedBattlePlayer, pinnedBattleEffect = PinnedBattleEffect,
                battleCount = Battles.Length, battles = Battles, pendingBattle = PendingBattle,
                pendingTactics = PendingTactics.Edit, pendingDiscardPrompt = PendingTactics.DiscardPrompt,
                liveSpeed = LiveView.Speed, livePlayer = LiveView.Player, liveHeroTab = LiveView.HeroTab,
                liveCharts = LiveView.Charts,
                fixtureTicks = Fixture.Date.Ticks, opponent = Fixture.Team2Id, gameNumber = GameNumber,
                seasonId = Fixture.SeasonId, matchId = Fixture.MatchId,
                hasSimulationSeed = simulationSeed.HasValue, simulationSeed = simulationSeed.GetValueOrDefault(),
                playerBans = playerBans.ToArray(), opponentBans = opponentBans.ToArray(),
                playerHeroes = playerPicks.Where(pick => pick.HasValue).Select(pick => pick.Value.HeroId).ToArray(),
                opponentHeroes = opponentPicks.Where(pick => pick.HasValue).Select(pick => pick.Value.HeroId).ToArray(),
                playerSkills = IsComplete ? playerPicks.Select(pick => pick.Value.SkillIndex).ToArray() : Array.Empty<int>()
            };
        }

        internal static LegacyOpeningMobaDraft RestoreCompleted(LegacyOpeningLeague league, DateTime day,
            LegacyOpeningSave.CompletedDraft saved)
        {
            if (saved == null)
                return null;
            if (!LegacyOpeningMobaReplay.ValidDecisions(saved.battles, saved.battleCount, saved.liveTick) ||
                (saved.manualBattles || saved.battleCount > 0) && (saved.liveTick == 0 || saved.liveSpeed == 0))
                throw new InvalidOperationException("Invalid spectator battle history.");
            var edit = saved.pendingTactics;
            var battle = saved.pendingBattle;
            if (saved.pausedBattleHit < 0 || saved.pausedBattleHit > Simulation.LegacyMobaNativeRuntime.MaxBattleHits ||
                saved.pausedBattleHit != 0 && !saved.reviewingBattle)
                throw new InvalidOperationException("Invalid paused battle position.");
            if (saved.reviewingBattle && (!saved.manualBattles || saved.battleCount == 0 ||
                saved.battles[^1].tick != saved.liveTick || battle.tick != 0 || edit.tick != 0 ||
                saved.pausedBattleHit > 0 && saved.battles[^1].kind == Simulation.LegacyMobaBattleOptionKind.GiveUp ||
                saved.liveCharts.open != LegacyOpeningSave.LiveChart.None))
                throw new InvalidOperationException("The battle result is not the latest order at this tick.");
            if (battle.tick == 0 ? !battle.Equals(default(LegacyOpeningMobaReplay.Decision)) :
                !saved.manualBattles || battle.tick != saved.liveTick + 1 || !battle.Valid(true) ||
                edit.tick != 0 || saved.liveCharts.open != LegacyOpeningSave.LiveChart.None)
                throw new InvalidOperationException("The pending battle does not match the spectator checkpoint.");
            int participants = saved.reviewingBattle ? saved.battles[^1].slots : battle.slots;
            int pinned = saved.pinnedBattlePlayer;
            if (pinned < 0 || pinned > 2 * LegacyOpeningMobaTactics.StarterCount ||
                pinned != 0 && (participants & (1 << (pinned - 1))) == 0)
                throw new InvalidOperationException("Pinned player is not in the pending or reviewed battle.");
            if (saved.pinnedBattleEffect != LegacyOpeningSave.BattleEffect.None &&
                (!saved.reviewingBattle || pinned == 0 ||
                    saved.pausedBattleHit == 0 && saved.pinnedBattleEffect == LegacyOpeningSave.BattleEffect.Hit ||
                    !Enum.IsDefined(typeof(LegacyOpeningSave.BattleEffect), saved.pinnedBattleEffect)))
                throw new InvalidOperationException("Pinned effects must match the battle report or paused strike.");
            if (edit.tick == 0
                ? saved.pendingDiscardPrompt || edit.instructions is { Length: > 0 } || edit.customLanes || edit.laneMask != 0
                : edit.tick != saved.liveTick || saved.liveSpeed == 0 || !LegacyOpeningMobaTactics.LanePlan.ValidEdit(edit.laneMask))
                throw new InvalidOperationException("The pending tactical pause does not match the spectator checkpoint.");
            // Old checkpoints have no spectator settings. A non-default view belongs to this live lineup only.
            var charts = saved.liveCharts;
            if (charts.HasSettings && (saved.liveTick == 0 || saved.liveSpeed == 0 ||
                !Enum.IsDefined(typeof(LegacyOpeningSave.LiveChart), charts.open) ||
                charts.goldFromRightPermille is < 0 or > 1000 ||
                (edit.tick != 0 && charts.open != LegacyOpeningSave.LiveChart.None)))
                throw new InvalidOperationException("Invalid live spectator chart settings.");
            if ((saved.liveSpeed != 0 || saved.livePlayer != 0 || saved.liveHeroTab) &&
                (saved.liveSpeed is < 1 or > 4 || saved.livePlayer < 0 ||
                 saved.livePlayer >= 2 * LegacyOpeningMobaTactics.StarterCount ||
                 (saved.liveTick == 0 && saved.liveOrderCount == 0)))
                throw new InvalidOperationException("Invalid live spectator settings.");
            if (saved.liveOrderCount != (saved.liveOrders?.Length ?? 0) ||
                (saved.liveTick == 0 && saved.liveOrderCount == 0 && !saved.awaitingFirstBan &&
                    saved.pendingTurn == 0 && saved.pendingStarters is { Length: > 0 }))
                throw new InvalidOperationException("Incomplete live tactics history.");
            if (!saved.awaitingFirstBan && saved.fixtureTicks == 0 && saved.pendingTurn == 0 && saved.liveOrderCount == 0 && saved.liveTick == 0)
                return null;
            var draft = league.CreateDueMobaDraft(day, _ => false);
            bool partialDraft = saved.awaitingFirstBan || saved.pendingTurn != 0;
            if (partialDraft && (saved.pendingTurn < 0 || saved.pendingTurn >= Turns.Length ||
                (saved.awaitingFirstBan && saved.pendingTurn != 0) ||
                saved.hasSimulationSeed || saved.gameNumber != draft.GameNumber ||
                draft.Fixture.SeasonId != saved.seasonId || draft.Fixture.MatchId != saved.matchId ||
                saved.pendingStarters == null || !saved.pendingStarters.SequenceEqual(draft.player.Members.Select(member => member.Id))))
                throw new InvalidOperationException("The unfinished draft does not match the pending game and lineup.");
            var confirmed = partialDraft ? Turns.Take(saved.pendingTurn).ToArray() : Turns;
            int savedGame = saved.gameNumber == 0 ? 1 : saved.gameNumber;
            bool hasFixtureId = saved.seasonId != 0 || saved.matchId != 0;
            if (draft.Fixture.Date.Ticks != saved.fixtureTicks || draft.Fixture.Team2Id != saved.opponent ||
                (hasFixtureId && (draft.Fixture.SeasonId != saved.seasonId || draft.Fixture.MatchId != saved.matchId)) ||
                draft.GameNumber != savedGame ||
                saved.playerBans?.Length != confirmed.Count(turn => turn.IsPlayer && !turn.StarterPosition.HasValue) ||
                saved.opponentBans?.Length != confirmed.Count(turn => !turn.IsPlayer && !turn.StarterPosition.HasValue) ||
                saved.playerHeroes?.Length != confirmed.Count(turn => turn.IsPlayer && turn.StarterPosition.HasValue) ||
                saved.opponentHeroes?.Length != confirmed.Count(turn => !turn.IsPlayer && turn.StarterPosition.HasValue) ||
                saved.playerSkills?.Length != (partialDraft ? 0 : LegacyOpeningMobaTactics.StarterCount))
                throw new InvalidOperationException("The saved draft does not match the pending opening fixture.");
            foreach (var turn in confirmed)
            {
                int hero = turn.StarterPosition is int position
                    ? (turn.IsPlayer ? saved.playerHeroes : saved.opponentHeroes)[position]
                    : turn.IsPlayer ? saved.playerBans[draft.playerBans.Count] : saved.opponentBans[draft.opponentBans.Count];
                if (!draft.IsAvailable(hero))
                    throw new InvalidOperationException("The saved draft contains an unavailable hero.");
                draft.CommitHero(turn, hero);
            }
            draft.ResumedTurn = partialDraft;
            for (int lane = 0; lane < saved.playerSkills.Length; lane++)
            {
                if (saved.playerSkills[lane] == 0 && draft.playerPicks[lane].Value.SkillIndex == 0)
                    continue;
                draft.SetPlayerSkill(lane, saved.playerSkills[lane]);
            }
            draft.simulationSeed = saved.hasSimulationSeed ? saved.simulationSeed : null;
            if (saved.liveOrderCount > 0 || saved.liveTick != 0)
            {
                const int limit = Simulation.LegacyMobaMatchClock.FastSimulationLimitSeconds /
                    Simulation.LegacyMobaMatchClock.SecondsPerTick;
                // Older checkpoints ended exactly at the last tactics dialog.
                var orders = saved.liveOrders ?? Array.Empty<LegacyOpeningMobaReplay.Order>();
                int tick = saved.liveTick == 0 ? orders[^1].tick : saved.liveTick;
                // Check the opening tick, cooldown and values together, but rebuild from closed dialogs only.
                var pauses = edit.tick == 0 ? orders : orders.Append(edit);
                if (tick < Simulation.LegacyMobaMatchClock.StartingTick || tick >= limit ||
                    partialDraft || !saved.hasSimulationSeed || saved.gameNumber != draft.GameNumber ||
                    saved.seasonId != draft.Fixture.SeasonId || saved.matchId != draft.Fixture.MatchId ||
                    saved.pendingStarters == null || !saved.pendingStarters.SequenceEqual(draft.LiveStarters()) ||
                    !LegacyOpeningMobaReplay.ValidOrders(pauses, tick + 1))
                    throw new InvalidOperationException("Live tactics do not match this game or lineup.");
                draft.LiveTick = tick;
                draft.LiveView = (saved.liveSpeed, saved.livePlayer, saved.liveHeroTab, charts);
                draft.LiveOrders = orders;
                draft.ManualBattles = saved.manualBattles;
                draft.ReviewingBattle = saved.reviewingBattle;
                draft.PausedBattleHit = saved.pausedBattleHit;
                draft.PinnedBattlePlayer = saved.pinnedBattlePlayer;
                draft.PinnedBattleEffect = saved.pinnedBattleEffect;
                draft.PendingBattle = saved.pendingBattle;
                draft.Battles = saved.battles ?? Array.Empty<LegacyOpeningMobaReplay.Decision>();
                draft.PendingTactics = (edit, saved.pendingDiscardPrompt);
            }
            return draft;
        }

        public void SetMode(Mode newMode)
        {
            if (IsComplete || HasPassed)
                throw new InvalidOperationException("Draft mode is locked after passing or finishing the draft.");
            league.SetMobaBanPickMode(newMode);
            mode = newMode;
        }

        public void PassRemainingTurns()
        {
            if (IsComplete || HasPassed)
                throw new InvalidOperationException("The draft has already been passed or completed.");
            HasPassed = true;
        }

        public void ChooseHero(int heroId)
        {
            if (!RequiresPlayerChoice)
                throw new InvalidOperationException("There is no manual player turn awaiting a hero.");
            if (!IsAvailable(heroId))
                throw new ArgumentOutOfRangeException(nameof(heroId), heroId, "The hero is unknown, banned or picked.");
            CommitHero(Turns[turnIndex], heroId);
        }

        public void AdvanceAutomatic(Random random)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));
            if (IsComplete || RequiresPlayerChoice)
                throw new InvalidOperationException("There is no automatic turn to advance.");
            var turn = Turns[turnIndex];
            var team = turn.IsPlayer ? player : opponent;
            bool usePreferences = turn.IsPlayer && mode == Mode.CustomAuto;
            int heroId;
            if (turn.StarterPosition is int position)
            {
                heroId = usePreferences ? team.MobaTactics.GetPickPreferences(position).FirstOrDefault(IsAvailable) : 0;
                if (heroId == 0)
                    heroId = AutoPick(team, turn.IsPlayer, position, random);
            }
            else
            {
                heroId = usePreferences ? team.MobaTactics.BanPreferences.FirstOrDefault(IsAvailable) : 0;
                if (heroId == 0)
                    heroId = AutoBan(team, turn.IsPlayer ? opponent : player, random);
            }
            CommitHero(turn, heroId);
        }

        internal Pick? PickForMember(int memberId) =>
            playerPicks.FirstOrDefault(pick => pick?.MemberId == memberId);

        // The research page can change a parked pick, never a live or recovered match.
        internal bool CanEquipFromResearch(int position, int memberId, int skillIndex)
        {
            if (league.PreparedMobaDraft != this || league.RunningMobaDraft != null || LiveTick != 0 ||
                !IsComplete || position < 0 || position >= playerPicks.Length ||
                playerPicks[position] is not { } pick || pick.MemberId != memberId || pick.SkillIndex == skillIndex ||
                league.PlayerTeam.Members[position].Id != memberId)
                return false;
            var skills = player.Members[position].Draft.Development.Skills;
            return skillIndex > 0 && skillIndex <= skills.Count &&
                Catalog.AppliesTo(skills[skillIndex - 1], league.DevelopmentRules.GetChampion(pick.HeroId));
        }

        // Research replaces the immutable team. Picks use one-based indices, while removal is zero-based.
        internal void RefreshPlayerSkills(int memberId, int? removedIndex = null)
        {
            int slot = Array.FindIndex(playerPicks, pick => pick?.MemberId == memberId);
            if (slot < 0 || slot >= league.PlayerTeam.Members.Count || league.PlayerTeam.Members[slot].Id != memberId)
                return;
            player = league.PlayerTeam;
            var pick = playerPicks[slot].Value;
            if (pick.SkillIndex == 0 || (removedIndex.HasValue && pick.SkillIndex == removedIndex.Value + 1))
                playerPicks[slot] = CreatePick(player, slot, pick.HeroId);
            else if (removedIndex is int removed && removed + 1 < pick.SkillIndex)
                playerPicks[slot] = new Pick(memberId, pick.HeroId, pick.SkillIndex - 1, pick.SkillEffectId);
        }

        public void SetPlayerSkill(int position, int skillIndex)
        {
            RequireEditablePicks();
            if (position < 0 || position >= playerPicks.Length)
                throw new ArgumentOutOfRangeException(nameof(position));
            var pick = playerPicks[position].Value;
            var options = SkillOptions(player, position, pick.HeroId);
            int option = options.FindIndex(skill => skill.Index == skillIndex);
            if (option < 0)
                throw new ArgumentOutOfRangeException(nameof(skillIndex), skillIndex, "The skill does not apply to this hero.");
            playerPicks[position] = new Pick(pick.MemberId, pick.HeroId, skillIndex, options[option].Skill.EffectId);
        }

        public void SwapPlayerHeroes(int firstPosition, int secondPosition) =>
            ExchangeHeroes(firstPosition, secondPosition, preserveSkills: false);

        internal void ExchangeHeroes(int firstPosition, int secondPosition, bool preserveSkills)
        {
            RequireEditablePicks();
            if (firstPosition < 0 || firstPosition >= playerPicks.Length)
                throw new ArgumentOutOfRangeException(nameof(firstPosition));
            if (secondPosition < 0 || secondPosition >= playerPicks.Length)
                throw new ArgumentOutOfRangeException(nameof(secondPosition));
            if (firstPosition == secondPosition)
                return;

            var first = playerPicks[firstPosition].Value;
            var second = playerPicks[secondPosition].Value;
            // UIHeroBanPickChange keeps each member's skill. HeroPositionMove auto-selects on drag.
            var forFirst = CreatePick(player, firstPosition, second.HeroId, preserveSkills ? first.SkillIndex : 0);
            var forSecond = CreatePick(player, secondPosition, first.HeroId, preserveSkills ? second.SkillIndex : 0);
            playerPicks[firstPosition] = forFirst;
            playerPicks[secondPosition] = forSecond;
        }

        public IReadOnlyList<int> GetBanWarningPositions()
        {
            if (CurrentTurn is not { StarterPosition: null })
                throw new InvalidOperationException("Ban warnings are available only during the ban phase.");
            return banWarningPositions.OrderBy(position => position).ToArray();
        }

        private void UpdateBanWarnings()
        {
            var threats = new List<(int Position, int Level, int Count, float SkillCost)>();
            for (int position = 0; position < opponentPicks.Length; position++)
            {
                var development = opponent.Members[position].Draft.Development;
                var available = ScoutedPool(opponent, position)
                    .Where(entry => IsAvailable(entry.Hero.Id)).ToList();
                int level = available.Max(entry => entry.Level);
                threats.Add((position, level, available.Count(entry => entry.Level == level), development.SkillCost));
            }
            Catalog.SortOriginal(threats, (left, right) =>
            {
                if (left.Level != right.Level)
                    return right.Level.CompareTo(left.Level);
                if (left.Count != right.Count)
                    return right.Count.CompareTo(left.Count);
                return right.SkillCost.CompareTo(left.SkillCost);
            });
            // A warning already raised in an earlier player ban round stays raised for this draft.
            foreach (var threat in threats.Take(3))
                banWarningPositions.Add(threat.Position);
        }

        public IReadOnlyList<(int HeroId, int Level, bool CanChoose)> GetHeroSuggestions(int banPosition)
        {
            if (CurrentTurn is not { } turn)
                throw new InvalidOperationException("Hero suggestions are available only before the draft is finished.");

            var isBan = !turn.StarterPosition.HasValue;
            if (isBan && (banPosition < 0 || banPosition >= opponentPicks.Length))
                throw new ArgumentOutOfRangeException(nameof(banPosition));
            var member = isBan ? opponent.Members[banPosition]
                : (turn.IsPlayer ? player : opponent).Members[turn.StarterPosition.Value];
            var ranked = league.DevelopmentRules.RankHeroes(member.Draft.Development);
            // Ban suggestions keep taken entries visible but disabled. Pick suggestions omit them before taking six.
            if (!isBan)
                ranked.RemoveAll(entry => !IsAvailable(entry.Hero.Id));
            bool canChoose = RequiresPlayerChoice;
            return ranked.Take(6).Select(entry =>
                (entry.Hero.Id, entry.Level, canChoose && IsAvailable(entry.Hero.Id))).ToArray();
        }

        public IReadOnlyList<(LegacyStarterRoster.HeroSkill Skill, int Index)> GetPlayerSkillSuggestions(int position)
        {
            if (!IsComplete)
                throw new InvalidOperationException("Skill suggestions are available only after the draft is finished.");
            if (position < 0 || position >= playerPicks.Length)
                throw new ArgumentOutOfRangeException(nameof(position));
            return RankedSkillOptions(player, position, playerPicks[position].Value.HeroId).Take(6).ToArray();
        }

        internal bool IsAvailable(int heroId) => league.DevelopmentRules.ContainsChampion(heroId) && !used.Contains(heroId);

        private void CommitHero(Turn turn, int heroId)
        {
            if (turn.StarterPosition is int position)
            {
                var team = turn.IsPlayer ? player : opponent;
                var picks = turn.IsPlayer ? playerPicks : opponentPicks;
                picks[position] = CreatePick(team, position, heroId);
            }
            else
            {
                (turn.IsPlayer ? playerBans : opponentBans).Add(heroId);
            }

            used.Add(heroId);
            ResumedTurn = false;
            turnIndex++;
            if (CurrentTurn is { IsPlayer: true, StarterPosition: null })
                UpdateBanWarnings();
        }

        private Pick CreatePick(Team team, int position, int heroId, int preferredSkill = 0)
        {
            var options = RankedSkillOptions(team, position, heroId);
            // A stale index from the previous champion would make a completed draft impossible to reload.
            var (skill, index) = preferredSkill == 0 ? options.FirstOrDefault() :
                options.FirstOrDefault(option => option.Index == preferredSkill);
            if (preferredSkill != 0 && index == 0)
                (skill, index) = options.FirstOrDefault();
            return new Pick(team.Members[position].Id, heroId, index, skill.EffectId);
        }

        // UIHeroBanPick uses Team2Id for both ban pools, but the opposing team ID for a single pick.
        // Rebuild in catalog order before filtering taken heroes. The roll stream is local to the lane.
        private Random ScoutingRandom(int teamId, int position) =>
            new Random(unchecked(Fixture.MatchId * 100000 + teamId * 10 + position));

        private IEnumerable<(Catalog.Champion Hero, int Level)> ScoutedPool(Team team, int position)
        {
            var random = ScoutingRandom(Fixture.Team2Id, position);
            var development = team.Members[position].Draft.Development;
            foreach (var hero in league.DevelopmentRules.Champions)
                yield return (hero, ScoutedMastery(development, hero, random));
        }

        private static int ScoutedMastery(LegacyStarterRoster.Specialization development, Catalog.Champion hero, Random random)
        {
            int level = 0;
            foreach (var skill in development.Skills)
            {
                if (skill.Stars <= level || !Catalog.AppliesTo(skill, hero))
                    continue;
                if (skill.HiddenUses > 0 && (float)random.NextDouble() <= skill.HidePercent / 100f)
                    continue;
                level = skill.Stars;
            }
            return level;
        }

        private int AutoBan(Team actingTeam, Team otherTeam, Random random)
        {
            var ranked = Enumerable.Range(0, LegacyOpeningMobaTactics.StarterCount)
                .SelectMany(position => ScoutedPool(otherTeam, position))
                .Distinct().ToList();
            RankPool(ranked, actingTeam.Id);
            int start = 0;
            while (start < 5 && (float)random.NextDouble() > (start < 3 ? 0.75f : 0.6f))
                start++;
            return ranked.Skip(start).First(entry => IsAvailable(entry.Hero.Id)).Hero.Id;
        }

        private int AutoPick(Team team, bool isPlayer, int position, Random random)
        {
            var ranked = league.DevelopmentRules.GetHeroPool(team.Members[position].Draft.Development);
            RankPool(ranked, team.Id);
            var best = ranked.First(entry => IsAvailable(entry.Hero.Id));
            var otherPick = (isPlayer ? opponentPicks : playerPicks)[position];
            if (otherPick is { } enemy && Array.IndexOf(best.Hero.Counters, enemy.HeroId) >= 0)
            {
                var otherTeam = isPlayer ? opponent : player;
                int opposingLevel = ScoutedMastery(otherTeam.Members[position].Draft.Development,
                    league.DevelopmentRules.GetChampion(enemy.HeroId),
                    ScoutingRandom(isPlayer ? Fixture.Team2Id : Fixture.Team1Id, position));
                if (best.Level <= opposingLevel)
                    return best.Hero.Id;
            }

            // The original candidate loop breaks after the first available hero, but still draws from it.
            LegacyStarterRoster.Next(random, 0, 1);
            return best.Hero.Id;
        }

        private static void RankPool(List<(Catalog.Champion Hero, int Level)> pool, int teamId) =>
            Catalog.SortOriginal(pool, (left, right) => left.Level != right.Level
                ? right.Level.CompareTo(left.Level)
                : ((right.Hero.Id % 10 + teamId % 10) % 10).CompareTo((left.Hero.Id % 10 + teamId % 10) % 10));

        private List<(LegacyStarterRoster.HeroSkill Skill, int Index)> SkillOptions(Team team, int position, int heroId)
        {
            var hero = league.DevelopmentRules.GetChampion(heroId);
            return team.Members[position].Draft.Development.Skills.Select((skill, i) => (Skill: skill, Index: i + 1))
                .Where(entry => Catalog.AppliesTo(entry.Skill, hero)).ToList();
        }

        private List<(LegacyStarterRoster.HeroSkill Skill, int Index)> RankedSkillOptions(Team team, int position, int heroId)
        {
            var options = SkillOptions(team, position, heroId);
            Catalog.SortOriginal(options, (left, right) => right.Skill.Stars.CompareTo(left.Skill.Stars));
            return options;
        }
    }
}
