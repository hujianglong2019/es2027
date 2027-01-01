using System;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using XLua;

namespace ESportsClub.Club
{
    public sealed class CreateClubScreen : MonoBehaviour
    {
        private const string BadgeDirectory = "UI/ClubIcons/";

        [SerializeField] private TextAsset initialConfiguration;
        [SerializeField] private TextAsset openingTemplate;
        [SerializeField] private GameObject createPanel;
        [SerializeField] private ClubHomeScreen homeScreen;
        [SerializeField] private TMP_InputField nameInput;
        [SerializeField] private Button createButton;
        [SerializeField] private Button frameButton;
        [SerializeField] private Button patternButton;
        [SerializeField] private Button logoButton;
        [SerializeField] private TMP_Text frameLabel;
        [SerializeField] private TMP_Text patternLabel;
        [SerializeField] private TMP_Text logoLabel;
        [SerializeField] private TMP_Text statusLabel;
        [SerializeField] private Image badgeBase;
        [SerializeField] private Image badgePattern;
        [SerializeField] private Image badgeFrame;
        [SerializeField] private Image badgeLogo;

        private ClubSaveStore saveStore;
        private ClubProfile activeProfile;
        private int frame = 1;
        private int pattern = 1;
        private int logo = 1;

        private void Start()
        {
            saveStore = new ClubSaveStore(LegacyLocalProfile.SaveDirectory);
            nameInput.characterLimit = ClubProfile.MaxNameLength;
            nameInput.onValueChanged.AddListener(OnNameChanged);
            nameInput.onSubmit.AddListener(_ => { if (createButton.interactable) Submit(); });
            createButton.onClick.AddListener(Submit);
            frameButton.onClick.AddListener(() => SelectBadge(frame % ClubProfile.FrameCount + 1, pattern, logo));
            patternButton.onClick.AddListener(() => SelectBadge(frame, pattern % ClubProfile.PatternCount + 1, logo));
            logoButton.onClick.AddListener(() => SelectBadge(frame, pattern, logo % ClubProfile.LogoCount + 1));
            createButton.interactable = false;

            ClubProfile profile;
            try
            {
                profile = saveStore.Load();
            }
            catch (Exception error) when (IsSaveError(error))
            {
                BlockCreation("无法读取本地存档。原文件未修改。", error);
                return;
            }

            try
            {
                ApplyBadge(profile?.frame ?? frame, profile?.pattern ?? pattern, profile?.logo ?? logo);
            }
            catch (InvalidDataException error)
            {
                BlockCreation("徽章素材缺失，无法打开俱乐部。", error);
                return;
            }

            if (profile == null)
            {
                nameInput.Select();
                return;
            }

            if (profile.version == ClubProfile.LegacyVersion)
            {
                try
                {
                    var opening = ClubOpeningConfig.Load(initialConfiguration, openingTemplate, profile.initialFunds);
                    ClubProfile upgraded = profile.Upgrade(opening.management);
                    saveStore.Update(profile, upgraded);
                    profile = upgraded;
                }
                catch (Exception error) when (IsConfigurationError(error) || IsSaveError(error))
                {
                    BlockCreation("无法升级本地存档。原文件未修改。", error);
                    return;
                }
            }
            ShowHome(profile);
        }

        private void OnNameChanged(string value)
        {
            statusLabel.text = string.Empty;
            createButton.interactable = ClubProfile.IsValidName(value.Trim());
        }

        private void SelectBadge(int newFrame, int newPattern, int newLogo)
        {
            try
            {
                ApplyBadge(newFrame, newPattern, newLogo);
                statusLabel.text = string.Empty;
            }
            catch (InvalidDataException error)
            {
                ReportError("这个徽章素材不可用，已保留上一次选择。", error);
            }
        }

        private void ApplyBadge(int newFrame, int newPattern, int newLogo)
        {
            string prefix = $"club_icon_frame_{newFrame}";
            Sprite nextBase = LoadSprite(prefix + "_base");
            Sprite nextPattern = LoadSprite($"{prefix}_layer_{newPattern}");
            Sprite nextFrame = LoadSprite(prefix);
            Sprite nextLogo = LoadSprite($"club_icon_logo_{newLogo}");

            frame = newFrame;
            pattern = newPattern;
            logo = newLogo;
            badgeBase.sprite = nextBase;
            badgePattern.sprite = nextPattern;
            badgeFrame.sprite = nextFrame;
            badgeLogo.sprite = nextLogo;
            frameLabel.text = $"边框  {frame} / {ClubProfile.FrameCount}";
            patternLabel.text = $"底纹  {pattern} / {ClubProfile.PatternCount}";
            logoLabel.text = $"标志  {logo} / {ClubProfile.LogoCount}";
        }

        private static Sprite LoadSprite(string name)
        {
            string key = BadgeDirectory + name;
            Sprite sprite = Resources.Load<Sprite>(key);
            return sprite != null ? sprite : throw new InvalidDataException($"Missing club badge sprite '{key}'.");
        }

        private void Submit()
        {
            if (!createPanel.activeSelf || !nameInput.interactable)
                return;

            string clubName = nameInput.text.Trim();
            if (!ClubProfile.IsValidName(clubName))
            {
                statusLabel.text = $"请输入 1 至 {ClubProfile.MaxNameLength} 个字符的俱乐部名称。";
                return;
            }

            (long funds, ClubManagement management) opening;
            try
            {
                opening = ClubOpeningConfig.Load(initialConfiguration, openingTemplate);
            }
            catch (Exception error) when (IsConfigurationError(error))
            {
                ReportError("无法读取开局配置，未创建存档。", error);
                return;
            }

            var profile = new ClubProfile
            {
                version = ClubProfile.CurrentVersion,
                clubName = clubName,
                frame = frame,
                pattern = pattern,
                logo = logo,
                initialFunds = opening.funds,
                management = opening.management,
            };

            try
            {
                saveStore.Create(profile);
            }
            catch (Exception error) when (IsSaveError(error))
            {
                ReportError("无法保存俱乐部。请检查存档目录后重试。", error);
                return;
            }

            ShowHome(profile);
        }

        private void AdvanceDay()
        {
            if (activeProfile.CurrentDate == DateTime.MaxValue.Date)
            {
                homeScreen.SetStatus("已到达日历上限。");
                return;
            }

            ClubProfile next = activeProfile.AdvanceDay();
            try
            {
                saveStore.Update(activeProfile, next);
            }
            catch (Exception error) when (IsSaveError(error))
            {
                homeScreen.SetStatus("保存失败，日期未推进。请重新打开游戏后重试。");
                Debug.LogException(error, this);
                return;
            }
            activeProfile = next;
            homeScreen.Render(activeProfile);
            homeScreen.SetStatus("已保存");
        }

        private void ShowHome(ClubProfile profile)
        {
            activeProfile = profile;
            homeScreen.Open(profile, AdvanceDay);
            createPanel.SetActive(false);
        }

        private static bool IsSaveError(Exception error) =>
            error is IOException or UnauthorizedAccessException or ArgumentException or InvalidDataException;

        private static bool IsConfigurationError(Exception error) =>
            error is InvalidDataException or ArgumentException or OverflowException or LuaException or
                DllNotFoundException or EntryPointNotFoundException or BadImageFormatException;

        private void BlockCreation(string message, Exception error)
        {
            nameInput.interactable = false;
            frameButton.interactable = false;
            patternButton.interactable = false;
            logoButton.interactable = false;
            createButton.interactable = false;
            ReportError(message, error);
        }

        private void ReportError(string message, Exception error)
        {
            statusLabel.text = message;
            Debug.LogException(error, this);
        }
    }
}
