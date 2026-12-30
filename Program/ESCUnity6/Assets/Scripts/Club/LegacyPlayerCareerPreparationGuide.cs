using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    // The first friendly uses the nine original StartMatch steps. Selecting a real
    // footer control is the only path through this guide that changes the career.
    internal sealed class LegacyPlayerCareerPreparationGuide : MonoBehaviour
    {
        private readonly Image[] shade = new Image[4];
        private readonly Vector3[] corners = new Vector3[4];
        private RectTransform panel, focus, card, arrow, sideArrow;
        private Button advance, command;
        private Text speech, hint;
        private LegacyPlayerCareerDialogueReveal reveal;
        private LegacyPlayerCareer owner;
        private int step, seen, opened;
        private bool Pointing => step is 2 or 4 or 6 or 9;
        internal int Step => step;
        internal bool Printing => reveal.Printing;
        internal bool AwaitingCommand => Pointing;

        internal static LegacyPlayerCareerPreparationGuide Create(Transform parent, Font font, bool draft)
        {
            var prefab = Resources.Load<GameObject>("PlayerCareer/Practice/preparation_guide");
            var instance = Instantiate(prefab, parent, false);
            var guide = instance.AddComponent<LegacyPlayerCareerPreparationGuide>();
            guide.Bind(font, draft);
            instance.SetActive(false);
            return guide;
        }

        private void Bind(Font font, bool draft)
        {
            panel = (RectTransform)transform;
            panel.offsetMin = panel.offsetMax = Vector2.zero;
            gameObject.name = "Original Career Preparation Guide";
            focus = (RectTransform)panel.Find("TargetRect");
            card = (RectTransform)panel.Find("Animation");
            arrow = (RectTransform)card.Find("Arrow");
            sideArrow = (RectTransform)card.Find("SideArrow");
            speech = card.Find("bg/TextContent").GetComponent<Text>();
            speech.name = draft ? "Player Career Draft Tutorial Dialogue" : "Player Career Preparation Tutorial Dialogue";
            hint = card.Find("bg/TextContent2").GetComponent<Text>();
            speech.font = hint.font = font;
            // Best fit can shrink an entire Chinese prompt to fit a single line.
            // Reserve three rows at the original size above the separate hint.
            speech.resizeTextForBestFit = false;
            speech.fontSize = 20;
            speech.lineSpacing = 1.08f;
            hint.resizeTextForBestFit = true;
            hint.resizeTextMinSize = 14;
            hint.resizeTextMaxSize = 18;
            speech.rectTransform.sizeDelta = new Vector2(365, 111);
            speech.rectTransform.anchoredPosition = new Vector2(445, -70);
            hint.rectTransform.anchoredPosition = new Vector2(445, -148);
            hint.rectTransform.sizeDelta = new Vector2(370, 50);
            reveal = speech.gameObject.AddComponent<LegacyPlayerCareerDialogueReveal>();
            var sides = new[] { "Top", "Bottom", "Left", "Right" };
            for (int i = 0; i < shade.Length; i++)
            {
                shade[i] = panel.Find("Cover_" + sides[i]).GetComponent<Image>();
                shade[i].raycastTarget = true;
            }
            advance = GuideButton(panel.Find("Cover"), "Read Career Preparation Guide");
            advance.image.color = Color.clear;
            advance.onClick.AddListener(ReadNext);
            var dismiss = GuideButton(card.Find("bg"), "Dismiss Career Preparation Guide");
            dismiss.onClick.AddListener(() => { if (Pointing) Close(); else ReadNext(); });
        }

        private static Button GuideButton(Transform item, string label)
        {
            item.name = label;
            var image = item.GetComponent<Image>();
            image.raycastTarget = true;
            var button = item.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        internal void Show(LegacyPlayerCareer career, int stage, Button target)
        {
            if (owner != career)
            {
                owner = career;
                seen = 0;
            }
            if (stage < 0 || career.IsFollowUpMatch || !TutorialEnabled)
            {
                Close();
                return;
            }
            int bit = 1 << stage;
            if ((seen & bit) != 0)
            {
                if (command != target || step < 2 * stage + 1 || stage < 3 && step > 2 * stage + 2)
                    Close();
                return;
            }
            seen |= bit;
            command = target;
            gameObject.SetActive(true);
            panel.SetAsLastSibling();
            ShowStep(2 * stage + 1);
        }

        private void ShowStep(int value)
        {
            step = value;
            opened = Time.frameCount;
            bool tactic = step == 8;
            bool highlight = Pointing || tactic;
            speech.text = LegacyPlayerCareerPreparationView.GuideLine(step);
            hint.text = Pointing
                ? Localize("点击高亮按钮继续，点此关闭引导", "Click the highlighted button or click here to dismiss.")
                : Localize("按任意键继续", "Press any key to continue");
            hint.enabled = false;
            reveal.Begin(speech);
            card.anchoredPosition = Pointing ? new Vector2(638, -194) :
                tactic ? new Vector2(4, 133) : new Vector2(0, -334);
            arrow.gameObject.SetActive(Pointing);
            sideArrow.gameObject.SetActive(tactic);
            advance.gameObject.SetActive(!Pointing);
            advance.image.rectTransform.sizeDelta = panel.rect.size;
            // The eighth panel overlaps the centre of the screen. Keep its
            // transparent reading surface in front, including at 720p.
            if (!Pointing)
                advance.transform.SetAsLastSibling();
            focus.gameObject.SetActive(highlight);
            foreach (var side in shade)
                side.gameObject.SetActive(highlight);
            if (highlight)
                FitFocus();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (panel == null || step == 0 || !isActiveAndEnabled)
                return;
            advance.image.rectTransform.sizeDelta = panel.rect.size;
            if (step == 8 || Pointing && command != null)
                FitFocus();
        }

        private void FitFocus()
        {
            var area = panel.rect;
            var target = new Rect(156.5f, 249, 599, 182);
            if (Pointing)
            {
                ((RectTransform)command.transform).GetWorldCorners(corners);
                Vector2 min = panel.InverseTransformPoint(corners[0]);
                Vector2 max = panel.InverseTransformPoint(corners[2]);
                Vector2 size = Vector2.Max(max - min, new Vector2(217, 60));
                target = new Rect((min + max - size) * .5f, size);
                var tip = new Vector2(target.center.x, target.yMax + 28) - card.anchoredPosition;
                arrow.anchoredPosition = tip;
                var line = (RectTransform)arrow.Find("Line");
                float length = Mathf.Max(6, -tip.y - 125);
                line.sizeDelta = new Vector2(3, length);
                line.anchoredPosition = new Vector2(0, length * .5f + 8);
            }
            focus.anchoredPosition = target.center;
            focus.sizeDelta = target.size;
            Set(shade[0], area.xMin, target.yMax, area.xMax, area.yMax);
            Set(shade[1], area.xMin, area.yMin, area.xMax, target.yMin);
            Set(shade[2], area.xMin, target.yMin, target.xMin, target.yMax);
            Set(shade[3], target.xMax, target.yMin, area.xMax, target.yMax);

            static void Set(Image image, float left, float bottom, float right, float top)
            {
                image.rectTransform.anchoredPosition = new Vector2(left + right, top + bottom) * .5f;
                image.rectTransform.sizeDelta = new Vector2(right - left, top - bottom);
            }
        }

        // Submit belongs to the text until the guide is pointing to the
        // actual footer action. It must not both reveal a line and confirm.
        internal bool ReadFromKeyboard()
        {
            if (!isActiveAndEnabled || Pointing)
                return false;
            ReadNext();
            return true;
        }

        private void ReadNext()
        {
            if (Pointing)
                return;
            if (reveal.Complete())
                hint.enabled = true;
            else
                ShowStep(step + 1);
        }

        internal void Close()
        {
            gameObject.SetActive(false);
            command = null;
        }

        private void Update()
        {
            reveal.Tick(Time.unscaledDeltaTime);
            hint.enabled = !Printing;
            if (Time.frameCount == opened)
                return;
            if (Input.GetKeyDown(KeyCode.Escape))
                Close();
            else if (!Pointing && (Input.GetMouseButtonDown(1) ||
                Input.anyKeyDown && !Input.GetMouseButtonDown(0) && !Input.GetKeyDown(KeyCode.Return)))
                ReadNext();
        }
    }
}
