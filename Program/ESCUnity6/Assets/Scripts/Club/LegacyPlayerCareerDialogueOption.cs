using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    // UICareerDialogueOption. The serialized prefab contains its selected colors.
    [DisallowMultipleComponent]
    internal sealed class LegacyPlayerCareerDialogueOption : MonoBehaviour, IPointerEnterHandler,
        IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        private Button button;

        internal static void Bind(GameObject item)
        {
            if (!item.TryGetComponent<LegacyPlayerCareerDialogueOption>(out _))
                item.AddComponent<LegacyPlayerCareerDialogueOption>();
        }

        private void OnEnable()
        {
            button = GetComponent<Button>();
            Highlight(button, false);
        }

        internal static void Highlight(Button button, bool selected)
        {
            button.transform.Find("select/Image").GetComponent<Image>().color = selected
                ? new Color32(43, 184, 170, 255) : new Color32(178, 178, 178, 255);
            button.GetComponentInChildren<Text>(true).color = new Color32(255, 255, 255, (byte)(selected ? 255 : 166));
        }

        public void OnPointerEnter(PointerEventData data)
        {
            if (!button.IsInteractable())
                return;
            LegacyPlayerCareerInterfaceAudio.Play(button, LegacyPlayerCareerInterfaceAudio.Cue.Hover);
            if (button.navigation.mode == Navigation.Mode.Explicit)
                button.Select();
            Highlight(button, true);
        }

        public void OnPointerExit(PointerEventData data) => Highlight(button,
            EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject);
        public void OnSelect(BaseEventData data) => Highlight(button, button.IsInteractable());
        public void OnDeselect(BaseEventData data) => Highlight(button, false);
    }
}
