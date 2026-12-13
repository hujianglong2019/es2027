using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using static ESportsClub.Club.LegacyOpeningBusinessView;
using static ESportsClub.Club.LegacyOpeningScheduleView;

namespace ESportsClub.Club
{
    internal sealed class LegacyPlayerCareerSocialView
    {
        private readonly RectTransform root;
        private readonly Text rank, fans, empty;
        private readonly Text[] rows = new Text[10];

        internal LegacyPlayerCareerSocialView(Transform parent, Font font)
        {
            root = Rect("Player Career Social", parent, Vector2.zero, Vector2.one);
            root.gameObject.AddComponent<Image>().color = new Color(.025f, .04f, .057f, .92f);
            var window = Rect("Player Career Social Window", root, new Vector2(.21f, .10f), new Vector2(.82f, .90f));
            window.gameObject.AddComponent<Image>().color = new Color(.048f, .073f, .10f);
            rank = Label("Player Career Social Rank", window, font, "", 28, new Vector2(.06f, .86f),
                new Vector2(.73f, .97f), TextAnchor.MiddleLeft);
            fans = Label("Player Career Social Fans", window, font, "", 22, new Vector2(.06f, .76f),
                new Vector2(.94f, .86f), TextAnchor.MiddleLeft);
            AddButton("Close Player Career Social", window, font, "关闭", new Vector2(.78f, .87f), new Vector2(.94f, .95f), Hide);
            empty = Label("Player Career Social Empty", window, font, "暂无动态", 21, new Vector2(.06f, .56f),
                new Vector2(.94f, .72f), TextAnchor.MiddleLeft);
            for (int index = 0; index < rows.Length; index++)
            {
                float bottom = .666f - index * .067f;
                rows[index] = Label($"Player Career Social Notice {index}", window, font, "", 20,
                    new Vector2(.06f, bottom), new Vector2(.94f, bottom + .062f), TextAnchor.MiddleLeft);
            }
            Hide();
        }

        internal void Show(LegacyPlayerCareer career)
        {
            root.SetAsLastSibling();
            root.gameObject.SetActive(true);
            rank.text = $"{career.CareerSocialTitle}　Lv. {career.CareerSocialLevel}";
            string threshold = career.CareerSocialNextLevel == 0 ? "" : $"　下一级 {career.CareerSocialNextLevel} 粉丝";
            fans.text = $"{career.CareerFans} 粉丝　社交工资 +{(career.CareerSocialLevel - 1) * 100}G{threshold}";
            var posts = career.CareerSocialHistory.ToArray();
            empty.gameObject.SetActive(posts.Length == 0);
            for (int index = 0; index < rows.Length; index++)
            {
                rows[index].gameObject.SetActive(index < posts.Length);
                if (index < posts.Length)
                    rows[index].text = career.CareerSocialCopy(posts[index]);
            }
        }

        internal void Hide() => root.gameObject.SetActive(false);
    }
}
