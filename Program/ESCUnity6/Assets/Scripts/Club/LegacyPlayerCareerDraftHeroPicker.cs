using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerDraftHeroPicker
    {
        private readonly RectTransform root, cards;
        private readonly Text heading;
        private readonly Transform selected, empty;
        private readonly Button confirm;
        private readonly ScrollRect scroll;
        private readonly Dictionary<int, (Button Button, GameObject Marker)> heroes = new();
        private readonly IReadOnlyDictionary<int, Sprite> art;
        private LegacyPlayerCareer career;
        private int choice;

        internal LegacyPlayerCareerDraftHeroPicker(Transform parent, Font font, IReadOnlyDictionary<int, Sprite> art,
            Action<int> lockHero)
        {
            this.art = art;
            root = (RectTransform)Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/hero_select"), parent, false).transform;
            root.name = "Original Player Career Manual Draft Heroes";
            var panel = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/Training/hero_select_panel"), root, false).transform;
            foreach (var text in root.GetComponentsInChildren<Text>(true))
                text.font = font;
            root.Find("Bg (1)/Title").GetComponent<Text>().text = "\u82f1\u96c4\u9009\u62e9";
            heading = panel.Find("Detail/Title").GetComponent<Text>();
            var controls = root.Find("Buttons");
            controls.Find("BtnDetail").gameObject.SetActive(false);
            confirm = Bind(controls.Find("BtnConfirm"), "Lock Player Career Draft Hero", () =>
            {
                if (career.CanLockPracticeHero(choice))
                    lockHero(choice);
            });
            confirm.GetComponentInChildren<Text>(true).text = "\u9501\u5b9a";
            Bind(controls.Find("BtnBackToTrainPlan"), "Cancel Player Career Manual Draft Hero", Hide)
                .GetComponentInChildren<Text>(true).text = "\u8fd4\u56de";

            var pool = panel.Find("Pool");
            scroll = pool.Find("Heros").GetComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            cards = scroll.content;
            var template = cards.Find("Item");
            template.gameObject.SetActive(false);
            var grid = cards.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            var fitter = cards.GetComponent<ContentSizeFitter>() ?? cards.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            pool.Find("Filter").gameObject.SetActive(false);
            pool.Find("Sort").gameObject.SetActive(false);
            var classes = LegacyPlayerCareerDraftRules.Original.champions.ToDictionary(hero => hero.id, hero => hero.characters);
            var filters = pool.Find("Buttons");
            var marker = filters.Find("Selected");
            foreach (var graphic in marker.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            string[] categoryNames = { "NONE", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
            for (int index = 0; index < categoryNames.Length; index++)
            {
                int category = index;
                var categoryButton = filters.Find(categoryNames[category]);
                Bind(categoryButton, $"Filter Player Career Manual Draft Role {category}", () =>
                {
                    marker.position = categoryButton.position;
                    foreach (var (id, entry) in heroes)
                        entry.Button.transform.parent.gameObject.SetActive(category == 0 || classes[id].Contains(category));
                    scroll.verticalNormalizedPosition = 1f;
                });
            }

            foreach (var hero in LegacyPlayerCareer.Training.heroes)
            {
                int id = hero.id;
                var card = Object.Instantiate(template, cards, false);
                var button = Bind(card.Find("Bg"), $"Select Player Career Manual Draft Hero {id}", () => Choose(id));
                card.Find("Icon").GetComponent<Image>().sprite = art[id];
                card.Find("Name").GetComponent<Text>().text = hero.name;
                card.Find("Level").gameObject.SetActive(false);
                card.Find("UnderstandCount").gameObject.SetActive(false);
                foreach (var graphic in card.GetComponentsInChildren<Graphic>(true))
                    graphic.raycastTarget = graphic == button.targetGraphic;
                heroes.Add(id, (button, card.Find("Lock").gameObject));
            }

            var slot = panel.Find("Detail/Scroll View/Viewport/Slots/Slot");
            empty = slot.Find("Lock");
            var originalSelected = slot.Find("Item");
            originalSelected.gameObject.SetActive(true);
            selected = Object.Instantiate(template, originalSelected, false);
            ((RectTransform)selected).anchoredPosition = Vector2.zero;
            selected.Find("Level").gameObject.SetActive(false);
            selected.Find("UnderstandCount").gameObject.SetActive(false);
            selected.Find("Lock").gameObject.SetActive(false);
            foreach (var graphic in selected.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
            Hide();
        }

        internal void Show(LegacyPlayerCareer state, string prompt)
        {
            career = state;
            heading.text = prompt;
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            Canvas.ForceUpdateCanvases();
            var grid = cards.GetComponent<GridLayoutGroup>();
            float width = scroll.viewport.rect.width - grid.padding.horizontal;
            grid.constraintCount = Mathf.Max(1, Mathf.FloorToInt((width + grid.spacing.x) / (grid.cellSize.x + grid.spacing.x)));
            foreach (var (id, entry) in heroes)
            {
                entry.Button.transform.parent.gameObject.SetActive(true);
                entry.Button.interactable = state.CanLockPracticeHero(id);
            }
            scroll.verticalNormalizedPosition = 1f;
            Choose(0);
        }

        internal void Hide() => root.gameObject.SetActive(false);

        private void Choose(int id)
        {
            choice = id;
            foreach (var (hero, entry) in heroes)
                entry.Marker.SetActive(hero == id || !entry.Button.interactable);
            selected.gameObject.SetActive(id != 0);
            empty.gameObject.SetActive(id == 0);
            confirm.interactable = career.CanLockPracticeHero(id);
            if (id != 0)
            {
                selected.Find("Icon").GetComponent<Image>().sprite = art[id];
                selected.Find("Name").GetComponent<Text>().text =
                    LegacyPlayerCareer.Training.heroes.Single(hero => hero.id == id).name;
            }
        }

        private static Button Bind(Transform target, string name, UnityEngine.Events.UnityAction action)
        {
            var button = target.GetComponent<Button>() ?? target.gameObject.AddComponent<Button>();
            button.targetGraphic ??= target.GetComponentInChildren<Graphic>(true);
            target.name = name;
            button.onClick.AddListener(action);
            return button;
        }
    }
}
