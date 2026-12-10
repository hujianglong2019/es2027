using System;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyLoginLoading : MonoBehaviour
    {
        [Serializable]
        private sealed class Tips
        {
            public string[] tips = Array.Empty<string>();
        }

        private RectTransform panel, process, spinner;
        private Text value;
        private float target;
        private float completionTime;
        private bool completing;
        private Action finished;

        internal static LegacyLoginLoading Show(Transform parent, Font font, Action onFinished = null, bool english = false)
        {
            var view = Instantiate(Resources.Load<GameObject>(LegacyStartupSequence.ResourcePath + "UILoginLoading"), parent);
            view.name = "UILoginLoading";
            var loading = view.AddComponent<LegacyLoginLoading>();
            loading.Initialize(font, onFinished, english);
            return loading;
        }

        private void Initialize(Font font, Action onFinished, bool english)
        {
            finished = onFinished;
            panel = (RectTransform)transform;
            process = (RectTransform)transform.Find("process");
            spinner = (RectTransform)transform.Find("bg");
            value = transform.Find("title").GetComponent<Text>();
            var tip = transform.Find("tip").GetComponent<Text>();
            tip.font = font ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var originalFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            value.font = originalFont;
            var catalog = Resources.Load<TextAsset>(LegacyStartupSequence.ResourcePath + (english ? "LoginTipsEnglish" : "LoginTipsChinese"));
            var tips = JsonUtility.FromJson<Tips>(catalog.text).tips;
            tip.text = tips[UnityEngine.Random.Range(0, tips.Length)];
            process.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 0);
            value.text = "0%";
        }

        internal void ReportProgress(float progress01)
        {
            if (float.IsNaN(progress01) || float.IsInfinity(progress01))
                return;
            target = Mathf.Max(target, Mathf.Clamp01(progress01));
        }

        internal void Complete()
        {
            if (completing)
                return;
            target = 1;
            completing = true;
            completionTime = 0;
        }

        internal void Cancel() => Close(invoke: false);

        private void Update()
        {
            float frameTime = Time.unscaledDeltaTime;
            // The source advances ten pixels and turns ten degrees per 60 Hz frame.
            spinner.Rotate(0, 0, -600 * frameTime);
            float fullWidth = panel.rect.width;
            if (fullWidth <= 0)
                return;
            bool alreadyFull = value.text == "100%";
            float width = Mathf.MoveTowards(process.rect.width, target * fullWidth, 600 * frameTime);
            process.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            value.text = Mathf.FloorToInt(100 * width / fullWidth + 0.0001f) + "%";

            if (completing)
            {
                completionTime += frameTime;
                if (completionTime >= 2 && width >= fullWidth && alreadyFull)
                    Close(invoke: true);
            }
        }

        private void Close(bool invoke)
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
            var callback = finished;
            finished = null;
            if (invoke)
                callback?.Invoke();
        }
    }
}
