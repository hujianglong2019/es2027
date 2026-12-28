using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningFpsRoundBackground
    {
        private readonly RawImage image;
        private readonly RenderTexture blurred;

        private LegacyOpeningFpsRoundBackground(Transform hud, RenderTexture blurred)
        {
            this.blurred = blurred;
            image = new GameObject("FPS Round Background", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.gameObject.layer = hud.gameObject.layer;
            var rect = image.rectTransform;
            rect.SetParent(hud, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            image.texture = blurred;
            image.raycastTarget = false;
        }

        internal static LegacyOpeningFpsRoundBackground Capture(Transform hud)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return null;
            var shader = Resources.Load<Shader>("UI/Club/fps_round_blur");
            if (shader == null || !shader.isSupported)
                return null;

            Canvas sourceCanvas = hud.GetComponentInParent<Canvas>().rootCanvas;
            int width = Mathf.Max(2, Mathf.RoundToInt(sourceCanvas.pixelRect.width));
            int height = Mathf.Max(2, Mathf.RoundToInt(sourceCanvas.pixelRect.height));
            var screen = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            screen.filterMode = FilterMode.Bilinear;
            var tint = new Material(shader);
            RenderTexture blurred = null;
            try
            {
                RenderHud(hud, sourceCanvas, screen);
                blurred = RenderTexture.GetTemporary(width / 2, height / 2, 0, screen.format);
                blurred.filterMode = FilterMode.Bilinear;
                LegacyOpeningClubBackdrop.Blur(screen, blurred, tint, 1.86f / 2, 2, 1f);
                var result = new LegacyOpeningFpsRoundBackground(hud, blurred);
                blurred = null;
                return result;
            }
            finally
            {
                if (blurred != null)
                    RenderTexture.ReleaseTemporary(blurred);
                RenderTexture.ReleaseTemporary(screen);
                Object.Destroy(tint);
            }
        }

        private static void RenderHud(Transform hud, Canvas source, RenderTexture screen)
        {
            var stage = new GameObject("FPS HUD Capture");
            var canvasObject = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            canvasObject.layer = hud.gameObject.layer;
            canvasObject.transform.SetParent(stage.transform, false);
            var renderCamera = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            renderCamera.transform.SetParent(stage.transform, false);
            renderCamera.enabled = false;
            renderCamera.clearFlags = CameraClearFlags.SolidColor;
            renderCamera.backgroundColor = new Color32(35, 35, 35, 255);
            renderCamera.cullingMask = 1 << hud.gameObject.layer;
            renderCamera.targetTexture = screen;
            var copyCanvas = canvasObject.GetComponent<Canvas>();
            copyCanvas.renderMode = RenderMode.ScreenSpaceCamera;
            copyCanvas.worldCamera = renderCamera;
            copyCanvas.scaleFactor = source.scaleFactor;
            copyCanvas.referencePixelsPerUnit = source.referencePixelsPerUnit;

            Transform parent = hud.parent;
            int sibling = hud.GetSiblingIndex();
            var active = RenderTexture.active;
            try
            {
                hud.SetParent(copyCanvas.transform, false);
                Canvas.ForceUpdateCanvases();
                renderCamera.Render();
            }
            finally
            {
                hud.SetParent(parent, false);
                hud.SetSiblingIndex(sibling);
                Canvas.ForceUpdateCanvases();
                renderCamera.targetTexture = null;
                RenderTexture.active = active;
                stage.SetActive(false);
                Object.Destroy(stage);
            }
        }

        internal void Dispose()
        {
            image.gameObject.SetActive(false);
            image.texture = null;
            Object.Destroy(image.gameObject);
            RenderTexture.ReleaseTemporary(blurred);
        }
    }
}
