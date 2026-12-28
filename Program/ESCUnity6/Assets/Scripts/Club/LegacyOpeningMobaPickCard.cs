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
        private GameObject selection;
        private bool draggingHero;
        private string category;
        private Text knowledge;
        internal int HeroId { get; private set; }

        internal void Bind(LegacyOpeningMobaPickSelector owner, ScrollRect list)
        {
            selector = owner;
            scroll = list;
            selection = transform.Find("select").gameObject;
            button.onClick.AddListener(() =>
            {
                if (category != null)
                    selector.SelectCategory(category);
                else
                    selector.SelectHero(HeroId);
            });
        }

        internal void Show(int heroId, Sprite sprite, string displayName, string levelName, Color32 levelColor)
        {
            if (knowledge != null)
                knowledge.gameObject.SetActive(false);
            category = null;
            HeroId = heroId;
            portrait.sprite = sprite;
            heroName.text = displayName;
            levelLabel.text = levelName;
            levelBackground.color = levelFrame.color = levelColor;
            gameObject.SetActive(true);
        }

        internal void ShowKnowledge(int amount)
        {
            if (knowledge == null)
            {
                // UIMemberHeroPool/Exp, below the taller preference card's mastery caption.
                knowledge = new GameObject("Exp", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                knowledge.rectTransform.SetParent(transform, false);
                knowledge.rectTransform.sizeDelta = new Vector2(110f, 22f);
                knowledge.rectTransform.anchoredPosition = new Vector2(0f, -89f);
                knowledge.font = levelLabel.font;
                knowledge.fontSize = 16;
                knowledge.alignment = TextAnchor.MiddleCenter;
                knowledge.color = new Color32(130, 186, 88, 255);
                knowledge.raycastTarget = false;
            }
            knowledge.text = $"{amount}/1000";
            knowledge.gameObject.SetActive(true);
        }

        internal void ShowCategory(string role, Sprite sprite, string displayName)
        {
            Show(0, sprite, displayName, LegacyTitleGameSettings.Localize("类别", "Class"),
                new Color32(79, 85, 113, 255));
            category = role;
        }

        internal void MarkPicked(bool picked)
        {
            portrait.color = new Color32(255, 255, 255, picked ? (byte)30 : (byte)255);
            portrait.raycastTarget = !picked;
        }

        internal void MarkInspected(int hero, string role) =>
            selection.SetActive(hero != 0 ? HeroId == hero : role != null && category == role);

        public void OnInitializePotentialDrag(PointerEventData eventData) => scroll.OnInitializePotentialDrag(eventData);

        public void OnBeginDrag(PointerEventData eventData)
        {
            draggingHero = category == null && eventData.button == PointerEventData.InputButton.Left &&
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
