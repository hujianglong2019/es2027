using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Editor
{
    public static class LegacyMobaSpectatorDetailsValidation
    {
        private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Spectator Details", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, 17729, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            var draft = league.CreateDueMobaDraft(league.FriendlyFixtures[0].Date.Date, _ => false);
            draft.PassRemainingTurns();
            var random = new System.Random(1729);
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            var input = draft.CreateMatchInput(1729);
            var assembly = typeof(LegacyOpeningLeague).Assembly;
            object Create(string type, params object[] args) => Activator.CreateInstance(assembly.GetType(type, true),
                Members, null, args, null);
            object runtime = Create("ESportsClub.Simulation.LegacyMobaNativeRuntime", input);
            var match = (LegacyMobaMatchSimulation)Read(runtime, "Match");
            object timeline = Create("ESportsClub.Simulation.LegacyMobaSpectatorTimeline", runtime);
            object BuildFrame() => Create("ESportsClub.Simulation.LegacyMobaLiveFrame", runtime,
                Invoke(runtime, "GetTotals", 0), Invoke(runtime, "GetTotals", 1), Invoke(timeline, "Capture"), null);

            var initial = BuildFrame();
            var canvas = new GameObject("Details Validation Canvas", typeof(RectTransform), typeof(Canvas));
            ((RectTransform)canvas.transform).sizeDelta = new Vector2(1920, 1080);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            try
            {
                var details = Create("ESportsClub.Club.LegacyOpeningMobaSpectatorDetails", canvas.transform, font, league, input);
                Invoke(details, "Update", initial);
                Invoke(details, "ShowStatistics");
                Require(Find(canvas, "Spectator Statistics/Blue/TeamBlue").childCount == 5 &&
                    Find(canvas, "Spectator Statistics/Red/TeamRed").childCount == 5, "Original statistics has five rows per team.");
                Invoke(details, "CloseOverlay");
                Invoke(details, "SelectPlayer", 1, 4);
                var attributes = Enumerable.Range(1, 5).Select(index =>
                    Find(canvas, $"Spectator Ability/attribute/ability/txt_abilityName{index}/txt_ability{index}").GetComponent<Text>().text);
                Require(attributes.Select(label => label.Split('<')[0]).SequenceEqual(
                    ((System.Collections.Generic.IReadOnlyList<float>)Read(input.Opponent.Starters[4], "BaseAbilities"))
                    .Select(value => ((int)value).ToString())),
                    "The original opening knowledge is 100 percent, so all five rival base values are shown.");
                var toggle = Find(canvas, "Spectator Ability/ToggleGroup/hero").GetComponent<Toggle>();
                toggle.isOn = true;
                toggle.onValueChanged.Invoke(true);
                Require(Find(canvas, "Spectator Ability/HeroAbility/Image/level").GetComponent<Text>().text == "LV1",
                    "The original hero tab opens on the selected hero's real level.");

                while (match.AdvanceTick())
                    Invoke(timeline, "RecordMinute");
                var final = BuildFrame();
                var players = ((IEnumerable)Read(final, "Players")).Cast<object>().ToArray();
                float dealt = players.Sum(player => (float)Read(player, "DamageDealt"));
                float taken = players.Sum(player => (float)Read(player, "DamageTaken"));
                Require(dealt > 0 && Math.Abs(dealt - taken) < 0.1f, "Full original PvP damage is present and balanced.");
                object history = Read(final, "Economy");
                var points = ((IEnumerable)Read(history, "Points")).Cast<object>().ToArray();
                var events = ((IEnumerable)Read(history, "Events")).Cast<object>().ToArray();
                foreach (var entry in events)
                {
                    var actor = (LegacyOpeningMobaMatchInput.Position)Read(entry, "Actor");
                    var team = (int)Read(entry, "Side") == 0 ? input.Player : input.Opponent;
                    var description = (string)Invoke(details, "EventDescription", entry);
                    Require(description.Contains(team.Starters[(int)actor].Nickname),
                        "A timeline tooltip must retain the player recorded at the event.");
                    if (Read(entry, "Tower") is LegacyMobaTowerType tower)
                    {
                        string location = (string)assembly.GetType("ESportsClub.Club.LegacyOpeningMobaSpectatorView", true)
                            .GetMethod("TowerName", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { tower });
                        Require(description.Contains(location), "Tower tooltips must identify the recorded structure.");
                    }
                }
                Require(points.Length > 5 && events.Length > 0, "Real minute and event sampling have populated the economy graph.");
                Require(!((IEnumerable)Read(Read(initial, "Economy"), "Events")).Cast<object>().Any(),
                    "Earlier frames are immutable as the match advances.");
                Invoke(details, "Update", final);
                Require(Find(canvas, "Spectator Ability/HeroAbility/Image/level").GetComponent<Text>().text != "LV1",
                    "The selected hero panel follows live levels.");
                Invoke(details, "ShowEconomy");
                Require(Find(canvas, "Spectator Economy/MobaPlayers").childCount == 10 &&
                    Find(canvas, "Spectator Economy/Scroll View/Viewport/Content/Blue/DrawPanels")
                        .GetComponent<MaskableGraphic>() != null, "Original economy window contains rank rows and a populated curve graphic.");
                Debug.Log($"Original spectator detail validation passed: {points.Length} economy points, {events.Length} events, {dealt:F0} PvP damage.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
            }
        }

        private static Transform Find(GameObject root, string path) => root.transform.Find(path) ??
            throw new InvalidOperationException($"Missing original UI node {path}.");
        private static object Read(object value, string name) =>
            value.GetType().GetProperty(name, Members)?.GetValue(value) ??
            value.GetType().GetField(name, Members).GetValue(value);
        private static object Invoke(object value, string name, params object[] arguments) =>
            value.GetType().GetMethod(name, Members).Invoke(value, arguments);
        private static void Require(bool value, string message)
        {
            if (!value)
                throw new InvalidOperationException(message);
        }
    }
}
