using System;
using System.Collections;
using System.Collections.Generic;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Review = ESportsClub.Club.LegacyOpeningMobaResultView.Review;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningMobaSpectatorView mobaReplay;
        private Coroutine mobaReplayCoroutine;

        private void OpenArchivedGame(LegacyOpeningLeague.ArchivedGame game, bool watch)
        {
            if (game.Moba is { } moba)
            {
                if (ShowMobaResultPage(moba, nowPlaying: false, readOnly: true) && watch)
                    OpenMobaReplay(moba);
            }
            else if (watch)
                OpenFpsReplay(game.Fps);
            else
                ShowSavedFpsResult(game.Fps);
        }

        private void OpenMobaReplay(LegacyOpeningMobaResult result, Review review = Review.Replay)
        {
            if (mobaResult?.Displays(result) != true || mobaReplayCoroutine != null || !result.CanReplay ||
                mobaResult.ReviewOpen)
                return;
            mobaReplayCoroutine = StartCoroutine(RunMobaReplay(result, review, mobaResult.ReplayPlayer));
        }

        private IEnumerator RunMobaReplay(LegacyOpeningMobaResult result, Review review, int player)
        {
            yield return null;
            // A click can be followed by leaving the scorecard or selecting another game in the same frame.
            if (mobaResult?.Displays(result) != true || mobaResult.ReplayPlayer != player)
            {
                mobaReplayCoroutine = null;
                yield break;
            }
            if (!result.CanReplay)
            {
                mobaReplayCoroutine = null;
                mobaResult.ReportReplayFailure(result);
                yield break;
            }
            bool finalOnly = review != Review.Replay;
            mobaResult.SetWatchingReplay(true, finalOnly);
            var replay = result.Replay;
            LegacyOpeningMobaMatchInput input = null;
            LegacyMobaPlayback playback = null;
            var frames = new List<LegacyMobaLiveFrame>();
            IEnumerator build = null;
            int frame = 0;
            bool MoveNext()
            {
                try
                {
                    if (build == null)
                    {
                        input = replay.CreateInput(result);
                        if (!finalOnly)
                            playback = new LegacyMobaPlayback(input.Player);
                        build = finalOnly ? replay.RebuildFinal(input, result, frames) : replay.Rebuild(input, result, frames);
                    }
                    return build.MoveNext();
                }
                catch (Exception error)
                {
                    Debug.LogWarning($"Opening MOBA replay could not be rebuilt: {error.Message}");
                    frames.Clear();
                    return false;
                }
            }

            LegacyOpeningMobaSpectatorView CreateViewer()
            {
                var viewer = new LegacyOpeningMobaSpectatorView(transform, funds.font, league, input,
                    playback, frames[0], CloseMobaReplay);
                viewer.FocusReplayPlayer(player);
                return viewer;
            }

            while (MoveNext())
            {
                if (!finalOnly && mobaReplay == null)
                {
                    mobaReplay = CreateViewer();
                    mobaReplay.Show(frames[0]);
                }
                yield return null;
            }

            if (frames.Count == 0 || !mobaResult.Displays(result) || result.Replay != replay)
            {
                mobaReplayCoroutine = null;
                ReleaseReplayView();
                mobaResult?.ReportReplayFailure(result);
                yield break;
            }

            if (finalOnly)
            {
                mobaReplayCoroutine = null;
                mobaResult.SetWatchingReplay(false);
                try
                {
                    mobaResult.ShowFinalReview(review, input, frames[^1]);
                }
                catch (Exception error)
                {
                    Debug.LogWarning($"Opening MOBA final chart could not be shown: {error.Message}");
                    mobaResult.ReportReplayFailure(result);
                }
                yield break;
            }

            mobaReplay ??= CreateViewer();
            float elapsed = 0f;
            var cursor = new LegacyOpeningMobaReplayProgress(mobaReplay.ReplayParent, frames, (index, advancing) =>
            {
                if (!advancing) elapsed = 0f;
                mobaReplay.SeekReplay(frames, frame, index, advancing);
                frame = index;
            });
            void ShowResult()
            {
                CloseMobaReplay();
                mobaResult.ShowReplayResult(result);
            }
            mobaReplay.BindReplayEnd(() => cursor.GoTo(0), ShowResult);
            mobaReplay.BindReplayBattles(frames, cursor);
            mobaReplay.Show(frames[0]);
            while (true)
            {
                yield return null;
                if (playback.Paused || cursor.Dragging || frame == frames.Count - 1)
                    continue;
                mobaReplay.AdvanceMap(Time.unscaledDeltaTime);
                elapsed += Time.unscaledDeltaTime;
                if (elapsed >= playback.SecondsPerTick)
                {
                    elapsed -= playback.SecondsPerTick;
                    cursor.GoTo(frame + 1, advancing: true);
                    // MobaUIMain.GameEnd opens the result on natural completion.
                    // A manual seek instead leaves the final frame available for inspection.
                    if (frame == frames.Count - 1)
                    {
                        mobaReplayCoroutine = null;
                        ShowResult();
                        yield break;
                    }
                }
            }
        }

        private void CloseMobaReplay()
        {
            if (mobaReplayCoroutine == null && mobaReplay == null)
                return;
            if (mobaReplayCoroutine != null)
                StopCoroutine(mobaReplayCoroutine);
            mobaReplayCoroutine = null;
            ReleaseReplayView();
        }

        private void ReleaseReplayView()
        {
            mobaReplay?.Close();
            mobaReplay = null;
            mobaResult?.SetWatchingReplay(false);
        }
    }

    internal sealed class LegacyOpeningMobaReplayProgress
    {
        private const int MinimumSeekTicks = 12;
        private readonly IReadOnlyList<LegacyMobaLiveFrame> frames;
        private readonly Action<int, bool> show;
        private readonly Scrollbar bar;
        private readonly RectTransform fill;
        private readonly Text time;
        private int current;

        internal bool Dragging { get; private set; }
        internal int Current => current;

        internal LegacyOpeningMobaReplayProgress(Transform parent, IReadOnlyList<LegacyMobaLiveFrame> frames, Action<int, bool> show)
        {
            this.frames = frames;
            this.show = show;
            var root = UnityEngine.Object.Instantiate(Resources.Load<GameObject>("UI/Club/spectator_replay_progress"), parent, false);
            root.name = "Progress";
            root.SetActive(true);
            bar = root.transform.Find("Slider").GetComponent<Scrollbar>();
            fill = (RectTransform)bar.transform.Find("Fill");
            time = bar.transform.Find("Sliding Area/Handle/Time").GetComponent<Text>();
            root.transform.Find("Cover").gameObject.SetActive(false);

            var pointer = bar.gameObject.AddComponent<EventTrigger>();
            Bind(pointer, EventTriggerType.PointerDown, () => Dragging = true);
            Bind(pointer, EventTriggerType.PointerUp, CommitDrag);
            Bind(pointer, EventTriggerType.EndDrag, CommitDrag);
            bar.onValueChanged.AddListener(value =>
            {
                int index = Mathf.RoundToInt(value * (frames.Count - 1));
                if (Dragging)
                    ShowPosition(index, value);
                else
                    GoTo(index);
            });
            GoTo(0);
        }

        private static void Bind(EventTrigger trigger, EventTriggerType type, Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }

        private void CommitDrag()
        {
            if (!Dragging)
                return;
            Dragging = false;
            int index = Mathf.RoundToInt(bar.value * (frames.Count - 1));
            if (index != 0 && index != frames.Count - 1 && Math.Abs(index - current) <= MinimumSeekTicks)
                index = current;
            GoTo(index);
        }

        internal void GoTo(int index, bool advancing = false)
        {
            float value = index / (float)Mathf.Max(1, frames.Count - 1);
            bar.SetValueWithoutNotify(value);
            ShowPosition(index, value);
            if (index != current)
            {
                show(index, advancing);
                current = index;
            }
        }

        private void ShowPosition(int index, float value)
        {
            fill.localScale = new Vector3(value, 1, 1);
            int second = frames[index].GameSeconds;
            time.text = FormattableString.Invariant($"{second / 60:00}:{second % 60:00}");
        }
    }
}
