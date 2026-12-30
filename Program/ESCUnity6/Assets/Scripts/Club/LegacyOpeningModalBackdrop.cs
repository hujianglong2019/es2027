using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // Modal UIs in the original stack freeze and filter everything beneath them, including the HUD.
    [DisallowMultipleComponent]
    internal sealed class LegacyOpeningModalBackdrop : MonoBehaviour
    {
        private CanvasGroup group;
        private RawImage sheet;
        private Material blur;
        private RenderTexture frozen;
        private float savedAlpha;
        private bool waiting;

        internal static void Show(Transform panel, float brightness, float fadeIn = 0f) =>
            BeginCapture(panel, brightness, fadeIn, 2, .75f, 3);

        // MobaWarChess applies the same FastBlur to the stage and HUD before opening the top canvas.
        internal static void ShowChess(Transform panel) => BeginCapture(panel, 1f, 0f, 1, 1.86f / 2, 2);

        private static void BeginCapture(Transform panel, float brightness, float fadeIn,
            int downsample, float radius, int iterations)
        {
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null ||
                !panel.gameObject.activeInHierarchy)
                return;
            if (!panel.TryGetComponent<LegacyOpeningModalBackdrop>(out var backdrop))
                backdrop = panel.gameObject.AddComponent<LegacyOpeningModalBackdrop>();
            if (backdrop.waiting || backdrop.frozen != null)
                return;
            backdrop.StartCoroutine(backdrop.Capture(brightness, fadeIn, downsample, radius, iterations));
        }

        private IEnumerator Capture(float brightness, float fadeIn, int downsample, float radius, int iterations)
        {
            if (blur == null)
                blur = LegacyOpeningClubBackdrop.CreateMaterial("UI/Club/fps_round_blur");
            if (blur == null)
                yield break;
            if (!TryGetComponent(out group))
                group = gameObject.AddComponent<CanvasGroup>();
            savedAlpha = group.alpha;
            group.alpha = 0;
            waiting = true;
            yield return new WaitForEndOfFrame();
            RestorePanel();

            var frame = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
            try
            {
                ScreenCapture.CaptureScreenshotIntoRenderTexture(frame);
                frozen = RenderTexture.GetTemporary(Mathf.Max(1, frame.width >> downsample),
                    Mathf.Max(1, frame.height >> downsample), 0, frame.format);
                frozen.filterMode = FilterMode.Bilinear;
                LegacyOpeningClubBackdrop.Blur(frame, frozen, blur, radius, iterations, brightness);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(frame);
            }

            if (sheet == null)
            {
                sheet = new GameObject("Modal Background", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                sheet.transform.SetParent(transform.parent, false);
                sheet.rectTransform.anchorMin = Vector2.zero;
                sheet.rectTransform.anchorMax = Vector2.one;
                sheet.rectTransform.offsetMin = sheet.rectTransform.offsetMax = Vector2.zero;
            }
            sheet.transform.SetAsLastSibling();
            sheet.transform.SetSiblingIndex(transform.GetSiblingIndex());
            sheet.texture = frozen;
            // CaptureScreenshotIntoRenderTexture writes the top row first on Direct3D.
            sheet.uvRect = SystemInfo.graphicsUVStartsAtTop ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1);
            sheet.gameObject.SetActive(true);

            if (fadeIn > 0f)
            {
                // Keep the original opacity when closing or changing pages before the fade finishes.
                waiting = true;
                for (float time = 0; time < fadeIn; time += Time.unscaledDeltaTime)
                {
                    float remaining = 1f - time / fadeIn;
                    group.alpha = savedAlpha * (1f - remaining * remaining);
                    yield return null;
                }
                RestorePanel();
            }
        }

        private void RestorePanel()
        {
            if (waiting && group != null)
                group.alpha = savedAlpha;
            waiting = false;
        }

        private void OnDisable()
        {
            StopAllCoroutines();
            RestorePanel();
            if (sheet != null)
            {
                sheet.gameObject.SetActive(false);
                sheet.texture = null;
            }
            if (frozen != null)
            {
                RenderTexture.ReleaseTemporary(frozen);
                frozen = null;
            }
        }

        private void OnDestroy()
        {
            if (sheet != null)
                Destroy(sheet.gameObject);
            if (blur != null)
                Destroy(blur);
        }
    }
}
