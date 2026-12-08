using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningMobaPlot : MaskableGraphic
    {
        private static readonly Color32 BlueArea = new(57, 192, 207, 115);
        private static readonly Color32 RedArea = new(203, 48, 69, 115);
        private IReadOnlyList<Vector2> curve;
        private float[] radar;

        internal void SetCurve(IReadOnlyList<Vector2> points)
        {
            curve = points;
            SetVerticesDirty();
        }

        internal void SetRadar(float[] values)
        {
            radar = values;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (curve != null)
            {
                for (int i = 1; i < curve.Count; i++)
                {
                    var left = curve[i - 1];
                    var right = curve[i];
                    if (left.y * right.y < 0)
                    {
                        var midpoint = new Vector2(Mathf.Lerp(left.x, right.x, Mathf.Abs(left.y) / (Mathf.Abs(left.y) + Mathf.Abs(right.y))), 0);
                        Segment(mesh, left, midpoint);
                        Segment(mesh, midpoint, right);
                    }
                    else
                        Segment(mesh, left, right);
                }
            }
            if (radar == null)
                return;
            for (int i = 0; i < radar.Length; i++)
                Triangle(mesh, Vector2.zero, RadarPoint(i), RadarPoint((i + 1) % radar.Length), BlueArea);
        }

        private Vector2 RadarPoint(int index)
        {
            float angle = (0.25f + index / (float)radar.Length) * Mathf.PI * 2;
            float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) / 2;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * radar[index]);
        }

        private static void Segment(VertexHelper mesh, Vector2 left, Vector2 right)
        {
            var fill = left.y > 0 || right.y > 0 ? BlueArea : RedArea;
            Vector2 lowerLeft = new(left.x, 0), lowerRight = new(right.x, 0);
            Triangle(mesh, lowerLeft, left, right, fill);
            Triangle(mesh, lowerLeft, right, lowerRight, fill);
        }

        private static void Triangle(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Color32 fill)
        {
            int offset = mesh.currentVertCount;
            mesh.AddVert(a, fill, Vector2.zero);
            mesh.AddVert(b, fill, Vector2.zero);
            mesh.AddVert(c, fill, Vector2.zero);
            mesh.AddTriangle(offset, offset + 1, offset + 2);
        }
    }
}
