using System;
using System.Linq;
using ESportsClub.Club;
using UnityEditor;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningScoutingSeekValidation
    {
        [MenuItem("Tools/ESports Club/Validate Scout Candidate Search")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateScoutSearch();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateScoutSearch()
        {
            ValidateScoutSearch(CreateLeague());
            var fpsConfig = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.FPS, 2, LegacyOpeningConfig.Finance.Normal);
            var fps = new LegacyOpeningLeague(fpsConfig, new LegacyOpeningLeague.ClubIdentity(
                "FPS Scouting", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang"), 17729, 38467);
            fps.SelectLeague(fpsConfig.LeagueId);
            fps.ConfirmTeam();
            ValidateScoutSearch(fps);
            Debug.Log("Scout candidate search validated: MOBA and FPS, cancellation, five-day delivery, candidates, selection, signing and replay.");
        }

        private static void ValidateScoutSearch(LegacyOpeningLeague league)
        {
            DateTime open = league.OpeningDate;
            int observerId = (int)InvokeRegionalCup(league, "DefaultObserverId", open);
            var model = ReadRegionalCup(league, "Scouting");
            Require(!(bool)InvokeRegionalCup(model, "CanSeek", int.MaxValue, open) &&
                (bool)InvokeRegionalCup(model, "TrySeek", observerId, open) &&
                !(bool)InvokeRegionalCup(model, "TrySeek", observerId, open),
                "An eligible employed observer can begin only one original search.");
            int days = (int)ReadRegionalCup(model, "SeekDays");
            DateTime cancelled = open.AddDays(1);
            Require(days == 5 && (bool)InvokeRegionalCup(model, "StopSeek", observerId, cancelled) &&
                (bool)InvokeRegionalCup(model, "TrySeek", observerId, cancelled),
                "The original five-day search can be cancelled and restarted.");
            DateTime due = cancelled.AddDays(days);
            (league, _) = Reload(league, due.AddDays(-1));
            model = ReadRegionalCup(league, "Scouting");
            InvokeRegionalCup(model, "AdvanceSeek", due.AddDays(-1));
            Require(RegionalCupItems(InvokeRegionalCup(model, "SeekCandidates", due.AddDays(-1))).Length == 0,
                "An active search must recover without candidates before its due date.");
            InvokeRegionalCup(model, "AdvanceSeek", due);
            InvokeRegionalCup(model, "AdvanceSeek", due);
            var report = RegionalCupItems(InvokeRegionalCup(model, "VisibleSeeks", due)).Single();
            var found = RegionalCupItems(InvokeRegionalCup(model, "SeekResults", report));
            var market = ReadRegionalCup(league, "Recruitment");
            Require(found.Length > 0 && found.All(candidate => Market(market, due).Contains(candidate)) &&
                (bool)ReadRegionalCup(model, "HasPendingSeek") && found.Select(Sequence).Distinct().Count() == found.Length,
                "The original search must issue a single inbox notice and distinct recruitable candidates.");

            var (loaded, _) = Reload(league, due);
            var restored = ReadRegionalCup(loaded, "Scouting");
            var receipt = RegionalCupItems(InvokeRegionalCup(restored, "VisibleSeeks", due)).Single();
            var recovered = RegionalCupItems(InvokeRegionalCup(restored, "SeekResults", receipt));
            Require(recovered.Select(Sequence).SequenceEqual(found.Select(Sequence)) &&
                recovered.Select(item => PublicDraft(item).PlayerIdentity.Nickname)
                    .SequenceEqual(found.Select(item => PublicDraft(item).PlayerIdentity.Nickname)) &&
                (bool)InvokeRegionalCup(restored, "TryConfirmSeek", receipt) &&
                !(bool)InvokeRegionalCup(restored, "TryConfirmSeek", receipt),
                "The same report and candidate identities must reload and acknowledge once.");

            var canvas = new GameObject("Scouting Market Test", typeof(RectTransform), typeof(Canvas));
            try
            {
                var viewType = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOpeningFreeMarketView", true);
                Action idle = () => { };
                var view = Activator.CreateInstance(viewType, Internal, null, new object[]
                {
                    canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), idle, idle, idle, idle
                }, null);
                InvokeRegionalCup(view, "Show", loaded, due);
                var list = (UnityEngine.UI.ScrollRect)DialogueField(view, "candidateScroll");
                Require(list.viewport.GetComponent<UnityEngine.UI.RectMask2D>() != null && list.content.childCount > 5 &&
                    list.content.rect.height >= list.viewport.rect.height, "Candidate overflow must remain reachable in the normal transfer view.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvas);
            }

            market = ReadRegionalCup(loaded, "Recruitment");
            var choiceType = market.GetType().GetNestedType("Choice", Internal);
            int signed = 0;
            foreach (var candidate in recovered)
            {
                var choice = Activator.CreateInstance(choiceType, Internal, null, new object[] { 3, 1, 1, 1 }, null);
                if (!(bool)InvokeRegionalCup(market, "TrySign", candidate, due, choice))
                    continue;
                signed = (int)InvokeRegionalCup(loaded, "RecruitedMemberId", Sequence(candidate));
                break;
            }
            Require(signed != 0, "At least one authentic scouted player must take the tested free-agent terms.");
            (loaded, _) = Reload(loaded, due);
            Require(RetirementLineup(loaded).Concat(RegionalCupItems(ReadRegionalCup(loaded, "Reserves"))
                .Cast<LegacyOpeningLeague.LeagueMember>()).Any(member => member.Id == signed) &&
                !(bool)ReadRegionalCup(ReadRegionalCup(loaded, "Scouting"), "HasPendingSeek"),
                "The normal transfer journal must restore the scouted player signing and confirmed search mail.");
        }
    }
}
