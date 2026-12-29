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
        private Image book;
        private float pickerY;
        private Text knowledge;
        internal int HeroId { get; private set; }

        internal void Bind(LegacyOpeningMobaPickSelector owner, ScrollRect list)
        {
            selector = owner;
            pickerY = ((RectTransform)transform).anchoredPosition.y;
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
            {
                knowledge.gameObject.SetActive(false);
                book.gameObject.SetActive(false);
            }
            levelLabel.gameObject.SetActive(true);
            levelBackground.gameObject.SetActive(true);
            var rect = (RectTransform)transform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, pickerY);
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
                knowledge = LegacyOpeningCareerMenu.Instantiate("UI/Club/moba_pool_exp", transform, "Exp",
                    levelLabel.font).GetComponent<Text>();
                book = LegacyOpeningCareerMenu.Instantiate("UI/Club/moba_pool_book", transform, "Knowledge Book",
                    levelLabel.font).GetComponent<Image>();
                knowledge.resizeTextMinSize = 13;
                knowledge.resizeTextMaxSize = 16;
                knowledge.resizeTextForBestFit = true;
                knowledge.raycastTarget = book.raycastTarget = false;
                heroName.rectTransform.sizeDelta = new Vector2(116, 21);
                heroName.resizeTextMinSize = 11;
                heroName.resizeTextMaxSize = heroName.fontSize;
                heroName.resizeTextForBestFit = true;
            }
            var rect = (RectTransform)transform;
            rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, -85f);
            knowledge.text = amount.ToString(System.Globalization.CultureInfo.InvariantCulture);
            knowledge.gameObject.SetActive(true);
            book.gameObject.SetActive(true);
        }

        internal void ShowCategory(string role, Sprite sprite, string displayName)
        {
            Show(0, sprite, displayName, LegacyTitleGameSettings.Localize("类别", "Class"),
                new Color32(79, 85, 113, 255));
            category = role;
            levelLabel.gameObject.SetActive(false);
            levelBackground.gameObject.SetActive(false);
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
