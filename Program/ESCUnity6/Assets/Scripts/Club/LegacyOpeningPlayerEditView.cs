using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using PlayerEdit = ESportsClub.Club.LegacyOpeningLeague.PlayerEdit;
using Rejection = ESportsClub.Club.LegacyOpeningLeague.PlayerEditRejection;

namespace ESportsClub.Club
{
    // Manager profiles share the same editor. Keep the panel outside the disabled sheet
    // and refresh the current page by the original player ID after closing it.
    internal sealed class LegacyOpeningRosterEditor
    {
        private readonly Transform parent;
        private readonly CanvasGroup inputs;
        private readonly Action<int> applied;
        private LegacyOpeningPlayerEditView editor;
        private int focus;

        internal LegacyOpeningRosterEditor(Transform parent, CanvasGroup inputs, Action<int> applied)
        {
            this.parent = parent;
            this.inputs = inputs;
            this.applied = applied;
        }

        internal void Open(LegacyOpeningLeague league, int memberId, int? rivalId = null,
            LegacyOpeningLeague.ContractDeparture released = null)
        {
            if (!inputs.gameObject.activeInHierarchy || !inputs.interactable ||
                !league.EditableRoster(rivalId, released).Any(member => member.Id == memberId))
                return;
            if (editor == null)
            {
                var prefab = Resources.Load<LegacyOpeningPlayerEditView>("UI/Club/team_member_edit");
                editor = UnityEngine.Object.Instantiate(prefab, parent, false);
                editor.name = "Current Player Editor";
                editor.Closed += () => inputs.interactable = inputs.blocksRaycasts = true;
                editor.Applied += () => applied(focus);
            }
            focus = memberId;
            editor.ShowCurrentTeam(league, memberId, rivalId, released);
            inputs.interactable = inputs.blocksRaycasts = false;
        }

        internal void Close()
        {
            if (editor != null) editor.Close();
        }

        internal void Destroy()
        {
            if (editor == null) return;
            Close();
            UnityEngine.Object.Destroy(editor.gameObject);
        }
    }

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
        private LegacyOpeningLeague.LeagueMember[] members;
        private bool managing;
        private LegacyOpeningRecruitment.Candidate prospect;
        private DateTime prospectDay;
        private int? rivalTeamId;
        private LegacyOpeningLeague.ContractDeparture departure;
        private int selectedMember, firstMember;
        private Action refreshCaptions;
        private static readonly string[] Portraits = Enumerable.Range(1, LegacyRosterPortraits.PlayerPortraitCount)
            .Select(LegacyRosterPortraits.PlayerPortraitFilename).OrderBy(filename => filename, StringComparer.Ordinal).ToArray();

