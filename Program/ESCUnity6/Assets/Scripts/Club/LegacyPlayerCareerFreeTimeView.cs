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
        private readonly RectTransform root;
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
        private RawImage previousMap;
        private readonly Text caption;
        private readonly Button dormBed, dormComputer, visit, up, exit, finish, encounter, plans;
        private readonly LegacyPlayerCareerFoodView foodView;
        private readonly LegacyPlayerCareerTrainingShopView trainingShop;
        private readonly Dictionary<int, LegacyPlayerCareerMapSite> mapSites = new();
        private readonly Action openCoach;
        private readonly Action<int> orderMeal;
        private readonly Action<int, bool> startOuting;
        private readonly Action<int> advanceOuting;
        private Action<int, int> startNpc;
        private Action endPeriod;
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
            contacts = ScenePart("npcs", "Career Scene Visitors");
            entrance = root.gameObject.AddComponent<LegacyPlayerCareerSceneEntrance>();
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
                {
                    HideSceneControls();
                    trainingShop.Show(career, merchant);
                }
            });
            action.gameObject.SetActive(false);
            exit = SceneAction(action, "Exit Career Free Time", () =>
            {
                Hide();
                ScheduleRequested?.Invoke();
            });
            exit.transform.SetParent(root, false);
            PlaceExit();
            finish = SceneAction(action, "Finish Career Free Time", () =>
            {
                if (CanNavigate && !inSceneConversation)
                    endPeriod?.Invoke();
            });
            var finishRect = (RectTransform)finish.transform;
            finishRect.SetParent(root, false);
            finishRect.anchorMin = finishRect.anchorMax = new Vector2(1, 0);
            finishRect.anchoredPosition = new Vector2(-688, 27);
            matchCard = CreateMatchCard(root, font, "Open Career Next Match");
            matchCard.GetComponent<Button>().onClick.AddListener(() => OpenNextOpponent(false));
            LegacyPlayerCareerPanelEntrance.Attach(matchCard.gameObject, nextMatch: true);
            up = CreateMapExit(root, font, "Back to Free Time Map");
            up.onClick.AddListener(() =>
            {
                if (NavigateMap())
                    LegacyTitleSettingsView.PlayClick();
            });
            refreshCaptions = BindCaptions(root.gameObject);
            foodView = new LegacyPlayerCareerFoodView(root, font, RefreshProfile);
            trainingShop = new LegacyPlayerCareerTrainingShopView(root, font, foodView.ShowTrainingShop,
                () => ShowAt(career, selected));
            Hide();
        }

        internal void BindEndPeriod(Action action) => endPeriod = action;

        internal void BindNpcVisits(Action<int, int> start) => startNpc = start;

        internal void Show(LegacyPlayerCareer state) => ShowAt(state, state.SavedFreeTimeLocation);

        internal void ReturnToLocation(LegacyPlayerCareer state) => ShowAt(state, state.NpcArrival == 0
            ? selected : LegacyPlayerCareer.FreeTime.locations.Single(scene => scene.id == state.NpcArrival));

        private void ShowAt(LegacyPlayerCareer state, Scene destination)
        {
            relationshipResult?.Hide();
            career = state;
            refreshCaptions();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            returnToSchedule = false;
            HideNavigation();
            clock.gameObject.SetActive(true);
            exit.gameObject.SetActive(true);
            finish.gameObject.SetActive(endPeriod != null && career.CanVisitFreeTime);
            SetSymbol(finish, career.IsNoonFreeTime ? "icon_moon" : "icon_bed");
            finish.GetComponentInChildren<Text>(true).text = career.IsNoonFreeTime
                ? Localize("结束自由时间", "End free time") : Localize("休息", "Rest");
            exit.GetComponentInChildren<Text>(true).text = Localize("返回日程", "Schedule");
            RefreshNextMatch(matchCard, career);
            destination ??= LegacyPlayerCareer.FreeTime.locations.Single(site => site.id == 2);
            OpenGroup(destination.parent, destination);
        }

        internal static Transform CreateMatchCard(Transform parent, Font font, string name)
        {
            var card = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/next_match", parent, name, font).transform;
            FitLabels(card);
            return card;
        }

        internal static Button CreateMapExit(Transform parent, Font font, string name)
        {
            var exit = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/map_exit", parent, name, font).GetComponent<Button>();
            var back = (RectTransform)exit.transform;
            back.anchorMin = back.anchorMax = new Vector2(1, 0);
            back.anchoredPosition = new Vector2(-130, 54);
            return exit;
        }

        internal static void RefreshNextMatch(Transform matchCard, LegacyPlayerCareer career)
        {
            bool visible = career.TryNextScheduledMatch(out var date, out var opponent);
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

        private void OpenNextOpponent(bool fromSchedule)
        {
            if (!career.TryNextFreeTimeMatch(out _, out var opponent))
                return;
            if (fromSchedule)
            {
                ReturnToLocation(career);
                returnToSchedule = true;
            }
            OpenRosterLayer();
            LegacyOpeningModalBackdrop.Show(scoutLayer, .86f);
            scout.ShowRival(career, opponent);
        }

        private void OpenCatalog(bool showRelationships)
        {
            if (!career.CanVisitFreeTime || career.InOuting || career.InNpcDialogue)
                return;
            catalog ??= new LegacyPlayerCareerHeroCatalogView(root, phoneFont, OpenTeam, () => ChangePage(4),
                GoToContact);
            catalog.Closed = CloseNavigation;
            catalog.BindSettings(() => { catalog.Hide(); ChangePage(5); });
            catalog.Show(career, showRelationships);
        }

        private void GoToContact(int npc)
        {
            // Travel is free. Only the existing visitor button starts the authored encounter.
            if (startNpc == null || career.RelationshipLocation(npc) is not { } destination)
                return;
            catalog.Hide();
            returnToSchedule = false;
            OpenGroup(destination.parent, destination: destination);
        }

        private void OpenTeam(bool fromStatus)
        {
            OpenRosterLayer();
            scout.ShowTeam(career, member => foodView.ShowForMember(career, member), fromStatus);
            ShowNavigationPage(fromStatus ? 0 : 1);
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

        internal void ShowMeal(LegacyPlayerCareer state, LegacyPlayerCareer.FreeTimeMeal meal)
        {
            OpenSceneStory(state, meal.scene);
            var step = state.Node;
            void Line(string text) => Conversation.Ask(text, advanceOuting, null);
            switch (step.action)
            {
                case "MealPayment":
                    int price = LegacyPlayerCareer.MealPrice;
                    Line(Localize($"支付了{price}G。", $"You paid {price}G."));
                    CityValue(Localize("现金", "Cash"), $"-{price}G");
                    break;
                case "MealRecovery":
                    int gain = state.MealStaminaGain;
                    Line(gain == 0 ? Localize("行动力已满。", "Your stamina is full.") :
                        Localize($"行动力恢复了{gain}点。", $"You recovered {gain} stamina."));
                    CityValue(Localize("行动力", "Stamina"), gain.ToString("+0;-0;0"));
                    break;
                case "MealBenefit" when meal.kind == LegacyPlayerCareer.MealKind.HotPot:
                    float relief = state.RestStressRelief;
                    string amount = relief.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                    Line(relief == 0 ? Localize("已经没有压力了。", "You have no stress to relieve.") :
                        Localize($"压力减少{amount}。", $"Stress reduced by {amount}."));
                    CityValue(Localize("压力减少", "Stress relief"), relief > 0 ? "-" + amount : "0");
                    break;
                case "MealBenefit":
                    Line(meal.kind == LegacyPlayerCareer.MealKind.FastFood
                        ? Localize("工作餐生效！今晚比赛获得的英雄理解翻倍。",
                            "Lunch special! You earn double hero knowledge from tonight's matches.")
                        : Localize("牛肉面生效！今晚比赛获得的个人经验翻倍。",
                            "Beef noodles! You earn double player XP from tonight's matches."));
                    break;
                default:
                    background.color = step.action == "MealDining" ? Color.black : Color.white;
                    Line(state.Substitute(LegacyPlayerCareer.MealCopy(step.id, step.text)));
                    break;
            }
        }

        internal void ShowOuting(LegacyPlayerCareer state, LegacyPlayerCareer.OutingNode node)
        {
            OpenSceneStory(state, node.Site);
            background.color = state.OutingBlackout ? Color.black : Color.white;
            void Advance(int choice)
            {
                if (!state.OutingPhone || phone.CanAdvance)
                    advanceOuting(choice);
            }
            if (node.Site == 14 && node.showReceipt)
            {
                // Book club decisions are committed by ResolveOuting, including the random list's loss.
                var result = state.OutingResult(node);
                if (node.operation == LegacyPlayerCareer.OutingEffect.Trait)
                {
                    PrepareCityReward();
                    string change = cityTrait.Show(state, node.attribute, (int)result.Change);
                    Conversation.Ask(change, Advance, null);
                    cityReward.SetAsLastSibling();
                }
                else
                {
                    Conversation.Ask(result.Title + " " + result.Value, Advance, null);
                    CityValue(result.Title, result.Value);
                }
                ShowPhone(false);
                return;
            }
            Conversation.Ask(state.OutingCopy(node), Advance,
                node.choices?.Select(choice => state.OutingCopy(LegacyPlayerCareer.OutingLine(choice))).ToArray(),
                state.OutingPhone);
            ShowPhone(state.OutingPhone);
        }

        private void OpenSceneStory(LegacyPlayerCareer state, int siteId)
        {
            relationshipResult?.Hide();
            career = state;
            refreshCaptions();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            var scene = LegacyPlayerCareer.FreeTime.locations.Single(site => site.id == siteId);
            Select(scene);
            HideSceneControls();
            foodView.Hide();
            trainingShop.Hide();
            background.color = Color.white;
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
                ShowPhone(false);
                relationshipResult ??= new LegacyPlayerCareerRelationResult(root, phoneFont, () => advanceOuting(0));
                relationshipResult.Show(career, actor);
                return;
            }
            relationshipResult?.Hide();
            Conversation.Show(career);
        }

        private void OpenSocial()
        {
            if (!career.CanVisitFreeTime || career.InOuting || career.InNpcDialogue)
                return;
            phone ??= new LegacyPlayerCareerSocialView(root, phoneFont);
            phone.ShowOnScene(career, background.transform);
        }

        private void ShowPhone(bool visible)
        {
            bool exploring = !career.InOuting && !career.InNpcDialogue && career.CanVisitFreeTime;
            clock.gameObject.SetActive(exploring);
            if (visible)
            {
                phone ??= new LegacyPlayerCareerSocialView(root, phoneFont);
                phone.ShowInDialogue(career);
            }
            else
                phone?.Hide();
        }

        internal void Hide()
        {
            returnToSchedule = false;
            HideCityReward();
            dormSaves?.Hide();
            HideNavigation();
            relationshipResult?.Hide();
            catalog?.Hide();
            // SetPanel also runs between consecutive lines of a single phone conversation.
            if (career?.InOuting != true || !career.OutingPhone)
                phone?.Hide();
            foodView.Hide();
            trainingShop.Hide();
            root.gameObject.SetActive(false);
        }

        private static readonly KeyCode[] MenuKeys =
            { KeyCode.A, KeyCode.LeftArrow, KeyCode.D, KeyCode.RightArrow, KeyCode.UpArrow, KeyCode.DownArrow };

        private bool MenuTabsVisible => activePage == 5 || (activePage == 4 ? foodView.CanSwitchPage : scout.InTeamMenu);

        // UICareerNavigationBar owns Left/Right above the team list. The player sheet
        // takes over those keys only after the selected card has been opened.
        internal bool TryMenuShortcut(KeyCode key)
        {
            if (navigation == null || !navigation.gameObject.activeInHierarchy || !MenuTabsVisible ||
                (foodView.IsOpen && !foodView.InNavigation))
                return false;
            switch (key)
            {
                case KeyCode.A:
                case KeyCode.LeftArrow:
                    ChangePage(activePage - 1);
                    return true;
                case KeyCode.D:
                case KeyCode.RightArrow:
                    ChangePage(activePage + 1);
                    return true;
                case KeyCode.UpArrow or KeyCode.DownArrow when activePage == 1:
                    scout.Shortcut(key);
                    return true;
                default:
                    return false;
            }
        }

        internal void UpdateShortcuts()
        {
            TickCityReward();
            if (settings != null || !root.gameObject.activeInHierarchy || leavePrompt?.Open == true)
                return;
            if (browsingSaves)
            {
                settingsSaves.KeepCareerSlotFocus();
                return;
            }
            if (dormSaves?.KeepCareerSlotFocus() == true)
                return;
            if (navigation != null && navigation.gameObject.activeSelf)
            {
                tabs.gameObject.SetActive(MenuTabsVisible);
                foreach (var key in MenuKeys)
                    if (Input.GetKeyDown(key) && TryMenuShortcut(key))
                        return;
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
            else if (appointment?.Visible == true && !trainingShop.IsOpen)
            {
                // Left click and Submit already go through the focused uGUI button. Leave Escape to TryBack.
                if (Input.anyKeyDown && !Input.GetMouseButtonDown(0) &&
                    !Input.GetButtonDown("Submit") && !Input.GetButtonDown("Cancel"))
                    TryDialogueShortcut();
                appointment.Tick(Time.unscaledDeltaTime);
            }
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
            if (leavePrompt?.Open == true)
            {
                leavePrompt.Back();
                return true;
            }
            if (browsingSaves && settingsSaves.TryBack()) return true;
            if (settingPage != null && settingPage.gameObject.activeInHierarchy)
            {
                CloseNavigation();
                return true;
            }
            if (relationshipResult?.Visible == true)
            {
                relationshipResult.Continue();
                return true;
            }
            if (!root.gameObject.activeInHierarchy || career.InOuting || career.InNpcDialogue || career.ActiveMeal != null)
                return false;
            if (career.InQuiz || dormSaves?.TryBack() == true || inSceneConversation && foodView.TryClose())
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

        private bool CanNavigate => settings == null && (navigation == null || !navigation.gameObject.activeSelf) &&
            up.gameObject.activeInHierarchy && phone?.IsOpen != true &&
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
            exit.gameObject.SetActive(false);
            finish.gameObject.SetActive(false);
            menu = null;
            HideActions();
            caption.text = parent == 0 ? Localize("城市地图", "City map") :
                LegacyPlayerCareer.FreeTime.locations.Single(scene => scene.id == parent).DisplayName;
            up.GetComponentInChildren<Text>(true).text = parent == 0
                ? Localize("返回原地点", "Return to location")
                : Localize("城市地图", "City map");
            string map = parent switch { 8 => "map_shangcheng", 9 => "map_meishijie", 13 => "map_jidi", _ => "map_zhu" };
            if (background.texture != null && background.texture.name.StartsWith("map_", StringComparison.Ordinal) &&
                background.texture.name != map)
            {
                if (previousMap == null)
                {
                    var prior = Rect("Previous Career Map", background.transform.parent, Vector2.zero, Vector2.one);
                    prior.SetAsFirstSibling();
                    previousMap = prior.gameObject.AddComponent<RawImage>();
                    previousMap.raycastTarget = false;
                }
                previousMap.texture = background.texture;
                var priorFit = previousMap.GetComponent<AspectRatioFitter>() ??
                    previousMap.gameObject.AddComponent<AspectRatioFitter>();
                priorFit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                priorFit.aspectRatio = background.GetComponent<AspectRatioFitter>().aspectRatio;
                previousMap.canvasRenderer.SetAlpha(1f);
                previousMap.CrossFadeAlpha(0f, .2f, true);
            }
            ShowArtwork("PlayerCareer/FreeTime/" + map);
            background.canvasRenderer.SetAlpha(0f);
            background.CrossFadeAlpha(1f, .2f, true);
            ShowMapSites(locations);
        }
        private void ShowArtwork(string image)
        {
            background.texture = Resources.Load<Texture2D>(image);
            background.color = Color.white;
            if (image is "PlayerCareer/Room/bedroom_afternoon" or "PlayerCareer/Room/bedroom_evening" &&
                background.texture != null)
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
            HideCityReward();
            bool arriving = browsingMap || selected?.id != scene.id;
            entrance.Stop();
            inSceneConversation = false;
            appointment?.Hide();
            selected = scene;
            career.RememberFreeTimeLocation(scene.id);
            browsingMap = false;
            exit.gameObject.SetActive(true);
            finish.gameObject.SetActive(endPeriod != null && career.CanVisitFreeTime);
            HideMapSites();
            up.GetComponentInChildren<Text>(true).text = scene.parent == 0 ? Localize("城市地图", "City map") :
                LegacyPlayerCareer.FreeTime.locations.Single(place => place.id == scene.parent).DisplayName;
            caption.text = scene.DisplayName;
            string image = scene.image.StartsWith("PlayerCareer/", StringComparison.Ordinal)
                ? scene.image : "PlayerCareer/FreeTime/" + scene.image;
            if (scene.id == 5 && !career.IsNoonFreeTime)
                image = "PlayerCareer/Room/bedroom_evening";
            background.CrossFadeAlpha(1f, 0f, true);
            if (previousMap != null)
                previousMap.CrossFadeAlpha(0f, 0f, true);
            ShowArtwork(image);
            line = -1;
            menu = LegacyPlayerCareer.FreeTime.meals.FirstOrDefault(item => item.scene == scene.id);
            bool inDialogue = career.InOuting || career.InNpcDialogue || career.ActiveMeal != null;
            var merchant = inDialogue ? null : career.TrainingShopAt(scene.id);
            plans.gameObject.SetActive(merchant != null);
            if (merchant != null)
                plans.GetComponentInChildren<Text>().text = merchant.MerchantName;
            bool inDorm = !inDialogue && scene.id == 5 && career.CanVisitFreeTime;
            dormBed.gameObject.SetActive(inDorm);
            dormComputer.gameObject.SetActive(inDorm);
            dormBed.GetComponentInChildren<Text>(true).text = Localize("床", "Bed");
            dormComputer.GetComponentInChildren<Text>(true).text = Localize("电脑", "Computer");
            visit.gameObject.SetActive(!inDialogue && (scene.id == 2 && !career.IsNoonFreeTime && career.CanVisitEveningCoach ||
                menu != null || career.CanStartOuting(scene.id, false)));
            encounter.gameObject.SetActive(!inDialogue && career.CanStartOuting(scene.id, true));
            encounter.GetComponentInChildren<Text>(true).text = Localize("附近见闻", "Nearby events");
            visit.GetComponentInChildren<Text>().text = menu != null ? Localize("与店员交谈", "Talk to staff") :
                scene.id != 2 ? scene.id == 1 ? Localize("推广合作", "Promotion") : career.IsNoonFreeTime ? Localize("开始活动", "Start activity") : Localize("与店员交谈", "Talk to staff") :
                career.CoachAppointmentAvailable ? Localize("查看教练预约", "Coach appointment") : Localize("拜访教练", "Visit coach");
            ShowPhone(false);
            var npcs = inDialogue || startNpc == null ? Array.Empty<LegacyPlayerCareer.NpcActor>() : career.NpcsAt(scene.id).Where(actor => scene.id != 5 || actor.id != 15).ToArray();
            ShowContacts(npcs, scene);
            ArrangeActions(scene);
            if (arriving && !inDialogue && (actions.gameObject.activeSelf || people.Any(p => p.gameObject.activeSelf)))
                entrance.Play(contacts, actions);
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
            NextLine();
        }

        private void NextLine()
        {
            line++;
            string prompt = career.Substitute(LegacyPlayerCareer.FreeTimeCopy(menu.greeting[Math.Min(line, menu.greeting.Length - 1)]));
            if (line < menu.greeting.Length)
            {
                Ask(prompt, _ => NextLine());
                return;
            }

            bool specials = career.OffersRestaurantSpecial(menu.scene);
            string special = menu.kind switch
            {
                LegacyPlayerCareer.MealKind.HotPot => Localize("特殊菜品", "Special dishes"),
                LegacyPlayerCareer.MealKind.FastFood => Localize("特殊盒饭", "Special lunch boxes"),
                _ => Localize("打包", "Takeout")
            };
            string cancel = Localize("算了", "Cancel");
            Ask(prompt, choice =>
            {
                if (choice == 0)
                {
                    // The original MoneyCheck runs after selection, including for an unaffordable meal.
                    int price = LegacyPlayerCareer.MealPrice;
                    if (career.Money < price)
                        Ask(Localize($"现金不足。这份餐要{price}G，你只有{career.Money}G。",
                            $"Not enough money. The meal costs {price}G and you have {career.Money}G."), LeaveConversation);
                    else
                        orderMeal((int)menu.kind);
                }
                else if (specials && choice == 1 && career.CanOpenRestaurant(menu.scene))
                    foodView.Show(career, selected.id);
                else
                    LeaveConversation();
            }, specials ? new[] { menu.DisplayName, special, cancel } : new[] { menu.DisplayName, cancel });
            Conversation.ConfigureChoice(0, "Order Career Lunch");
            if (specials)
                Conversation.ConfigureChoice(1, "Open Career Restaurant Shop");
            Conversation.ConfigureChoice(specials ? 2 : 1, "Cancel Career Lunch");
        }

        private void RefreshProfile()
        {
            RefreshClock();
            scout?.RefreshCondition();
        }
    }
}
