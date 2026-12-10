using System;
using UnityEngine;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private GameObject fpsPregame, fpsResult;
        private LegacyOpeningFpsSpectatorView fpsSpectator;
        private bool FpsPanelOpen => fpsPregame != null || fpsResult != null || fpsSpectator != null;

        private void Update() => fpsSpectator?.Advance(Time.unscaledDeltaTime);

        private bool ShowFpsMatchDay(DateTime day, Predicate<LegacyOpeningLeague.PlayerFixture> isFinished)
        {
            if (fpsSpectator != null || fpsResult != null)
                return false;
            var fixture = league.GetDuePlayerFixture(day, isFinished);
            if (fixture == null)
                return false;
            league.AdvanceAiMatchesThrough(day);
            ShowFpsPregame(fixture, () => StartFpsMatch(fixture));
            return true;
        }

        private void ShowFpsPregame(LegacyOpeningLeague.PlayerFixture fixture, Action start)
        {
            CloseFpsPregame();
            fpsPregame = LegacyOpeningFpsPresentation.ShowPregame(transform, league, fixture, start);
        }

        private void StartFpsMatch(LegacyOpeningLeague.PlayerFixture fixture)
        {
            if (fpsSpectator != null || fpsResult != null ||
                fixture != league.GetDuePlayerFixture(currentDate, isFixtureFinished))
                return;
            var (player, opponent) = league.GetFpsLineups(fixture);
            int seed = unchecked((int)fixture.Date.Ticks ^ fixture.Team1Id * 397 ^ fixture.Team2Id ^ fixture.MatchId);
            try
            {
                fpsSpectator = new LegacyOpeningFpsSpectatorView(transform.parent, league, fixture, player, opponent,
                    seed, frame =>
                    {
                        if (!league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore))
                        {
                            Debug.LogError("Could not settle the finished FPS fixture.");
                            continueButton.gameObject.SetActive(true);
                            return;
                        }
                        continueButton.gameObject.SetActive(true);
                        continueButton.interactable = true;
                        CheckpointChanged?.Invoke(currentDate);
                        fpsResult = LegacyOpeningFpsPresentation.ShowResult(transform.parent, league,
                            league.GetFpsMatchResult(fixture), frame, FinishFpsResult);
                    },
                    CloseFpsSpectator);
                CloseFpsPregame();
                LockFpsHome();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }

        private void CloseFpsSpectator()
        {
            fpsSpectator?.Dispose();
            fpsSpectator = null;
            if (fpsResult == null)
                UnlockFpsHome();
        }

        private void FinishFpsResult()
        {
            CloseFpsResult();
            UnlockFpsHome();
            TryShowMatchDay(currentDate, isFixtureFinished);
        }

        private bool ShowSavedFpsResult(LegacyOpeningFpsMatchResult result)
        {
            if (fpsResult != null || fpsSpectator != null || result == null ||
                league.GetFpsMatchResult(result.Fixture) != result)
                return false;
            fpsResult = LegacyOpeningFpsPresentation.ShowResult(transform.parent, league, result, null, () =>
            {
                CloseFpsResult();
                UnlockFpsHome();
            });
            LockFpsHome();
            return true;
        }

        private void LockFpsHome()
        {
            draftInputLock ??= gameObject.AddComponent<CanvasGroup>();
            draftInputLock.interactable = false;
            draftInputLock.blocksRaycasts = false;
        }

        private void UnlockFpsHome()
        {
            if (draftInputLock != null)
            {
                draftInputLock.interactable = true;
                draftInputLock.blocksRaycasts = true;
            }
            if (pregameNav != null)
                pregameNav.SetSelected(false);
        }

        private void CloseFpsPregame()
        {
            if (fpsPregame == null)
                return;
            CloseFpsPage(ref fpsPregame);
            continueButton.gameObject.SetActive(true);
            pregameNav?.SetSelected(false);
        }

        private void CloseFpsResult()
        {
            CloseFpsPage(ref fpsResult);
        }

        private static void CloseFpsPage(ref GameObject page)
        {
            if (page == null)
                return;
            page.SetActive(false);
            Destroy(page);
            page = null;
        }
    }
}
