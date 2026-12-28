using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    public sealed class LegacyCreateClubForm : MonoBehaviour
    {
        public readonly struct Request
        {
            public readonly string Name, Nickname, BadgeFigure, Continent, Nation, Region;
            internal readonly string Division;
            public readonly int GameType, FinanceLevel, LeagueLevel;
            public readonly bool Tutorial, Cloud;

            internal Request(LegacyCreateClubForm form)
            {
                Name = form._name.text;
                Nickname = form._nickName.text;
                BadgeFigure = form._createClubIcon.Figure;
                Continent = form.config.Continents[form._Continent.value];
                var selectedNation = form.nations[form._Nation.value];
                Nation = selectedNation.Code;
                Region = selectedNation.Regions[form._Region.value];
                GameType = Array.FindIndex(form._gameType, button => button.isOn);
                Division = GameType == (int)LegacyOpeningConfig.Game.MOBA ? selectedNation.MobaDivision : selectedNation.FpsDivision;
                FinanceLevel = Array.FindIndex(form._finance, button => button.isOn);
                LeagueLevel = form._leagueSelect.gameObject.activeSelf
                    ? Array.FindIndex(form._league, button => button.isOn) : 0;
                Tutorial = form._tutorials[1].isOn;
                Cloud = form._cloud[1].isOn;
            }
        }

        [SerializeField] private LegacyClubBadgeEditor _createClubIcon;
        [SerializeField] private RectTransform _focusPanel;
        [SerializeField] private TMP_InputField _name;
        [SerializeField] private Image _nameOK;
        [SerializeField] private Text _nameError;
        [SerializeField] private TMP_InputField _nickName;
        [SerializeField] private Image _nickNameOK;
        [SerializeField] private Text _nickNameError;
        [SerializeField] private Dropdown _Continent;
        [SerializeField] private Dropdown _Nation;
        [SerializeField] private Dropdown _Region;
        [SerializeField] private Toggle[] _finance;
        [SerializeField] private Toggle[] _gameType;
        [SerializeField] private Toggle[] _league;
        [SerializeField] private Toggle[] _tutorials;
        [SerializeField] private Toggle[] _cloud;
        [SerializeField] private RectTransform _leagueSelect;
        [SerializeField] private Button _btnOK;
        [SerializeField] private Button _btnCancel;

        private LegacyCreateClubConfig config;
        private LegacyCreateClubConfig.Nation[] nations;
        private string lengthWarning;
        private bool rejectedName;

        public event Action<Request> Confirmed;
        public event Action Cancelled;
        internal Color[] BadgePalette => config.Colors;

        private void Awake()
        {
            config = new LegacyCreateClubConfig();
            lengthWarning = _nameError.text;
            _createClubIcon.Initialize(config);
            _leagueSelect.gameObject.SetActive(false);
            _name.richText = false;
            _nickName.richText = false;
            _name.onValueChanged.AddListener(value =>
            {
                rejectedName = false;
                _nameError.text = lengthWarning;
                UpdateName(_name, _nameOK, _nameError, value);
                UpdateSubmit();
            });
            _nickName.onValueChanged.AddListener(value => UpdateName(_nickName, _nickNameOK, _nickNameError, value));
            UpdateName(_name, _nameOK, _nameError, _name.text);
            UpdateName(_nickName, _nickNameOK, _nickNameError, _nickName.text);
            _btnOK.onClick.AddListener(Confirm);
            _btnCancel.onClick.AddListener(() => Cancelled?.Invoke());

            SetOptions(_Continent, config.Continents.Select(config.ContinentLabel).ToArray(),
                Array.IndexOf(config.Continents, "Asia"));
            SetContinent(_Continent.value);
            _Continent.onValueChanged.AddListener(SetContinent);
            _Nation.onValueChanged.AddListener(SetNation);
            UpdateSubmit();
        }

        private void Start() => _name.Select();

        private void OnEnable()
        {
            if (config != null)
                SetOptions(_Continent, config.Continents.Select(config.ContinentLabel).ToArray(), _Continent.value);
            bool enabled = LegacyManagerTutorial.GlobalEnabled;
            _tutorials[enabled ? 1 : 0].isOn = true;
        }

        internal void Reopen()
        {
            _createClubIcon.ResetBadge();
            _name.Select();
        }

        internal void ResetNames()
        {
            _name.text = "";
            _nickName.text = "";
        }

        private void LateUpdate()
        {
            var focus = _name.isFocused ? (RectTransform)_name.transform :
                _nickName.isFocused ? (RectTransform)_nickName.transform : null;
            _focusPanel.gameObject.SetActive(focus != null);
            if (focus == null)
                return;
            if (_focusPanel.parent != focus.parent)
                _focusPanel.SetParent(focus.parent, false);
            _focusPanel.anchoredPosition = focus.anchoredPosition;
        }

        private static void UpdateName(TMP_InputField input, Image valid, Text error, string value)
        {
            const int limit = 20;
            bool tooLong = value.Length > limit;
            if (tooLong)
            {
                int end = char.IsHighSurrogate(value[limit - 1]) ? limit - 1 : limit;
                input.SetTextWithoutNotify(value.Substring(0, end));
            }
            valid.gameObject.SetActive(!string.IsNullOrWhiteSpace(input.text));
            error.gameObject.SetActive(tooLong);
        }

        private void UpdateSubmit() => _btnOK.interactable = !rejectedName && !string.IsNullOrWhiteSpace(_name.text);

        private void Confirm()
        {
            if (!_btnOK.interactable)
                return;
            if (config.IsSensitive(_name.text))
            {
                rejectedName = true;
                _nameOK.gameObject.SetActive(false);
                _nameError.text = config.SensitiveName;
                _nameError.gameObject.SetActive(true);
                UpdateSubmit();
                return;
            }
            if (Confirmed == null)
            {
                Debug.LogError("No club-opening handler is connected to the legacy creation form.", this);
                return;
            }
            var request = new Request(this);
            LegacyManagerTutorial.SetGlobalEnabled(request.Tutorial);
            Confirmed.Invoke(request);
        }

        private void SetContinent(int index)
        {
            nations = config.Nations.Where(nation => nation.Continent == config.Continents[index]).ToArray();
            if (nations.Length == 0)
                throw new InvalidOperationException($"No nations for {config.Continents[index]}.");
            SetOptions(_Nation, nations.Select(nation => config.DisplayNation(nation.Code, nation.Name)).ToArray(), Array.FindIndex(nations, nation => nation.Code == "CHN"));
            SetNation(_Nation.value);
        }

        private void SetNation(int index)
        {
            string[] regions = nations[index].Regions;
            SetOptions(_Region, regions.Select(region => LegacyRegionLabels.Display(nations[index].Code, region)).ToArray(),
                Array.IndexOf(regions, "Zhejiang"));
        }

        private static void SetOptions(Dropdown dropdown, string[] options, int index)
        {
            dropdown.ClearOptions();
            dropdown.AddOptions(options.ToList());
            dropdown.SetValueWithoutNotify(Math.Max(index, 0));
            dropdown.RefreshShownValue();
        }
    }
}
