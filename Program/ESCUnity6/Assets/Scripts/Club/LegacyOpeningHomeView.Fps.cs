using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private GameObject fpsPregame, fpsResult;
        private LegacyOpeningFpsCupView fpsCup;
        private LegacyOpeningLeagueSponsorView fpsPlayoffSponsors;
        private Action refreshPlayoffSponsors;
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

        private void EnterFpsFixture(LegacyOpeningLeague.PlayerFixture fixture)
        {
            if (advancing != null || fpsSpectator != null || fpsResult != null || fpsMapDraft != null ||
                fpsKnife != null || fixture == null || league.GameType != LegacyOpeningConfig.Game.FPS ||
                league.GetDuePlayerFixture(currentDate, isFixtureFinished) != fixture)
                return;

            if (FixtureEntryRequirement() != null)
            {
                schedule?.Close();
                if (league.WelcomeMail is { IsRead: false } || league.MandatoryClubMailPending)
                    OpenRequiredMail();
                else
                    OpenRecruitment();
                return;
            }
            TryShowMatchDay(currentDate, isFixtureFinished);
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
            if (fixture is { IsCup: true })
                fpsCup = new LegacyOpeningFpsCupView(league, fixture, () => OpenBusiness(fixture),
                    () => ShowPregameCupDetails(fixture));
            fpsPregame = LegacyOpeningFpsPresentation.ShowPregame(transform, league, fixture, start,
                () => CheckpointChanged?.Invoke(currentDate), currentDate,
                fpsCup, game => ShowSavedFpsResult(game));
            LegacyOpeningCareerMenu.Bind(fpsPregame.transform.Find("UICenter"), "Btn_Close", "Close FPS Pregame", () =>
            {
                if (CanBrowsePages && VisiblePage() == ClubPage.Pregame)
                    CloseFpsPregame();
            });
            if (fixture is { IsPromotionPlayoff: true, IsRelegationPlayoff: false })
                refreshPlayoffSponsors = LegacyOpeningFpsPresentation.BindPlayoffSponsors(
                    fpsPregame.transform, league, fixture, currentDate, OpenSponsors);

            void OpenSponsors()
            {
                if (fpsPregame == null || fpsMapDraft != null || fpsKnife != null || fpsSpectator != null ||
                    fpsResult != null || league.GetFpsMatchResult(fixture) != null)
                    return;
                fpsPlayoffSponsors ??= new LegacyOpeningLeagueSponsorView(transform, funds.font,
                    OnClubMailSettlement, CloseSponsors, CloseSponsors);
                fpsPlayoffSponsors.ShowForPlayoff(league, currentDate);
                OnClubMailSettlement();
            }

            void CloseSponsors()
            {
                fpsPlayoffSponsors.Close();
                refreshPlayoffSponsors?.Invoke();
            }
        }

        private void ShowPregameCupDetails(LegacyOpeningLeague.PlayerFixture fixture)
        {
            if (!fixture.IsWorldCup)
            {
                CupBrowser.ShowEdition(league, currentDate,
                    league.GetOpeningCupEdition(fixture.CompetitionId, fixture.SeasonId / 1000000));
                return;
            }

            string project = league.GameType == LegacyOpeningConfig.Game.MOBA ? "MOBA" : "FPS";
            var panel = LegacyOpeningScheduleView.Rect($"{project} World Cup Details", transform, Vector2.zero, Vector2.one);
            panel.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color32(12, 21, 33, 255);
            var calendar = new LegacyOpeningWorldCupView(panel, date.font);
            calendar.ShowEdition(league, currentDate, fixture.CompetitionId);
            LegacyOpeningBusinessView.AddButton($"Back To {project} Cup", panel, date.font,
                LegacyTitleGameSettings.Localize("返回", "Back"), new Vector2(.84f, .9f), new Vector2(.97f, .97f),
                () =>
                {
                    panel.gameObject.SetActive(false);
                    Destroy(panel.gameObject);
                });
        }

        private void OpenFpsMapDraft(LegacyOpeningLeague.PlayerFixture fixture)
        {
            if (fpsMapDraft != null || fpsSpectator != null || fpsResult != null || fpsKnife != null ||
                fpsPlayoffSponsors?.IsOpen == true ||
                fixture != league.GetDuePlayerFixture(currentDate, isFixtureFinished))
                return;
            if (fixture.IsPromotionPlayoff && league.HasPendingSponsorMail)
            {
                OpenRequiredMail();
                return;
            }
            int seed = league.FpsMapSeed(fixture);
            if (league.NextFpsSeriesMap(fixture) is int nextMap)
            {
                OpenFpsKnifeRound(fixture, seed, nextMap);
                fpsPregame.SetActive(false);
                LockFpsHome();
                if (fixture.IsCup)
                    CheckpointChanged?.Invoke(currentDate);
                return;
            }
            void PauseVeto()
            {
                CloseFpsMapDraft();
                ReturnToFpsPreparation();
            }

            fpsMapDraft = new LegacyOpeningFpsMapDraft(transform.parent, league, fixture,
                () => CheckpointChanged?.Invoke(currentDate), PauseVeto, (maps, prepareFirst) =>
            {
                if (fixture != league.GetDuePlayerFixture(currentDate, isFixtureFinished) ||
                    !league.TrySetFpsSeriesMaps(fixture, maps))
                    return;
                if (prepareFirst)
                {
                    if (fixture.IsCup)
                        league.CupSponsors.Lock(fixture);
                    PauseVeto();
                    return;
                }
                OpenFpsKnifeRound(fixture, seed, maps[0]);
                CheckpointChanged?.Invoke(currentDate);
            });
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
            if (fixture.IsCup)
                league.CupSponsors.Lock(fixture);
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
                        var result = league.GetFpsGames(fixture).Last();
                        ShowFpsMapResult(result, live: true);
                    },
                    CloseFpsSpectator, configureOpeningRound: configureOpeningRound, firstOnDefense: firstOnDefense);
                if (configureOpeningRound && fpsKnife?.OpeningTacticId is int tacticId)
                    fpsSpectator.PreviewOpeningTactic(tacticId);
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

        private void ReturnToFpsPreparation()
        {
            CloseFpsPregame();
            UnlockFpsHome();
            if (TryShowMatchDay(currentDate, isFixtureFinished))
                return;
            CheckpointChanged?.Invoke(currentDate);
            if (league.MandatoryClubMailPending)
                OpenRequiredMail();
            else if (league.NeedsStartingPlayers)
                OpenRecruitment();
        }

        private void FinishFpsResult(LegacyOpeningLeague.PlayerFixture fixture)
        {
            CloseFpsResult();
            if (league.NextFpsSeriesMap(fixture) is int nextMap)
            {
                OpenFpsKnifeRound(fixture, league.FpsMapSeed(fixture), nextMap);
                return;
            }
            UnlockFpsHome();
            TryShowMatchDay(currentDate, isFixtureFinished);
        }

        private bool ShowSavedFpsResult(LegacyOpeningFpsMatchResult result)
        {
            if (fpsResult != null || fpsSpectator != null || fpsMapDraft != null || fpsKnife != null || result == null ||
                !league.GetFpsGames(result.Fixture).Contains(result))
                return false;
            ShowFpsMapResult(result, live: false);
            LockFpsHome();
            return true;
        }

        private void ShowFpsMapResult(LegacyOpeningFpsMatchResult result, bool live)
        {
            var fixture = result.Fixture;
            GameObject page = null;
            page = LegacyOpeningFpsPresentation.ShowResult(transform.parent, league, result, currentDate, Finish,
                result.Replay == null ? null : Replay);
            fpsResult = page;
            int? nextMap = live ? league.NextFpsSeriesMap(fixture) : null;
            if (fixture.BestOf > 1)
                LegacyOpeningFpsPresentation.BindSeriesResult(page.transform, league, result, Select,
                    nextMap.HasValue ? Prepare : null);
            LegacyOpeningFpsPresentation.BindPlayoffBonus(page.transform, league, result, currentDate,
                live ? ClaimBonus : null);
            LegacyOpeningFpsPresentation.BindDevelopment(page.transform, league, result, nextMap, ApplyLineup);
            if (!live)
                LegacyOpeningFpsPresentation.Label(page.transform, "Btn_Finish/txt_timer").text =
                    LegacyTitleGameSettings.Localize("返回", "Back");

            // A report opened from history stays read-only even when the series is still in progress.
            bool Current() => page != null && page == fpsResult && fpsSpectator == null;

            void ClaimBonus(LegacyOpeningLeagueSponsors.Entry payment)
            {
                if (!live || !Current() || !page.activeInHierarchy || !page.GetComponent<CanvasGroup>().interactable ||
                    !league.LeagueSponsors.TryClaim(payment, currentDate))
                    return;
                OnClubMailSettlement();
            }

            bool ApplyLineup(int slot, LegacyOpeningLeague.LeagueMember outgoing, LegacyOpeningLeague.LeagueMember incoming)
            {
                if (!Current() || !page.activeInHierarchy || !live || !nextMap.HasValue ||
                    league.NextFpsSeriesMap(fixture) != nextMap ||
                    fixture != league.GetDuePlayerFixture(currentDate, isFixtureFinished) ||
                    !league.TryChangeFpsLineupOn(currentDate, slot, outgoing, incoming))
                    return false;
                CheckpointChanged?.Invoke(currentDate);
                return true;
            }

            void Replay(LegacyOpeningFpsScorecard.Player focus, LegacyFpsHistoryPage history)
            {
                if (Current() && page.activeInHierarchy)
                    StartFpsReplay(result, focus, history);
            }

            void Select(LegacyOpeningFpsMatchResult game)
            {
                if (!Current() || game == result || game.Fixture != fixture || !league.GetFpsGames(fixture).Contains(game))
                    return;
                CloseFpsResult();
                ShowFpsMapResult(game, live);
            }

            void Prepare()
            {
                if (!Current() || !live || !league.NextFpsSeriesMap(fixture).HasValue ||
                    fixture != league.GetDuePlayerFixture(currentDate, isFixtureFinished))
                    return;
                CloseFpsResult();
                ReturnToFpsPreparation();
            }

            void Finish()
            {
                if (!Current())
                    return;
                if (live)
                    FinishFpsResult(fixture);
                else
                {
                    CloseFpsResult();
                    UnlockFpsHome();
                    if (fpsPregame != null && fpsPregame.activeSelf)
                        pregameNav.SetSelected(true);
                }
            }
        }

        private void OpenFpsReplay(LegacyOpeningFpsMatchResult result) => StartFpsReplay(result, null);

        private void StartFpsReplay(LegacyOpeningFpsMatchResult result, LegacyOpeningFpsScorecard.Player focus,
            LegacyFpsHistoryPage history = LegacyFpsHistoryPage.Rounds)
        {
            if (result?.Replay == null || fpsSpectator != null || fpsMapDraft != null || fpsKnife != null ||
                !league.GetFpsGames(result.Fixture).Contains(result) ||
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
                if (focus != null)
                    fpsSpectator.OpenPlayerHistory(focus, history);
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
            fpsCup = null;
            refreshPlayoffSponsors = null;
            fpsPlayoffSponsors?.Close();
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
