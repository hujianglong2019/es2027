using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningScheduleView;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerSocialView
    {
        private readonly RectTransform root, info;
        private readonly Image shade;
        private RawImage location;
        private readonly Button back;
        private readonly Text pay, empty;
        private readonly ScrollRect scroll;
        private readonly RectTransform[] rows = new RectTransform[LegacyPlayerCareer.CareerSocialHistoryLimit];
        private RectTransform story;
        private readonly LegacyPlayerCareerSocialSlide slide;
        private GameObject[] covered;
        internal bool CanAdvance => !IsOpen || slide.Ready;

        internal LegacyPlayerCareerSocialView(Transform parent, Font font)
        {
            root = Rect("Player Career Social", parent, Vector2.zero, Vector2.one);
            shade = root.gameObject.AddComponent<Image>();
            Hide();
            slide = root.gameObject.AddComponent<LegacyPlayerCareerSocialSlide>();
            var window = Object.Instantiate(Resources.Load<GameObject>("PlayerCareer/FreeTime/UICareerSNSPhone"),
                root, false).transform;
            foreach (var label in window.GetComponentsInChildren<Text>(true))
            {
                label.font = font;
                label.supportRichText = false;
                label.resizeTextMaxSize = label.fontSize;
                label.resizeTextMinSize = 15;
                label.resizeTextForBestFit = true;
            }
            back = window.Find("BtnClose").GetComponent<Button>();
            back.name = "Close Player Career Social";
            var rect = (RectTransform)back.transform;
            rect.anchoredPosition = new Vector2(0, rect.anchoredPosition.y);
            back.onClick.AddListener(() => TryClose());
            info = (RectTransform)window.Find("SNS/Info");
            pay = Label("Player Career Social Pay", info, font, "", 20,
                new Vector2(.64f, .875f), new Vector2(.97f, .96f));
            scroll = window.Find("SNS/Scroll View").GetComponent<ScrollRect>();
            // A burst of wheel input must not move every post outside the phone while it rebounds.
            scroll.movementType = ScrollRect.MovementType.Clamped;
            empty = Label("Player Career Social Empty", scroll.viewport, font, "", 22,
                new Vector2(.04f, .80f), new Vector2(.96f, .98f));
            empty.color = Color.black;
            rows[0] = (RectTransform)scroll.content.Find("Item");
            for (int i = 1; i < rows.Length; i++)
                rows[i] = Object.Instantiate(rows[0], scroll.content, false);
            for (int i = 0; i < rows.Length; i++)
                rows[i].name = $"Player Career Social Notice {i}";
        }

        internal void BindStory(RectTransform panel) => story = panel;
        internal bool IsOpen => root.gameObject.activeInHierarchy;
        internal void Show(LegacyPlayerCareer career, RawImage artwork)
        {
            // The schedule owns a blurred crop. The phone uses the original scene without its controls.
            if (artwork != null && artwork.texture != null)
            {
                if (location == null)
                {
                    var frame = Rect("Career Phone Location", root, Vector2.zero, Vector2.one);
                    frame.SetAsFirstSibling();
                    location = frame.gameObject.AddComponent<RawImage>();
                    location.raycastTarget = false;
                    frame.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
                }
                location.texture = artwork.texture;
                location.uvRect = artwork.uvRect;
                location.GetComponent<AspectRatioFitter>().aspectRatio = artwork.GetComponent<AspectRatioFitter>().aspectRatio;
                location.gameObject.SetActive(true);
                shade.color = Color.black;
            }
            Display(career, true);
        }
        internal void ShowOnScene(LegacyPlayerCareer career, Transform artwork)
        {
            if (IsOpen)
                return;
            // Keep the scene art, including the currently browsed district, under the phone.
            covered = root.parent.Cast<Transform>().Where(t => t != root && t != artwork.parent)
                .Concat(artwork.Cast<Transform>()).Where(t => t.gameObject.activeSelf)
                .Select(t => t.gameObject).ToArray();
            foreach (var view in covered)
                view.SetActive(false);
            shade.color = Color.clear;
            Display(career, true);
        }

        internal void ShowInDialogue(LegacyPlayerCareer career) => Display(career, false);

        private static Text At(Transform parent, string path) => parent.Find(path).GetComponent<Text>();

        private void Display(LegacyPlayerCareer career, bool standalone)
        {
            bool continuing = !standalone && root.gameObject.activeSelf && !back.gameObject.activeSelf;
            if (standalone && story != null)
                story.gameObject.SetActive(false);
            shade.enabled = standalone;
            back.gameObject.SetActive(standalone);
            At(back.transform, "Text").text = Localize("返回", "Back");
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            At(info, "Title").text = career.CareerSocialTitle;
            At(info, "LevelBg/Level").text = career.CareerSocialLevel.ToString();
            At(info, "FansText").text = Localize("粉丝", "Fans");
            At(info, "Fans").text = career.CareerFans.ToString();
            At(info, "NextLevelText").text = Localize("下一级", "Next level");
            At(info, "NextLevel").text = career.CareerSocialNextLevel == 0 ? "—" : career.CareerSocialNextLevel.ToString();
            int bonus = (career.CareerSocialLevel - 1) * 100;
            pay.gameObject.SetActive(bonus > 0);
            pay.text = Localize($"工资加成\n+{bonus}G", $"Salary bonus\n+{bonus}G");

            var posts = career.CareerSocialHistory.ToArray();
            empty.gameObject.SetActive(posts.Length == 0);
            empty.text = Localize("暂无动态", "No posts yet.");
            for (int i = 0; i < rows.Length; i++)
            {
                var row = rows[i];
                row.gameObject.SetActive(i < posts.Length);
                if (i < posts.Length)
                    BindNotice(row, career, posts[i]);
            }
            scroll.StopMovement();
            LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            scroll.verticalNormalizedPosition = 1;
            if (!continuing)
                slide.Play((RectTransform)info.parent, (RectTransform)back.transform);
        }

        private static void BindNotice(RectTransform row, LegacyPlayerCareer career, LegacyPlayerCareer.CareerSocialNotice notice)
        {
            var time = At(row, "Time");
            time.text = LegacyPlayerCareer.SocialTime(notice);
            var post = row.Find("Notice");
            var rank = row.Find("LevelChange");
            post.gameObject.SetActive(notice.level == 0);
            rank.gameObject.SetActive(notice.level != 0);
            float extra = 0;
            if (notice.level == 0)
            {
                var text = At(post, "Text");
                text.resizeTextForBestFit = false;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.text = career.OutingCopy(LegacyPlayerCareer.SocialPost(notice.post));
                float height = Mathf.Max(84, Mathf.Ceil(text.preferredHeight));
                extra = height - 84;
                text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                var fans = At(post, "Fans");
                fans.rectTransform.anchoredPosition = new Vector2(-7.2f, -57.4f - extra / 2);
                string change = notice.change.ToString("+0;-0;0");
                fans.text = notice.change == 0 ? "" : Localize($"{change} 粉丝",
                    notice.change is 1 or -1 ? $"{change} fan" : $"{change} fans");
            }
            else
            {
                At(rank, "Text").text = notice.change > 0 ? Localize("升级到", "Promoted to") : Localize("降级到", "Demoted to");
                At(rank, "LevelBg/Level").text = notice.level.ToString();
                At(rank, "Title").text = LegacyPlayerCareer.SocialTitle(notice.level);
                // The original horizontal layout script sized these around the level badge.
                At(rank, "Text").rectTransform.sizeDelta = new Vector2(140, 38);
                ((RectTransform)rank.Find("LevelBg")).anchoredPosition = new Vector2(152, 0);
                var title = At(rank, "Title").rectTransform;
                title.anchoredPosition = new Vector2(206, 0);
                title.sizeDelta = new Vector2(220, 48);
            }
            time.rectTransform.anchoredPosition = new Vector2(-2, 57.1f + extra / 2);
            row.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 163 + extra);
        }

        internal bool TryClose()
        {
            if (!IsOpen || !back.gameObject.activeSelf)
                return false;
            Hide();
            if (story != null)
                story.gameObject.SetActive(true);
            return true;
        }

        internal void Hide()
        {
            root.gameObject.SetActive(false);
            if (location != null)
            {
                location.texture = null;
                location.gameObject.SetActive(false);
            }
            shade.color = new Color(.025f, .04f, .057f, .92f);
            if (covered == null)
                return;
            foreach (var view in covered)
                view.SetActive(true);
            covered = null;
        }
    }
}
