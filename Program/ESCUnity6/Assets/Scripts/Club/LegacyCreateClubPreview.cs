using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyCreateClubPreview : MonoBehaviour
    {
        [SerializeField] private LegacyCreateClubForm form;
        [SerializeField] private GameObject menu;
        [SerializeField] private Button reopen;
        [SerializeField] private GameObject status;

        private void Awake()
        {
            form.Confirmed += ShowUnavailable;
            form.Cancelled += Close;
            reopen.onClick.AddListener(Reopen);
        }

        private void OnDestroy()
        {
            form.Confirmed -= ShowUnavailable;
            form.Cancelled -= Close;
            reopen.onClick.RemoveListener(Reopen);
        }

        private void ShowUnavailable(LegacyCreateClubForm.Request request) => status.SetActive(true);

        private void Close()
        {
            form.gameObject.SetActive(false);
            status.SetActive(false);
            menu.SetActive(true);
            reopen.Select();
        }

        private void Reopen()
        {
            menu.SetActive(false);
            form.gameObject.SetActive(true);
            form.Reopen();
        }
    }
}
