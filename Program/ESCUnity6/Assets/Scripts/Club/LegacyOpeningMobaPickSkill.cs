using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningMobaPickSkill : MonoBehaviour
    {
        [SerializeField] private Text skillName;
        [SerializeField] private Image typeIcon, targetIcon;
        [SerializeField] private LegacyRosterSegmentedBar stars;

        internal void EnableHint()
        {
            skillName.raycastTarget = targetIcon.raycastTarget = true;
            if (typeIcon != null)
                typeIcon.raycastTarget = true;
        }

        internal void Show(string name, Sprite type, Sprite target, int level)
        {
            skillName.text = name;
            if (typeIcon != null)
                typeIcon.sprite = type;
            targetIcon.sprite = target;
            stars.Show(level / 5f);
            gameObject.SetActive(true);
        }
    }
}
