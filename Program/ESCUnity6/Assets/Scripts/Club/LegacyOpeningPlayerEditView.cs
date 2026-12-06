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
        private struct NationLabel
        {
            public string code, label;
        }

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
        [SerializeField] private NationLabel[] nationLabels;
        [SerializeField] private int portraitsPerRow;
        [SerializeField] private float portraitStep, rowGap;

        private LegacyCreateClubConfig config;
        private LegacyCreateClubConfig.Nation[][] nationsByContinent;
        private bool portraitsBuilt;
        private PlayerEdit[] edits;
        private LegacyOpeningLeague league;
        private int selectedMember;
        private LegacyOpeningEditPortrait selectedPortrait;

        internal event Action Closed;

        private void Awake()
        {
            foreach (var input in new[] { nickname, firstName, lastName })
                input.richText = false;
            continent.onValueChanged.AddListener(index => PopulateNations(index, null));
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
            league = state;
            edits = league.CapturePlayerEdits();
            if (edits.Length > roster.Length)
                throw new InvalidOperationException("The original opening editor can only show one page of players.");
            if (config == null)
            {
                config = league.IdentityEditConfig;
                nationsByContinent = config.Continents.Select(key => config.Nations
                    .Where(entry => entry.Continent == key)
                    .OrderBy(entry => NationName(entry.Code)).ToArray()).ToArray();
                continent.ClearOptions();
                continent.AddOptions(config.Continents.Select(config.ContinentLabel).ToList());
            }
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            if (!portraitsBuilt)
            {
                BuildPortraitList();
                portraitsBuilt = true;
            }
            if (selectedPortrait != null)
                selectedPortrait.SetSelected(false);
            selectedPortrait = null;
            portraits.StopMovement();
            portraits.verticalNormalizedPosition = 1;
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
            int current = Array.FindIndex(nationsByContinent, entries => entries.Any(entry => entry.Code == edit.Nation));
            if (current < 0)
                throw new InvalidOperationException($"Missing original editor nationality '{edit.Nation}'.");
            continent.SetValueWithoutNotify(current);
            PopulateNations(current, edit.Nation);
        }

        private void PopulateNations(int index, string selection)
        {
            var entries = nationsByContinent[index];
            nation.ClearOptions();
            nation.AddOptions(entries.Select(entry => NationName(entry.Code)).ToList());
            nation.SetValueWithoutNotify(selection == null ? 0 : Array.FindIndex(entries, entry => entry.Code == selection));
        }

        private string NationName(string code)
        {
            int index = Array.FindIndex(nationLabels, entry => entry.code == code);
            return index >= 0 ? nationLabels[index].label :
                throw new InvalidOperationException($"Missing original nation label for '{code}'.");
        }

        private void StoreSelected()
        {
            edits[selectedMember] = new PlayerEdit(nickname.text, firstName.text, lastName.text,
                nationsByContinent[continent.value][nation.value].Code, edits[selectedMember].CustomFigure);
        }

        private void ShowPortrait(int index)
        {
            var identity = league.PlayerTeam.Members[index].Draft.PlayerIdentity;
            roster[index].face.Show(identity.Figure, edits[index].CustomFigure);
        }

        private void BuildPortraitList()
        {
            var filenames = Enumerable.Range(1, LegacyRosterPortraits.PlayerPortraitCount)
                .Select(LegacyRosterPortraits.PlayerPortraitFilename).OrderBy(filename => filename, StringComparer.Ordinal).ToArray();
            int rowCount = (filenames.Length + portraitsPerRow - 1) / portraitsPerRow;
            float rowStep = rowTemplate.rect.height + rowGap;
            portraits.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, rowCount * rowStep);
            for (int row = 0; row < rowCount; row++)
            {
                var rowRect = Instantiate(rowTemplate, portraits.content, false);
                rowRect.anchorMin = rowRect.anchorMax = rowRect.pivot = new Vector2(0, 1);
                rowRect.anchoredPosition = new Vector2(0, -row * rowStep);
                rowRect.gameObject.SetActive(true);
                var template = rowRect.GetComponentInChildren<LegacyOpeningEditPortrait>();
                Vector2 start = template.Rect.anchoredPosition;
                for (int column = 0; column < portraitsPerRow && row * portraitsPerRow + column < filenames.Length; column++)
                {
                    int index = row * portraitsPerRow + column;
                    var choice = column == 0 ? template : Instantiate(template, rowRect, false);
                    choice.Rect.anchoredPosition = start + Vector2.right * (column * portraitStep);
                    string filename = filenames[index];
                    choice.Bind(LegacyRosterPortraits.ResolvePlayer(filename), () => SelectPortrait(choice, filename));
                }
            }
        }

        private void SelectPortrait(LegacyOpeningEditPortrait choice, string filename)
        {
            StoreSelected();
            var edit = edits[selectedMember];
            edits[selectedMember] = new PlayerEdit(edit.Nickname, edit.FirstName, edit.LastName, edit.Nation, filename);
            if (selectedPortrait != null)
                selectedPortrait.SetSelected(false);
            selectedPortrait = choice;
            selectedPortrait.SetSelected(true);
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
