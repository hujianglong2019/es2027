using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    [DefaultExecutionOrder(-200)]
    internal sealed class LegacyPlayerCareerDraftPlayback : MonoBehaviour
    {
        internal Action SwitchView, OpenHeroes;
        internal Action UpdateDetail;
        internal Func<bool> CanStep;
        private int stepFrame = -1;
        internal bool CaptureReturn()
        {
            if (!CanStep()) return false;
            ClearSelection();
            stepFrame = Time.frameCount;
            return true;
        }

        internal bool TakeReturn()
        {
            if (stepFrame != Time.frameCount) return false;
            stepFrame = -1;
            return true;
        }

        private Action next;
        private const int RoundSeconds = 3;
        private readonly Text[] timers = new Text[2];
        private AudioSource source;
        private AudioClip clock, ban, pick, click;
        private Text display;
        private float due;
        private float? pausedAt;
        private int seconds;

        private void Awake()
        {
            timers[0] = transform.Find("BlueTimer").GetComponentInChildren<Text>(true);
            timers[1] = transform.Find("RedTimer").GetComponentInChildren<Text>(true);
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            clock = Resources.Load<AudioClip>("PlayerCareer/Practice/clock_1");
            ban = Resources.Load<AudioClip>("PlayerCareer/Practice/ban_1");
            pick = Resources.Load<AudioClip>("PlayerCareer/Practice/pick_1");
            click = Resources.Load<AudioClip>("PlayerCareer/Practice/UI_通用确定");
        }

        private void Play(AudioClip clip)
        {
            if (clip != null && source.isActiveAndEnabled && LegacyTitleSettingsView.EffectVolume > 0)
                source.PlayOneShot(clip, LegacyTitleSettingsView.EffectVolume);
        }

        internal void PlayClick() => Play(click);
        internal void PlayDecision(bool isBan) => Play(isBan ? ban : pick);

        internal void Cancel()
        {
            next = null;
            pausedAt = null;
            if (display != null)
                display.transform.parent.gameObject.SetActive(false);
            display = null;
        }

        // The opening tutorial is already being skipped. A normal manual turn keeps
        // the clock visible but has no deadline and cannot pick on the player's behalf.
        internal void Schedule(Action turn, int side)
        {
            Cancel();
            next = turn;
            due = Time.unscaledTime + (side < 0 ? .12f : RoundSeconds);
            if (side < 0)
                return;
            display = timers[side];
            display.transform.parent.gameObject.SetActive(true);
            ShowSeconds(RoundSeconds);
        }

        private void ShowSeconds(int value)
        {
            seconds = value;
            display.text = value.ToString();
            Play(clock);
        }

        internal void ShowSynergy(bool visible)
        {
            if (display != null)
                display.transform.parent.gameObject.SetActive(!visible);
            if (visible)
                pausedAt ??= Time.unscaledTime;
            else if (pausedAt.HasValue)
            {
                due += Time.unscaledTime - pausedAt.Value;
                pausedAt = null;
            }
        }

        private void Update()
        {
            UpdateDetail?.Invoke();
            // Capture before Submit. The career view dispatches Return once, before it can
            // advance the duties screen that replaces this board on the same frame.
            if (Input.GetKeyDown(KeyCode.Return) && CaptureReturn())
                return;
            if (Input.GetKeyDown(KeyCode.A))
                SwitchView?.Invoke();
            else if (Input.GetKeyDown(KeyCode.Space))
            {
                // Space is also mapped to Submit. Do not click the last selected card after opening or confirming.
                ClearSelection();
                OpenHeroes?.Invoke();
            }
            if (next == null || pausedAt.HasValue)
                return;
            float left = due - Time.unscaledTime;
            if (left > 0)
            {
                if (display != null && Mathf.CeilToInt(left) < seconds)
                    ShowSeconds(Mathf.CeilToInt(left));
                return;
            }
            var turn = next;
            Cancel();
            turn();
        }

        private void ClearSelection()
        {
            var events = EventSystem.current;
            if (events != null && events.currentSelectedGameObject != null &&
                events.currentSelectedGameObject.transform.IsChildOf(transform))
                events.SetSelectedGameObject(null);
        }

        private void OnDisable()
        {
            Cancel();
            stepFrame = -1;
        }
    }
}