        internal event Action Closed;
        internal event Action Applied;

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
                    SelectMember(firstMember + index);
                });
            }
            previous.onClick.AddListener(() => TurnPage(-1));
            next.onClick.AddListener(() => TurnPage(1));
            apply.onClick.AddListener(Apply);
            cancel.onClick.AddListener(Close);
        }

        internal void Show(LegacyOpeningLeague state, int index) =>
            Open(state, state.PlayerTeam.Members.ToArray(), index, false);

        internal void ShowCurrentTeam(LegacyOpeningLeague state, int memberId, int? rivalId = null,
            LegacyOpeningLeague.ContractDeparture released = null)
        {
            var current = state.EditableRoster(rivalId, released).ToArray();
            int index = Array.FindIndex(current, member => member.Id == memberId);
            if (index < 0)
                return;
            rivalTeamId = rivalId;
            departure = released;
            Open(state, current, index, true);
            ShowEditorActions();
        }

        internal void ShowProspect(LegacyOpeningLeague state, LegacyOpeningRecruitment.Candidate player, DateTime day)
        {
            // UITeamMemberEdit has a single slot when the selected player has no club.
            prospect = player;
            prospectDay = day;
            Open(state, null, 0, true);
            ShowEditorActions();
        }

        private void ShowEditorActions()
        {
            apply.name = "Apply Player Identity";
            cancel.name = "Cancel Player Identity";
            previous.name = "Previous Player Identities";
            next.name = "Next Player Identities";
            LegacyOpeningModalBackdrop.Show(transform, .49f);
        }

        private void Open(LegacyOpeningLeague state, LegacyOpeningLeague.LeagueMember[] current, int index,
            bool management)
        {
            refreshCaptions ??= LegacyTitleGameSettings.BindCaptions(gameObject);
            refreshCaptions();
            transform.Find("panel/editpanel/Text").GetComponent<Text>().text =
                LegacyTitleGameSettings.Localize("昵称", "Nickname");
            apply.GetComponentInChildren<Text>(true).text = LegacyTitleGameSettings.Localize("确定", "Confirm");
            league = state;
            members = current;
            managing = management;
            edits = prospect != null ? new[] { new PlayerEdit(prospect.Player.PlayerIdentity) } :
                managing ? members.Select(member => new PlayerEdit(member.Draft.PlayerIdentity)).ToArray() :
                league.CapturePlayerEdits();
            config ??= league.IdentityEditConfig;
            nations ??= new LegacyOpeningEditNations(config, nationLabels, continent, nation);
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            gallery ??= new LegacyOpeningPortraitGrid(portraits, rowTemplate, portraitsPerRow, portraitStep, rowGap,
                Portraits.Length, SelectPortrait);
            gallery.Show(Portraits, LegacyRosterPortraits.ResolvePlayer);
            SelectMember(index);
        }

        private void TurnPage(int direction)
        {
            int index = firstMember + direction * roster.Length;
            if (edits == null || index < 0 || index >= edits.Length)
                return;
            StoreSelected();
            SelectMember(index);
        }

        private void SelectMember(int index)
        {
            selectedMember = index;
            var edit = edits[index];
            firstMember = index / roster.Length * roster.Length;
            page.text = $"{index / roster.Length + 1}/{(edits.Length - 1) / roster.Length + 1}";
            previous.interactable = firstMember > 0;
            next.interactable = firstMember + roster.Length < edits.Length;
            for (int i = 0; i < roster.Length; i++)
            {
                int position = firstMember + i;
                bool show = position < edits.Length;
                var slot = roster[i];
                slot.button.gameObject.SetActive(show);
                slot.face.gameObject.SetActive(show);
                slot.selected.SetActive(show && position == index);
                if (!show) continue;
                if (managing)
                    slot.button.name = "Edit Player Slot " + position;
                ShowPortrait(position);
            }
            gallery.Highlight(edit.CustomFigure);
            nickname.SetTextWithoutNotify(edit.Nickname);
            firstName.SetTextWithoutNotify(edit.FirstName);
            lastName.SetTextWithoutNotify(edit.LastName);
            nations.Show(managing && !nations.Contains(edit.Nation) ? nations.FirstCode : edit.Nation);
        }

        private void StoreSelected()
        {
            var edit = edits[selectedMember];
            // A name or portrait change must preserve an imported country outside the dropdown.
            string code = managing && !nations.Contains(edit.Nation) && nations.Code == nations.FirstCode
                ? edit.Nation : nations.Code;
            edits[selectedMember] = new PlayerEdit(nickname.text, firstName.text, lastName.text, code, edit.CustomFigure);
        }

        private void ShowPortrait(int index)
        {
            var identity = (prospect?.Player ?? members[index].Draft).PlayerIdentity;
            roster[index - firstMember].face.Show(identity.Figure, edits[index].CustomFigure);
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
            int rejectedIndex = -1;
            var rejected = prospect != null ? league.ApplyProspectEdit(prospect, prospectDay, edits[0]) :
                managing ? league.ApplyCurrentPlayerEdits(members, edits, out rejectedIndex, rivalTeamId, departure) :
                league.ApplyPlayerEdits(edits);
            if (rejected == Rejection.None)
            {
                Close();
                Applied?.Invoke();
                return;
            }
            if (rejectedIndex >= 0)
                SelectMember(rejectedIndex);
            if ((rejected & Rejection.Nickname) != 0)
                nickname.SetTextWithoutNotify(config.SensitiveName);
            if ((rejected & Rejection.FirstName) != 0)
                firstName.SetTextWithoutNotify(config.SensitiveName);
            if ((rejected & Rejection.LastName) != 0)
                lastName.SetTextWithoutNotify(config.SensitiveName);
        }

        internal void Close()
        {
            if (edits == null) return;
            gameObject.SetActive(false);
            edits = null;
            members = null;
            prospect = null;
            rivalTeamId = null;
            departure = null;
            league = null;
            Closed?.Invoke();
        }
    }
}
