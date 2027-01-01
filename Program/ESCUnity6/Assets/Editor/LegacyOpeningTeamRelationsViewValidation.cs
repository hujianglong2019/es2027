using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Activity = ESportsClub.Club.LegacyOpeningCoachOptions.TeamActivity;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningTeamRelationsViewValidation
    {
        [MenuItem("Tools/ESports Club/Validate Team Relations View")]
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateTeamRelationsView();

        private const string PlayModeRun = "ESportsClub.ValidateCoachTeamBuilding";
        private const string PlayModeFailed = PlayModeRun + ".Failed";
        private static IEnumerator validation;

        public static void RunPlayMode()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(PlayModeRun, true);
            SessionState.SetBool(PlayModeFailed, false);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        private static void RegisterPlayMode() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(PlayModeRun, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                validation = LegacyOpeningRegularSeasonValidation.ValidateTeamRelationsViewSteps(pointer: true);
                EditorApplication.update += ValidatePlayMode;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(PlayModeRun);
                if (Application.isBatchMode)
                    EditorApplication.Exit(SessionState.GetBool(PlayModeFailed, false) ? 1 : 0);
            }
        }

        private static void ValidatePlayMode()
        {
            try
            {
                if (validation.MoveNext())
                    return;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                SessionState.SetBool(PlayModeFailed, true);
            }
            EditorApplication.update -= ValidatePlayMode;
            EditorApplication.ExitPlaymode();
        }
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        internal static void ValidateTeamRelationsView()
        {
            var steps = ValidateTeamRelationsViewSteps(pointer: false);
            while (steps.MoveNext()) { }
        }

        internal static IEnumerator ValidateTeamRelationsViewSteps(bool pointer)
        {
            var league = CreateLeague();
            var model = ReadRegionalCup(league, "TeamRelations");
            var roster = RegionalCupItems(ReadRegionalCup(league, "AllPlayerMembers")).Cast<Member>().ToArray();
            var activities = RegionalCupItems(ReadRegionalCup(model, "Activities")).Cast<Activity>().ToArray();
            var coach = league.Coach.Value.Staff;
            var specialty = coach.TeamActivities.First(activity => activity.Id != 1 && activity.Id != 6 &&
                activity.Id != 101 && activity.Id != 201 && activity.Type != LegacyOpeningCoachOptions.ActivityType.Emotion &&
                roster.Any(organizer => roster.Count(guest => (string)InvokeRegionalCup(model, "ParticipantBlock",
                    activity.Id, guest.Id, false, organizer.Id) == "") >= activity.MinMembers - 1));
            var canvas = new GameObject("Team Relations Test", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            var events = new GameObject("Team Relations Test Events", typeof(EventSystem));
            var canvasComponent = canvas.GetComponent<Canvas>();
            canvasComponent.renderMode = RenderMode.ScreenSpaceOverlay;
            // Match LegacyOpeningLeaguePreview's 1920-wide canvas. Fixed-size authored
            // panels otherwise land off screen in the 640 x 480 batch Game view.
            var scaler = canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0;
            var eventSystem = events.GetComponent<EventSystem>();
            const string language = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(language);
            int previousLanguage = PlayerPrefs.GetInt(language);
            try
            {
                yield return null;
                PlayerPrefs.SetInt(language, 0);
                var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                int changed = 0;
                object view = null;
                view = TeamBuildingView("LegacyOpeningTeamRelationsView", canvas.transform, font,
                    (Action)(() => changed++), (Action)(() => InvokeRegionalCup(view, "Close")));
                var staff = TeamBuildingView("LegacyOpeningStaffCenterView", canvas.transform, font, (Action)(() => { }), (Action)(() => { }));

                Button ButtonNamed(string name) => canvas.GetComponentsInChildren<Button>()
                    .Single(button => button.name == name);
                Text LabelNamed(string name) => canvas.GetComponentsInChildren<Text>().Single(label => label.name == name);
                void Click(string name)
                {
                    var button = ButtonNamed(name);
                    Require(button.IsInteractable(), $"Team relations button {name} must be available.");
                    ClickButton(button, eventSystem, pointer);
                }

                DateTime day = league.OpeningDate;
                InvokeRegionalCup(staff, "Show", league, day);
                yield return null;
                var center = canvas.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Original Staff Center");
                var coachSlot = center.Find("List/Coach/Coach1/Coach").GetComponent<Button>();
                Require(coachSlot != null && coachSlot.gameObject.activeInHierarchy, "The employed coach must have an accessible original staff card.");
                ClickButton(coachSlot, eventSystem, pointer);
                yield return null;
                var profile = canvas.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Original Coach Specialties");
                var staffScroll = profile.GetComponentInParent<ScrollRect>();
                if (staffScroll != null)
                {
                    Canvas.ForceUpdateCanvases();
                    staffScroll.verticalNormalizedPosition = 0;
                    yield return null;
                }
                var items = profile.Find("content").Cast<Transform>().Skip(1).Where(item => item.gameObject.activeInHierarchy).ToArray();
                Require(items.Select(item => item.name).SequenceEqual(coach.TeamActivities.Select(item => "Coach Specialty " + item.Id)),
                    "The signed coach's profile must list only their original specialty pool, in source order.");
                var source = items.Single(item => item.name == "Coach Specialty " + specialty.Id);
                Require(source.Find("icon").GetComponent<Image>().sprite.name == specialty.Icon,
                    "The coach's source program card must bind the original atlas image.");
                var info = (RectTransform)source.Find("i");
                var hover = pointer ? HitControl(info, info.gameObject, eventSystem, ExecuteEvents.pointerEnterHandler) :
                    new PointerEventData(eventSystem);
                ExecuteEvents.Execute(info.gameObject, hover, ExecuteEvents.pointerEnterHandler);
                var tooltip = canvas.GetComponentsInChildren<RectTransform>()
                    .Single(item => item.name == "Original Coach Specialty Details");
                Require(tooltip.Find("Activity/Name").GetComponent<Text>().text == source.Find("name").GetComponent<Text>().text &&
                    tooltip.Find("Activity/Time").GetComponent<Text>().text == specialty.Days + "天" &&
                    tooltip.Find("Activity/Cost").GetComponent<Text>().text == ActivityPrice(specialty),
                    "Hovering the original info control must show the authored activity name, duration and cost.");
                ExecuteEvents.Execute(info.gameObject, hover, ExecuteEvents.pointerExitHandler);
                Require(!tooltip.gameObject.activeSelf, "Moving off the specialty must hide its original tooltip.");
                Click("Close Staff Contract Profile");
                yield return null;
                Click("Close Staff Center");
                yield return null;

                InvokeRegionalCup(view, "Show", league, day);
                yield return null;
                Require((bool)ReadRegionalCup(view, "IsOpen") &&
                    canvas.GetComponentsInChildren<Text>().Count(text => text.name.StartsWith("Team Relation Pair ", StringComparison.Ordinal)) == roster.Length - 1,
                    "The relationship screen must present the current roster's real teammate pairs.");
                var firstArrow = canvas.GetComponentsInChildren<RectTransform>()
                    .Single(item => item.name == "Team Relation Arrow 0");
                float distance = (float)InvokeRegionalCup(model, "RelationValue", roster[1].Id, roster[0].Id);
                Require(firstArrow.Find("Rects").GetComponentsInChildren<Image>().Length == 1 + (int)(distance / 5) &&
                    ButtonNamed("Team Graph Member 1").transform.Find("Head/Image/head") != null &&
                    ButtonNamed("Team Relation Member 0").transform.Find("Relation Portrait/select").gameObject.activeInHierarchy,
                    "The original graph must use the teammate-to-center distance and the actual selected portrait.");
                Click("Team Relation Member 1");
                yield return null;
                Require(LabelNamed("Selected Relation Member").text == roster[1].Draft.PlayerIdentity.Nickname &&
                    LabelNamed("Selected Relation Status").text.Contains("士气") &&
                    LabelNamed("Selected Relation Status").text.Contains("情绪"),
                    "Changing focus must refresh actual relationship values and morale.");
                Require(ButtonNamed("Team Graph Member 1").IsInteractable() &&
                    ButtonNamed("Team Graph Member 0").IsInteractable() &&
                    LabelNamed("Relation Member Name").text == roster[1].Draft.PlayerIdentity.Nickname,
                    "All portraits remain inspectable, including the centre.");
                var graphNode = (RectTransform)ButtonNamed("Team Graph Member 1").transform;
                var viewport = graphNode.GetComponentInParent<ScrollRect>().viewport;
                Vector2 local = viewport.InverseTransformPoint(graphNode.TransformPoint(graphNode.rect.center));
                Require(Mathf.Abs(local.x - viewport.rect.center.x) < viewport.rect.width * .22f &&
                    Mathf.Abs(local.y - viewport.rect.center.y) < viewport.rect.height * .22f &&
                    graphNode.parent.parent.localScale == Vector3.one,
                    "The selected portrait must stay near the center without double-scaling the graph.");
                Click("Team Graph Member 0");
                yield return null;
                Require(LabelNamed("Selected Relation Member").text == roster[1].Draft.PlayerIdentity.Nickname &&
                    LabelNamed("Relation Member Name").text == roster[0].Draft.PlayerIdentity.Nickname &&
                    ButtonNamed("Team Relation Member 1").transform.Find("Relation Portrait/select").gameObject.activeInHierarchy,
                    "Inspect the other player without changing the relationship being viewed.");
                Click("Close Relation Sidebar");
                Click("Team Graph Member 1");
                Require(LabelNamed("Relation Member Name").text == roster[1].Draft.PlayerIdentity.Nickname,
                    "Reopen the selected player from the centre of the graph.");
                Click("Show Team Activities");
                yield return null;
                var planner = canvas.GetComponentsInChildren<RectTransform>().Single(item => item.name == "Original Team Building Planner");
                var scroll = planner.Find("Scroll View").GetComponent<ScrollRect>();
                Require(scroll.verticalScrollbar != null && scroll.viewport != null &&
                    !ButtonNamed("Start Team Activity").IsInteractable() &&
                    !canvas.GetComponentsInChildren<Button>().Any(button => button.name.StartsWith("Team Activity Organizer ", StringComparison.Ordinal)),
                    "The original planner must start with no chosen activity and scrollable original player rows.");
                Click("Cancel Team Building");
                yield return null;
                Require(!planner.gameObject.activeSelf && changed == 0, "Cancelling must return without creating a plan.");
                Click("Show Team Activities");
                yield return null;
                IEnumerable<object> Choose(Activity activity)
                {
                    int index = Array.IndexOf(activities, activity);
                    for (int page = 0; page < index / 3; page++)
                    {
                        yield return null;
                        Click("Next Team Activities");
                    }
                    yield return null;
                    Click($"Team Activity {index % 3}");
                    yield return null;
                }

                foreach (object frame in Choose(specialty))
                    yield return frame;
                int activitySlot = Array.IndexOf(activities, specialty) % 3;
                var chosen = ButtonNamed($"Team Activity {activitySlot}").transform.parent;
                string title = chosen.Find("Name").GetComponent<Text>().text;
                Require(title == source.Find("name").GetComponent<Text>().text &&
                    chosen.Find("Cost").GetComponent<Text>().text == ActivityPrice(specialty) &&
                    chosen.Find("Time").GetComponent<Text>().text == specialty.Days + "天" &&
                    chosen.Find("Select").gameObject.activeSelf &&
                    !ButtonNamed("Start Team Activity").IsInteractable() && !ButtonNamed("Team Activity Member 0").IsInteractable(),
                    "The coach's same original activity must be selectable but lock participant selection before choosing an organizer.");

                int organizer = Array.FindIndex(roster, member => roster.Count(guest => (string)InvokeRegionalCup(model,
                    "ParticipantBlock", specialty.Id, guest.Id, false, member.Id) == "") >= specialty.MinMembers - 1);
                int[] guests = Enumerable.Range(0, roster.Length).Where(index => (string)InvokeRegionalCup(model,
                    "ParticipantBlock", specialty.Id, roster[index].Id, false, roster[organizer].Id) == "")
                    .Take(specialty.MinMembers - 1).ToArray();
                Click($"Team Activity Organizer {organizer}");
                yield return null;
                foreach (int index in guests)
                    Click($"Team Activity Member {index}");
                Click($"Team Activity Organizer {organizer}");
                yield return null;
                Require(!ButtonNamed("Start Team Activity").IsInteractable(),
                    "Deselecting the organizer must clear their previously chosen participants.");
                Click($"Team Activity Organizer {organizer}");
                yield return null;
                Require(!ButtonNamed($"Team Activity Member {organizer}").IsInteractable(),
                    "The organizer must stay out of the separate guest row.");
                foreach (int index in guests)
                    Click($"Team Activity Member {index}");
                var email = specialty.Type == LegacyOpeningCoachOptions.ActivityType.Morale
                    ? Email.TeamBuildResult_Morale : Email.TeamBuildResult_Character;
                league.Settings.SetEmailAutoConfirmed(email, false);
                long balance = league.Balance;
                Click("Start Team Activity");
                yield return null;
                string active = LabelNamed("Active Team Activity 0").text;
                var expected = new[] { organizer }.Concat(guests).Select(index => roster[index]).ToArray();
                Require(changed == 1 && league.Balance == balance && active.Contains(title) &&
                    expected.All(member => active.Contains(member.Draft.PlayerIdentity.Nickname)) &&
                    active.Contains($"剩余 {specialty.Days} 天"),
                    "Confirming from the original button must start the real activity without debiting the quoted price.");
                var (restored, savedDay) = Reload(league, day);
                var restoredModel = ReadRegionalCup(restored, "TeamRelations");
                var plan = RegionalCupItems(ReadRegionalCup(restoredModel, "ActivePlans")).Single();
                Require(savedDay == day && ReadRegionalCup(plan, "EndsOn").Equals(day.AddDays(specialty.Days)) &&
                    RegionalCupItems(ReadRegionalCup(plan, "MemberIds")).Cast<int>().SequenceEqual(expected.Select(member => member.Id)),
                    "The actual v1 checkpoint must retain the filed activity and ordered members.");

                InvokeRegionalCup(view, "Show", restored, savedDay);
                yield return null;
                for (int slot = 0; slot < expected.Length; slot++)
                {
                    Click($"Activity 0 Member {slot}");
                    yield return null;
                    string nickname = expected[slot].Draft.PlayerIdentity.Nickname;
                    Require(LabelNamed("Relation Member Name").text == nickname &&
                        LabelNamed("Selected Relation Member").text == nickname,
                        "Reopen each saved participant from the activity card and focus their relationships.");
                }
                Click("Close Relation Sidebar");
                yield return null;
                Require(!canvas.GetComponentsInChildren<Text>().Any(label => label.name == "Relation Member Name") &&
                    LabelNamed("Selected Relation Member").text == expected.Last().Draft.PlayerIdentity.Nickname &&
                    changed == 1 && restored.Balance == balance &&
                    RegionalCupItems(ReadRegionalCup(restoredModel, "ActivePlans")).Single() == plan,
                    "Closing the participant profile must preserve the selected player and the original booking.");
                Click("Show Team Activities");
                yield return null;
                foreach (object frame in Choose(specialty))
                    yield return frame;
                Require(!ButtonNamed($"Team Activity Organizer {organizer}").IsInteractable() &&
                    ButtonNamed($"Team Activity Organizer {organizer}").transform.Find("busy").gameObject.activeSelf,
                    "The loaded original organizer card must flag a player already busy in this team building.");
                Click("Close Team Building Planner");
                yield return null;

                DateTime finish = day.AddDays(specialty.Days);
                restored.Settings.SetEmailAutoConfirmed(email, false);
                InvokeRegionalCup(restoredModel, "AdvanceThrough", finish.AddDays(-1));
                Require(!RegionalCupItems(InvokeRegionalCup(restoredModel, "Visible", finish)).Any(),
                    "The coach specialty must wait its original number of days.");
                InvokeRegionalCup(restoredModel, "AdvanceThrough", finish);
                InvokeRegionalCup(restoredModel, "AdvanceThrough", finish);
                var report = TeamReport(restoredModel, finish, specialty.Id);
                Require((bool)ReadRegionalCup(restoredModel, "HasPending") &&
                    (int)ReadRegionalCup(restoredModel, "UnreadCount") == 1 &&
                    (bool)InvokeRegionalCup(restoredModel, "TryAcknowledge", report),
                    "The coach specialty must create exactly one acknowledgement-required original completion mail.");
                (var archived, _) = Reload(restored, finish);
                var archivedModel = ReadRegionalCup(archived, "TeamRelations");
                Require((bool)ReadRegionalCup(TeamReport(archivedModel, finish, specialty.Id), "IsAcknowledged"),
                    "The acknowledged mail and final activity results must survive v1 reload.");
                InvokeRegionalCup(view, "Show", archived, finish);
                yield return null;
                Click("Show Active Team Activities");
                yield return null;
                Require(LabelNamed("Active Team Activity Summary").text == "暂无进行中的团建",
                    "The original activity must stop appearing under active plans after settlement.");
                Click("Close Team Relations");
                yield return null;
                Require(!(bool)ReadRegionalCup(view, "IsOpen"), "Return must close the relationship overlay.");

                // Reuse the existing planner so cached labels cannot mask a stale locale.
                foreach (int locale in new[] { 1, 0 })
                {
                    PlayerPrefs.SetInt(language, locale);
                    InvokeRegionalCup(view, "Show", archived, finish);
                    yield return null;
                    Require(LabelNamed("Selected Relation Status").text.Contains(locale == 1 ? "Morale" : "士气"),
                        "The same selected player must show morale in the active language.");
                    Click("Show Team Activities");
                    yield return null;
                    var first = scroll.content.Find("Activities/Activity");
                    Require(first.GetComponentsInChildren<Text>(true).Any(label => label.text == (locale == 1 ? "Relationship" : "关系要求")) &&
                        first.Find("Name").GetComponent<Text>().text == (locale == 1 ? "Battle royale" : "一起吃鸡"),
                        "Activity names and original prefab labels must change together.");
                    Click("Close Team Building Planner");
                    yield return null;
                    Click("Close Team Relations");
                    yield return null;
                }
                Debug.Log($"Original coach team building validated: {title}, staff card/hover, original participant rows, file, reload, completion and acknowledged mail. Real Canvas pointer raycasts: {pointer}.");
            }
            finally
            {
                if (hadLanguage) PlayerPrefs.SetInt(language, previousLanguage);
                else PlayerPrefs.DeleteKey(language);
                Object.DestroyImmediate(events);
                Object.DestroyImmediate(canvas);
            }
        }

        private static void ClickButton(Button button, EventSystem system, bool pointer)
        {
            if (!pointer)
            {
                button.onClick.Invoke();
                return;
            }
            var graphic = button.targetGraphic != null ? button.targetGraphic.rectTransform : (RectTransform)button.transform;
            PointerEventData click = HitControl(graphic, button.gameObject, system, ExecuteEvents.pointerClickHandler);
            ExecuteEvents.Execute(button.gameObject, click, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button.gameObject, click, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button.gameObject, click, ExecuteEvents.pointerClickHandler);
        }

        private static PointerEventData HitControl<T>(RectTransform graphic, GameObject control, EventSystem system,
            ExecuteEvents.EventFunction<T> handler) where T : IEventSystemHandler
        {
            Canvas.ForceUpdateCanvases();
            var scroll = graphic.GetComponentInParent<ScrollRect>();
            if (scroll != null && scroll.vertical)
            {
                Vector3 position = graphic.TransformPoint(graphic.rect.center);
                var view = scroll.viewport;
                float localY = view.InverseTransformPoint(position).y;
                float available = scroll.content.rect.height - view.rect.height;
                if (available > 0 && (localY < view.rect.yMin || localY > view.rect.yMax))
                {
                    float fromTop = scroll.content.rect.yMax - scroll.content.InverseTransformPoint(position).y;
                    scroll.verticalNormalizedPosition = 1 - Mathf.Clamp01((fromTop - view.rect.height / 2) / available);
                    Canvas.ForceUpdateCanvases();
                }
            }
            var point = RectTransformUtility.WorldToScreenPoint(null, graphic.TransformPoint(graphic.rect.center));
            var data = new PointerEventData(system) { position = point, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            system.RaycastAll(data, hits);
            var top = hits.FirstOrDefault().gameObject;
            var source = graphic.GetComponent<Graphic>();
            Require(top != null && ExecuteEvents.GetEventHandler<T>(top) == control,
                $"An actual pointer at {point} must hit {control.name}; reached {(top != null ? top.transform.parent.name + "/" + top.name : "nothing")}. " +
                $"Screen {Screen.width}×{Screen.height}, {graphic.name} depth {source?.depth}, raycast {source?.raycastTarget}, culled {source?.canvasRenderer.cull}.");
            return data;
        }

        private static string ActivityPrice(Activity activity)
        {
            var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyTitleGameSettings", true);
            return (string)type.GetMethod("FormatMoney", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { (long)activity.Cost, false });
        }

        private static object TeamBuildingView(string name, Transform parent, Font font, Action changed, Action close)
        {
            var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club." + name, true);
            return Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic, null,
                new object[] { parent, font, changed, close }, null);
        }
    }
}
