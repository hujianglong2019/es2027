using UnityEngine;

namespace ESportsClub.Club
{
    // Original UIManager CanvasBottom processes the facility camera before drawing GameMain.
    [DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    internal sealed class LegacyOpeningClubBackdrop : MonoBehaviour
    {
        private Material blur;

        private void OnEnable()
        {
            if (blur != null)
                return;
            var shader = Resources.Load<Shader>("UI/Club/fps_round_blur");
            if (shader == null || !shader.isSupported)
            {
                enabled = false;
                return;
            }
            blur = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }

        private void OnDestroy()
        {
            if (blur != null)
                Destroy(blur);
        }

        private void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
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
