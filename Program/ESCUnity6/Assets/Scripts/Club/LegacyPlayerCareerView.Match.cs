using System;
using System.IO;
using ESportsClub.Simulation;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerView
    {
        private LegacyCareerPracticeLoadingView practiceLoading;
        private LegacyCareerPracticeSpectatorView practiceSpectator;
        private LegacyCareerPracticeEncounterView practiceEncounter;
        private LegacyCareerPracticeMatch practiceMatch;
        private LegacyCareerChessView practiceChess;
        private LegacyCareerChessBoard practiceBoard;
        private bool practiceMatchStopped;
        private float practiceTickTime, practiceEncounterTime;

        private void OpenPracticeMatch()
        {
            SetPanel(null);
            try
            {
                career.PreparePracticeSimulationSeed();
                practiceLoading = new LegacyCareerPracticeLoadingView(root, career);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Show();
                notice.text = LegacyTitleGameSettings.Localize("无法保存赛前进度。", "Could not save pre-match progress.");
            }
        }

        // Keep a delayed load or window switch from consuming both calendar clips before a frame renders.
        internal void AdvancePlayerFrame(float delta) => AdvanceCareer(delta, Mathf.Min(delta, .1f));

        internal void AdvancePracticeMatch(float delta) => AdvanceCareer(delta, delta);

        private void AdvanceCareer(float delta, float animationDelta)
        {
            research?.UpdateShortcuts();
            if (!root.gameObject.activeInHierarchy)
                return;
            freeTime?.UpdateShortcuts();
            training?.UpdateShortcuts();
            practice?.UpdateShortcuts();
            eveningLadder?.Tick(animationDelta);
            eveningCoach?.Tick(delta);
            coachRoster?.UpdateShortcuts();
            eveningOpponents?.UpdateShortcuts();
            settlement?.Tick(animationDelta);
            qualifierStory?.Tick(delta);
            bedroom?.Tick(delta);
            if (practiceMatchStopped)
                return;
            if (practiceLoading != null)
            {
                if (!practiceLoading.Advance(delta))
                    return;
                practiceLoading.Dispose();
                practiceLoading = null;
                practiceMatch = new LegacyCareerPracticeMatch(career, career.PreparePracticeSimulationSeed());
                practiceSpectator = new LegacyCareerPracticeSpectatorView(root, font, career, practiceMatch,
                    ExitPracticeMatch);
                return;
            }
            if (practiceEncounter != null)
            {
                practiceEncounter.Advance(delta);
                return;
            }
            if (practiceMatch == null || practiceBoard != null)
                return;
            if (practiceMatch.PendingEncounter is { } pending)
            {
                practiceEncounterTime += delta;
                if (practiceEncounterTime >= 1f)
                {
                    practiceEncounter = new LegacyCareerPracticeEncounterView(root, font, career, pending,
                        practiceMatch.Capture(), OpenPracticeEncounter, RetreatFromPracticeEncounter);
                    practiceSpectator.MarkEncounter(null);
                }
                return;
            }
            practiceSpectator.AdvanceTacticPrompt(animationDelta);
            if (practiceSpectator.Paused)
                return;

            practiceTickTime += delta;
            float interval = 1f / (1 << practiceSpectator.Speed);
            float travel = delta;
            for (int tick = 0; tick < 8 && practiceTickTime >= interval; tick++)
            {
                practiceTickTime -= interval;
                bool advanced = practiceMatch.AdvanceTick();
                // Only the last tick of a catch-up frame is visible. Snap to a pending
                // encounter so its preview never disagrees with the map behind it.
                bool moving = advanced && practiceMatch.PendingEncounter == null && !practiceMatch.Result.HasValue;
                practiceSpectator.Show(practiceMatch.Capture(), moving);
                travel = practiceTickTime;
                if (practiceMatch.PendingEncounter is { } encounter)
                {
                    practiceEncounterTime = practiceTickTime = 0f;
                    practiceSpectator.SetInputEnabled(false);
                    practiceSpectator.MarkEncounter(encounter.Position);
                    break;
                }
                if (!advanced)
                {
                    practiceMatchStopped = true;
                    if (practiceMatch.Result.HasValue)
                        FinishPracticeMatch();
                    return;
                }
            }
            practiceSpectator.AdvanceMap(travel / interval, travel);
        }

        private void FinishPracticeMatch()
        {
            try
            {
                if (career.RecordPracticeResult(practiceMatch))
                    RenderStory();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                practiceSpectator.ShowActivity(LegacyTitleGameSettings.Localize("比赛结果保存失败，请检查存档目录后重试。",
                    "Could not save the match result. Check the save folder and try again."));
                practiceSpectator.SetResultRetry(FinishPracticeMatch);
            }
        }

        private void OpenPracticeEncounter()
        {
            practiceEncounter?.Dispose();
            practiceEncounter = null;
            try
            {
                practiceBoard = practiceMatch.CreatePendingBoard();
                if (!practiceBoard.CanFight)
                    throw new InvalidDataException("An encounter participant has no combat data.");
                practiceChess ??= new LegacyCareerChessView(root, font, ReturnFromPracticeEncounter);
                practiceChess.SetCareer(career);
                practiceChess.SetMatchLogos("PlayerCareer/" + career.Logo, career.ActivePracticeOpponent.logo);
                practiceChess.Show(practiceBoard, career.TeamName, career.ActivePracticeOpponent.name,
                    (_, member) => member == 0 ? career.PlayerNickname : career.PracticeMember(member).nickname);
                practiceSpectator.SetInputEnabled(false);
            }
            catch (Exception error) when (error is InvalidDataException or NotSupportedException)
            {
                StopOnEncounterFailure(error is NotSupportedException);
                Debug.LogWarning(error.Message);
            }
        }

        private void StopOnEncounterFailure(bool unsupported)
        {
            // A missing input is not proof that a board rule is absent.
            // Do not advance the map or award an outcome on a failed load.
            practiceMatchStopped = true;
            practiceChess?.Hide();
            practiceBoard = null;
            practiceSpectator.ShowEncounterFailure(unsupported);
        }

        private void RetreatFromPracticeEncounter()
        {
            if (!practiceMatch.TryRetreatPendingEncounter())
                return;
            practiceEncounter?.Dispose();
            practiceEncounter = null;
            ResumePracticeMap();
        }

        private void ReturnFromPracticeEncounter()
        {
            if (practiceBoard?.Outcome == null || !practiceMatch.TryApplyChessOutcome(practiceBoard.Outcome))
                return;
            practiceChess.Hide();
            practiceBoard = null;
            ResumePracticeMap();
        }

        private void ResumePracticeMap()
        {
            practiceSpectator.SetInputEnabled(true);
            practiceSpectator.MarkEncounter(null);
            practiceSpectator.Show(practiceMatch.Capture());
        }

        internal void ExitPracticeMatch()
        {
            if (chapterSaves?.TryBack() == true || titleSaves?.TryBack() == true ||
                social?.TryClose() == true || practice?.TryBack() == true || draft?.TryBack() == true ||
                practiceEncounter?.TryCloseDetails() == true || practiceChess?.TryBack() == true ||
                practiceSpectator?.TryClosePanel() == true)
                return;
            if (schedule != null && schedule.gameObject.activeInHierarchy && !freeTime.Visible)
            {
                scheduleReturn.onClick.Invoke();
                return;
            }
            if (teamForm.gameObject.activeInHierarchy && teamName.isFocused ||
                playerForm.gameObject.activeInHierarchy &&
                (playerName.isFocused || playerId.isFocused || playerPosition.transform.Find("Dropdown List") != null))
                return;
            if (career?.Node.action == "Rest")
            {
                if (bedroom?.TryBack() != true)
                    Show();
                return;
            }
            if (career?.InIntroduction == true)
            {
                Show();
                return;
            }
            if (chapter.gameObject.activeInHierarchy)
            {
                Hide();
                returnToMenu();
                return;
            }
            if (freeTime?.TryBack() != true && eveningLadder?.TryClose() != true && eveningOpponents?.TryBack() != true &&
                qualifierPoints?.TryBack() != true && research?.TryBack() != true &&
                coachRoster?.TryBack() != true && eveningCoach?.TryClose() != true &&
                settlement?.TryConfirm() != true && bedroom?.TryBack() != true &&
                training?.TryBack() != true && (practiceLoading != null || practiceMatch != null))
                Show();
        }

        private void ClosePracticeMatch()
        {
            practiceLoading?.Dispose();
            practiceLoading = null;
            practiceEncounter?.Dispose();
            practiceEncounter = null;
            practiceChess?.Hide();
            practiceBoard = null;
            practiceSpectator?.Dispose();
            practiceSpectator = null;
            practiceMatch = null;
            practiceMatchStopped = false;
            practiceTickTime = practiceEncounterTime = 0f;
        }
    }
}
