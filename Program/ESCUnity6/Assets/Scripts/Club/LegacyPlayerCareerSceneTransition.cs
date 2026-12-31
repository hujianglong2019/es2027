using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // UICareerScreenEffect closes the previous scene and then fades in the new one.
    // The career backdrops are stills, so the closing circle can reuse the old texture.
    internal sealed class LegacyPlayerCareerSceneTransition : RawImage
    {
        private const float Duration = .5f;
        private float remaining;
        private Rect frame;
        internal bool Playing => remaining > 0;
        internal bool Closing => remaining > Duration;

        internal void Play(Texture previous, Rect previousFrame)
        {
            raycastTarget = false;
            texture = previous;
            frame = previousFrame;
            remaining = previous != null ? Duration * 2 : Duration;
            color = Color.black;
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            SetVerticesDirty();
        }

        internal void Tick(float delta)
        {
            remaining -= Mathf.Min(delta, .1f);
            if (!Playing)
            {
                Stop();
                return;
            }
            if (!Closing)
            {
                texture = null;
                color = new Color(0, 0, 0, remaining / Duration);
            }
            SetVerticesDirty();
        }

        internal void Stop()
        {
            remaining = 0;
            texture = null;
            gameObject.SetActive(false);
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            base.OnPopulateMesh(mesh);
            if (!Closing || texture == null)
                return;

            // The original material measures the radius in screen heights. Two soft
            // edges around its midpoint approximate the falloff without a GPU readback.
            var rect = GetPixelAdjustedRect();
            float radius = remaining / Duration - 1;
            const int segments = 128;
            int center = mesh.currentVertCount;
            AddPoint(Vector2.zero, 1);
            for (int i = 0; i < segments; i++)
            {
                float angle = 2 * Mathf.PI * i / segments;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * rect.height;
                AddPoint(direction * Mathf.Max(0, radius - .02f), 1);
                AddPoint(direction * radius, .5f);
                AddPoint(direction * (radius + .02f), 0);
            }
            for (int i = 0; i < segments; i++)
            {
                int a = center + 1 + i * 3;
                int b = center + 1 + (i + 1) % segments * 3;
                mesh.AddTriangle(center, b, a);
                for (int edge = 0; edge < 2; edge++)
                {
                    mesh.AddTriangle(a + edge, b + edge, b + edge + 1);
                    mesh.AddTriangle(a + edge, b + edge + 1, a + edge + 1);
                }
            }

            void AddPoint(Vector2 offset, float opacity)
            {
                var uv = frame.center + new Vector2(offset.x * frame.width / rect.width, offset.y * frame.height / rect.height);
                mesh.AddVert(rect.center + offset, new Color(1, 1, 1, opacity), uv);
            }
        }
    }
}
