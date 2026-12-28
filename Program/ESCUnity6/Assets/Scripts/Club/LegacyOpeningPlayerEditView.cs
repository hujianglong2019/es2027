using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using PlayerEdit = ESportsClub.Club.LegacyOpeningLeague.PlayerEdit;
using Rejection = ESportsClub.Club.LegacyOpeningLeague.PlayerEditRejection;

namespace ESportsClub.Club
{
    public sealed class LegacyOpeningPlayerEditView : MonoBehaviour
    {
        [Serializable]
        private struct RosterSlot
        {
            public LegacyRosterFaceView face;
            public Button button;
            public GameObject selected;
        }

        [SerializeField] private TMP_InputField nickname, firstName, lastName;
        [SerializeField] private Dropdown continent, nation;
        [SerializeField] private Button apply, cancel, next, previous;
        [SerializeField] private Text page;
        [SerializeField] private RosterSlot[] roster;
        [SerializeField] private ScrollRect portraits;
        [SerializeField] private RectTransform rowTemplate;
        [SerializeField] private LegacyOpeningNationLabel[] nationLabels;
        [SerializeField] private int portraitsPerRow;
        [SerializeField] private float portraitStep, rowGap;

        // Reuse the original labels without mounting a second editor or retaining its prefab.
        private static readonly Lazy<System.Collections.Generic.Dictionary<string, string>> NationNames = new(() =>
            Resources.Load<GameObject>("UI/Club/team_member_edit").GetComponentInChildren<LegacyOpeningPlayerEditView>(true)
                .nationLabels.ToDictionary(entry => entry.code, entry => entry.label, StringComparer.Ordinal));

        internal static string ChineseNation(string code, string fallback) =>
            !string.IsNullOrEmpty(code) && NationNames.Value.TryGetValue(code, out var name) ? name : fallback;

        private LegacyCreateClubConfig config;
        private LegacyOpeningEditNations nations;
        private LegacyOpeningPortraitGrid gallery;
        private PlayerEdit[] edits;
        private LegacyOpeningLeague league;
        private int selectedMember;
        private Action refreshCaptions;
        private static readonly string[] Portraits = Enumerable.Range(1, LegacyRosterPortraits.PlayerPortraitCount)
            .Select(LegacyRosterPortraits.PlayerPortraitFilename).OrderBy(filename => filename, StringComparer.Ordinal).ToArray();

        internal event Action Closed;

        private void Awake()
        {
            foreach (var input in new[] { nickname, firstName, lastName })
                input.richText = false;
            for (int i = 0; i < roster.Length; i++)
            {
                int index = i;
                roster[i].button.onClick.AddListener(() =>
                {
                    StoreSelected();
                    SelectMember(index);
                });
            }
            next.interactable = previous.interactable = false;
            apply.onClick.AddListener(Apply);
            cancel.onClick.AddListener(Close);
        }

        internal void Show(LegacyOpeningLeague state, int index)
        {
            refreshCaptions ??= LegacyTitleGameSettings.BindCaptions(gameObject);
            refreshCaptions();
            league = state;
            edits = league.CapturePlayerEdits();
            if (edits.Length > roster.Length)
                throw new InvalidOperationException("The original opening editor can only show one page of players.");
            config ??= league.IdentityEditConfig;
            nations ??= new LegacyOpeningEditNations(config, nationLabels, continent, nation);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            gallery ??= new LegacyOpeningPortraitGrid(portraits, rowTemplate, portraitsPerRow, portraitStep, rowGap,
                Portraits.Length, SelectPortrait);
            gallery.Show(Portraits, LegacyRosterPortraits.ResolvePlayer);
            page.text = "1/1";
            for (int i = 0; i < roster.Length; i++)
            {
                bool show = i < edits.Length;
                roster[i].face.gameObject.SetActive(show);
                if (show)
                    ShowPortrait(i);
            }
            SelectMember(index);
        }

        private void SelectMember(int index)
        {
            selectedMember = index;
            var edit = edits[index];
            for (int i = 0; i < edits.Length; i++)
                roster[i].selected.SetActive(i == index);
            nickname.SetTextWithoutNotify(edit.Nickname);
            firstName.SetTextWithoutNotify(edit.FirstName);
            lastName.SetTextWithoutNotify(edit.LastName);
            nations.Show(edit.Nation);
        }

        private void StoreSelected()
        {
            edits[selectedMember] = new PlayerEdit(nickname.text, firstName.text, lastName.text,
                nations.Code, edits[selectedMember].CustomFigure);
        }

        private void ShowPortrait(int index)
        {
            var identity = league.PlayerTeam.Members[index].Draft.PlayerIdentity;
            roster[index].face.Show(identity.Figure, edits[index].CustomFigure);
        }

        private void SelectPortrait(string filename)
        {
            StoreSelected();
            var edit = edits[selectedMember];
            edits[selectedMember] = new PlayerEdit(edit.Nickname, edit.FirstName, edit.LastName, edit.Nation, filename);
            ShowPortrait(selectedMember);
        }

        private void Apply()
        {
            StoreSelected();
            var rejected = league.ApplyPlayerEdits(edits);
            if (rejected == Rejection.None)
            {
                Close();
                return;
            }
            if ((rejected & Rejection.Nickname) != 0)
                nickname.SetTextWithoutNotify(config.SensitiveName);
            if ((rejected & Rejection.FirstName) != 0)
                firstName.SetTextWithoutNotify(config.SensitiveName);
            if ((rejected & Rejection.LastName) != 0)
                lastName.SetTextWithoutNotify(config.SensitiveName);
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
