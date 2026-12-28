using UnityEngine;
using UnityEngine.EventSystems;

namespace ESportsClub.Club
{
    // A starter's portrait must still pass clicks to its row and wheel events to the pool.
    internal sealed class LegacyCareerHeroHover : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private LegacyPlayerCareerHeroCatalogView.HeroHint hint;
        private int hero;

        internal void Bind(LegacyPlayerCareerHeroCatalogView.HeroHint window, int id)
        {
            if (hero != id)
                hint?.Leave(transform);
            hint = window;
            hero = id;
        }

        public void OnPointerEnter(PointerEventData data)
        {
            if (!data.dragging)
                hint.Show((RectTransform)transform, hero);
        }

        public void OnPointerExit(PointerEventData data) => hint?.Leave(transform);
        private void OnDisable() => hint?.Leave(transform);
    }
}
