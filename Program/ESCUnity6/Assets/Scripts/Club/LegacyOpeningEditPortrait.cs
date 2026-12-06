using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    [RequireComponent(typeof(Button))]
    public sealed class LegacyOpeningEditPortrait : MonoBehaviour
    {
        [SerializeField] private Image portrait;
        [SerializeField] private GameObject selected;

        internal RectTransform Rect => (RectTransform)transform;

        internal void Bind(Sprite sprite, UnityAction click)
        {
            portrait.sprite = sprite;
            SetSelected(false);
            GetComponent<Button>().onClick.AddListener(click);
        }

        internal void SetSelected(bool value) => selected.SetActive(value);
    }
}
