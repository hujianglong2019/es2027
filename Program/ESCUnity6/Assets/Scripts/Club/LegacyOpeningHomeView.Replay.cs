using System;
using System.Collections;
using System.Collections.Generic;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
                if (ShowMobaResultPage(moba, nowPlaying: false, fromMail: true, fromArchive: true) && watch)
                    OpenMobaReplay(moba);
            }
            else if (watch)
                OpenFpsReplay(game.Fps);
            else
                ShowSavedFpsResult(game.Fps);
        }

        private void OpenMobaReplay(LegacyOpeningMobaResult result)
        {
            if (mobaResult?.IsOpen != true || mobaReplayCoroutine != null ||
                result.Replay?.CanPlay(result.FinishedTick) != true)
                return;
            mobaReplayCoroutine = StartCoroutine(RunMobaReplay(result));
        }

        private IEnumerator RunMobaReplay(LegacyOpeningMobaResult result)
        {
            yield return null;
            var replay = result.Replay;
            var input = replay.CreateInput(result);
            var playback = new LegacyMobaPlayback(input.Player);
            var frames = new List<LegacyMobaLiveFrame>();
            var build = replay.Rebuild(input, result, frames);
            int frame = 0;
            bool MoveNext()
            {
                try { return build.MoveNext(); }
                catch (Exception error)
                {
                    Debug.LogWarning($"Opening MOBA replay could not be rebuilt: {error.Message}");
                    frames.Clear();
                    return false;
                }
            }

            while (MoveNext())
            {
                if (mobaReplay == null)
                {
                    mobaReplay = new LegacyOpeningMobaSpectatorView(transform, funds.font, league, input,
                        playback, frames[0], CloseMobaReplay);
                    mobaReplay.Show(frames[0]);
                }
                yield return null;
            }

            if (frames.Count == 0)
            {
                mobaReplay?.Close();
                mobaReplay = null;
                mobaReplayCoroutine = null;
                yield break;
            }

            mobaReplay ??= new LegacyOpeningMobaSpectatorView(transform, funds.font, league, input,
                playback, frames[0], CloseMobaReplay);
            var cursor = new LegacyOpeningMobaReplayProgress(mobaReplay.ReplayParent, frames, index =>
            {
                mobaReplay.SeekReplay(frames, frame, index);
                frame = index;
            });
            mobaReplay.Show(frames[0]);
            float elapsed = 0f;
            while (true)
            {
                yield return null;
                if (playback.Paused || cursor.Dragging || frame == frames.Count - 1)
                {
                    elapsed = 0;
                    continue;
                }
                elapsed += Time.unscaledDeltaTime;
                if (elapsed >= playback.SecondsPerTick)
                {
                    elapsed -= playback.SecondsPerTick;
                    cursor.GoTo(frame + 1);
                }
            }
        }

        private void CloseMobaReplay()
        {
            if (mobaReplayCoroutine != null)
                StopCoroutine(mobaReplayCoroutine);
            mobaReplayCoroutine = null;
            mobaReplay?.Close();
            mobaReplay = null;
        }
    }

    internal sealed class LegacyOpeningMobaReplayProgress
    {
        private const int MinimumSeekTicks = 12;
        private readonly IReadOnlyList<LegacyMobaLiveFrame> frames;
        private readonly Action<int> show;
        private readonly Scrollbar bar;
        private readonly RectTransform fill;
        private readonly Text time;
        private int current;

        internal bool Dragging { get; private set; }

        internal LegacyOpeningMobaReplayProgress(Transform parent, IReadOnlyList<LegacyMobaLiveFrame> frames, Action<int> show)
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
            if (Math.Abs(index - current) <= MinimumSeekTicks)
                index = current;
            GoTo(index);
        }

        internal void GoTo(int index)
        {
            float value = index / (float)Mathf.Max(1, frames.Count - 1);
            bar.SetValueWithoutNotify(value);
            ShowPosition(index, value);
            if (index != current)
            {
                show(index);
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
