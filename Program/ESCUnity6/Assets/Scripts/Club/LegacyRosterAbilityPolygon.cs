using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyRosterAbilityPolygon : MaskableGraphic
    {
        [SerializeField] private float rotation;
        private IReadOnlyList<float> abilities;

        internal void BindOriginal(Transform target, IReadOnlyList<float> values)
        {
            var polygon = target.gameObject.AddComponent<LegacyRosterAbilityPolygon>();
            polygon.rotation = rotation;
            polygon.color = color;
            polygon.raycastTarget = false;
            polygon.Show(values);
        }

        internal void Show(IReadOnlyList<float> values)
        {
            abilities = values;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (abilities == null || abilities.Count < 3)
                return;

            var rect = rectTransform.rect;
            float radius = -rectTransform.pivot.x * Mathf.Min(rect.width, rect.height);
            mesh.AddVert(Vector3.zero, color, Vector2.zero);
            for (int i = 0; i < abilities.Count; i++)
            {
                float angle = (rotation + i * (360f / abilities.Count)) * Mathf.Deg2Rad;
                var vertex = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * abilities[i] / 100f);
                mesh.AddVert(vertex, color, Vector2.zero);
                mesh.AddTriangle(0, (i + 1) % abilities.Count + 1, i + 1);
            }
        }
    }
}
