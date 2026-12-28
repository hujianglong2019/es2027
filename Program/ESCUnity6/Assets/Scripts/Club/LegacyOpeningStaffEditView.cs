using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using IdentityEdit = ESportsClub.Club.LegacyOpeningStaff.IdentityEdit;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningStaffEditView : MonoBehaviour
    {
        [Serializable]
        private struct StaffSlot
        {
            public Button button;
            public Image portrait;
            public GameObject selected;
        }

        [SerializeField] private TMP_InputField staffName;
        [SerializeField] private Dropdown continent, nation;
        [SerializeField] private GameObject continentLocation, nationLocation;
        [SerializeField] private Button apply, cancel;
        [SerializeField] private StaffSlot[] roster;
        [SerializeField] private ScrollRect portraits;
        [SerializeField] private RectTransform rowTemplate;
        [SerializeField] private LegacyOpeningNationLabel[] nationLabels;
        [SerializeField] private int portraitsPerRow;
        [SerializeField] private float portraitStep, rowGap;
        [SerializeField] private string secretaryName;

        private LegacyOpeningLeague league;
        private LegacyCreateClubConfig config;
        private LegacyOpeningEditNations nations;
        private LegacyOpeningPortraitGrid gallery;
        private IdentityEdit[] edits;
        private int selectedMember;
        private Action refreshCaptions;
        private string defaultSecretaryLabel;
        private static readonly string[][] Portraits =
        {
            PortraitNames("secretary", 5), PortraitNames("coach", 15), PortraitNames("observers", 15),
        };

        internal event Action Closed;

        private static string[] PortraitNames(string prefix, int count) => Enumerable.Range(1, count)
            .Select(i => FormattableString.Invariant($"{prefix}_{i}.png"))
            .OrderBy(file => file, StringComparer.Ordinal).ToArray();

        private void Awake()
        {
            staffName.richText = false;
            for (int i = 0; i < roster.Length; i++)
            {
                int index = i;
                roster[i].button.onClick.AddListener(() =>
                {
                    StoreSelected();
                    SelectMember(index);
                });
            }
            apply.onClick.AddListener(Apply);
            cancel.onClick.AddListener(Close);
        }

        internal void Show(LegacyOpeningLeague state, Role role)
        {
            refreshCaptions ??= LegacyTitleGameSettings.BindCaptions(gameObject);
            refreshCaptions();
            league = state;
            edits = league.CaptureStaffEdits();
            if (edits.Length > roster.Length)
                throw new InvalidOperationException("The staff edit prefab has too few roster slots.");
            config ??= state.IdentityEditConfig;
            nations ??= new LegacyOpeningEditNations(config, nationLabels, continent, nation);
            // The original reuses its nation indexes when a staff member is not in the visible nation list.
            string lastNation = nations.FirstCode;
            for (int i = 0; i < edits.Length; i++)
            {
                var edit = edits[i];
                if (edit.StaffRole == Role.Secretary)
                    continue; // No nationality dropdown for this slot. Preserve the saved sentinel.
                if (nations.Contains(edit.Nation))
                    lastNation = edit.Nation;
                else
                    edits[i] = new IdentityEdit(edit.StaffId, edit.StaffRole, edit.Name, lastNation, edit.Portrait);
            }
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            gallery ??= new LegacyOpeningPortraitGrid(portraits, rowTemplate, portraitsPerRow, portraitStep, rowGap,
                Portraits.Max(files => files.Length), SelectPortrait);
            for (int i = 0; i < roster.Length; i++)
            {
                bool show = i < edits.Length;
                roster[i].button.gameObject.SetActive(show);
                if (show)
                    RenderPortrait(i);
            }
            SelectMember((int)role);
        }

        private void SelectMember(int index)
        {
            selectedMember = index;
            var edit = edits[index];
            bool isSecretary = edit.StaffRole == Role.Secretary;
            for (int i = 0; i < edits.Length; i++)
                roster[i].selected.SetActive(i == index);
            defaultSecretaryLabel = isSecretary && edit.Name == LegacyOpeningLeague.DefaultSecretaryName
                ? LegacyTitleGameSettings.Localize(secretaryName, "Club Secretary") : null;
            staffName.SetTextWithoutNotify(defaultSecretaryLabel ?? edit.Name);
            continentLocation.SetActive(!isSecretary);
            nationLocation.SetActive(!isSecretary);
            if (!isSecretary)
                nations.Show(edit.Nation);
            gallery.Show(Portraits[index], LegacyRosterPortraits.ResolveStaff);
        }

        private void StoreSelected()
        {
            var edit = edits[selectedMember];
            // A portrait change alone must not turn a localized default label into a custom name.
            string name = defaultSecretaryLabel != null && staffName.text == defaultSecretaryLabel ? edit.Name : staffName.text;
            edits[selectedMember] = new IdentityEdit(edit.StaffId, edit.StaffRole, name,
                edit.StaffRole == Role.Secretary ? edit.Nation : nations.Code, edit.Portrait);
        }

        private void RenderPortrait(int index) =>
            roster[index].portrait.sprite = LegacyRosterPortraits.ResolveStaff(edits[index].Portrait);

        private void SelectPortrait(string filename)
        {
            StoreSelected();
            var edit = edits[selectedMember];
            edits[selectedMember] = new IdentityEdit(edit.StaffId, edit.StaffRole, edit.Name, edit.Nation, filename);
            RenderPortrait(selectedMember);
        }

        private void Apply()
        {
            StoreSelected();
            if (league.ApplyStaffEdits(edits))
                Close();
            else
                staffName.SetTextWithoutNotify(config.SensitiveName);
        }

        private void Close()
        {
            gameObject.SetActive(false);
            edits = null;
            league = null;
            Closed?.Invoke();
        }
    }
}
