#if UNITY_EDITOR || (ES2027_STANDALONE_CHECK && UNITY_STANDALONE_WIN)
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public static class LegacyCareerPreviewValidation
    {
        // The high-reward route must follow the current question, not a fixed button index.
        public static int BestInterviewAnswer(int[] scores)
        {
            if (scores == null || scores.Length == 0)
                throw new InvalidOperationException("Missing interview choice scores.");
            return Array.IndexOf(scores, scores.Max());
        }

        // InputField.text can reach the save while the label has no visible geometry.
        public static void CheckText(InputField field, string value)
        {
            Canvas.ForceUpdateCanvases();
            var label = field.textComponent;
            var mesh = label.canvasRenderer.GetMesh();
            if (label.text != value || !label.isActiveAndEnabled || label.canvasRenderer.cull ||
                mesh == null || mesh.vertexCount < 4 * value.Count(c => !char.IsWhiteSpace(c)))
                throw new InvalidOperationException($"{field.name} must render the entered text. " +
                    $"Rect={label.rectTransform.rect}, font={label.fontSize}, height={label.preferredHeight}, " +
                    $"vertices={mesh?.vertexCount}, scale={label.canvas.scaleFactor}.");
        }
    }

#if !UNITY_EDITOR
    public sealed partial class LegacyOpeningMailbox
    {
        internal LegacyOpeningMatchMail.Notice DisplayedMatch =>
            matchMailPanel != null && matchMailPanel.gameObject.activeInHierarchy &&
            matchMailResult.gameObject.activeInHierarchy ? shownMatchMail : null;
    }

    internal sealed partial class LegacyPlayerCareerView
    {
        internal bool StandaloneMatchReady => practiceMatch != null && practiceLoading == null;
        internal bool StandaloneHasBoard => practiceBoard != null;
        internal LegacyCareerPracticeMatch StandaloneMatch => practiceMatch;
        internal LegacyCareerChessBoard StandaloneBoard => practiceBoard;
        internal LegacyCareerChessView StandaloneChess => practiceChess;
        internal void SimulateEncounterFailure(bool unsupported) => StopOnEncounterFailure(unsupported);

        internal void PlayStandaloneFinal(bool champion)
        {
            var match = practiceMatch;
            int encounters = 0, moves = 0, attacks = 0;
            while (match.Result == null && match.TickCount < 2400)
            {
                if (match.PendingEncounter == null)
                {
                    if (!match.AdvanceTick() && !match.Result.HasValue)
                        throw new InvalidOperationException("The final stopped before a result.");
                    continue;
                }
                var board = match.CreatePendingBoard();
                var outcome = LegacyCareerBoardValidation.ResolveBoard(board, ref moves, ref attacks, champion);
                if (outcome == null || !match.TryApplyChessOutcome(outcome))
                    throw new InvalidOperationException("Failed to resolve a final encounter.");
                encounters++;
            }
            var result = match.Result ?? throw new InvalidOperationException("City final did not finish.");
            Debug.Log($"Preview LG tick={match.TickCount} winner={result.WinnerSide} encounters={encounters}.");
            if (encounters < 1 || result.WinnerSide != (champion ? 0 : 1) || champion && (match.TickCount != 594 || encounters != 11))
                throw new InvalidOperationException("Unexpected final result.");
            practiceMatchStopped = true;
            FinishPracticeMatch();
        }
    }

    public sealed partial class LegacyOpeningPreview
    {
        private void CheckDisplayedMatchMail(bool writing)
        {
            var opened = GetComponentInChildren<LegacyOpeningMailbox>()?.DisplayedMatch;
            var original = save.Load();
            var current = league.MatchMail.Capture().ToDictionary(n => n.Key);
            // Pending results take priority over the newer retirement report. Reopening must be idempotent.
            if (opened == null || opened.seasonId != 2025001011 || opened.matchId != 126 ||
                opened.type != LegacyOpeningSettings.EmailType.MatchResult || !opened.read || !opened.Pending ||
                original.matchMail.Length != current.Count || current.Count != 398 ||
                original.matchMail.Single(old => old.Key == opened.Key).read != !writing)
                throw new InvalidOperationException("The archived pending FPS result must open on both loads.");
            foreach (var old in original.matchMail)
                if (!current.TryGetValue(old.Key, out var mail) || mail.acknowledged != old.acknowledged ||
                    mail.read != (old.read || old.Key == opened.Key))
                    throw new InvalidOperationException("Unexpected read or confirmation change in a match letter.");
            if (league.RetirementReports.OrderBy(report => report.Day).Last().Read)
                throw new InvalidOperationException("The unopened retirement report was marked read.");
            Debug.Log($"Standalone visible FPS mail season={opened.seasonId} match={opened.matchId} " +
                $"acknowledged={opened.acknowledged} firstRead={writing} checked={current.Count}.");
        }

        private static void ClickStandalone(Selectable button) =>
            ClickStandalone(button, PointerEventData.InputButton.Left);

        private static void ClickStandalone(Selectable button, PointerEventData.InputButton click)
        {
            Canvas.ForceUpdateCanvases();
            var rect = (RectTransform)button.transform;
            if (button.name is "Continue Latest Career" or "Continue Latest Player Career")
            {
                var subtitle = button.transform.Find("Newgame1 (1)").GetComponent<Text>();
                if (!subtitle.isActiveAndEnabled || string.IsNullOrWhiteSpace(subtitle.text) ||
                    subtitle.color.a < .95f || subtitle.cachedTextGenerator.lineCount != 1 ||
                    subtitle.cachedTextGenerator.characterCountVisible < subtitle.text.Length)
                    throw new InvalidOperationException($"Hidden or clipped latest save in {button.name}.");
            }
            var camera = button.GetComponentInParent<Canvas>().worldCamera;
            var input = new PointerEventData(EventSystem.current) { button = click };
            var hits = new List<RaycastResult>();
            string blocker = "off screen";
            if (rect.parent.name == "TabsBg")
            {
                foreach (float edge in new[] { .16f, .84f })
                {
                    var point = Rect.NormalizedToPoint(rect.rect, new Vector2(edge, .5f));
                    input.position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(point));
                    EventSystem.current.RaycastAll(input, hits);
                    if (hits.Count == 0 || ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) != button.gameObject)
                        throw new InvalidOperationException($"Tab edge blocked: {button.name} at {edge}, hit " +
                            (hits.Count == 0 ? "none" : hits[0].gameObject.name));
                }
                Debug.Log($"Standalone tab edges verified: {button.name}");
            }
            foreach (float u in new[] { .5f, .25f, .75f })
            foreach (float v in new[] { .5f, .25f, .75f })
            {
                Vector2 local = Rect.NormalizedToPoint(rect.rect, new Vector2(u, v));
                input.position = RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(local));
                if (input.position.x < 0 || input.position.x >= Screen.width ||
                    input.position.y < 0 || input.position.y >= Screen.height)
                    continue;
                EventSystem.current.RaycastAll(input, hits);
                if (hits.Count == 0) { blocker = "no UI hit"; continue; }
                var hit = hits[0];
                if (ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit.gameObject) != button.gameObject)
                {
                    blocker = hit.gameObject.name;
                    continue;
                }
                input.pointerCurrentRaycast = input.pointerPressRaycast = hit;
                Debug.Log($"Standalone pointer {button.name} at {input.position}");
                ExecuteEvents.Execute(button.gameObject, input, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.Execute(button.gameObject, input, ExecuteEvents.pointerUpHandler);
                ExecuteEvents.Execute(button.gameObject, input, ExecuteEvents.pointerClickHandler);
                return;
            }
            throw new InvalidOperationException($"Pointer cannot reach {button.name}, hit {blocker} at {Screen.width}x{Screen.height}.");
        }

        // A correctly populated panel can still be clipped by the camera. Check
        // the two long gold edges in the captured frame, independently of uGUI.
        private static bool GuideFrameVisible(string file, RectTransform background)
        {
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!image.LoadImage(File.ReadAllBytes(file)))
                    return false;
                var corners = new Vector3[4];
                background.GetWorldCorners(corners);
                var camera = background.GetComponentInParent<Canvas>().worldCamera;
                Vector2 a = RectTransformUtility.WorldToScreenPoint(camera, corners[0]);
                Vector2 b = RectTransformUtility.WorldToScreenPoint(camera, corners[2]);
                int left = Mathf.Max(0, Mathf.CeilToInt(a.x) + 6);
                int right = Mathf.Min(image.width, Mathf.FloorToInt(b.x) - 6);
                var pixels = image.GetPixels32();
                bool Edge(float height)
                {
                    int count = 0;
                    int y = Mathf.RoundToInt(height);
                    for (int x = left; x < right; x += 3)
                        for (int row = Mathf.Max(0, y - 4); row < Mathf.Min(image.height, y + 5); row++)
                        {
                            Color32 c = pixels[row * image.width + x];
                            if (c.r < 130 || c.g < 94 || c.r < c.b + 65 || c.g < c.b + 35) continue;
                            count++;
                            break;
                        }
                    return count * 3 > (right - left) * .35f;
                }
                return right - left > 200 && b.y - a.y > 60 && Edge(a.y) && Edge(b.y);
            }
            finally { Destroy(image); }
        }

        private static bool StreamNameOnPlate(string file, Text speaker)
        {
            var ink = speaker.canvasRenderer.GetMesh();
            if (ink == null || ink.vertexCount < 4 * speaker.text.Count(c => !char.IsWhiteSpace(c))) return false;
            Vector2 ScreenPoint(Vector3 point) => RectTransformUtility.WorldToScreenPoint(speaker.canvas.worldCamera,
                speaker.rectTransform.TransformPoint(point));
            Vector2 min = ScreenPoint(ink.bounds.min), max = ScreenPoint(ink.bounds.max);
            int left = Mathf.FloorToInt(min.x) - 2, right = Mathf.CeilToInt(max.x) + 2;
            int bottom = Mathf.FloorToInt(min.y) - 2, top = Mathf.CeilToInt(max.y) + 2;
            var image = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!image.LoadImage(File.ReadAllBytes(file)) || left < 0 || right >= image.width ||
                    bottom < 0 || top >= image.height || min.x >= max.x || min.y >= max.y) return false;
                var pixels = image.GetPixels32();
                bool Teal(int x, int y)
                {
                    Color32 c = pixels[y * image.width + x];
                    return c.g > 110 && c.b > 105 && c.g > c.r + 65 && c.b > c.r + 50;
                }
                // The sloped end and the gap before the two stripes are inside the sprite's rectangle.
                // Require the rendered plate to surround all four edges of the glyph mesh.
                for (int x = left; x <= right; x++)
                    if (!Teal(x, bottom) || !Teal(x, top)) return false;
                for (int y = bottom; y <= top; y++)
                    if (!Teal(left, y) || !Teal(right, y)) return false;
                return true;
            }
            finally { Destroy(image); }
        }

        private static void CheckStreamOptions(int level, Func<string, Button> buttonFor, Action<bool, string> require)
        {
            bool english = LegacyTitleGameSettings.English;
            string[] topics = english
                ? new[] { "Share funny team stories", "Discuss news", "Quick quiz", "Work out live", "Sing covers", "Share a ramen hack" }
                : new[] { "聊一聊一些战队趣事", "聊聊近期热点新闻", "挑战快速问答", "直播运动锻炼", "翻唱几首歌曲", "展示泡面新吃法" };
            string[] traits = english
                ? new[] { "Integrity", "Intelligence", "Fitness", "Taste", "Diligence" }
                : new[] { "德行", "智力", "体质", "审美", "劳动" };
            var pointer = new PointerEventData(EventSystem.current);
            var hits = new List<RaycastResult>();
            for (int i = 0; i < topics.Length; i++)
            {
                string expected = topics[i];
                if (i > 0)
                    expected += english ? $" ({traits[i - 1]} Lv. {level} recommended)" :
                        level == 1 ? $"(社会属性[{"德智体美劳"[i - 1]}]达到1级)" : $"(建议{traits[i - 1]}达到{level}级)";
                var button = buttonFor($"Player Career April Choice {i}");
                require(button != null && button.IsInteractable(), $"Stream option {i} must remain available below the recommended level.");
                var label = button.GetComponentInChildren<Text>();
                var ink = label.canvasRenderer.GetMesh();
                var layout = label.cachedTextGenerator;
                require(label.text == expected && label.isActiveAndEnabled && !label.canvasRenderer.cull &&
                    layout.lineCount == 1 && layout.characterCountVisible >= expected.Length &&
                    ink != null && ink.vertexCount >= 4 * expected.Count(c => !char.IsWhiteSpace(c)),
                    $"Render all of '{expected}' on one line. Got '{label.text}' with {layout.characterCountVisible} visible characters.");

                var face = button.targetGraphic.rectTransform;
                Vector2 OnFace(Vector3 point) => face.InverseTransformPoint(label.rectTransform.TransformPoint(point));
                Vector2 min = OnFace(ink.bounds.min), max = OnFace(ink.bounds.max);
                Rect rect = face.rect;
                require(min.x >= rect.xMin + 16 && max.x <= rect.xMax - 16 &&
                    min.y >= rect.yMin + 2 && max.y <= rect.yMax - 2 && min.x < max.x && min.y < max.y,
                    $"Keep '{expected}' clear of the button edges. Ink {min} to {max}, button {rect}.");
                pointer.position = RectTransformUtility.WorldToScreenPoint(label.canvas.worldCamera, face.TransformPoint(rect.center));
                EventSystem.current.RaycastAll(pointer, hits);
                require(hits.Count > 0 && ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject) == button.gameObject,
                    $"The pointer must reach '{expected}' before selecting a stream topic.");
            }
        }

        private IEnumerable InspectPreparationGuide(Action<string> press, Action<bool, string> require,
            Func<string, string> snapshot, bool dismiss = false)
        {
            var guide = GetComponentInChildren<LegacyPlayerCareerPreparationGuide>();
            if (guide == null)
                yield break;

            for (int i = 0; i < 3; i++)
            {
                int page = guide.Step;
                yield return null;
                if (!guide.AwaitingCommand && guide.Printing)
                {
                    press("Read Career Preparation Guide");
                    require(guide.Step == page && !guide.Printing, "A first click must reveal one complete line.");
                }
                if (snapshot != null)
                {
                    while (guide.Printing) yield return null;
                    if (page <= 2)
                    {
                        var board = guide.transform.parent;
                        var recommendations = board.GetComponentsInChildren<Button>()
                            .Where(button => button.name.StartsWith("Coach Suggested Ban ")).ToArray();
                        var active = board.Find("BanPanel/BanBlue").GetChild(0).Find("select");
                        var hand = board.Find("BanPanel/Controller/Hand").GetComponent<Toggle>();
                        var clock = board.Find("BlueTimer").GetComponentInChildren<Text>();
                        require(recommendations.Length == 3 && recommendations.All(b => !b.IsInteractable()) &&
                            recommendations.Select(b => b.name).Distinct().Count() == 3 &&
                            active.gameObject.activeInHierarchy && hand.isOn && !hand.IsInteractable() &&
                            clock != null && clock.text == "3", "The coach should preview three bans and hold the first turn.");
                    }
                    string file = snapshot("DraftGuide" + page);
                    foreach (var frame in WaitForScreen(file)) yield return frame;
                    var tip = guide.transform.Find("Animation");
                    var card = (RectTransform)tip.Find("Dismiss Career Preparation Guide");
                    require(GuideFrameVisible(file, card), $"Missing rendered guide frame at step {page}.");
                    var portrait = card.Find("Head").GetComponent<Image>();
                    var outline = guide.transform.Find("TargetRect/shan").GetComponent<Image>();
                    var speech = guide.GetComponentInChildren<LegacyPlayerCareerDialogueReveal>().GetComponent<Text>();
                    require(portrait.sprite != null && portrait.material.shader.name == "Custom/UIGradientAlpha" &&
                        outline.sprite != null && outline.gameObject.activeInHierarchy == (guide.AwaitingCommand || page == 8) &&
                        tip.Find("Arrow").gameObject.activeInHierarchy == guide.AwaitingCommand &&
                        tip.Find("SideArrow").gameObject.activeInHierarchy == (page == 8) &&
                        !speech.resizeTextForBestFit && speech.fontSize == 20 &&
                        speech.cachedTextGenerator.characterCountVisible >= speech.text.TrimEnd().Length,
                        $"Check coach, focus and complete tutorial text for page {page}.");
                }
                if (guide.AwaitingCommand)
                {
                    if (dismiss)
                    {
                        press("Dismiss Career Preparation Guide");
                        yield return null;
                        require(!guide.gameObject.activeInHierarchy, "The guide must close without advancing setup.");
                    }
                    yield break;
                }
                press("Read Career Preparation Guide");
                require(guide.Step == page + 1, "Advance only one page at a time.");
            }
            throw new InvalidOperationException("Too many guide pages before the next preparation command.");
        }

        private IEnumerator CheckPreview(string phase, Action<string> press, Action<bool, string> require,
            Func<string, string> snapshot, Func<string, Button> buttonFor)
        {
            string root = Application.persistentDataPath;
            bool discard = phase == "Preview-discard";
            if (discard)
            {
                phase = "Preview-draft";
                var capture = snapshot;
                snapshot = name => capture("Discard" + name);
            }
            bool liveRetry = phase is "Preview-finalPlay" or "Preview-finalDefend";
            bool inspectFinal = liveRetry || phase is "Preview-finalWin" or "Preview-finalLoss";
            bool champion = phase is "Preview-win" or "Preview-rollback" or "Preview-finalWin";
            string finalFixture = Path.Combine(Application.dataPath, "..", "Samples",
                phase switch
                {
                    "Preview-finalLoss" => "LGRetry.json",
                "Preview-finalPlay" or "Preview-finalDefend" => "LGCurrent.json",
                    "Preview-interview" => "Interview.json",
                    _ => "LG.json"
                });
            if (phase is "Preview-win" or "Preview-live" or "Preview-interview" || inspectFinal)
            {
                string file = Path.Combine(root, "legacy-player-career." + Guid.NewGuid().ToString("N") + ".json");
                File.Copy(finalFixture, file);
                File.SetLastWriteTimeUtc(file, DateTime.UtcNow);
            }
            while (!GetComponentsInChildren<Button>().Any(b => b.name == "Enter Career Game")) yield return null;
            yield return null;
            if (phase == "Preview-exit")
            {
                press("Exit Career Game");
                yield return null;
                press("Cancel Career Exit");
                yield return null;
                press("Exit Career Game");
                yield return null;
                // The menu must quit the process itself. Do not let the driver's normal exit mask a dead confirmation.
                bool expired = false;
                Application.quitting += () =>
                {
                    if (!expired) Debug.Log("Standalone phase passed: Preview-exit");
                };
                press("Confirm Career Exit");
                // A Windows close request can be deferred until the following player update.
                yield return new WaitForSecondsRealtime(2f);
                expired = true;
                throw new InvalidOperationException("The exit confirmation did not close the player.");
            }
            press("Enter Career Game");
            yield return null;
            press("Open Career Story Mode");
            yield return null;
            if (phase is "Preview-new" or "Preview-draft")
            {
                press("Open Player Career");
                yield return null;
                press("Select Player Career Chapter 1");
                while (loadingProfile) yield return null;
                require(playerCareer.StandaloneCareer.Date == new DateTime(2017, 4, 8), "Wrong new story date.");
                for (int n = 0; n < 10; n++)
                {
                    yield return null;
                    PressStoryLine(press, n is 2 or 8 ? "Player Career Dialogue Choice 0" : "Advance Player Career Story");
                }
                yield return null;
                var fields = GetComponentsInChildren<InputField>();
                var nameField = fields.Single(f => f.name == "Player Career Name");
                var idField = fields.Single(f => f.name == "Player Career ID");
                nameField.text = "林舟";
                string nickname = phase == "Preview-draft" ? "WinterWolf" : "Pilot";
                idField.text = nickname;
                yield return null;
                LegacyCareerPreviewValidation.CheckText(nameField, "林舟");
                LegacyCareerPreviewValidation.CheckText(idField, nickname);
                Debug.Log($"Registration text rendered at {Screen.width}x{Screen.height}.");
                press("Create Player Career Player");
                yield return null;
                var record = LegacyPlayerCareerStore.Discover(root).First().Checkpoint.Value;
                require(record.node == "invite:40" && record.rosterVersion == 3483620, "New chapter registration did not persist.");
                Debug.Log("Preview registration 2017-04-08 roster=3483620.");
                if (phase == "Preview-new")
                    yield break;
            }
            else
                press("Continue Latest Player Career");
            while (loadingProfile) yield return null;
            yield return null;
            var career = playerCareer.StandaloneCareer;
            var saved = LegacyPlayerCareerStore.Discover(root).First().Checkpoint.Value;
            string expected = phase switch
            {
                "Preview-pay" => saved.node.StartsWith("interview:", StringComparison.Ordinal) ? saved.node : null,
                "Preview-stream" => "salary:thanks",
                "Preview-loss" => "may:june:live:90",
                "Preview-retry" => "may:lg:loss:options",
                "Preview-win" or "Preview-finalWin" or "Preview-live" or "Preview-finalPlay" or "Preview-finalDefend" => "may:lg:chess",
                "Preview-finalLoss" => "may:lg:morning:6",
                "Preview-interview" => "interview:3:start",
                "Preview-rollback" => "may:lg:win:options",
                "Preview-resume" or "Preview-draft" => "invite:40",
                _ => throw new InvalidOperationException("Unknown preview phase.")
            };
            if (phase is "Preview-stream" or "Preview-loss")
                require(LegacyTitleGameSettings.English == Environment.GetCommandLineArgs().Contains("-checkEnglish"),
                    $"{phase} must use the requested language.");
            require(career != null && career.Node.id == expected && saved.node == expected, "Failed to resume the selected node.");
            int money = career.Money, fans = career.CareerFans;
            Debug.Log($"Preview start {career.Date:yyyy-MM-dd} {expected} balance={money} fans={fans}.");
            if (phase == "Preview-resume")
            {
                require(saved.rosterVersion == 3483620 && saved.nickname == "Pilot", "New character not restored.");
                PressStoryLine(press, "Advance Player Career Story");
                require(career.Node.id != expected, "New character cannot advance.");
                yield break;
            }
            if (liveRetry || phase == "Preview-live")
            {
                require(saved.rosterVersion == 3483620, "Use the completed LG draft and its original roster.");
                foreach (var frame in PlayLiveFinal(career, press, buttonFor, snapshot, require,
                    phase == "Preview-finalDefend" ? ManualPlan.Withdraw :
                    phase == "Preview-finalPlay" ? ManualPlan.Focus : ManualPlan.Standard))
                    yield return frame;
                if (!liveRetry) yield break;
                champion = career.Node.id.StartsWith("may:lg:win:", StringComparison.Ordinal);
            }
            require(saved.rosterVersion == (liveRetry || champion || phase == "Preview-draft" ? 3483620 : 0), "The route changed roster version.");
            if (phase == "Preview-interview")
            {
                foreach (var frame in InspectInterview(career, snapshot, press, require)) yield return frame;
                yield break;
            }
            if (phase is "Preview-retry" or "Preview-rollback")
            {
                if (champion)
                {
                    // Prior training and interview choices affect the balance going into the final.
                    var before = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(File.ReadAllText(finalFixture));
                    int opening = LegacyPlayerCareer.MoneyFor(before);
                    require(before.node == "may:lg:chess" && before.rosterVersion == saved.rosterVersion &&
                        career.QualifierTitle == "城市冠军" && money == opening + 500,
                        $"Lost champion title or prize. Opening {opening}, restored {money}.");
                }
                press("Player Career Qualifier Ending Choice 0");
                while (loadingProfile) yield return null;
                require(career.Node.id == "may:lg:morning:6" && career.Money == money - (champion ? 500 : 0) &&
                    career.QualifierTitle != "城市冠军", "Incorrect LG retry.");
                var restored = LegacyPlayerCareerStore.Discover(root).First();
                var resumed = new LegacyPlayerCareer(restored.Store, restored.Checkpoint.Value);
                require(resumed.Node.id == career.Node.id && resumed.Money == career.Money &&
                    resumed.QualifierTitle == career.QualifierTitle, "LG retry was not saved.");
                Debug.Log($"Preview retry {career.Node.id} balance={career.Money}.");
                yield break;
            }

            int salary = 0;
            bool heroSelected = false;
            int streamRound = phase == "Preview-loss" ? 1 : 0;
            for (int step = 0; step < 600; step++)
            {
                var node = career.Node;
                if (inspectFinal && (node.id.StartsWith("may:lg:loss:", StringComparison.Ordinal) ||
                    node.id.StartsWith("may:lg:win:", StringComparison.Ordinal)))
                    foreach (var frame in InspectFinalFrame(career, champion, snapshot, require))
                        yield return frame;
                if (node.id == "salary:notice") salary = career.CareerSalary;
                if (node.id == "salary:thanks" && phase == "Preview-pay" ||
                    node.id == "may:june:live:90" && phase == "Preview-stream" ||
                    node.action == "QualifierEndingOptions")
                {
                    if (inspectFinal)
                    {
                        foreach (var frame in InspectFinalRetry(career, champion, money, fans, snapshot, press, require))
                            yield return frame;
                        yield break;
                    }
                    bool valid = phase switch
                    {
                        "Preview-pay" => salary > 0 && career.Money == money + salary && career.CareerFans == fans + 300,
                        "Preview-stream" => career.Money == money && career.CareerFans == fans + 40,
                        "Preview-loss" => node.id == "may:lg:loss:options" && career.Money == money && career.CareerFans == fans + 80,
                        "Preview-win" => node.id == "may:lg:win:options" && career.Money == money + 500 &&
                            career.QualifierTitle == "城市冠军",
                        _ => false
                    };
                    if (phase is "Preview-stream" or "Preview-loss")
                        require(streamRound == (phase == "Preview-stream" ? 1 : 3), "Inspect all three June stream questions across both saves.");
                    require(valid, $"Incorrect rewards at {node.id}, balance={career.Money}, fans={career.CareerFans}.");
                    Debug.Log($"Preview end {career.Date:yyyy-MM-dd} {node.id} balance={career.Money} fans={career.CareerFans}.");
                    yield break;
                }
                if (node.action == "Rest")
                {
                    foreach (var control in new[] { "Use Original Player Career Bed", "Advance Player Career Rest",
                        "Player Career Rest Choice 0", "Advance Player Career Rest", "Advance Player Career Rest" })
                    {
                        yield return null;
                        press(control);
                    }
                    yield return null;
                    continue;
                }
                if (career.FirstScrimTransition || node.action == "CareerCalendarTransition")
                {
                    // Advance the same animation clock in larger steps. A2 checks both clips in real time.
                    playerCareer.AdvancePracticeMatch(.25f);
                    yield return null;
                    step--;
                    continue;
                }
                if (career.AwaitingDraftConfirmation)
                {
                    yield return null;
                    var picks = career.PracticeDraftDecisions.Select(d => d.HeroId).ToArray();
                    require(picks.Length == 16 && picks.Distinct().Count() == 16 &&
                        GetComponentsInChildren<Button>().All(button => button.name != "Continue Player Career Preparation"),
                        "A completed draft must wait for the player to confirm before opening duties.");
                    if (phase == "Preview-draft")
                    {
                        foreach (var frame in WaitForScreen(snapshot("DraftReady"))) yield return frame;
                        var board = GetComponentsInChildren<LegacyPlayerCareerDraftPlayback>().Single();
                        var labels = board.GetComponentsInChildren<Text>();
                        foreach (string expectedLabel in new[] { "WinterWolf", "WolfPack" })
                            require(labels.Any(t => t.text == expectedLabel &&
                                    t.cachedTextGenerator.characterCountVisible >= t.text.Length && t.cachedTextGenerator.vertexCount > 4),
                                $"Render the full registration-length draft name {expectedLabel}.");
                    }
                    if (discard)
                    {
                        var playback = GetComponentsInChildren<LegacyPlayerCareerDraftPlayback>().Single();
                        require(playback.CaptureReturn(), "The finished board must accept Return.");
                        playerCareer.ConfirmPreparationFromKeyboard();
                        require(!playback.TakeReturn(), "A Return press must be consumed once.");
                    }
                    else
                        press("Confirm Player Career Draft");
                    yield return null;
                    require(!career.AwaitingDraftConfirmation && career.Node.action == "PracticeDuty" &&
                        career.PracticeDraftDecisions.Select(d => d.HeroId).SequenceEqual(picks) &&
                        GetComponentsInChildren<Button>().Any(button => button.name == "Continue Player Career Preparation"),
                        "One confirmation opens duties without skipping them or rerolling a pick.");
                    continue;
                }
                if (node.action == "PracticeTutorial" && !career.PracticeDraftStarted)
                {
                    foreach (var frame in InspectPreparationGuide(press, require, phase == "Preview-draft" ? snapshot : null))
                        yield return frame;
                }
                else if (phase != "Preview-draft" && node.action is "PracticeDuty" or "PracticeTalents" or "PracticeTactics")
                {
                    foreach (var frame in InspectPreparationGuide(press, require, null)) yield return frame;
                }
                if (phase == "Preview-draft" && node.action == "PracticeDuty")
                {
                    foreach (var frame in InspectCareerSwap(career, press, require, snapshot, discard)) yield return frame;
                    yield break;
                }
                if (node.action == "PracticeChess")
                {
                    while (!playerCareer.StandaloneMatchReady) yield return null;
                    playerCareer.PlayStandaloneFinal(champion);
                    yield return null;
                    continue;
                }
                if (node.action == "PracticeTutorial" && career.PracticeDraftStarted)
                {
                    while (career.Node.action == "PracticeTutorial") yield return null;
                    // The autonomous draft completes in Update, before this frame's canvas pass.
                    yield return null;
                    continue;
                }
                // The calendar can replace the entire dialogue from Update this frame.
                // Let the new canvas render before testing the actual pointer target.
                yield return null;
                if (node.id != career.Node.id || node.action != career.Node.action)
                    throw new InvalidOperationException($"The story advanced without input at {node.id}.");
                Debug.Log($"Preview step {career.Date:MM-dd} {node.id} {node.action}");
                bool choices = node.choices is { Length: > 0 };
                if (node.id is "may:june:live:34" or "may:june:live:190")
                {
                    bool intro = node.id == "may:june:live:34";
                    var speech = GetComponentsInChildren<Text>().Single(t => t.name == "Player Career Qualifier Line");
                    var subtitles = speech.transform.parent;
                    var speaker = subtitles.Find("NameBG/Name").GetComponent<Text>();
                    string expectedLine = intro
                        ? LegacyTitleGameSettings.Localize("那大家准备一下，我让化妆师给大家简单化个妆，一会我们就开始了。",
                            "Get ready. I'll have the makeup artist give everyone a quick touch-up. We'll start soon.")
                        : LegacyTitleGameSettings.Localize("感谢你们的支持。期待我们的下次合作。",
                            "Thanks for your support. We look forward to working with you again.");
                    string file = snapshot(intro ? "StreamStaffIntro" : "StreamStaffClose");
                    foreach (var frame in WaitForScreen(file)) yield return frame;
                    require(speaker.text == LegacyTitleGameSettings.Localize("痘痘音平台工作人员", "Doudouyin staff") &&
                        speech.text == expectedLine && !subtitles.Find("Portrait").gameObject.activeSelf &&
                        new[] { speaker, speech }.All(t => t.isActiveAndEnabled && !t.canvasRenderer.cull &&
                            t.cachedTextGenerator.characterCountVisible >= t.text.Length && t.cachedTextGenerator.vertexCount > 4),
                        $"Show the full stream line and staff name separately without a portrait at {node.id}.");
                    require(StreamNameOnPlate(file, speaker), $"Keep every letter of the staff name on the coloured plate at {node.id}.");
                }
                if (node.action == "AprilLivePerformance")
                {
                    int level = career.Date.Month - 3;
                    require(level is >= 1 and <= 3 && node.choices?.Length == 6, $"Missing stream choices at {node.id}.");
                    string screen = level == 3 ? $"StreamOptions{++streamRound}" : $"StreamOptionsLv{level}";
                    foreach (var frame in WaitForScreen(snapshot(screen))) yield return frame;
                    CheckStreamOptions(level, buttonFor, require);
                }
                if (node.action == "OpenUICreateTeam")
                {
                    var team = GetComponentsInChildren<InputField>().Single(f => f.name == "Player Career Team Name");
                    string clubName = phase == "Preview-draft" ? "WolfPack" : "New Five";
                    team.text = clubName;
                    yield return null;
                    LegacyCareerPreviewValidation.CheckText(team, clubName);
                    press("Select Player Career Team Logo 3");
                    yield return null;
                    foreach (var frame in WaitForScreen(snapshot("DraftTeam"))) yield return frame;
                }
                string id = node.action switch
                {
                    "OpenMap" => "Visit Original Career Training Room",
                    "OpenUICreateTeam" => "Create Player Career Team",
                    "ResearchTutorial" => "Advance Player Career Research Tutorial",
                    "PracticeOpponent" => "Confirm Player Career Practice Opponent",
                    "TrainingPlan" => "Confirm Player Career Training Plan",
                    "TrainingHero" => heroSelected ? "Confirm Player Career Training Hero" : "Select Player Career Training Hero 1",
                    "TrainingResult" => "Confirm Player Career Training Result",
                    "SettlementLevelUp" => "Advance Player Career Settlement Level Up",
                    "QualifierAllocatePoints" => "Confirm Player Career Qualifier Ability Points",
                    "PracticeLineup" => "Confirm Player Career Practice Lineup",
                    "PracticePreferences" => "Proceed to Player Career Draft Tutorial",
                    "PracticeTutorial" => "Skip Player Career Draft Tutorial",
                    "PracticeDuty" or "PracticeTalents" => "Continue Player Career Preparation",
                    "PracticeTactics" => "Start Player Career Practice Match",
                    "PracticeResult" => "Confirm Player Career Match Result",
                    _ when node is LegacyPlayerCareer.InterviewNode question && choices =>
                        "Player Career Interview Answer " + LegacyCareerPreviewValidation.BestInterviewAnswer(question.scoreDelta),
                    _ when career.IsInterviewNarrative => "Advance Player Career Interview",
                    _ when career.IsAprilNarrative => choices ? "Player Career April Choice " + (node.id == "may:june:live:10" ? 1 : 0) :
                        "Advance Player Career April Story",
                    _ when career.IsQualifierNarrative => "Advance Player Career Qualifier Story",
                    _ when career.CanVisitFreeTime => "Finish Career Free Time",
                    _ => choices ? "Player Career Dialogue Choice 0" : "Advance Player Career Story"
                };
                heroSelected = node.action == "TrainingHero" && !heroSelected;
                if (node.action == "PracticeLineup") UnityEngine.Random.InitState(1);
                PressStoryLine(press, id);
                yield return null;
            }
            throw new InvalidOperationException("Preview route failed to reach the next checkpoint.");
        }
    }
#endif
}
#endif
