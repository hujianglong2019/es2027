using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using Scene = ESportsClub.Club.LegacyPlayerCareer.FreeTimeLocation;
using static ESportsClub.Club.LegacyOpeningScheduleView;
using static ESportsClub.Club.LegacyOpeningBusinessView;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareerFreeTimeView
    {
        private readonly System.Action refreshCaptions;
        private readonly RectTransform root, paper;
        private readonly Font phoneFont;
        private readonly Transform matchCard;
        private RectTransform scoutLayer;
        private LegacyPlayerCareerCoachRosterView scout;
        private LegacyPlayerCareerSocialView phone;
        private readonly Button social;
        private LegacyPlayerCareerHeroCatalogView catalog;
        private LegacyPlayerCareerRelationResult relationshipResult;
        private readonly Text socialTitle, socialLevel;
        private readonly RawImage background;
        private readonly Text caption, dialogue;
        private readonly Button dormBed, dormComputer, visit, nextLine, order, up, exit, encounter, shop, plans;
        private readonly LegacyPlayerCareerFoodView foodView;
        private readonly LegacyPlayerCareerTrainingShopView trainingShop;
        private readonly Button[] answers = new Button[5];
        private readonly Dictionary<int, LegacyPlayerCareerMapSite> mapSites = new();
        private readonly Action openCoach;
        private readonly Action<int> orderMeal;
        private readonly Action<int, bool> startOuting;
        private readonly Action<int> advanceOuting;
        private Action<int, int> startNpc;
        private LegacyPlayerCareer career;
        private Scene selected;
        private LegacyPlayerCareer.FreeTimeMeal menu;
        private int parent, line;
        private bool browsingMap;

        internal LegacyPlayerCareerFreeTimeView(Transform owner, Font font, string directory, Action openCoach,
            Action<int> orderMeal, Action<int, bool> startOuting, Action<int> advanceOuting)
        {
            saveDirectory = directory;
            this.openCoach = openCoach;
            this.orderMeal = orderMeal;
            this.startOuting = startOuting;
            this.advanceOuting = advanceOuting;
            root = Rect("Career Free Time", owner, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = Color.black;
            phoneFont = font;
            var art = Rect("Original Career Scene", root, Vector2.zero, Vector2.one);
            var picture = Rect("Scene Artwork", art, Vector2.zero, Vector2.one);
            background = picture.gameObject.AddComponent<RawImage>();
            background.raycastTarget = false;
            picture.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            clock = ScenePart("time", "Career Scene Time");
            caption = clock.Find("location").GetComponent<Text>();
            caption.name = "Free Time Location";
            social = clock.Find("SNS").GetComponent<Button>();
            socialTitle = social.transform.Find("Title").GetComponent<Text>();
            socialLevel = social.transform.Find("Level").GetComponent<Text>();
            social.name = "Open Free Time Social";
            social.onClick.AddListener(OpenSocial);
            var menuButton = clock.Find("Btn_esc").GetComponent<Button>();
            menuButton.name = "Open Career Menu";
            menuButton.onClick.AddListener(() => OpenTeam(true));
            clock.Find("Status").GetComponent<Button>().onClick.AddListener(() => OpenTeam(true));
            FitLabels(clock);
            var contacts = ScenePart("npcs", "Career Scene Visitors");
            card = contacts.Find("Item").GetComponent<RectTransform>();
            card.gameObject.SetActive(false);
            actions = ScenePart("actions", "Original Scene Actions");
            var action = actions.Find("Item").GetComponent<Button>();
            dormBed = SceneAction(action, "Use Original Player Career Bed", VisitBed);
            dormComputer = SceneAction(action, "Use Original Player Career Computer", VisitComputer);
            artIcons["icon_bed"] = Resources.Load<Sprite>("PlayerCareer/FreeTime/icon_bed");
            artIcons["icon_computer"] = Resources.Load<Sprite>("PlayerCareer/Room/icon_computer");
            visit = SceneAction(action, "Enter Free Time Activity", Visit);
            encounter = SceneAction(action, "Enter Free Time Encounter", () => startOuting(selected.id, true));
            plans = SceneAction(action, "Open Career Training Merchant", () =>
            {
                if (career.TrainingShopAt(selected.id) is { } merchant)
                    trainingShop.Show(career, merchant);
            });
            action.gameObject.SetActive(false);
            exit = SceneAction(action, "Exit Career Free Time", Hide);
            exit.transform.SetParent(root, false);
            PlaceExit();
            matchCard = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/next_match", root,
                "Open Career Next Match", font).transform;
            matchCard.GetComponent<Button>().onClick.AddListener(OpenNextOpponent);
            FitLabels(matchCard);
            up = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/map_exit", root,
                "Back to Free Time Map", font).GetComponent<Button>();
            var back = (RectTransform)up.transform;
            back.anchorMin = back.anchorMax = new Vector2(1, 0);
            back.anchoredPosition = new Vector2(-130, 54);
            up.onClick.AddListener(() =>
            {
                if (NavigateMap())
                    LegacyTitleSettingsView.PlayClick();
            });
            paper = Rect("Free Time Interaction", root, new Vector2(.044f, .082f), new Vector2(.956f, .266f));
            paper.gameObject.AddComponent<Image>().color = new Color(.032f, .05f, .069f, .94f);
            dialogue = Label("Free Time Dialogue", paper, font, "", 22, new Vector2(.026f, .46f), new Vector2(.97f, .95f), TextAnchor.MiddleLeft);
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
            for (int index = 0; index < answers.Length; index++)
            {
                int choice = index;
                float left = .04f + .47f * index;
                answers[index] = AddButton("Career Outing Choice " + index, paper, font, "", new Vector2(left, .08f),
                    new Vector2(left + .45f, .42f), () => advanceOuting(choice));
            }
            refreshCaptions = BindCaptions(root.gameObject);
            foodView = new LegacyPlayerCareerFoodView(root, font, RefreshProfile);
            trainingShop = new LegacyPlayerCareerTrainingShopView(root, font, foodView.ShowTrainingShop);
            Hide();
        }

        internal void BindNpcVisits(Action<int, int> start) => startNpc = start;

        internal void Show(LegacyPlayerCareer state) => ShowAt(state, null);

        internal void ReturnToLocation(LegacyPlayerCareer state) => ShowAt(state, state.NpcArrival == 0
            ? selected : LegacyPlayerCareer.FreeTime.locations.Single(scene => scene.id == state.NpcArrival));

        private void ShowAt(LegacyPlayerCareer state, Scene destination)
        {
            relationshipResult?.Hide();
            career = state;
            refreshCaptions();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            CloseNavigation();
            clock.gameObject.SetActive(true);
            exit.gameObject.SetActive(true);
            exit.GetComponentInChildren<Text>(true).text = Localize("返回日程", "Schedule");
            RefreshNextMatch();
            destination ??= LegacyPlayerCareer.FreeTime.locations.Single(site => site.id == 2);
            OpenGroup(destination.parent, destination);
        }

        private void RefreshNextMatch()
        {
            bool visible = career.TryNextFreeTimeMatch(out var date, out var opponent);
            matchCard.gameObject.SetActive(visible);
            if (!visible)
                return;
            int days = (date - career.Date).Days;
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            matchCard.Find("Date/Days").GetComponent<Text>().text = days.ToString(invariant);
            matchCard.Find("Date/Text").GetComponent<Text>().text = Localize("天后", days == 1 ? "day left" : "days left");
            matchCard.Find("Date/Date").GetComponent<Text>().text = date.ToString(Localize("M月d日", "MMM d"), invariant);
            matchCard.Find("Team/Text").GetComponent<Text>().text = Localize("查看对手", "Scout");
            matchCard.Find("Team/Text (1)").GetComponent<Text>().text = Localize("比赛", "Match");
            matchCard.Find("Team/Name").GetComponent<Text>().text = opponent.name;
            // ContentSizeFitter adjusts the suffix, but the 2017 horizontal layout was a custom script.
            // Reflow the date after localization, including two-digit countdowns.
            var suffix = matchCard.Find("Date/Text").GetComponent<Text>();
            var next = (RectTransform)matchCard.Find("Date/Date");
            next.anchoredPosition = new Vector2(suffix.rectTransform.anchoredPosition.x +
                Mathf.Ceil(suffix.preferredWidth) + 18, next.anchoredPosition.y);
            var icon = matchCard.Find("Team/Icon").GetComponent<Image>();
            icon.sprite = Resources.Load<Sprite>(opponent.logo);
            icon.enabled = icon.sprite != null;
            icon.preserveAspect = true;
        }

        private void OpenNextOpponent()
        {
            if (!career.TryNextFreeTimeMatch(out _, out var opponent))
                return;
            OpenRosterLayer();
            scout.Show(opponent);
        }

        private void OpenCatalog(bool showRelationships)
        {
            if (!career.CanVisitFreeTime || career.InOuting || career.InNpcDialogue)
                return;
            catalog ??= new LegacyPlayerCareerHeroCatalogView(root, phoneFont, OpenTeam, () => foodView.Show(career),
                GoToContact);
            catalog.BindSettings(OpenSettings);
            catalog.Show(career, showRelationships);
        }

        private void GoToContact(int npc)
        {
            // Travel is free. Only the existing visitor button starts the authored encounter.
            if (startNpc == null || career.RelationshipLocation(npc) is not { } destination)
                return;
            catalog.Hide();
            OpenGroup(destination.parent, destination: destination);
        }

        private void OpenTeam(bool fromStatus)
        {
            OpenRosterLayer();
            scout.ShowTeam(career, member => foodView.ShowForMember(career, member), fromStatus);
            ShowNavigation(fromStatus);
        }

        private void OpenRosterLayer()
        {
            if (scout == null)
            {
                scoutLayer = Rect("Career Next Match Overlay", root, Vector2.zero, Vector2.one);
                scoutLayer.gameObject.AddComponent<Image>().color = Color.clear;
                scout = new LegacyPlayerCareerCoachRosterView(scoutLayer, phoneFont, CloseNavigation);
            }
            LegacyTitleSettingsView.PlayClick();
            scoutLayer.SetAsLastSibling();
            scoutLayer.gameObject.SetActive(true);
        }

        internal void ShowOuting(LegacyPlayerCareer state, LegacyPlayerCareer.OutingNode node)
        {
            relationshipResult?.Hide();
            career = state;
            refreshCaptions();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            var scene = LegacyPlayerCareer.FreeTime.locations.Single(site => site.id == node.Site);
            Select(scene);
            HideSceneControls();
            foodView.Hide();
            trainingShop.Hide();
            background.color = state.OutingBlackout ? Color.black : Color.white;
            paper.gameObject.SetActive(true);
            dialogue.text = career.OutingCopy(node);
            SetChoices(node.choices, line => career.OutingCopy(LegacyPlayerCareer.OutingLine(line)));
            ShowPhone(state.OutingPhone);
        }

        internal void ShowNpc(LegacyPlayerCareer state)
        {
            career = state;
            refreshCaptions();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            Select(LegacyPlayerCareer.FreeTime.locations.Single(scene => scene.id == career.NpcDialogueScene));
            HideSceneControls();
            background.color = career.NpcDialogueBlackout ? Color.black : Color.white;
            if (career.PendingRelationshipActor is { } actor)
            {
                paper.gameObject.SetActive(false);
                ShowPhone(false);
                relationshipResult ??= new LegacyPlayerCareerRelationResult(root, phoneFont, () => advanceOuting(0));
                relationshipResult.Show(career, actor);
                return;
            }
            relationshipResult?.Hide();
            paper.gameObject.SetActive(false);
            Conversation.Show(career);
        }

        private void OpenSocial()
        {
            if (!career.CanVisitFreeTime || career.InOuting || career.InNpcDialogue)
                return;
            phone ??= new LegacyPlayerCareerSocialView(root, phoneFont);
            phone.Show(career);
        }

        private void ShowPhone(bool visible)
        {
            bool exploring = !career.InOuting && !career.InNpcDialogue && career.CanVisitFreeTime;
            clock.gameObject.SetActive(exploring);
            // Leave the dialogue and choices to the right of the original phone.
            paper.anchorMin = new Vector2(visible ? .32f : .044f, paper.anchorMin.y);
            if (visible)
            {
                phone ??= new LegacyPlayerCareerSocialView(root, phoneFont);
                phone.ShowInDialogue(career);
            }
            else
                phone?.Hide();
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

        internal void Hide()
        {
            dormSaves?.Hide();
            CloseNavigation();
            relationshipResult?.Hide();
            catalog?.Hide();
            phone?.Hide();
            foodView.Hide();
            trainingShop.Hide();
            root.gameObject.SetActive(false);
        }

        internal void UpdateShortcuts()
        {
            if (settings != null || !root.gameObject.activeInHierarchy)
                return;
            if (navigation != null && navigation.gameObject.activeSelf)
            {
                tabs.gameObject.SetActive(scout.InTeamMenu);
                if (scout.InTeamMenu && !foodView.IsOpen)
                {
                    if (Input.GetKeyDown(KeyCode.A) || showStatus && Input.GetKeyDown(KeyCode.LeftArrow))
                    {
                        ChangePage(showStatus ? 5 : 0);
                        return;
                    }
                    if (Input.GetKeyDown(KeyCode.D) || showStatus && Input.GetKeyDown(KeyCode.RightArrow))
                    {
                        ChangePage(showStatus ? 1 : 2);
                        return;
                    }
                }
            }
            if (relationshipResult?.Visible == true)
            {
                relationshipResult.Resize();
                if (Input.GetKeyDown(KeyCode.Space))
                    relationshipResult.Continue();
            }
            else if (catalog?.IsOpen == true)
                catalog.UpdateShortcuts();
            else if (!foodView.IsOpen && scout?.IsOpen == true)
                scout.UpdateShortcuts();
            else if (foodView.IsOpen)
                foodView.UpdateStoreShortcuts();
            else if (Input.GetKeyDown(KeyCode.Q))
                NavigateMap();
        }

        internal bool TryBack()
        {
            if (settings != null)
            {
                settings.GetComponent<LegacyTitleSettingsView>().Cancel();
                return true;
            }
            if (relationshipResult?.Visible == true)
            {
                relationshipResult.Continue();
                return true;
            }
            if (!root.gameObject.activeInHierarchy || career.InOuting || career.InNpcDialogue)
                return false;
            if (career.InQuiz || dormSaves?.TryBack() == true)
                return true;
            if (inSceneConversation)
            {
                LeaveConversation();
                return true;
            }
            if (catalog?.TryBack() == true || phone?.TryClose() == true)
                return true;
            if (scout?.IsOpen == true && foodView.TryClose())
                return true;
            if (scout?.TryBack() != true && !trainingShop.TryClose() && !foodView.TryClose())
                OpenTeam(true);
            return true;
        }

        private bool CanNavigate => settings == null && up.gameObject.activeInHierarchy && phone?.IsOpen != true &&
            !foodView.IsOpen && !trainingShop.IsOpen && scout?.IsOpen != true && catalog?.IsOpen != true &&
            !career.InOuting && !career.InNpcDialogue && career.CanVisitFreeTime;

        // UICareerMain.OnExit keeps the visited scene while browsing the map.
        private bool NavigateMap()
        {
            if (!CanNavigate)
                return false;
            if (!browsingMap)
                OpenGroup(selected.parent);
            else if (parent != 0)
                OpenGroup(LegacyPlayerCareer.FreeTime.locations.Single(scene => scene.id == parent).parent);
            else
                OpenGroup(selected.parent, destination: selected);
            return true;
        }

        private void EnterSite(Scene scene)
        {
            if (!CanNavigate || scene.parent != parent)
                return;
            if (string.IsNullOrEmpty(scene.image))
                OpenGroup(scene.id);
            else
                Select(scene);
        }

        private void ShowMapSites(Scene[] locations)
        {
            if (mapSites.Count == 0)
            {
                foreach (var scene in LegacyPlayerCareer.FreeTime.locations)
                {
                    var pin = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/map_site", background.transform,
                        "Career Map Site " + scene.id, phoneFont).AddComponent<LegacyPlayerCareerMapSite>();
                    pin.Bind(scene, artIcons, () => EnterSite(scene));
                    mapSites.Add(scene.id, pin);
                }
            }
            HideMapSites();
            foreach (var scene in locations)
                mapSites[scene.id].Show(scene, scene.id == selected.id);
        }

        private void HideMapSites()
        {
            foreach (var pin in mapSites.Values)
                pin.gameObject.SetActive(false);
        }

        private void OpenGroup(int category, Scene destination = null)
        {
            parent = category;
            up.gameObject.SetActive(true);
            int slot = career.IsNoonFreeTime ? 1 : 2;
            var locations = LegacyPlayerCareer.FreeTime.locations.Where(scene => scene.parent == parent &&
                (scene.slots.Contains(slot) || startNpc != null && career.NpcsAt(scene.id).Any())).ToArray();
            if (destination != null)
            {
                Select(destination);
                return;
            }

            browsingMap = true;
            menu = null;
            paper.gameObject.SetActive(false);
            HideActions();
            caption.text = parent == 0 ? Localize("城市地图", "City map") :
                LegacyPlayerCareer.FreeTime.locations.Single(scene => scene.id == parent).DisplayName;
            up.GetComponentInChildren<Text>(true).text = parent == 0
                ? Localize("返回原地点", "Return to location")
                : Localize("城市地图", "City map");
            string map = parent switch { 8 => "map_shangcheng", 9 => "map_meishijie", 13 => "map_jidi", _ => "map_zhu" };
            ShowArtwork("PlayerCareer/FreeTime/" + map);
            ShowMapSites(locations);
        }
        private void ShowArtwork(string image)
        {
            background.texture = Resources.Load<Texture2D>(image);
            background.color = Color.white;
            if (image == "PlayerCareer/Room/bedroom_afternoon" && background.texture != null)
            {
                LegacyPlayerCareerRoomView.FrameDorm(background);
                return;
            }
            background.uvRect = new Rect(0, 0, 1, 1);
            var fit = background.GetComponent<AspectRatioFitter>();
            fit.aspectRatio = background.texture == null ? 16f / 9f : (float)background.texture.width / background.texture.height;
        }

        private void Select(Scene scene)
        {
            inSceneConversation = false;
            appointment?.Hide();
            selected = scene;
            browsingMap = false;
            HideMapSites();
            up.GetComponentInChildren<Text>(true).text = scene.parent == 0 ? Localize("城市地图", "City map") :
                LegacyPlayerCareer.FreeTime.locations.Single(place => place.id == scene.parent).DisplayName;
            caption.text = scene.DisplayName;
            string image = scene.image.StartsWith("PlayerCareer/", StringComparison.Ordinal)
                ? scene.image : "PlayerCareer/FreeTime/" + scene.image;
            ShowArtwork(image);
            dialogue.text = "";
            line = -1;
            menu = LegacyPlayerCareer.FreeTime.meals.FirstOrDefault(item => item.scene == scene.id);
            bool inDialogue = career.InOuting || career.InNpcDialogue;
            var merchant = inDialogue ? null : career.TrainingShopAt(scene.id);
            plans.gameObject.SetActive(merchant != null);
            if (merchant != null)
                plans.GetComponentInChildren<Text>().text = merchant.MerchantName;
            bool inDorm = !inDialogue && scene.id == 5 && career.IsNoonFreeTime;
            dormBed.gameObject.SetActive(inDorm);
            dormComputer.gameObject.SetActive(inDorm);
            dormBed.GetComponentInChildren<Text>(true).text = Localize("床", "Bed");
            dormComputer.GetComponentInChildren<Text>(true).text = Localize("电脑", "Computer");
            visit.gameObject.SetActive(!inDialogue && (scene.id == 2 && !career.IsNoonFreeTime && career.CanVisitEveningCoach ||
                menu != null || career.CanStartOuting(scene.id, false)));
            encounter.gameObject.SetActive(!inDialogue && career.CanStartOuting(scene.id, true));
            paper.gameObject.SetActive(false);
            encounter.GetComponentInChildren<Text>(true).text = Localize("附近见闻", "Nearby events");
            visit.GetComponentInChildren<Text>().text = menu != null ? Localize("与店员交谈", "Talk to staff") :
                scene.id != 2 ? scene.id == 1 ? Localize("推广合作", "Promotion") : career.IsNoonFreeTime ? Localize("开始活动", "Start activity") : Localize("与店员交谈", "Talk to staff") :
                career.CoachAppointmentAvailable ? Localize("查看教练预约", "Coach appointment") : Localize("拜访教练", "Visit coach");
            order.gameObject.SetActive(false);
            shop.gameObject.SetActive(false);
            nextLine.gameObject.SetActive(false);
            ShowPhone(false);
            foreach (var answer in answers)
                answer.gameObject.SetActive(false);
            var npcs = inDialogue || startNpc == null ? Array.Empty<LegacyPlayerCareer.NpcActor>() : career.NpcsAt(scene.id).Where(actor => scene.id != 5 || actor.id != 15).ToArray();
            ShowContacts(npcs, scene);
            ArrangeActions(scene);
            RefreshProfile();
        }

        private void Visit()
        {
            if (selected.id == 2)
            {
                openCoach();
                return;
            }
            if (menu == null)
            {
                startOuting(selected.id, false);
                return;
            }
            HideActions();
            paper.gameObject.SetActive(true);
            NextLine();
        }

        private void NextLine()
        {
            line++;
            bool more = line < menu.greeting.Length;
            dialogue.text = more ? career.Substitute(LegacyPlayerCareer.FreeTimeCopy(menu.greeting[line])) : Localize("要怎么做呢？", "What would you like to do?");
            nextLine.gameObject.SetActive(more);
            order.gameObject.SetActive(!more);
            shop.gameObject.SetActive(!more && career.CanOpenRestaurant(menu.scene));
            order.interactable = career.Money >= LegacyPlayerCareer.MealPrice;
            order.GetComponentInChildren<Text>().text = $"{menu.DisplayName} · {LegacyPlayerCareer.MealPrice}G";
        }

        private void RefreshProfile()
        {
            RefreshClock();
            scout?.RefreshCondition();
            if (order.gameObject.activeSelf)
                order.interactable = career.Money >= LegacyPlayerCareer.MealPrice;
            if (menu != null && line >= menu.greeting.Length)
                shop.gameObject.SetActive(career.CanOpenRestaurant(menu.scene));
        }
    }
}
