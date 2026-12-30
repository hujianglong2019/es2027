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

            // The two pages share some IDs but have different original Chinese labels.
            public string Caption => type == EmailType.CupSecretaryEnd
                ? LegacyTitleGameSettings.Localize("打开邮件时领取杯赛奖励", "Claim cup rewards on open")
                : type == EmailType.ClubEndorsementResult
                ? LegacyTitleGameSettings.Localize("打开邮件时领取投资代言款", "Claim plan payouts on open")
                : !LegacyTitleGameSettings.English ? label : type switch
            {
                EmailType.Welcome => "Welcome letter",
                EmailType.MatchPreAnalyze => "League match previews",
                EmailType.LeagueRoundResult => "Round results",
                EmailType.LeagueSeasonResult => "Season results",
                EmailType.LeagueSeasonResultTeam => "Team season results",
                EmailType.CupSponsorRemind => "Cup sponsorship reminders",
                EmailType.CupSecretaryBegin => "Cup start reminders",
                EmailType.CupOfficialBegin => "Official cup opening notices",
                EmailType.CupOfficialEnd => "Official cup results",
                EmailType.Communication_Trade => "Club negotiations",
                EmailType.Communication_Train => "Joint training",
                EmailType.FinanceMonthReport => "Monthly payroll",
                EmailType.FinanceMaintenanceFee => "Monthly maintenance",
                EmailType.MatchResult => "Match results",
                EmailType.PlayerMarket => "Scouting results",
                EmailType.StaffPositionUnlock => "Staff slots unlocked",
                EmailType.StaffRecruitStyleUnlock => "Hiring methods unlocked",
                EmailType.TeamBuildResult_Character => "Team events · Relationships",
                EmailType.TeamBuildResult_Mood => "Team events · Mood",
                EmailType.TeamBuildResult_Morale => "Team events · Morale",
                EmailType.ClubFacilityRomeLevelUp => "Room upgrades",
                EmailType.ClubPublicityResult => "Campaign results",
                _ => label
            };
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

            public void RefreshCaptions()
            {
                if (rows == null)
                    return;
                for (int i = 0; i < entries.Length; i++)
                {
                    var text = rows[i].GetComponentInChildren<Text>(true);
                    // Keep both payment conditions and the staff unlock labels inside the original four columns.
                    text.resizeTextForBestFit = true;
                    text.resizeTextMinSize = 14;
                    text.resizeTextMaxSize = 20;
                    text.text = entries[i].Caption;
                }
            }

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
                }
                RefreshCaptions();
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
        private Action refreshCaptions;

        private void RefreshLanguage()
        {
            // Refresh only the captions. Reopening a page here would discard draft choices.
            refreshCaptions?.Invoke();
            blocked.RefreshCaptions();
            automatic.RefreshCaptions();
        }

        private void OnDestroy() => LegacyTitleGameSettings.PresentationChanged -= RefreshLanguage;

        public event Action Confirmed;

        private void Awake()
        {
            refreshCaptions = LegacyTitleGameSettings.BindCaptions(gameObject);
            LegacyTitleGameSettings.PresentationChanged += RefreshLanguage;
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
            RefreshLanguage();
            blocked.Begin();
            automatic.Begin();
            transform.SetAsLastSibling();
            gameObject.SetActive(true);
            LegacyOpeningModalBackdrop.Show(transform, .9f);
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
            CloseWithoutApplying();
            Confirmed?.Invoke();
        }

        // The next Show rebuilds both draft pages from the committed settings.
        internal void CloseWithoutApplying()
        {
            selected = null;
            settings = null;
            gameObject.SetActive(false);
        }
    }
}
