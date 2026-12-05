using System;
using UnityEngine;
using UnityEngine.UI;
using EmailType = ESportsClub.Club.LegacyOpeningSettings.EmailType;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningSettingsView : MonoBehaviour
    {
        [Serializable]
        private struct Entry
        {
            public EmailType type;
            public string label;
        }

        [Serializable]
        private sealed class Page
        {
            public Toggle tab;
            public GameObject content, template;
            public Entry[] entries;

            private Toggle[] rows;
            private bool visited;

            public void Begin() => visited = false;

            public void Open(Func<EmailType, bool> isChecked)
            {
                if (!visited)
                {
                    if (rows == null)
                        CreateRows();
                    for (int i = 0; i < entries.Length; i++)
                        rows[i].SetIsOnWithoutNotify(isChecked(entries[i].type));
                    visited = true;
                }
                content.SetActive(true);
            }

            private void CreateRows()
            {
                rows = new Toggle[entries.Length];
                for (int i = 0; i < entries.Length; i++)
                {
                    GameObject row = i == 0 ? template : Instantiate(template, content.transform);
                    row.name = entries[i].type.ToString();
                    rows[i] = row.GetComponentInChildren<Toggle>(true);
                    rows[i].GetComponentInChildren<Text>(true).text = entries[i].label;
                }
            }

            public void Reset()
            {
                foreach (Toggle row in rows)
                    row.SetIsOnWithoutNotify(false);
            }

            public void Apply(Action<EmailType, bool> setChecked)
            {
                if (!visited)
                    return;
                for (int i = 0; i < entries.Length; i++)
                    setChecked(entries[i].type, rows[i].isOn);
            }
        }

        [SerializeField] private Page blocked, automatic;
        [SerializeField] private Button confirm, reset;

        private LegacyOpeningSettings settings;
        private Page selected;

        public event Action Confirmed;

        private void Awake()
        {
            blocked.tab.onValueChanged.AddListener(isOn =>
            {
                if (isOn && settings != null)
                    Select(blocked);
            });
            automatic.tab.onValueChanged.AddListener(isOn =>
            {
                if (isOn && settings != null)
                    Select(automatic);
            });
            reset.onClick.AddListener(() => selected?.Reset());
            confirm.onClick.AddListener(Apply);
        }

        public void Show(LegacyOpeningSettings state)
        {
            settings = state ?? throw new ArgumentNullException(nameof(state));
            blocked.Begin();
            automatic.Begin();
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            blocked.tab.SetIsOnWithoutNotify(true);
            Select(blocked);
            blocked.tab.Select();
        }

        private void Select(Page page)
        {
            selected = page;
            if (page == blocked)
            {
                automatic.content.SetActive(false);
                blocked.Open(type => !settings.IsEmailEnabled(type));
            }
            else
            {
                blocked.content.SetActive(false);
                automatic.Open(settings.IsEmailAutoConfirmed);
            }
        }

        private void Apply()
        {
            if (!isActiveAndEnabled)
                return;
            var state = settings ?? throw new InvalidOperationException("Opening settings must be shown before confirmation.");
            blocked.Apply((type, isChecked) => state.SetEmailEnabled(type, !isChecked));
            automatic.Apply(state.SetEmailAutoConfirmed);
            selected = null;
            settings = null;
            gameObject.SetActive(false);
            Confirmed?.Invoke();
        }
    }
}
