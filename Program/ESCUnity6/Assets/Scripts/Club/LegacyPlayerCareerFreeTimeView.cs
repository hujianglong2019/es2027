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
        private readonly RectTransform root, list, paper, phone;
        private readonly RawImage background;
        private readonly Text caption, dialogue, profile, post;
        private readonly Button visit, nextLine, order, up, exit, encounter, shop, bag, plans;
        private readonly LegacyPlayerCareerFoodView foodView;
        private readonly LegacyPlayerCareerTrainingShopView trainingShop;
        private readonly Button[] answers = new Button[5];
        private readonly Button[] visitors = new Button[4];
        private readonly Button[] sites = new Button[8];
        private readonly Action openRoom, openCoach;
        private readonly Action<int> orderMeal;
        private readonly Action<int, bool> startOuting;
        private readonly Action<int> advanceOuting;
        private Action<int, int> startNpc;
        private LegacyPlayerCareer career;
        private Scene selected;
        private LegacyPlayerCareer.FreeTimeMeal menu;
        private int parent, line;

        internal LegacyPlayerCareerFreeTimeView(Transform owner, Font font, Action openRoom, Action openCoach,
            Action<int> orderMeal, Action<int, bool> startOuting, Action<int> advanceOuting)
        {
            this.openRoom = openRoom;
            this.openCoach = openCoach;
            this.orderMeal = orderMeal;
            this.startOuting = startOuting;
            this.advanceOuting = advanceOuting;
            root = Rect("Career Free Time", owner, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(.03f, .048f, .06f);
            var art = Rect("Original Career Scene", root, new Vector2(.258f, .06f), new Vector2(.96f, .89f));
            var picture = Rect("Scene Artwork", art, Vector2.zero, Vector2.one);
            background = picture.gameObject.AddComponent<RawImage>();
            background.raycastTarget = false;
            picture.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            caption = Label("Free Time Location", root, font, "", 26, new Vector2(.260f, .888f), new Vector2(.69f, .975f), TextAnchor.MiddleLeft);
            exit = AddButton("Exit Career Free Time", root, font, "返回日程", new Vector2(.835f, .906f), new Vector2(.96f, .96f), Hide);
            bag = AddButton("Open Career Food Bag", root, font, "背包", new Vector2(.038f, .91f), new Vector2(.22f, .968f),
                () => foodView.Show(career));
            profile = Label("Career Outing Status", root, font, "", 18, new Vector2(.526f, .89f), new Vector2(.822f, .97f), TextAnchor.MiddleRight);
            list = Rect("Free Time Sites", root, new Vector2(.035f, .115f), new Vector2(.227f, .88f));
            for (int i = 0; i < sites.Length; i++)
            {
                float y = 1 - i * .12f;
                sites[i] = AddButton("Free Time Site " + i, list, font, "", new Vector2(0, y - .1f), new Vector2(1, y), () => { });
            }
            up = AddButton("Back to Free Time Map", root, font, "上一级", new Vector2(.035f, .05f), new Vector2(.227f, .102f),
                () => OpenGroup(0));
            paper = Rect("Free Time Interaction", root, new Vector2(.262f, .06f), new Vector2(.958f, .24f));
            paper.gameObject.AddComponent<Image>().color = new Color(.032f, .05f, .069f, .94f);
            dialogue = Label("Free Time Dialogue", paper, font, "", 22, new Vector2(.026f, .46f), new Vector2(.97f, .95f), TextAnchor.MiddleLeft);
            visit = AddButton("Enter Free Time Activity", paper, font, "", new Vector2(.64f, .10f), new Vector2(.96f, .43f), Visit);
            encounter = AddButton("Enter Free Time Encounter", paper, font, "附近见闻", new Vector2(.31f, .10f), new Vector2(.61f, .43f),
                () => startOuting(selected.id, true));
            nextLine = AddButton("Advance Free Time Dialogue", paper, font, "继续", new Vector2(.78f, .10f), new Vector2(.96f, .43f), () =>
            {
                if (career.InOuting || career.InNpcDialogue)
                    advanceOuting(0);
                else
                    NextLine();
            });
            order = AddButton("Order Career Lunch", paper, font, "", new Vector2(.56f, .10f), new Vector2(.96f, .43f), () => orderMeal((int)menu.kind));
            shop = AddButton("Open Career Restaurant Shop", paper, font, "购买特制商品", new Vector2(.06f, .10f), new Vector2(.52f, .43f),
                () => foodView.Show(career, selected.id));
            plans = AddButton("Open Career Training Merchant", root, font, "神秘人", new Vector2(.29f, .28f), new Vector2(.48f, .35f),
                () =>
                {
                    if (career.TrainingShopAt(selected.id) is { } merchant)
                        trainingShop.Show(career, merchant);
                });
            for (int index = 0; index < answers.Length; index++)
            {
                int choice = index;
                float left = .04f + .47f * index;
                answers[index] = AddButton("Career Outing Choice " + index, paper, font, "", new Vector2(left, .08f),
                    new Vector2(left + .45f, .42f), () => advanceOuting(choice));
            }
            for (int index = 0; index < visitors.Length; index++)
            {
                float left = .27f + index * .17f;
                visitors[index] = AddButton($"Talk to Career NPC {index}", root, font, "",
                    new Vector2(left, .76f), new Vector2(left + .158f, .826f), () => { });
            }
            phone = Rect("Career Outing Social Post", root, new Vector2(.43f, .29f), new Vector2(.79f, .73f));
            phone.gameObject.AddComponent<Image>().color = new Color(.032f, .05f, .069f, .96f);
            Label("Career Outing Social Title", phone, font, "社交动态", 25, new Vector2(.06f, .76f), new Vector2(.94f, .95f), TextAnchor.MiddleLeft);
            post = Label("Career Outing Social Copy", phone, font, "", 22, new Vector2(.06f, .10f), new Vector2(.94f, .72f), TextAnchor.UpperLeft);
            foodView = new LegacyPlayerCareerFoodView(root, font, RefreshProfile);
            trainingShop = new LegacyPlayerCareerTrainingShopView(root, font, RefreshProfile);
            Hide();
        }

        internal void BindNpcVisits(Action<int, int> start) => startNpc = start;

        internal void Show(LegacyPlayerCareer state)
        {
            career = state;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            list.gameObject.SetActive(true);
            exit.gameObject.SetActive(true);
            bag.gameObject.SetActive(career.CanOpenFoodBag);
            OpenGroup(0);
        }

        internal void ShowOuting(LegacyPlayerCareer state, LegacyPlayerCareer.OutingNode node)
        {
            career = state;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            var scene = LegacyPlayerCareer.FreeTime.locations.Single(site => site.id == node.Site);
            Select(scene);
            list.gameObject.SetActive(false);
            up.gameObject.SetActive(false);
            exit.gameObject.SetActive(false);
            bag.gameObject.SetActive(false);
            foodView.Hide();
            trainingShop.Hide();
            background.color = state.OutingBlackout ? Color.black : Color.white;
            paper.gameObject.SetActive(true);
            dialogue.text = career.OutingCopy(node);
            SetChoices(node.choices, career.OutingCopy);
            phone.gameObject.SetActive(state.OutingPhone);
            if (state.OutingPhone)
                post.text = career.OutingCopy(career.OutingPost);
        }

        internal void ShowNpc(LegacyPlayerCareer state)
        {
            career = state;
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Select(LegacyPlayerCareer.FreeTime.locations.Single(scene => scene.id == career.NpcDialogueScene));
            list.gameObject.SetActive(false);
            up.gameObject.SetActive(false);
            exit.gameObject.SetActive(false);
            bag.gameObject.SetActive(false);
            background.color = career.NpcDialogueBlackout ? Color.black : Color.white;
            paper.gameObject.SetActive(true);
            var node = career.ActiveNpcLine;
            string speaker = node.speaker == 0 ? "" : career.NpcName(node.speaker);
            dialogue.text = (speaker.Length == 0 ? "" : speaker + "　") + career.NpcLineCopy(node.text);
            SetChoices(node.choices, career.NpcLineCopy);
            phone.gameObject.SetActive(career.NpcDialoguePhone);
            if (career.NpcDialoguePhone)
                post.text = string.Join("\n", career.CareerSocialHistory.Take(3).Select(career.CareerSocialCopy));
        }

        private void SetChoices(string[] options, Func<string, string> copy)
        {
            int count = options?.Length ?? 0;
            nextLine.gameObject.SetActive(count == 0);
            for (int index = 0; index < answers.Length; index++)
            {
                var button = answers[index];
                button.gameObject.SetActive(index < count);
                if (index >= count)
                    continue;
                float width = .94f / Math.Max(count, 2);
                var rect = (RectTransform)button.transform;
                rect.anchorMin = new Vector2(.04f + index * width, .08f);
                rect.anchorMax = new Vector2(.02f + (index + 1) * width, .42f);
                button.GetComponentInChildren<Text>().text = copy(options[index]);
            }
        }

        internal void ReturnToLocation(LegacyPlayerCareer state)
        {
            var scene = selected;
            Show(state);
            if (scene == null)
                return;
            OpenGroup(scene.parent);
            Select(scene);
        }

        internal void Hide()
        {
            foodView.Hide();
            trainingShop.Hide();
            root.gameObject.SetActive(false);
        }

        internal bool TryBack()
        {
            if (!root.gameObject.activeInHierarchy || career.InOuting || career.InNpcDialogue)
                return false;
            if (!trainingShop.TryClose() && !foodView.TryClose())
                Hide();
            return true;
        }

        private void OpenGroup(int category)
        {
            parent = category;
            up.gameObject.SetActive(parent != 0);
            selected = null;
            int slot = career.IsNoonFreeTime ? 1 : 2;
            var locations = LegacyPlayerCareer.FreeTime.locations.Where(scene => scene.parent == parent &&
                (scene.slots.Contains(slot) || startNpc != null && career.NpcsAt(scene.id).Any())).ToArray();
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
            caption.text = $"{(career.IsNoonFreeTime || career.InOuting && !career.InEveningOuting ? "午间" : "晚间")}　{scene.label}";
            string image = scene.image.StartsWith("PlayerCareer/", StringComparison.Ordinal)
                ? scene.image : "PlayerCareer/FreeTime/" + scene.image;
            background.texture = Resources.Load<Texture2D>(image);
            background.color = Color.white;
            var fit = background.GetComponent<AspectRatioFitter>();
            fit.aspectRatio = background.texture == null ? 16f / 9f : (float)background.texture.width / background.texture.height;
            dialogue.text = "";
            line = -1;
            menu = LegacyPlayerCareer.FreeTime.meals.FirstOrDefault(item => item.scene == scene.id);
            bool inDialogue = career.InOuting || career.InNpcDialogue;
            var merchant = inDialogue ? null : career.TrainingShopAt(scene.id);
            plans.gameObject.SetActive(merchant != null);
            if (merchant != null)
                plans.GetComponentInChildren<Text>().text = merchant.merchant;
            visit.gameObject.SetActive(!inDialogue && (scene.id == 5 && career.IsNoonFreeTime ||
                scene.id == 2 && (career.IsNoonFreeTime || career.CanVisitEveningCoach) ||
                menu != null || career.CanStartOuting(scene.id, false)));
            encounter.gameObject.SetActive(!inDialogue && career.CanStartOuting(scene.id, true));
            paper.gameObject.SetActive(visit.gameObject.activeSelf || encounter.gameObject.activeSelf);
            visit.GetComponentInChildren<Text>().text = menu != null ? "与店员交谈" :
                scene.id is not (2 or 5) ? scene.id == 1 ? "推广合作" : career.IsNoonFreeTime ? "开始活动" : "与店员交谈" :
                career.IsNoonFreeTime ? "前往选手宿舍" : "拜访教练";
            order.gameObject.SetActive(false);
            shop.gameObject.SetActive(false);
            nextLine.gameObject.SetActive(false);
            phone.gameObject.SetActive(false);
            foreach (var answer in answers)
                answer.gameObject.SetActive(false);
            var npcs = inDialogue || startNpc == null ? Array.Empty<LegacyPlayerCareer.NpcActor>() : career.NpcsAt(scene.id).ToArray();
            for (int index = 0; index < visitors.Length; index++)
            {
                var button = visitors[index];
                button.gameObject.SetActive(index < npcs.Length);
                if (index >= npcs.Length)
                    continue;
                var npc = npcs[index];
                button.GetComponentInChildren<Text>().text = npc.name;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => startNpc(scene.id, npc.id));
            }
            RefreshProfile();
        }

        private void Visit()
        {
            if (selected.id is 2 or 5)
            {
                if (career.IsNoonFreeTime)
                    openRoom();
                else
                    openCoach();
                return;
            }
            if (menu == null)
            {
                startOuting(selected.id, false);
                return;
            }
            visit.gameObject.SetActive(false);
            NextLine();
        }

        private void NextLine()
        {
            line++;
            bool more = line < menu.greeting.Length;
            dialogue.text = more ? career.Substitute(menu.greeting[line]) : "要怎么做呢？";
            nextLine.gameObject.SetActive(more);
            order.gameObject.SetActive(!more);
            shop.gameObject.SetActive(!more && career.CanOpenRestaurant(menu.scene));
            order.interactable = career.Money >= LegacyPlayerCareer.MealPrice;
            order.GetComponentInChildren<Text>().text = $"{menu.label} · {LegacyPlayerCareer.MealPrice}G";
        }

        private void RefreshProfile()
        {
            profile.text = $"资金 {career.Money}G　粉丝 {career.CareerFans}\n德 {career.OutingTrait(0)}　智 {career.OutingTrait(1)}　体 {career.OutingTrait(2)}　美 {career.OutingTrait(3)}　劳 {career.OutingTrait(4)}";
            if (order.gameObject.activeSelf)
                order.interactable = career.Money >= LegacyPlayerCareer.MealPrice;
            if (menu != null && line >= menu.greeting.Length)
                shop.gameObject.SetActive(career.CanOpenRestaurant(menu.scene));
        }
    }
}
