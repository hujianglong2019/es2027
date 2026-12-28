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
    internal sealed class LegacyPlayerCareerFreeTimeView
    {
        private readonly System.Action refreshCaptions;
        private readonly RectTransform root, list, paper;
        private readonly Font phoneFont;
        private readonly Transform matchCard;
        private RectTransform scoutLayer;
        private LegacyPlayerCareerCoachRosterView scout;
        private LegacyPlayerCareerSocialView phone;
        private readonly Button social, status, heroes, relationships;
        private LegacyPlayerCareerHeroCatalogView catalog;
        private LegacyPlayerCareerRelationResult relationshipResult;
        private readonly Text socialTitle, socialLevel;
        private readonly RawImage background;
        private readonly Text caption, dialogue, profile;
        private readonly Button visit, nextLine, order, up, exit, encounter, shop, bag, plans, team;
        private readonly LegacyPlayerCareerFoodView foodView;
        private readonly LegacyPlayerCareerTrainingShopView trainingShop;
        private readonly Button[] answers = new Button[5];
        private readonly Button[] visitors = new Button[4];
        private readonly Button[] sites = new Button[8];
        private readonly Dictionary<int, LegacyPlayerCareerMapSite> mapSites = new();
        private readonly Action openRoom, openCoach;
        private readonly Action<int> orderMeal;
        private readonly Action<int, bool> startOuting;
        private readonly Action<int> advanceOuting;
        private Action<int, int> startNpc;
        private LegacyPlayerCareer career;
        private Scene selected;
        private LegacyPlayerCareer.FreeTimeMeal menu;
        private int parent, line;
        private bool browsingMap;
        private readonly int[] siteIds = new int[8];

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
            caption = Label("Free Time Location", root, font, "", 26, new Vector2(.260f, .888f), new Vector2(.52f, .975f), TextAnchor.MiddleLeft);
            caption.resizeTextForBestFit = true;
            caption.resizeTextMinSize = 12;
            caption.resizeTextMaxSize = 26;
            // UICareerMain/SNS uses the CareerUI2 level badge beside the player's title.
            social = AddButton("Open Free Time Social", root, font, "", new Vector2(.396f, .897f),
                new Vector2(.522f, .975f), OpenSocial);
            social.image.color = Color.clear;
            socialTitle = social.GetComponentInChildren<Text>();
            socialTitle.rectTransform.anchorMax = new Vector2(.75f, 1);
            socialTitle.resizeTextMinSize = 10;
            var badge = Rect("Image", social.transform, new Vector2(.75f, .15f), new Vector2(1, .85f));
            var icon = badge.gameObject.AddComponent<Image>();
            icon.sprite = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2").First(sprite => sprite.name == "bg_19");
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            social.targetGraphic = icon;
            socialLevel = Label("Level", badge, font, "", 24, Vector2.zero, Vector2.one);
            exit = AddButton("Exit Career Free Time", root, font, "返回日程", new Vector2(.835f, .906f), new Vector2(.96f, .96f), Hide);
            bag = AddButton("Open Career Food Bag", root, font, "背包", new Vector2(.035f, .91f), new Vector2(.089f, .968f),
                () => foodView.Show(career));
            status = AddButton("Open Career Status", root, font, "", new Vector2(.093f, .91f), new Vector2(.155f, .968f),
                () => OpenTeam(true));
            team = AddButton("Open Career Home Team", root, font, "", new Vector2(.159f, .91f), new Vector2(.245f, .968f), () => OpenTeam(false));
            heroes = AddButton("Open Career Hero Catalog", root, font, "", new Vector2(.262f, .006f),
                new Vector2(.395f, .054f), () => OpenCatalog(false));
            relationships = AddButton("Open Career Relationships", root, font, "", new Vector2(.402f, .006f),
                new Vector2(.535f, .054f), () => OpenCatalog(true));
            profile = Label("Career Outing Status", root, font, "", 18, new Vector2(.526f, .89f), new Vector2(.822f, .97f), TextAnchor.MiddleRight);
            matchCard = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/next_match", root,
                "Open Career Next Match", font).transform;
            matchCard.GetComponent<Button>().onClick.AddListener(OpenNextOpponent);
            list = Rect("Free Time Sites", root, new Vector2(.035f, .115f), new Vector2(.227f, .73f));
            for (int i = 0; i < sites.Length; i++)
            {
                float y = 1 - i * .12f;
                sites[i] = AddButton("Free Time Site " + i, list, font, "", new Vector2(0, y - .1f), new Vector2(1, y), () => { });
            }
            profile.resizeTextForBestFit = true;
            profile.resizeTextMinSize = 11;
            profile.resizeTextMaxSize = 18;
            up = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/map_exit", root,
                "Back to Free Time Map", font).GetComponent<Button>();
            var back = (RectTransform)up.transform;
            back.anchorMin = back.anchorMax = new Vector2(1, 0);
            back.anchoredPosition = new Vector2(-140, 32);
            up.onClick.AddListener(() =>
            {
                if (NavigateMap())
                    LegacyTitleSettingsView.PlayClick();
            });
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
            phoneFont = font;
            refreshCaptions = BindCaptions(root.gameObject);
            foodView = new LegacyPlayerCareerFoodView(root, font, RefreshProfile);
            trainingShop = new LegacyPlayerCareerTrainingShopView(root, font, foodView.ShowTrainingShop);
            Hide();
        }

        internal void BindNpcVisits(Action<int, int> start) => startNpc = start;

        internal void Show(LegacyPlayerCareer state) => ShowAt(state, null);

        internal void ReturnToLocation(LegacyPlayerCareer state) => ShowAt(state, selected);

        private void ShowAt(LegacyPlayerCareer state, Scene destination)
        {
            relationshipResult?.Hide();
            career = state;
            refreshCaptions();
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            list.gameObject.SetActive(true);
            exit.gameObject.SetActive(true);
            bag.gameObject.SetActive(career.CanOpenFoodBag);
            team.gameObject.SetActive(career.CanVisitFreeTime && !string.IsNullOrEmpty(career.TeamName));
            team.GetComponentInChildren<Text>(true).text = Localize("我的战队", "My team");
            status.GetComponentInChildren<Text>(true).text = Localize("状态", "Status");
            status.gameObject.SetActive(team.gameObject.activeSelf);
            heroes.GetComponentInChildren<Text>(true).text = Localize("全部英雄", "All heroes");
            heroes.gameObject.SetActive(career.CanVisitFreeTime);
            relationships.GetComponentInChildren<Text>(true).text = Localize("关系", "Relationships");
            relationships.gameObject.SetActive(career.CanVisitFreeTime);
            RefreshNextMatch();
            OpenGroup(destination?.parent ?? 0, initial: destination == null, destination: destination);
        }

        private void RefreshNextMatch()
        {
            bool visible = career.TryNextFreeTimeMatch(out var date, out var opponent);
            matchCard.gameObject.SetActive(visible);
            list.anchorMax = new Vector2(.227f, visible ? .73f : .88f);
            if (!visible)
                return;
            int days = (date - career.Date).Days;
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            matchCard.Find("Date/Days").GetComponent<Text>().text = days.ToString(invariant);
            matchCard.Find("Date/Text").GetComponent<Text>().text = Localize("天后", days == 1 ? "day left" : "days left");
            matchCard.Find("Date/Date").GetComponent<Text>().text = date.ToString(Localize("M月d日", "MMM d"), invariant);
            matchCard.Find("Team/Text").GetComponent<Text>().text = Localize("查看对手", "Scout");
            matchCard.Find("Team/Name").GetComponent<Text>().text = opponent.name;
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
        }

        private void OpenRosterLayer()
        {
            if (scout == null)
            {
                scoutLayer = Rect("Career Next Match Overlay", root, Vector2.zero, Vector2.one);
                scoutLayer.gameObject.AddComponent<Image>().color = Color.clear;
                scout = new LegacyPlayerCareerCoachRosterView(scoutLayer, phoneFont, () => scoutLayer.gameObject.SetActive(false));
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
            list.gameObject.SetActive(false);
            up.gameObject.SetActive(false);
            exit.gameObject.SetActive(false);
            bag.gameObject.SetActive(false);
            team.gameObject.SetActive(false);
            status.gameObject.SetActive(false);
            heroes.gameObject.SetActive(false);
            relationships.gameObject.SetActive(false);
            matchCard.gameObject.SetActive(false);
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
            list.gameObject.SetActive(false);
            up.gameObject.SetActive(false);
            exit.gameObject.SetActive(false);
            bag.gameObject.SetActive(false);
            team.gameObject.SetActive(false);
            status.gameObject.SetActive(false);
            heroes.gameObject.SetActive(false);
            relationships.gameObject.SetActive(false);
            matchCard.gameObject.SetActive(false);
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
            paper.gameObject.SetActive(true);
            var node = career.ActiveNpcLine;
            string speaker = node.speaker == 0 ? "" : career.NpcName(node.speaker);
            dialogue.text = (speaker.Length == 0 ? "" : speaker + "　") + career.NpcLineCopy(node.text);
            SetChoices(node.choices, career.NpcLineCopy);
            ShowPhone(career.NpcDialoguePhone);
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
            social.gameObject.SetActive(exploring);
            caption.rectTransform.anchorMax = new Vector2(exploring ? .392f : .52f, caption.rectTransform.anchorMax.y);
            // Leave the dialogue and choices to the right of the original phone.
            paper.anchorMin = new Vector2(visible ? .32f : .262f, paper.anchorMin.y);
            caption.rectTransform.anchorMin = new Vector2(visible ? .32f : .26f, caption.rectTransform.anchorMin.y);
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
            relationshipResult?.Hide();
            catalog?.Hide();
            phone?.Hide();
            scout?.Hide();
            if (scoutLayer != null)
                scoutLayer.gameObject.SetActive(false);
            foodView.Hide();
            trainingShop.Hide();
            root.gameObject.SetActive(false);
        }

        internal void UpdateShortcuts()
        {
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
            if (relationshipResult?.Visible == true)
            {
                relationshipResult.Continue();
                return true;
            }
            if (!root.gameObject.activeInHierarchy || career.InOuting || career.InNpcDialogue)
                return false;
            if (catalog?.TryBack() == true || phone?.TryClose() == true)
                return true;
            if (scout?.IsOpen == true && foodView.TryClose())
                return true;
            if (scout?.TryBack() != true && !trainingShop.TryClose() && !foodView.TryClose())
                Hide();
            return true;
        }

        private bool CanNavigate => up.gameObject.activeInHierarchy && phone?.IsOpen != true &&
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
                var sprites = Resources.LoadAll<Sprite>("PlayerCareer/CareerUI2").ToDictionary(sprite => sprite.name);
                foreach (var scene in LegacyPlayerCareer.FreeTime.locations)
                {
                    var pin = LegacyOpeningCareerMenu.Instantiate("PlayerCareer/FreeTime/map_site", background.transform,
                        "Career Map Site " + scene.id, phoneFont).AddComponent<LegacyPlayerCareerMapSite>();
                    pin.Bind(scene, sprites, () => EnterSite(scene));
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

        private void OpenGroup(int category, bool initial = false, Scene destination = null)
        {
            parent = category;
            up.gameObject.SetActive(true);
            int slot = career.IsNoonFreeTime ? 1 : 2;
            var locations = LegacyPlayerCareer.FreeTime.locations.Where(scene => scene.parent == parent &&
                (scene.slots.Contains(slot) || startNpc != null && career.NpcsAt(scene.id).Any())).ToArray();
            if (initial)
                destination = locations.First(scene => !string.IsNullOrEmpty(scene.image));
            foreach (var (button, index) in sites.Select((button, index) => (button, index)))
            {
                button.gameObject.SetActive(index < locations.Length);
                if (index >= locations.Length)
                    continue;
                var scene = locations[index];
                siteIds[index] = scene.id;
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(() => EnterSite(scene));
                var label = button.GetComponentInChildren<Text>();
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 11;
                label.resizeTextMaxSize = 18;
                label.text = scene.DisplayName;
            }
            if (destination != null)
            {
                Select(destination);
                return;
            }

            browsingMap = true;
            menu = null;
            paper.gameObject.SetActive(false);
            plans.gameObject.SetActive(false);
            foreach (var visitor in visitors)
                visitor.gameObject.SetActive(false);
            caption.text = parent == 0 ? Localize("城市地图", "City map") :
                LegacyPlayerCareer.FreeTime.locations.Single(scene => scene.id == parent).DisplayName;
            up.GetComponentInChildren<Text>(true).text = parent == 0
                ? Localize("返回原地点", "Return to location")
                : Localize("城市地图", "City map");
            string map = parent switch { 8 => "map_shangcheng", 9 => "map_meishijie", 13 => "map_jidi", _ => "map_zhu" };
            ShowArtwork("PlayerCareer/FreeTime/" + map);
            ShowMapSites(locations);
            HighlightLocation();
        }

        private void HighlightLocation()
        {
            int current = browsingMap && parent == 0 && selected.parent != 0 ? selected.parent : selected.id;
            for (int i = 0; i < sites.Length; i++)
                sites[i].image.color = siteIds[i] == current
                    ? new Color(.08f, .49f, .46f) : new Color(.21f, .32f, .44f);
        }

        private void ShowArtwork(string image)
        {
            background.texture = Resources.Load<Texture2D>(image);
            background.color = Color.white;
            var fit = background.GetComponent<AspectRatioFitter>();
            fit.aspectRatio = background.texture == null ? 16f / 9f : (float)background.texture.width / background.texture.height;
        }

        private void Select(Scene scene)
        {
            selected = scene;
            browsingMap = false;
            HideMapSites();
            up.GetComponentInChildren<Text>(true).text = Localize("查看地图", "View map");
            HighlightLocation();
            caption.text = $"{(career.IsNoonFreeTime || career.InOuting && !career.InEveningOuting ? Localize("午间", "Noon") : Localize("晚间", "Evening"))}　{scene.DisplayName}";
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
            visit.gameObject.SetActive(!inDialogue && (scene.id == 5 && career.IsNoonFreeTime ||
                scene.id == 2 && (career.IsNoonFreeTime || career.CanVisitEveningCoach) ||
                menu != null || career.CanStartOuting(scene.id, false)));
            encounter.gameObject.SetActive(!inDialogue && career.CanStartOuting(scene.id, true));
            paper.gameObject.SetActive(visit.gameObject.activeSelf || encounter.gameObject.activeSelf);
            visit.GetComponentInChildren<Text>().text = menu != null ? Localize("与店员交谈", "Talk to staff") :
                scene.id is not (2 or 5) ? scene.id == 1 ? Localize("推广合作", "Promotion") : career.IsNoonFreeTime ? Localize("开始活动", "Start activity") : Localize("与店员交谈", "Talk to staff") :
                career.IsNoonFreeTime ? Localize("前往选手宿舍", "Visit dorm") :
                career.CoachAppointmentAvailable ? Localize("查看教练预约", "Coach appointment") : Localize("拜访教练", "Visit coach");
            order.gameObject.SetActive(false);
            shop.gameObject.SetActive(false);
            nextLine.gameObject.SetActive(false);
            ShowPhone(false);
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
                button.GetComponentInChildren<Text>().text = career.NpcName(npc.id);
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
            dialogue.text = more ? career.Substitute(LegacyPlayerCareer.FreeTimeCopy(menu.greeting[line])) : Localize("要怎么做呢？", "What would you like to do?");
            nextLine.gameObject.SetActive(more);
            order.gameObject.SetActive(!more);
            shop.gameObject.SetActive(!more && career.CanOpenRestaurant(menu.scene));
            order.interactable = career.Money >= LegacyPlayerCareer.MealPrice;
            order.GetComponentInChildren<Text>().text = $"{menu.DisplayName} · {LegacyPlayerCareer.MealPrice}G";
        }

        private void RefreshProfile()
        {
            socialTitle.text = Localize("社交", "Social") + "\n" + career.CareerSocialTitle;
            socialLevel.text = career.CareerSocialLevel.ToString();
            scout?.RefreshCondition();
            profile.text = English
                ? $"{career.Money}G    Fans {career.CareerFans}\nIntegrity {career.OutingTrait(0)}  Intelligence {career.OutingTrait(1)}" +
                    $"\nFitness {career.OutingTrait(2)}  Taste {career.OutingTrait(3)}  Diligence {career.OutingTrait(4)}"
                : $"资金 {career.Money}G　粉丝 {career.CareerFans}\n德 {career.OutingTrait(0)}　智 {career.OutingTrait(1)}　体 {career.OutingTrait(2)}　美 {career.OutingTrait(3)}　劳 {career.OutingTrait(4)}";
            if (order.gameObject.activeSelf)
                order.interactable = career.Money >= LegacyPlayerCareer.MealPrice;
            if (menu != null && line >= menu.greeting.Length)
                shop.gameObject.SetActive(career.CanOpenRestaurant(menu.scene));
        }
    }
}
