using System;
using System.Collections.Generic;
using System.Linq;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Editor
{
    internal static class LegacyMobaHeroTravelValidation
    {
        internal static void Run(LegacyOpeningMobaMatchInput input)
        {
            var catalog = LegacyMobaHeroCatalog.LoadOriginal();
            var random = input.CreateSimulationRandom();
            var actions = new WalkToTopLane();
            var blue = input.Player.Starters.Select(starter => new LegacyMobaHeroActor(0, starter, catalog, random, actions)).ToArray();
            var red = input.Opponent.Starters.Select(starter => new LegacyMobaHeroActor(1, starter, catalog, random, actions)).ToArray();
            var world = new LegacyMobaBattlefield(LegacyMobaMap.LoadOriginal(), blue, red);
            var hero = blue[0];
            float initialHealth = hero.CurrentHealth;
            Check(hero.Position == Vector2Int.zero && red[0].Position == new Vector2Int(17, 17) &&
                initialHealth == catalog.Get(hero.Starter.HeroId).InitialHealth,
                "The actual drafted heroes must enter at their own fountain with their champion HP.");

            hero.Tick(21);
            hero.Tick(22);
            Check(hero.Position == Vector2Int.zero && hero.Travel.NextPosition == Vector2Int.one,
                "Assigning a lane must queue the next step after movement has already run in that tick.");
            hero.Tick(23);
            Check(hero.Position == Vector2Int.one && hero.Gold == 18,
                "The drafted hero must take the queued step and earn original passive gold.");
            Check(hero.EscapeFlash() && hero.Position == Vector2Int.zero && hero.Travel.AtTarget,
                "Flash must move one step toward the fountain and reset the queued target.");

            hero.Tick(24);
            hero.Tick(25);
            hero.Tick(26);
            Check(hero.Position == Vector2Int.one && !hero.Travel.SeekSafeRecall() && hero.Travel.RecallRequested,
                "Recall from an active lane must request a route to the fountain.");
            hero.Travel.BeginRecall();
            Check(!hero.Travel.AdvanceRecall(hero.ReturnToFountain) && !hero.Travel.AdvanceRecall(hero.ReturnToFountain) &&
                !hero.Travel.MovementEnabled && hero.Travel.AdvanceRecall(hero.ReturnToFountain) &&
                hero.Travel.MovementEnabled && hero.Travel.AtTarget && !hero.Travel.RecallRequested,
                "The original recall waits for two action ticks and completes on the next update.");

            hero.CurrentHealth = 0;
            for (int tick = 27; tick < 30; tick++)
            {
                hero.Tick(tick);
                Check(hero.IsDead, "A level-one hero must wait for the original three death ticks.");
            }
            hero.Tick(30);
            Check(!hero.IsDead && hero.CurrentHealth == hero.MaximumHealth && hero.Position == Vector2Int.zero &&
                hero.Gold == 60 && world.GetPlayers(0)[0] == hero,
                "A respawned hero must return to its own fountain and retain accrued gold.");

            hero.ChangeStress(76);
            Check(Mathf.Abs(hero.GetAbility(LegacyMobaHeroActor.Ability.Judgement) - hero.Starter.Abilities[4] * 0.6f) < 0.00001f,
                "The original pressure band must reduce the ordered judgement attribute.");
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private sealed class WalkToTopLane : ILegacyMobaHeroActions
        {
            public void TickDecision(LegacyMobaHeroActor hero, int tick) => hero.Travel.Target = new Vector2Int(1, 4);
            public void TickSkills(LegacyMobaHeroActor hero) { }
            public bool HasLaneTask(LegacyMobaHeroActor hero, LegacyMobaLane lane) => lane == LegacyMobaLane.TopLane;
            public float LostCreeps(LegacyMobaHeroActor hero, IReadOnlyList<LegacyMobaBattlefieldPlayer> enemies, bool forGold) => 0f;
        }
    }
}
