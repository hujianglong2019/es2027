using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaPickCard : MonoBehaviour, IInitializePotentialDragHandler,
        IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [SerializeField] private Button button;
        [SerializeField] private Image portrait, levelBackground, levelFrame;
        [SerializeField] private Text heroName, levelLabel;

        private LegacyOpeningMobaPickSelector selector;
        private ScrollRect scroll;
        private bool draggingHero;
        internal int HeroId { get; private set; }

        internal void Bind(LegacyOpeningMobaPickSelector owner, ScrollRect list)
        {
            selector = owner;
            scroll = list;
            button.onClick.AddListener(() => selector.SelectHero(HeroId));
        }

        internal void Show(int heroId, Sprite sprite, string displayName, string levelName, Color32 levelColor)
        {
            HeroId = heroId;
            portrait.sprite = sprite;
            heroName.text = displayName;
            levelLabel.text = levelName;
            levelBackground.color = levelFrame.color = levelColor;
            gameObject.SetActive(true);
        }

        internal void MarkPicked(bool picked)
        {
            portrait.color = new Color32(255, 255, 255, picked ? (byte)30 : (byte)255);
            portrait.raycastTarget = !picked;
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
