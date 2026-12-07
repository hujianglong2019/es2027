using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaBanCard : MonoBehaviour, IInitializePotentialDragHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Image portrait;
        [SerializeField] private Text heroName;
        [SerializeField] private GameObject highlight;

        private LegacyOpeningMobaBanSelector selector;
        private ScrollRect scroll;
        private bool draggingHero;
        internal int HeroId { get; private set; }

        internal void Bind(LegacyOpeningMobaBanSelector owner, ScrollRect list)
        {
            selector = owner;
            scroll = list;
            button.onClick.AddListener(() => selector.SelectHero(HeroId));
        }

        internal void Show(int heroId, Sprite sprite, string displayName)
        {
            HeroId = heroId;
            portrait.sprite = sprite;
            heroName.text = displayName;
            gameObject.SetActive(true);
        }

        internal void SetMarks(bool selected, bool banned)
        {
            highlight.SetActive(selected);
            portrait.color = new Color32(255, 255, 255, banned ? (byte)30 : (byte)255);
            portrait.raycastTarget = !banned;
        }

        public void OnInitializePotentialDrag(PointerEventData eventData) => scroll.OnInitializePotentialDrag(eventData);

        public void OnBeginDrag(PointerEventData eventData)
        {
            draggingHero = eventData.button == PointerEventData.InputButton.Left &&
                eventData.pointerPressRaycast.gameObject == portrait.gameObject &&
                selector.BeginHeroDrag(HeroId, portrait.sprite, eventData);
            if (!draggingHero)
                scroll.OnBeginDrag(eventData);
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (draggingHero)
                selector.MoveHeroDrag(eventData);
            else
                scroll.OnDrag(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (draggingHero)
                selector.EndHeroDrag(eventData);
            else
                scroll.OnEndDrag(eventData);
            draggingHero = false;
        }

        private void OnDisable()
        {
            if (draggingHero)
                selector.CancelHeroDrag();
            draggingHero = false;
        }
    }
}
