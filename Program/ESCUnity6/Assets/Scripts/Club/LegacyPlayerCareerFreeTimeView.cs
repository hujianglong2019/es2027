using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Scene = ESportsClub.Club.LegacyPlayerCareer.FreeTimeLocation;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningBusinessView;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerFreeTimeView
    {
        private readonly RectTransform root, list;
        private readonly RawImage background;
        private readonly Text caption, dialogue;
        private readonly Button visit, nextLine, order, up;
        private readonly Button[] sites = new Button[8];
        private readonly Action openRoom, openCoach;
        private readonly Action<int> orderMeal;
        private LegacyPlayerCareer career;
        private Scene selected;
        private LegacyPlayerCareer.FreeTimeMeal menu;
        private int parent, line;

        internal LegacyPlayerCareerFreeTimeView(Transform owner, Font font, Action openRoom, Action openCoach, Action<int> orderMeal)
        {
            this.openRoom = openRoom;
            this.openCoach = openCoach;
            this.orderMeal = orderMeal;
            root = Rect("Career Free Time", owner, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(.03f, .048f, .06f);
            var art = Rect("Original Career Scene", root, new Vector2(.258f, .06f), new Vector2(.96f, .89f));
            var picture = Rect("Scene Artwork", art, Vector2.zero, Vector2.one);
            background = picture.gameObject.AddComponent<RawImage>();
            background.raycastTarget = false;
            picture.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            caption = Label("Free Time Location", root, font, "", 26, new Vector2(.260f, .888f), new Vector2(.69f, .975f), TextAnchor.MiddleLeft);
            AddButton("Exit Career Free Time", root, font, "返回日程", new Vector2(.835f, .906f), new Vector2(.96f, .96f), Hide);
            list = Rect("Free Time Sites", root, new Vector2(.035f, .115f), new Vector2(.227f, .88f));
            for (int i = 0; i < sites.Length; i++)
            {
                float y = 1 - i * .12f;
                sites[i] = AddButton("Free Time Site " + i, list, font, "", new Vector2(0, y - .1f), new Vector2(1, y), () => { });
            }
            up = AddButton("Back to Free Time Map", root, font, "上一级", new Vector2(.035f, .05f), new Vector2(.227f, .102f),
                () => OpenGroup(0));
            var paper = Rect("Free Time Interaction", root, new Vector2(.262f, .06f), new Vector2(.958f, .24f));
            paper.gameObject.AddComponent<Image>().color = new Color(.032f, .05f, .069f, .94f);
            dialogue = Label("Free Time Dialogue", paper, font, "", 22, new Vector2(.026f, .46f), new Vector2(.97f, .95f), TextAnchor.MiddleLeft);
            visit = AddButton("Enter Free Time Activity", paper, font, "", new Vector2(.60f, .10f), new Vector2(.96f, .43f), Visit);
            nextLine = AddButton("Advance Free Time Dialogue", paper, font, "继续", new Vector2(.78f, .10f), new Vector2(.96f, .43f), NextLine);
            order = AddButton("Order Career Lunch", paper, font, "", new Vector2(.56f, .10f), new Vector2(.96f, .43f), () => orderMeal((int)menu.kind));
            Hide();
        }

        internal void Show(LegacyPlayerCareer state)
        {
            career = state;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            OpenGroup(0);
        }

        internal void Hide() => root.gameObject.SetActive(false);

        internal bool TryBack()
        {
            if (!root.gameObject.activeInHierarchy)
                return false;
            Hide();
            return true;
        }

        private void OpenGroup(int category)
        {
            parent = category;
            up.gameObject.SetActive(parent != 0);
            selected = null;
            int slot = career.IsNoonFreeTime ? 1 : 2;
            var locations = LegacyPlayerCareer.FreeTime.locations.Where(scene => scene.parent == parent && scene.slots.Contains(slot)).ToArray();
            Scene defaultScene = locations.FirstOrDefault(scene => !string.IsNullOrEmpty(scene.image));
            foreach (var (button, index) in sites.Select((button, index) => (button, index)))
            {
                button.gameObject.SetActive(index < locations.Length);
                if (index >= locations.Length)
                    continue;
                var scene = locations[index];
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() =>
                {
                    if (string.IsNullOrEmpty(scene.image))
                        OpenGroup(scene.id);
                    else
                        Select(scene);
                });
                button.GetComponentInChildren<Text>().text = scene.label;
            }
            if (defaultScene != null)
                Select(defaultScene);
        }

        private void Select(Scene scene)
        {
            selected = scene;
            caption.text = $"{(career.IsNoonFreeTime ? "午间" : "晚间")}　{scene.label}";
            background.texture = Resources.Load<Texture2D>("PlayerCareer/FreeTime/" + scene.image);
            var fit = background.GetComponent<AspectRatioFitter>();
            fit.aspectRatio = background.texture == null ? 16f / 9f : (float)background.texture.width / background.texture.height;
            dialogue.text = "";
            line = -1;
            menu = LegacyPlayerCareer.FreeTime.meals.FirstOrDefault(item => item.scene == scene.id);
            visit.gameObject.SetActive(scene.id == 2 || menu != null);
            dialogue.transform.parent.gameObject.SetActive(visit.gameObject.activeSelf);
            visit.GetComponentInChildren<Text>().text = menu != null ? "与店员交谈" : career.IsNoonFreeTime ? "前往选手宿舍" : "拜访教练";
            order.gameObject.SetActive(false);
            nextLine.gameObject.SetActive(false);
        }

        private void Visit()
        {
            if (selected.id == 2)
            {
                if (career.IsNoonFreeTime)
                    openRoom();
                else
                    openCoach();
                return;
            }
            visit.gameObject.SetActive(false);
            NextLine();
        }

        private void NextLine()
        {
            line++;
            bool more = line < menu.greeting.Length;
            dialogue.text = more ? career.Substitute(menu.greeting[line]) : career.Money < LegacyPlayerCareer.MealPrice ? "现金不足" : "";
            nextLine.gameObject.SetActive(more);
            order.gameObject.SetActive(!more);
            order.interactable = career.Money >= LegacyPlayerCareer.MealPrice;
            order.GetComponentInChildren<Text>().text = $"{menu.label} · {LegacyPlayerCareer.MealPrice}G";
        }
    }
}
