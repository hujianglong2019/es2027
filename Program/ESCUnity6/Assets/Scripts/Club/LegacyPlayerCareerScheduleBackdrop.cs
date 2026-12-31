using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // Blur only the location artwork. Capturing the previous screen would also capture visitors and actions.
    [RequireComponent(typeof(RawImage))]
    internal sealed class LegacyPlayerCareerScheduleBackdrop : MonoBehaviour
    {
        private Texture location;
        private RenderTexture blurred;
        private Material material;
        private RawImage image;

        internal void SetLocation(RawImage source)
        {
            location = source.texture;
            // The original venues are letterboxed inside the 16:9 files. Keep the full frame in
            // the scene, but use the illustrated centre behind the translucent status panel.
            image = GetComponent<RawImage>();
            image.uvRect = location != null && location.name is "arena" or "bar" or "barbecue" or "books" or
                "cinema" or "club" or "fastfood" or "gym" or "hotpot" or "netbar" or "noodles"
                ? new Rect(.33f, .33f, .34f, .34f) : source.uvRect;
            if (isActiveAndEnabled)
                Render();
        }

        private void OnEnable()
        {
            if (location != null)
                Render();
        }

        private void Render()
        {
            Release();
            image.texture = location;
            if (location == null)
                return;
            GetComponent<AspectRatioFitter>().aspectRatio = (float)location.width / location.height;
            if (Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                return;
            if (material == null)
                material = LegacyOpeningClubBackdrop.CreateMaterial("UI/Club/fps_round_blur");
            if (material == null)
                return;
            blurred = RenderTexture.GetTemporary(Mathf.Max(1, location.width / 4), Mathf.Max(1, location.height / 4),
                0, RenderTextureFormat.ARGB32);
            blurred.filterMode = FilterMode.Bilinear;
            blurred.wrapMode = TextureWrapMode.Clamp;
            LegacyOpeningClubBackdrop.Blur(location, blurred, material, .75f, 3, 1);
            image.texture = blurred;
        }

        private void Release()
        {
            if (blurred == null)
                return;
            image.texture = null;
            RenderTexture.ReleaseTemporary(blurred);
            blurred = null;
        }

        private void OnDisable() => Release();

        private void OnDestroy()
        {
            if (material != null)
                Destroy(material);
        }
    }
}
