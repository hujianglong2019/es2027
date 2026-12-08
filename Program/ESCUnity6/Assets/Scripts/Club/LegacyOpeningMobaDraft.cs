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
        private readonly Team player, opponent;
        private readonly List<int> playerBans = new(), opponentBans = new();
        private readonly Pick?[] playerPicks = new Pick?[LegacyOpeningMobaTactics.StarterCount];
        private readonly Pick?[] opponentPicks = new Pick?[LegacyOpeningMobaTactics.StarterCount];
        private readonly HashSet<int> used = new();
        private readonly HashSet<int> banWarningPositions = new();
        private int turnIndex;
        private int? simulationSeed;
        private Mode mode;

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

        private void RequireEditablePicks()
        {
            if (!IsComplete)
                throw new InvalidOperationException("Finish drafting all heroes before changing them.");
            if (league.RunningMobaDraft == this)
                throw new InvalidOperationException("The completed draft is locked during the match.");
        }

        internal LegacyOpeningSave.CompletedDraft CaptureCompleted()
        {
            if (!IsComplete)
                return null;
            return new LegacyOpeningSave.CompletedDraft
            {
                fixtureTicks = Fixture.Date.Ticks, opponent = Fixture.Team2Id, gameNumber = GameNumber,
                seasonId = Fixture.SeasonId, matchId = Fixture.MatchId,
                hasSimulationSeed = simulationSeed.HasValue, simulationSeed = simulationSeed.GetValueOrDefault(),
                playerBans = playerBans.ToArray(), opponentBans = opponentBans.ToArray(),
                playerHeroes = playerPicks.Select(pick => pick.Value.HeroId).ToArray(),
                opponentHeroes = opponentPicks.Select(pick => pick.Value.HeroId).ToArray(),
                playerSkills = playerPicks.Select(pick => pick.Value.SkillIndex).ToArray()
            };
        }

        internal static LegacyOpeningMobaDraft RestoreCompleted(LegacyOpeningLeague league, DateTime day,
            LegacyOpeningSave.CompletedDraft saved)
        {
            if (saved == null || saved.fixtureTicks == 0)
                return null;
            var draft = league.CreateDueMobaDraft(day, _ => false);
            int savedGame = saved.gameNumber == 0 ? 1 : saved.gameNumber;
            bool hasFixtureId = saved.seasonId != 0 || saved.matchId != 0;
            if (draft.Fixture.Date.Ticks != saved.fixtureTicks || draft.Fixture.Team2Id != saved.opponent ||
                (hasFixtureId && (draft.Fixture.SeasonId != saved.seasonId || draft.Fixture.MatchId != saved.matchId)) ||
                draft.GameNumber != savedGame ||
                saved.playerBans?.Length != 3 || saved.opponentBans?.Length != 3 ||
                saved.playerHeroes?.Length != 5 || saved.opponentHeroes?.Length != 5 || saved.playerSkills?.Length != 5)
                throw new InvalidOperationException("The saved draft does not match the pending opening fixture.");
            foreach (var turn in Turns)
            {
                int hero = turn.StarterPosition is int position
                    ? (turn.IsPlayer ? saved.playerHeroes : saved.opponentHeroes)[position]
                    : turn.IsPlayer ? saved.playerBans[draft.playerBans.Count] : saved.opponentBans[draft.opponentBans.Count];
                if (!draft.IsAvailable(hero))
                    throw new InvalidOperationException("The saved draft contains an unavailable hero.");
                draft.CommitHero(turn, hero);
            }
            for (int lane = 0; lane < saved.playerSkills.Length; lane++)
            {
                if (saved.playerSkills[lane] == 0 && draft.playerPicks[lane].Value.SkillIndex == 0)
                    continue;
                draft.SetPlayerSkill(lane, saved.playerSkills[lane]);
            }
            draft.simulationSeed = saved.hasSimulationSeed ? saved.simulationSeed : null;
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

        public void SwapPlayerHeroes(int firstPosition, int secondPosition)
        {
            RequireEditablePicks();
            if (firstPosition < 0 || firstPosition >= playerPicks.Length)
                throw new ArgumentOutOfRangeException(nameof(firstPosition));
            if (secondPosition < 0 || secondPosition >= playerPicks.Length)
                throw new ArgumentOutOfRangeException(nameof(secondPosition));
            if (firstPosition == secondPosition)
                return;

            int firstHero = playerPicks[firstPosition].Value.HeroId;
            int secondHero = playerPicks[secondPosition].Value.HeroId;
            // HeroPositionMove retains the lane's member and runs AutoSelectSkill for both new pairings.
            playerPicks[firstPosition] = CreatePick(player, firstPosition, secondHero);
            playerPicks[secondPosition] = CreatePick(player, secondPosition, firstHero);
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
                var available = league.DevelopmentRules.GetHeroPool(development)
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
            turnIndex++;
            if (CurrentTurn is { IsPlayer: true, StarterPosition: null })
                UpdateBanWarnings();
        }

        private Pick CreatePick(Team team, int position, int heroId)
        {
            var (skill, index) = RankedSkillOptions(team, position, heroId).FirstOrDefault();
            return new Pick(team.Members[position].Id, heroId, index, skill.EffectId);
        }

        private int AutoBan(Team actingTeam, Team otherTeam, Random random)
        {
            // Opening skills have not been hidden by training and therefore need no visibility rolls.
            var ranked = otherTeam.Members.Take(LegacyOpeningMobaTactics.StarterCount)
                .SelectMany(member => league.DevelopmentRules.GetHeroPool(member.Draft.Development))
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
                int opposingLevel = SkillOptions(otherTeam, position, enemy.HeroId)
                    .Select(entry => entry.Skill.Stars).DefaultIfEmpty().Max();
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
