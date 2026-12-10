using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyPlayerCareerRadar : MaskableGraphic
    {
        [SerializeField] private float rotation;
        private float[] distances;

        internal void Show(LegacyPlayerCareer.Role role)
        {
            distances = new float[role.baseAbility.Length];
            for (int index = 0; index < distances.Length; index++)
                distances[index] = Mathf.Sqrt(role.baseAbility[index] + role.addAbilityPerLevel[index] * role.level) / 10f;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            if (distances == null)
                return;
            mesh.AddVert(Vector2.zero, color, Vector2.zero);
            float radius = -rectTransform.pivot.x * Mathf.Min(rectTransform.rect.width, rectTransform.rect.height);
            for (int index = 0; index < distances.Length; index++)
            {
                float angle = (360f * index / distances.Length + rotation) * Mathf.Deg2Rad;
                mesh.AddVert(radius * distances[index] * new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), color, Vector2.zero);
                mesh.AddTriangle(0, index + 1, (index + 1) % distances.Length + 1);
            }
        }
    }
}
