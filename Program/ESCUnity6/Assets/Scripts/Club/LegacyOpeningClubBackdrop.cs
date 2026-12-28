using UnityEngine;

namespace ESportsClub.Club
{
    // Original UIManager CanvasBottom processes the facility camera before drawing GameMain.
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    internal sealed class LegacyOpeningClubBackdrop : MonoBehaviour
    {
        internal bool BlurBackground { get; set; }
        private Material blur, antialiasing;

        private void OnEnable()
        {
            if (blur == null)
                blur = CreateMaterial("UI/Club/fps_round_blur");
            if (antialiasing == null)
                antialiasing = CreateMaterial("UI/Club/club_aa");
        }

        internal static Material CreateMaterial(string resource)
        {
            var shader = Resources.Load<Shader>(resource);
            return shader == null || !shader.isSupported ? null :
                new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        private void OnDestroy()
        {
            if (blur != null)
                Destroy(blur);
            if (antialiasing != null)
                Destroy(antialiasing);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            // The authored camera uses Antialiasing mode 5 (SSAA). A downsampled blur already filters edges.
            if (!BlurBackground || blur == null)
            {
                if (antialiasing == null)
                    Graphics.Blit(source, destination);
                else
                    Graphics.Blit(source, destination, antialiasing);
                return;
            }
            var target = RenderTexture.GetTemporary(Mathf.Max(1, source.width >> 2),
                Mathf.Max(1, source.height >> 2), 0, source.format);
            target.filterMode = FilterMode.Bilinear;
            try
            {
                Blur(source, target, blur, 2.2f / 4, 3, .9f);
                Graphics.Blit(target, destination);
            }
            finally
            {
                RenderTexture.ReleaseTemporary(target);
            }
        }

        internal static void Blur(RenderTexture source, RenderTexture target, Material material,
            float radiusStep, int passes, float brightness)
        {
            var vertical = RenderTexture.GetTemporary(target.width, target.height, 0, target.format);
            vertical.filterMode = FilterMode.Bilinear;
            var active = RenderTexture.active;
            try
            {
                material.SetFloat("_ParameterBlack", brightness);
                Graphics.Blit(source, target, material, 0);
                for (int iteration = 0; iteration < passes; iteration++)
                {
                    float radius = radiusStep + iteration;
                    material.SetVector("_Parameter", new Vector4(radius, -radius, 0, 0));
                    Graphics.Blit(target, vertical, material, 1);
                    Graphics.Blit(vertical, target, material, 2);
                }
            }
            finally
            {
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(vertical);
            }
        }
    }
}
