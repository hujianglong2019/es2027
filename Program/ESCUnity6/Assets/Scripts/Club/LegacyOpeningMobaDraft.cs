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
        private int turnIndex;
        private Mode mode;

        internal LegacyOpeningMobaDraft(LegacyOpeningLeague league, LegacyOpeningLeague.PlayerFixture fixture)
        {
            this.league = league;
            Fixture = fixture;
            player = league.PlayerTeam;
            opponent = league.Teams.Single(team => team.Id == fixture.Team2Id);
            mode = league.MobaBanPickMode;
            PlayerBans = playerBans.AsReadOnly();
            OpponentBans = opponentBans.AsReadOnly();
            PlayerPicks = Array.AsReadOnly(playerPicks);
            OpponentPicks = Array.AsReadOnly(opponentPicks);
        }

        public LegacyOpeningLeague.PlayerFixture Fixture { get; }
        public IReadOnlyList<int> PlayerBans { get; }
        public IReadOnlyList<int> OpponentBans { get; }
        public IReadOnlyList<Pick?> PlayerPicks { get; }
        public IReadOnlyList<Pick?> OpponentPicks { get; }
        public bool IsComplete => turnIndex == Turns.Length;
        public Turn? CurrentTurn => IsComplete ? null : Turns[turnIndex];
        public bool HasPassed { get; private set; }
        public bool RequiresPlayerChoice =>
            CurrentTurn is { IsPlayer: true } && !HasPassed && mode == Mode.Hand;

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
            if (!IsComplete)
                throw new InvalidOperationException("Finish drafting all heroes before changing their skills.");
            if (position < 0 || position >= playerPicks.Length)
                throw new ArgumentOutOfRangeException(nameof(position));
            var pick = playerPicks[position].Value;
            var options = SkillOptions(player, position, pick.HeroId);
            int option = options.FindIndex(skill => skill.Index == skillIndex);
            if (option < 0)
                throw new ArgumentOutOfRangeException(nameof(skillIndex), skillIndex, "The skill does not apply to this hero.");
            playerPicks[position] = new Pick(pick.MemberId, pick.HeroId, skillIndex, options[option].Skill.EffectId);
        }

        private bool IsAvailable(int heroId) => league.DevelopmentRules.ContainsChampion(heroId) && !used.Contains(heroId);

        private void CommitHero(Turn turn, int heroId)
        {
            if (turn.StarterPosition is int position)
            {
                var team = turn.IsPlayer ? player : opponent;
                var options = SkillOptions(team, position, heroId);
                Catalog.SortOriginal(options, (left, right) => right.Skill.Stars.CompareTo(left.Skill.Stars));
                var (skill, index) = options.FirstOrDefault();
                var picks = turn.IsPlayer ? playerPicks : opponentPicks;
                picks[position] = new Pick(team.Members[position].Id, heroId, index, skill.EffectId);
            }
            else
            {
                (turn.IsPlayer ? playerBans : opponentBans).Add(heroId);
            }

            used.Add(heroId);
            turnIndex++;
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
    }
}
