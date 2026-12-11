using System;
using System.IO;
using UnityEngine;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private GameObject fpsPregame, fpsResult;
        private LegacyOpeningFpsSpectatorView fpsSpectator;
        private LegacyOpeningFpsMapDraft fpsMapDraft;
        private LegacyOpeningFpsDaggerView fpsKnife;
        private bool FpsPanelOpen => fpsPregame != null || fpsResult != null || fpsSpectator != null ||
            fpsMapDraft != null || fpsKnife != null;

        private void Update()
        {
            fpsMapDraft?.Advance(Time.unscaledDeltaTime);
            fpsKnife?.Advance(Time.unscaledDeltaTime);
            fpsSpectator?.Advance(Time.unscaledDeltaTime);
        }

        private bool ShowFpsMatchDay(DateTime day, Predicate<LegacyOpeningLeague.PlayerFixture> isFinished)
        {
            if (fpsSpectator != null || fpsResult != null || fpsMapDraft != null || fpsKnife != null)
                return false;
            var fixture = league.GetDuePlayerFixture(day, isFinished);
            if (fixture == null)
                return false;
            league.AdvanceAiMatchesThrough(day);
            ShowFpsPregame(fixture, () => OpenFpsMapDraft(fixture));
            return true;
        }

        private void ShowFpsPregame(LegacyOpeningLeague.PlayerFixture fixture, Action start)
        {
            CloseFpsPregame();
            fpsPregame = LegacyOpeningFpsPresentation.ShowPregame(transform, league, fixture, start,
                () => CheckpointChanged?.Invoke(currentDate), currentDate);
        }

        private void OpenFpsMapDraft(LegacyOpeningLeague.PlayerFixture fixture)
        {
            if (fpsMapDraft != null || fpsSpectator != null || fpsResult != null || fpsKnife != null ||
                fixture != league.GetDuePlayerFixture(currentDate, isFixtureFinished))
                return;
            int seed = unchecked((int)fixture.Date.Ticks ^ fixture.Team1Id * 397 ^ fixture.Team2Id ^ fixture.MatchId);
            fpsMapDraft = new LegacyOpeningFpsMapDraft(transform.parent, league, fixture, seed,
                mapId => OpenFpsKnifeRound(fixture, seed, mapId));
            fpsPregame.SetActive(false);
            LockFpsHome();
        }

        private void CloseFpsMapDraft()
        {
            fpsMapDraft?.Dispose();
            fpsMapDraft = null;
        }

        private void OpenFpsKnifeRound(LegacyOpeningLeague.PlayerFixture fixture, int seed, int mapId)
        {
            if (fpsKnife != null || fpsSpectator != null || fpsResult != null ||
                fixture != league.GetDuePlayerFixture(currentDate, isFixtureFinished))
                return;
            fpsKnife = new LegacyOpeningFpsDaggerView(transform.parent, league, fixture, seed, mapId,
                (firstOnDefense, configureOpeningRound) => StartFpsMatch(fixture, seed, mapId, firstOnDefense, configureOpeningRound));
            CloseFpsMapDraft();
        }

        private void CloseFpsKnifeRound()
        {
            fpsKnife?.Dispose();
            fpsKnife = null;
        }

        private void StartFpsMatch(LegacyOpeningLeague.PlayerFixture fixture, int seed, int mapId, bool firstOnDefense,
            bool configureOpeningRound)
        {
            if (fpsSpectator != null || fpsResult != null ||
                fixture != league.GetDuePlayerFixture(currentDate, isFixtureFinished))
                return;
            var (player, opponent) = league.GetFpsLineups(fixture);
            var firstTeam = league.GetMatchTeam(fixture.Team1Id);
            var secondTeam = league.GetMatchTeam(fixture.Team2Id);
            try
            {
                fpsSpectator = new LegacyOpeningFpsSpectatorView(transform.parent, league, fixture, player, opponent,
                    seed, mapId, frame =>
                    {
                        LegacyOpeningFpsReplay replay = null;
                        try
                        {
                            replay = fpsSpectator.CaptureReplay(firstTeam, secondTeam);
                        }
                        catch (Exception exception) when (exception is InvalidDataException or ArgumentException)
                        {
                            Debug.LogWarning($"The FPS recording could not be saved: {exception.Message}");
                        }
                        var statistics = LegacyOpeningFpsScorecard.Capture(frame, firstTeam, secondTeam);
                        if (!league.TryRecordFpsMatch(fixture, seed, frame.FirstScore, frame.SecondScore, mapId, replay, statistics))
                        {
                            Debug.LogError("Could not settle the finished FPS fixture.");
                            continueButton.gameObject.SetActive(true);
                            return;
                        }
                        continueButton.gameObject.SetActive(true);
                        continueButton.interactable = true;
                        UpdateUnread();
                        CheckpointChanged?.Invoke(currentDate);
                        var result = league.GetFpsMatchResult(fixture);
                        fpsResult = LegacyOpeningFpsPresentation.ShowResult(transform.parent, league, result,
                            FinishFpsResult, result.Replay == null ? null : () => OpenFpsReplay(result));
                    },
                    CloseFpsSpectator, configureOpeningRound: configureOpeningRound, firstOnDefense: firstOnDefense);
                CloseFpsKnifeRound();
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
            if (fpsResult != null || fpsSpectator != null || fpsMapDraft != null || fpsKnife != null || result == null ||
                league.GetFpsMatchResult(result.Fixture) != result)
                return false;
            fpsResult = LegacyOpeningFpsPresentation.ShowResult(transform.parent, league, result, () =>
            {
                CloseFpsResult();
                UnlockFpsHome();
            }, result.Replay == null ? null : () => OpenFpsReplay(result));
            LockFpsHome();
            return true;
        }

        private void OpenFpsReplay(LegacyOpeningFpsMatchResult result)
        {
            if (result?.Replay == null || fpsSpectator != null || fpsMapDraft != null || fpsKnife != null ||
                league.GetFpsMatchResult(result.Fixture) != result ||
                (fpsResult == null && !ShowSavedFpsResult(result)))
                return;

            try
            {
                fpsSpectator = new LegacyOpeningFpsSpectatorView(transform.parent, league, result.Fixture, null, null,
                    result.Seed, result.MapId, null, () =>
                    {
                        CloseFpsSpectator();
                        if (fpsResult != null)
                            fpsResult.SetActive(true);
                    }, archive: result);
                fpsResult.SetActive(false);
            }
            catch (InvalidDataException exception)
            {
                Debug.LogWarning($"The FPS recording could not be loaded: {exception.Message}");
            }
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
