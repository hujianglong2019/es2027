using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using ESportsClub.Configuration;
using ESportsClub.Simulation;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using XLua;
using EmailType = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    [InitializeOnLoad]
    public static class LegacyLeaguePreviewValidation
    {
        private const string Scene = "Assets/Scenes/LegacyOpeningLeaguePreview.unity";
        private const string Running = "ESportsClub.ValidateLegacyLeaguePreview";
        private const string Failed = Running + ".Failed";
        private const string ValidationScope = Running + ".Scope";
        private enum Scope { All, SuperLeague2018, WorldCup2018, Spring2019, WorldCup2019, Summer2019, WorldCup2020, Spring2020, Summer2020, CupSponsorBusiness, WorldCup2021, Spring2021, LeagueSponsorBusiness, Summer2021, LeagueSponsorMail, Spring2022, WorldCup2022, Summer2022, Spring2023, WorldCup2023, Summer2023, PlayerTraining, Potential, ClubSocial, CareerMenu, Career2024, MobaResearch, MobaSpectator, MatchMail, FpsPresentation, FpsMatchMail, OriginalFrontend, FacilityUpgrade, PracticeSettlement, PromotedSummer2017, PromotedSpring2018, ListedTransferFilters, CityCupRegistration, CupMail, PromotionCalendar, TransferScreens, RenewalContracts }
        private static IEnumerator matchLaunchProbe;

        static LegacyLeaguePreviewValidation() => EditorApplication.playModeStateChanged += OnPlayModeChanged;

        [MenuItem("Tools/ESports Club/Validate Original League Preview")]
        public static void Run() => EnterValidation(Scope.All);

        public static void RunPromotionCalendar() => EnterValidation(Scope.PromotionCalendar);

        public static void RunPromotedSummer2017() => EnterValidation(Scope.PromotedSummer2017);

        public static void RunPromotedSpring2018() => EnterValidation(Scope.PromotedSpring2018);

        [MenuItem("Tools/ESports Club/Validate 2018 Super League Start")]
        public static void RunSuperLeague2018() => EnterValidation(Scope.SuperLeague2018);

        [MenuItem("Tools/ESports Club/Validate 2018 World Cup Career")]
        public static void RunWorldCup2018() => EnterValidation(Scope.WorldCup2018);

        [MenuItem("Tools/ESports Club/Validate 2019 Spring Season")]
        public static void RunSpring2019() => EnterValidation(Scope.Spring2019);

        [MenuItem("Tools/ESports Club/Validate 2019 World Cup Career")]
        public static void RunWorldCup2019() => EnterValidation(Scope.WorldCup2019);

        [MenuItem("Tools/ESports Club/Validate 2019 Summer Season")]
        public static void RunSummer2019() => EnterValidation(Scope.Summer2019);

        [MenuItem("Tools/ESports Club/Validate 2020 World Cup Career")]
        public static void RunWorldCup2020() => EnterValidation(Scope.WorldCup2020);

        [MenuItem("Tools/ESports Club/Validate 2020 Spring Season")]
        public static void RunSpring2020() => EnterValidation(Scope.Spring2020);

        [MenuItem("Tools/ESports Club/Validate 2020 Summer Season")]
        public static void RunSummer2020() => EnterValidation(Scope.Summer2020);

        [MenuItem("Tools/ESports Club/Validate Cup Sponsor Business")]
        public static void RunCupSponsorBusiness() => EnterValidation(Scope.CupSponsorBusiness);

        [MenuItem("Tools/ESports Club/Validate 2021 World Cup Career")]
        public static void RunWorldCup2021() => EnterValidation(Scope.WorldCup2021);

        [MenuItem("Tools/ESports Club/Validate 2021 Spring Season")]
        public static void RunSpring2021() => EnterValidation(Scope.Spring2021);

        [MenuItem("Tools/ESports Club/Validate League Sponsor Business")]
        public static void RunLeagueSponsorBusiness() => EnterValidation(Scope.LeagueSponsorBusiness);

        [MenuItem("Tools/ESports Club/Validate 2021 Summer Season")]
        public static void RunSummer2021() => EnterValidation(Scope.Summer2021);

        [MenuItem("Tools/ESports Club/Validate League Sponsor Mail")]
        public static void RunLeagueSponsorMail() => EnterValidation(Scope.LeagueSponsorMail);

        [MenuItem("Tools/ESports Club/Validate 2022 Spring Season")]
        public static void RunSpring2022() => EnterValidation(Scope.Spring2022);

        [MenuItem("Tools/ESports Club/Validate 2022 World Cup Career")]
        public static void RunWorldCup2022() => EnterValidation(Scope.WorldCup2022);

        [MenuItem("Tools/ESports Club/Validate 2022 Summer Season")]
        public static void RunSummer2022() => EnterValidation(Scope.Summer2022);

        [MenuItem("Tools/ESports Club/Validate 2023 Spring Season")]
        public static void RunSpring2023() => EnterValidation(Scope.Spring2023);

        [MenuItem("Tools/ESports Club/Validate 2023 World Cup Career")]
        public static void RunWorldCup2023() => EnterValidation(Scope.WorldCup2023);

        [MenuItem("Tools/ESports Club/Validate 2023 Summer Season")]
        public static void RunSummer2023() => EnterValidation(Scope.Summer2023);

        [MenuItem("Tools/ESports Club/Validate Player Training")]
        public static void RunPlayerTraining() => EnterValidation(Scope.PlayerTraining);
        public static void RunPotential() => EnterValidation(Scope.Potential);

        [MenuItem("Tools/ESports Club/Validate Team Relations and Club Diplomacy")]
        public static void RunClubSocial() => EnterValidation(Scope.ClubSocial);

        [MenuItem("Tools/ESports Club/Validate Career Menu and Local Saves")]
        public static void RunCareerMenu() => EnterValidation(Scope.CareerMenu);

        [MenuItem("Tools/ESports Club/Validate 2024 Continued Career")]
        public static void RunCareer2024() => EnterValidation(Scope.Career2024);

        [MenuItem("Tools/ESports Club/Validate MOBA Research UI")]
        public static void RunMobaResearch() => EnterValidation(Scope.MobaResearch);

        [MenuItem("Tools/ESports Club/Validate Original MOBA Spectator")]
        public static void RunMobaSpectator() => EnterValidation(Scope.MobaSpectator);

        public static void RunFacilityUpgrade() => EnterValidation(Scope.FacilityUpgrade);

        [MenuItem("Tools/ESports Club/Validate Original Match Mail")]
        public static void RunMatchMail() => EnterValidation(Scope.MatchMail);

        public static void RunFpsPresentation() => EnterValidation(Scope.FpsPresentation);

        public static void RunFpsMatchMail() => EnterValidation(Scope.FpsMatchMail);

        public static void RunCupMail() => EnterValidation(Scope.CupMail);

        public static void RunCityCupRegistration() => EnterValidation(Scope.CityCupRegistration);

        [MenuItem("Tools/ESports Club/Validate Original Frontend")]
        public static void RunOriginalFrontend() => EnterValidation(Scope.OriginalFrontend);

        public static void RunTransferScreens() => EnterValidation(Scope.TransferScreens);
        public static void RunRenewalContracts() => EnterValidation(Scope.RenewalContracts);
        public static void RunListedTransferFilters() => EnterValidation(Scope.ListedTransferFilters);

        [MenuItem("Tools/ESports Club/Validate Original Career Settlement")]
        public static void RunPracticeSettlement() => EnterValidation(Scope.PracticeSettlement);

        private static void EnterValidation(Scope scope)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Run the league preview validation from Edit Mode.");
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;
            EditorSceneManager.OpenScene(Scene);
            SessionState.SetBool(Failed, false);
            SessionState.SetBool(Running, true);
            SessionState.SetInt(ValidationScope, (int)scope);
            EditorApplication.EnterPlaymode();
        }

        public static void BuildWin64()
        {
            const string output = "Builds/LegacyOpeningLeague/LegacyOpeningLeague.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            string product = PlayerSettings.productName;
            bool runInBackground = PlayerSettings.runInBackground;
            try
            {
                PlayerSettings.productName = "ESports Club - League Preview";
                PlayerSettings.runInBackground = true;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { Scene },
                    locationPathName = output,
                    target = BuildTarget.StandaloneWindows64
                });
                if (report.summary.result != BuildResult.Succeeded)
                    throw new BuildFailedException($"League preview build {report.summary.result}: {report.summary.totalErrors} errors.");
                Debug.Log($"Legacy league preview build succeeded: {output}");
            }
            finally
            {
                PlayerSettings.runInBackground = runInBackground;
                PlayerSettings.productName = product;
            }
        }

        private static void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Running, false))
                return;
            if (state == PlayModeStateChange.EnteredPlayMode)
                EditorApplication.update += ValidateAndExit;
            else if (state == PlayModeStateChange.ExitingPlayMode)
            {
                EditorApplication.update -= ValidateAndExit;
                (matchLaunchProbe as IDisposable)?.Dispose();
                matchLaunchProbe = null;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(Running);
                SessionState.EraseInt(ValidationScope);
                if (Application.isBatchMode)
                    EditorApplication.Exit(SessionState.GetBool(Failed, false) ? 1 : 0);
            }
        }

        internal static bool CheckingSeasonCalendar { get; private set; }

        // Calendar and standings assertions compare the original Chinese labels.
        private static IEnumerator WithChineseCalendar(IEnumerator scenario, bool validateOpening = false,
            bool advanceStatements = true)
        {
            const string language = "ESC2027.Language";
            bool existed = PlayerPrefs.HasKey(language);
            int saved = PlayerPrefs.GetInt(language);
            try
            {
                PlayerPrefs.SetInt(language, 0);
                using (scenario as IDisposable)
                {
                    CheckingSeasonCalendar = !validateOpening && advanceStatements;
                    if (validateOpening)
                        Validate();
                    while (scenario.MoveNext())
                    {
                        if (CheckingSeasonCalendar)
                            ConfirmInterveningStatement();
                        yield return scenario.Current;
                    }
                }
            }
            finally
            {
                CheckingSeasonCalendar = false;
                if (existed)
                    PlayerPrefs.SetInt(language, saved);
                else
                    PlayerPrefs.DeleteKey(language);
            }
        }

        // The calendar also pauses for maintenance and prizes between the requested checkpoints.
        // Use the visible statement. Leave payroll, registration, match and contract decisions to the scenario.
        private static void ConfirmInterveningStatement()
        {
            var inbox = Object.FindFirstObjectByType<LegacyOpeningMailbox>();
            if (inbox == null)
                return;
            var action = inbox.GetComponentsInChildren<Button>().SingleOrDefault(button =>
                button.name is "Confirm Facility Maintenance" or "Confirm Season Team Prize" or "Confirm Cup Notice" &&
                button.IsInteractable());
            if (action == null)
                return;
            var home = inbox.GetComponentInParent<LegacyOpeningHomeView>();
            var advance = Bound<Button>(home, "continueButton");
            Require(advance.IsInteractable(), "A statement must stop the calendar before payment.");
            Click(action);
            Require(!action.isActiveAndEnabled || !action.IsInteractable(),
                "A maintenance bill, prize or cup announcement cannot be confirmed twice.");
            advance.onClick.Invoke();
        }

        private static void ValidateAndExit()
        {
            try
            {
                var scope = (Scope)SessionState.GetInt(ValidationScope, (int)Scope.All);
                if (matchLaunchProbe == null)
                {
                    matchLaunchProbe = scope switch
                    {
                        Scope.PromotionCalendar => LegacyOpeningRegularSeasonValidation.ValidatePromotionCalendar(),
                        Scope.PromotedSummer2017 => LegacyOpeningRegularSeasonValidation.ValidatePromotedSummer2017(),
                        Scope.PromotedSpring2018 => LegacyOpeningRegularSeasonValidation.ValidatePromotedSpring2018(),
                        Scope.SuperLeague2018 => LegacyOpeningRegularSeasonValidation.ValidatePromotedTopSpring2018(),
                        Scope.WorldCup2018 => LegacyOpeningRegularSeasonValidation.ValidateWorldCup2018Career(),
                        Scope.Spring2019 => LegacyOpeningRegularSeasonValidation.ValidateSpring2019(),
                        Scope.WorldCup2019 => LegacyOpeningRegularSeasonValidation.ValidateWorldCup2019Career(),
                        Scope.Summer2019 => LegacyOpeningRegularSeasonValidation.ValidateSummer2019Career(),
                        Scope.WorldCup2020 => LegacyOpeningRegularSeasonValidation.ValidateWorldCup2020Career(),
                        Scope.Spring2020 => LegacyOpeningRegularSeasonValidation.ValidateSpring2020Career(),
                        Scope.Summer2020 => LegacyOpeningRegularSeasonValidation.ValidateSummer2020Career(),
                        Scope.CupSponsorBusiness => LegacyOpeningRegularSeasonValidation.ValidateCupSponsorBusiness(),
                        Scope.WorldCup2021 => LegacyOpeningRegularSeasonValidation.ValidateWorldCup2021Career(),
                        Scope.Spring2021 => LegacyOpeningRegularSeasonValidation.ValidateSpring2021Career(),
                        Scope.LeagueSponsorBusiness => LegacyOpeningRegularSeasonValidation.ValidateLeagueSponsorBusiness(),
                        Scope.Summer2021 => LegacyOpeningRegularSeasonValidation.ValidateSummer2021Career(),
                        Scope.LeagueSponsorMail => LegacyOpeningRegularSeasonValidation.ValidateLeagueSponsorMail(),
                        Scope.Spring2022 => LegacyOpeningRegularSeasonValidation.ValidateSpring2022Career(),
                        Scope.WorldCup2022 => LegacyOpeningRegularSeasonValidation.ValidateWorldCup2022Career(),
                        Scope.Summer2022 => LegacyOpeningRegularSeasonValidation.ValidateSummer2022Career(),
                        Scope.Spring2023 => LegacyOpeningRegularSeasonValidation.ValidateSpring2023Career(),
                        Scope.WorldCup2023 => LegacyOpeningRegularSeasonValidation.ValidateWorldCup2023Career(),
                        Scope.Summer2023 => LegacyOpeningRegularSeasonValidation.ValidateSummer2023Career(),
                        Scope.PlayerTraining => LegacyOpeningRegularSeasonValidation.ValidatePlayerTraining(),
                        Scope.Potential => LegacyOpeningRegularSeasonValidation.ValidatePotential(),
                        Scope.ClubSocial => LegacyOpeningRegularSeasonValidation.ValidateClubSocial(),
                        Scope.CareerMenu => LegacyOpeningRegularSeasonValidation.ValidateCareerMenu(),
                        Scope.Career2024 => LegacyOpeningRegularSeasonValidation.ValidateContinuedCareer(),
                        Scope.MobaResearch => LegacyOpeningMobaResearchValidation.RunUi(),
                        Scope.MobaSpectator => LegacyMobaSpectatorValidation.Run(),
                        Scope.MatchMail => LegacyOpeningRegularSeasonValidation.ValidateMatchMail(),
                        Scope.FpsPresentation => LegacyOpeningRegularSeasonValidation.ValidateFpsPresentation(),
                        Scope.FpsMatchMail => LegacyOpeningRegularSeasonValidation.ValidateFpsMatchMail(),
                        Scope.CityCupRegistration => LegacyOpeningCupRegistrationValidation.RunCityCups(),
                    Scope.CupMail => LegacyOpeningCupRegistrationValidation.RunCupMail(),
                        Scope.PracticeSettlement => LegacyOpeningRegularSeasonValidation.ValidatePracticeSettlement(),
                        Scope.OriginalFrontend => LegacyOpeningRegularSeasonValidation.ValidateOriginalFrontend(),
                        Scope.TransferScreens => LegacyOpeningContractMarketValidation.ValidateListedTransferFilters(screensOnly: true),
                        Scope.RenewalContracts => LegacyOpeningContractMarketValidation.ValidateListedTransferFilters(renewalsOnly: true),
                        Scope.ListedTransferFilters => LegacyOpeningContractMarketValidation.ValidateListedTransferFilters(),
                        Scope.FacilityUpgrade => LegacyOpeningRegularSeasonValidation.ValidateFacilityUpgradeInHome(),
                        _ => ValidateMatchesAndSeason()
                    };
                    if (scope is Scope.PromotionCalendar or Scope.PromotedSummer2017 or Scope.PromotedSpring2018 or Scope.SuperLeague2018 or
                        Scope.Spring2019 or Scope.Summer2019 or Scope.Spring2020 or Scope.Summer2020 or
                        Scope.Spring2021 or Scope.Summer2021 or Scope.Spring2022 or Scope.Summer2022 or
                        Scope.Spring2023 or Scope.Summer2023 or Scope.Career2024 or Scope.WorldCup2018 or
                        Scope.WorldCup2019 or Scope.WorldCup2020 or Scope.WorldCup2021 or Scope.WorldCup2022 or
                        Scope.WorldCup2023)
                        matchLaunchProbe = WithChineseCalendar(matchLaunchProbe);
                    else if (scope is Scope.CupSponsorBusiness or Scope.LeagueSponsorBusiness)
                        matchLaunchProbe = WithChineseCalendar(matchLaunchProbe, advanceStatements: false);
                    else if (scope is Scope.All or Scope.LeagueSponsorMail)
                        matchLaunchProbe = WithChineseCalendar(matchLaunchProbe, validateOpening: true);
                }
                if (matchLaunchProbe.MoveNext())
                    return;
                Debug.Log(scope switch
                {
                    Scope.PromotionCalendar => "2017 promotion and winter playoff calendars passed.",
                    Scope.PromotedSummer2017 => "2017 promoted summer Play Mode validation passed.",
                    Scope.PromotedSpring2018 => "2018 promoted spring Play Mode validation passed.",
                    Scope.SuperLeague2018 => "2018 Super League Play Mode validation passed.",
                    Scope.WorldCup2018 => "2018 World Cup Career Play Mode validation passed.",
                    Scope.Spring2019 => "2019 spring Play Mode validation passed.",
                    Scope.WorldCup2019 => "2019 World Cup Career Play Mode validation passed.",
                    Scope.Summer2019 => "2019 summer Play Mode validation passed.",
                    Scope.WorldCup2020 => "2020 World Cup Career Play Mode validation passed.",
                    Scope.Spring2020 => "2020 spring Play Mode validation passed.",
                    Scope.Summer2020 => "2020 summer Play Mode validation passed.",
                    Scope.CupSponsorBusiness => "Cup sponsor business Play Mode validation passed.",
                    Scope.WorldCup2021 => "2021 World Cup Career Play Mode validation passed.",
                    Scope.Spring2021 => "2021 spring Play Mode validation passed.",
                    Scope.LeagueSponsorBusiness => "League sponsor business Play Mode validation passed.",
                    Scope.Summer2021 => "2021 summer Play Mode validation passed.",
                    Scope.LeagueSponsorMail => "League sponsor inbox Play Mode validation passed.",
                    Scope.Spring2022 => "2022 spring Play Mode validation passed.",
                    Scope.WorldCup2022 => "2022 World Cup Career Play Mode validation passed.",
                    Scope.Summer2022 => "2022 summer Play Mode validation passed.",
                    Scope.Spring2023 => "2023 spring Play Mode validation passed.",
                    Scope.WorldCup2023 => "2023 World Cup Career Play Mode validation passed.",
                    Scope.Summer2023 => "2023 summer Play Mode validation passed.",
                    Scope.PlayerTraining => "Player training Play Mode validation passed.",
                    Scope.Potential => "Player potential Play Mode validation passed.",
                    Scope.ClubSocial => "Club relations and diplomacy Play Mode validation passed.",
                    Scope.CareerMenu => "Career menu and local save slots Play Mode validation passed.",
                    Scope.Career2024 => "2024 continued career Play Mode validation passed.",
                    Scope.MobaResearch => "MOBA research Play Mode validation passed.",
                    Scope.FpsPresentation => "Original FPS pregame, tactical pause, settlement, mailbox and replay Play Mode validation passed.",
                    Scope.FpsMatchMail => "Original FPS match mail Play Mode validation passed.",
                    Scope.CupMail => "Original cup mail Play Mode passed.",
                    Scope.CityCupRegistration => "FPS city cup and MOBA registration Play Mode validation passed.",
                    Scope.PracticeSettlement => "Original player career settlement Play Mode validation passed.",
                    Scope.OriginalFrontend => "Original startup, title settings and profile loading Play Mode validation passed.",
                    Scope.TransferScreens => "Original market interface Play Mode validation passed.",
                    Scope.RenewalContracts => "Renewal contracts and lineup Play Mode validation passed.",
                    Scope.ListedTransferFilters => "MOBA and FPS listed transfer filters, purchase and reload Play Mode validation passed.",
                    _ => "Legacy league preview validation passed, including the BO1 match runner lifecycle."
                });
            }
            catch (Exception exception)
            {
                SessionState.SetBool(Failed, true);
                Debug.LogException(exception);
            }
            EditorApplication.update -= ValidateAndExit;
            (matchLaunchProbe as IDisposable)?.Dispose();
            matchLaunchProbe = null;
            EditorApplication.ExitPlaymode();
        }

        private static IEnumerator ValidateMatchesAndSeason()
        {
            // Keep the native BO1 roster and player decisions. Only service intervening bills
            // during the calendar, not during the cup and launch scenarios that inspect them.
            var season = LegacyOpeningRegularSeasonValidation.Run();
            foreach (var validation in new[] { LegacyOpeningCupValidation.Run(), LegacyOpeningShanghaiCupValidation.Run(),
                LegacyMobaMatchLaunchValidation.Run(), LegacyOpeningMobaSeriesValidation.Run(), season,
                WithChineseCalendar(LegacyOpeningRegularSeasonValidation.ValidatePromotionCalendar()) })
            {
                try
                {
                    while (validation.MoveNext())
                    {
                        if (validation == season)
                            ConfirmInterveningStatement();
                        yield return validation.Current;
                    }
                }
                finally
                {
                    (validation as IDisposable)?.Dispose();
                }
            }
            LegacyOpeningWorldCupValidation.Run();
        }

        private static void Validate()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            Require(host != null, "The preview host must be active.");
            host.ValidationSeed = 1729;
            foreach (Transform child in host.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                    $"Missing script on {child.name}.");
            var form = Bound<LegacyCreateClubForm>(host, "form");
            var view = host.GetComponentInChildren<LegacyLeagueSelectionView>(true);
            var name = Bound<TMP_InputField>(form, "_name");
            var nickname = Bound<TMP_InputField>(form, "_nickName");
            var submit = Bound<Button>(form, "_btnOK");
            var status = Bound<Text>(host, "status");
            name.text = "Port Test Club";
            nickname.text = "";
            var finance = new SerializedObject(form).FindProperty("_finance");
            var normal = (Toggle)finance.GetArrayElementAtIndex((int)LegacyOpeningConfig.Finance.Normal).objectReferenceValue;
            var poor = (Toggle)finance.GetArrayElementAtIndex((int)LegacyOpeningConfig.Finance.Poor).objectReferenceValue;
            poor.isOn = true;
            Click(submit);
            Require(view.gameObject.activeInHierarchy && view.SelectedLeagueId == 231,
                "The poor-finance option must reach the same league selection as the normal option.");
            Click(Bound<Button>(view, "back"));
            normal.isOn = true;
            Click(submit);
            Require(!form.gameObject.activeSelf && view.gameObject.activeInHierarchy && view.SelectedLeagueId == 231,
                "Submitting a valid China/MOBA/normal form without a manager name must open league 231.");

            var scroll = Bound<ScrollRect>(view, "leagues");
            var cards = scroll.content.GetComponentsInChildren<LegacyLeagueCard>();
            var prize = Bound<Text>(view, "championPrize");
            var heroInfo = Bound<GameObject>(view, "heroInfo");
            var badges = view.GetComponentsInChildren<LegacyClubBadgeView>(true);
            var next = Bound<Button>(view, "next");
            Require(cards.Select(card => card.name).SequenceEqual(new[] { "LTPL", "LSPL", "LPL" }) &&
                cards.Select(card => Bound<Image>(card, "logo").sprite.name).SequenceEqual(new[] { "moba6", "moba5", "moba4" }),
                "The scroll list must show the three original leagues and their logos in level order.");
            Require(prize.text == "$50,000" && heroInfo.activeInHierarchy &&
                Bound<RectTransform>(view, "totalWidth").sizeDelta.x > 0 &&
                badges.Count(badge => badge.gameObject.activeInHierarchy) == 11,
                "League 231 must show its championship prize, populated specialization chart and eleven club badges.");
            using (var generator = new TextGenerator())
                Require(generator.Populate(prize.text, prize.GetGenerationSettings(prize.rectTransform.rect.size)) &&
                    generator.vertexCount > 4, "The original prize label bounds must render the replacement font without clipping all digits.");
            foreach (var badge in badges.Where(badge => badge.gameObject.activeInHierarchy))
                Require(Bound<TMP_Text>(badge, "_textMeshName").text.Length > 0 &&
                    badge.GetComponentsInChildren<Image>().All(image => image.sprite != null),
                    $"Club badge {badge.name} has an empty name or missing sprite.");

            Click(Bound<Button>(cards[1], "button"));
            Require(view.SelectedLeagueId == 221 && prize.text == "$150,000" && heroInfo.activeSelf &&
                badges.Count(badge => badge.gameObject.activeInHierarchy) == 11 && next.IsInteractable(),
                "League 221 must show its own prize, specialization chart, clubs and team setup action.");
            Click(Bound<Button>(cards[2], "button"));
            Require(view.SelectedLeagueId == 211 && prize.text == "$450,000" && heroInfo.activeSelf &&
                badges.Count(badge => badge.gameObject.activeInHierarchy) == 11 && next.IsInteractable(),
                "League 211 must show its own prize, specialization chart, clubs and team setup action.");
            Click(Bound<Button>(cards[0], "button"));
            Require(view.SelectedLeagueId == 231 && heroInfo.activeSelf && next.IsInteractable(),
                "Returning to league 231 must restore its chart and team setup action.");
            ValidateRosterFlow(host, view, next);
            Click(Bound<Button>(view, "back"));
            Require(form.gameObject.activeInHierarchy && !view.gameObject.activeSelf &&
                !status.gameObject.activeInHierarchy && name.text == "Port Test Club" && nickname.text == "",
                "Back in the isolated preview must restore the unchanged club form.");

            ValidateSettings(host.transform);
            Click(submit);
            Click(next);
            Click(Bound<Button>(host.GetComponentInChildren<LegacyOpeningSettingsView>(), "confirm"));
            ValidateLiveFacilityEntry(host);
        }

        private static void ValidateRosterFlow(LegacyOpeningPreview host, LegacyLeagueSelectionView picker, Button next)
        {
            var roster = host.GetComponentInChildren<LegacyTeamInitView>(true);
            var modal = host.GetComponentInChildren<LegacyOpeningSettingsView>(true);
            var players = Bound<LegacyRosterCard>(roster, "memberTemplate").transform.parent;
            var coach = Bound<LegacyRosterCard>(roster, "coach");
            var observer = Bound<LegacyRosterCard>(roster, "observer");
            var selectCoach = Bound<Button>(coach, "selectPlayer");
            var selectObserver = Bound<Button>(observer, "selectPlayer");
            var staffDetail = Bound<LegacyOpeningStaffDetail>(roster, "staffDetail");
            var back = Bound<Button>(roster, "back");
            var start = Bound<Button>(roster, "start");
            var rollPlayers = Bound<Button>(roster, "rerollMembers");
            var rollCoach = Bound<Button>(roster, "rerollCoach");
            var rollObserver = Bound<Button>(roster, "rerollObserver");
            var detail = Bound<LegacyOpeningPlayerDetail>(roster, "playerDetail");
            var overviewTab = Bound<Button>(detail, "overviewTab");
            var abilityTab = Bound<Button>(detail, "abilityTab");
            var champions = ReadChampions();
            var confirm = Bound<Button>(modal, "confirm");
            var blocked = Bound<GameObject>(modal, "blocked.content");
            Click(next);
            Require(roster.gameObject.activeInHierarchy && modal.gameObject.activeInHierarchy && !picker.gameObject.activeSelf &&
                modal.transform.GetSiblingIndex() > roster.transform.GetSiblingIndex() &&
                !back.IsInteractable() && !rollPlayers.IsInteractable(),
                "League Next must show the seven prepared cards behind a modal that blocks roster input.");
            Click(back);
            Require(modal.gameObject.activeSelf && roster.gameObject.activeSelf, "Roster Back must not run through the settings modal.");

            var cards = players.GetComponentsInChildren<LegacyRosterCard>();
            Require(cards.Length == 5 && players.childCount == 5, "The original player template must produce exactly five starter cards.");
            var league = (LegacyOpeningLeague)typeof(LegacyOpeningPreview)
                .GetField("league", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(host);
            LegacyOpeningLeague.LeagueMember Member(int index) =>
                league.Teams.Single(team => team.OriginalSlotClubId == 1043).Members[index];
            var targets = cards.Select(card => Bound<Button>(card, "selectPlayer")).ToArray();
            var first = (RectTransform)cards[0].transform;
            var positions = new[] { "\u4E0A\u5355", "\u6253\u91CE", "\u4E2D\u5355", "\u5C04\u624B", "\u8F85\u52A9" };
            string CardName(LegacyRosterCard card) => Bound<Text>(card, "displayName").text;
            string Identity(LegacyRosterCard card) => CardName(card) + "|" + Bound<Text>(card, "age").text + "|" +
                Bound<Image>(Bound<LegacyRosterFaceView>(card, "face"), "head").sprite.name;
            Image Portrait(LegacyRosterCard card) => Bound<Image>(card, "portrait");
            float RatingWidth(LegacyRosterCard card, string mask) =>
                Bound<RectTransform>(Bound<LegacyRosterStars>(card, "stars"), mask).sizeDelta.x;
            for (int i = 0; i < cards.Length; i++)
            {
                var rect = (RectTransform)cards[i].transform;
                var tags = new SerializedObject(cards[i]).FindProperty("positions");
                var role = (Text)tags.GetArrayElementAtIndex(0).objectReferenceValue;
                var expectedPosition = first.anchoredPosition + new Vector2(i * (first.sizeDelta.x + 10), 0);
                Require(Vector2.Distance(rect.anchoredPosition, expectedPosition) < 0.001f,
                    $"Starter {i} must use its original one-row slot {expectedPosition}, not {rect.anchoredPosition}.");
                var flag = Bound<Image>(cards[i], "nationFlag").sprite;
                Require(Identity(cards[i]).Length > 8 && role.text == positions[i] && flag.name == "chn",
                    $"Starter {i} should show its generated identity, localized lane and flag; saw '{role.text}' / '{flag.name}'.");
                Require(RatingWidth(cards[i], "currentMask") is > 0 and <= 80 && RatingWidth(cards[i], "potentialMask") is > 0 and <= 80,
                    $"Starter {i}'s rating and potential must each clip the original five-star strip.");
            }
            Canvas.ForceUpdateCanvases();
            using var generator = new TextGenerator();
            var detailsScroll = Bound<ScrollRect>(detail, "scroll");
            var sections = detailsScroll.content.Cast<RectTransform>().ToArray();
            Require(detailsScroll.viewport.rect.height > 800 &&
                sections.Where(section => section.gameObject.activeSelf).Select(section => section.name)
                    .SequenceEqual(new[] { "person", "buttonType", "contract", "evaluation", "status", "characteristic" }) &&
                sections[2].anchoredPosition.y == -274 && sections[3].anchoredPosition.y == -459 &&
                Mathf.Approximately(detailsScroll.content.rect.height, sections.Take(6).Sum(section => section.rect.height) + 50),
                "The right panel must retain the original viewport and overview spacing.");
            Require(detailsScroll.content.GetComponentsInChildren<Image>().Single(image => image.name == "gameType").sprite.name == "MOBA",
                "The detail panel must show the original MOBA icon rather than the prefab's FPS placeholder.");
            Require(Bound<TMP_Text>(detail, "leagueName").text == Bound<Text>(picker, "title").text &&
                Bound<TMP_Text>(Bound<LegacyClubBadgeView>(detail, "badge"), "_textMeshName").text == league.PlayerClub.Name,
                "Player details must show the selected competition and the club that created the contract.");
            ValidatePlayerDetail(detail, Member(0), positions[0], generator);
            ValidateOverview(detail, Member(0), cards[0]);
            Require(targets.All(target => !target.IsInteractable()), "The settings modal must block player selection.");
            Click(targets[3]);
            Click(abilityTab);
            Click(selectCoach);
            Require(!overviewTab.interactable && abilityTab.interactable && !abilityTab.IsInteractable() &&
                !staffDetail.gameObject.activeSelf && !selectObserver.IsInteractable(),
                "The settings modal must also prevent tab changes.");
            ValidatePlayerDetail(detail, Member(0), positions[0], generator);
            foreach (var (staff, label) in new[] { (coach, "\u6559\u7EC3"), (observer, "\u5206\u6790\u5E08") })
            {
                Require(CardName(staff).Length > 0 && Portrait(staff).sprite.rect == new Rect(0, 0, 99, 122) &&
                    RatingWidth(staff, "currentMask") > 0 && RatingWidth(staff, "currentMask") == RatingWidth(staff, "potentialMask"),
                    "Each original staff card must show the appointed staff member and exact portrait crop and rating.");
                var role = staff.GetComponentsInChildren<Text>().Single(text => text.text == label);
                Require(generator.Populate(label, role.GetGenerationSettings(role.rectTransform.rect.size)) &&
                    generator.characterCountVisible >= label.Length && generator.lineCount == 1,
                    $"Staff role '{label}' must fit on one line in {role.rectTransform.rect.size}; visible characters: {generator.characterCountVisible}.");
            }
            Require(Portrait(coach).sprite.name.StartsWith("coach_", StringComparison.Ordinal) &&
                Portrait(observer).sprite.name.StartsWith("observers_", StringComparison.Ordinal),
                "The two staff cards must use their own original portrait pools.");

            var welcome = blocked.transform.GetChild(0).GetComponentInChildren<Toggle>();
            Click(welcome);
            Click(confirm);
            Require(!modal.gameObject.activeSelf && roster.gameObject.activeInHierarchy &&
                back.IsInteractable() && rollPlayers.IsInteractable() && start.IsInteractable(),
                "Confirming mail settings must restore roster controls and allow the original home entry.");
            Click(targets[3]);
            ValidatePlayerDetail(detail, Member(3), positions[3], generator);
            ValidateOverview(detail, Member(3), cards[3]);
            var status = Bound<LegacyOpeningPlayerStatus>(detail, "status");
            Require(status.GetComponentsInChildren<Image>().Single(image => image.name == "bg").sprite != null,
                "The original player status panel must render its imported background sprite.");
            var overview = Bound<LegacyOpeningPlayerOverview>(detail, "overview");
            foreach (var foldout in new[] { status.GetComponentInChildren<LegacyRosterFoldout>(),
                Bound<LegacyRosterFoldout>(overview, "evaluation"), Bound<LegacyRosterFoldout>(overview, "characteristics") })
            {
                var button = Bound<Button>(foldout, "toggle");
                var arrow = Bound<RectTransform>(foldout, "arrow");
                Click(button);
                Require(Mathf.Approximately(arrow.localEulerAngles.z, 0), $"The original {foldout.transform.parent.name} foldout must close.");
                Click(button);
                Require(Mathf.Approximately(arrow.localEulerAngles.z, 270), $"The original {foldout.transform.parent.name} foldout must reopen.");
            }

            string[] identities = cards.Select(Identity).ToArray();
            string coachName = CardName(coach);
            string observerName = CardName(observer);
            Click(abilityTab);
            ValidateAbility(detail, Member(3), cards[3], champions);
            Click(targets[1]);
            ValidateAbility(detail, Member(1), cards[1], champions);
            Click(targets[3]);
            Click(rollPlayers);
            ValidateAbility(detail, Member(3), cards[3], champions);
            Click(overviewTab);
            Require(!overviewTab.IsInteractable() && abilityTab.IsInteractable() &&
                sections.Where(section => section.gameObject.activeSelf).Select(section => section.name)
                    .SequenceEqual(new[] { "person", "buttonType", "contract", "evaluation", "status", "characteristic" }),
                "Returning to the overview must hide all ability sections and restore the four overview sections.");
            ValidatePlayerDetail(detail, Member(3), positions[3], generator);
            ValidateOverview(detail, Member(3), cards[3]);
            Require(cards.Select(Identity).SequenceEqual(identities) && CardName(coach) == coachName && CardName(observer) == observerName,
                "Rolling players must retain their identities and both staff appointments.");
            Click(rollCoach);
            Require(cards.Select(Identity).SequenceEqual(identities) && CardName(observer) == observerName,
                "Rolling the coach must not touch the players or observer.");
            coachName = CardName(coach);
            Click(rollObserver);
            ValidatePlayerDetail(detail, Member(3), positions[3], generator);
            Require(cards.Select(Identity).SequenceEqual(identities) && CardName(coach) == coachName,
                "Rolling the observer must not touch the players or coach.");

            Click(selectCoach);
            ValidateStaffDetail(staffDetail, detail, league.Coach.Value, "coach", coach, league);
            ValidateCoachOptions(staffDetail, league.Coach.Value.Staff);
            var coachOptions = Bound<LegacyOpeningCoachView>(staffDetail, "coachOptions");
            var trainingInfo = Bound<LegacyOpeningTrainingInfo>(coachOptions, "trainingInfo");
            var activityInfo = Bound<LegacyOpeningActivityInfo>(coachOptions, "activityInfo");
            var trainingFoldout = Bound<LegacyRosterFoldout>(coachOptions, "training.foldout");
            var activityPanel = Bound<RectTransform>(Bound<LegacyRosterFoldout>(coachOptions, "activities.foldout"), "panel");
            float activityOffset = activityPanel.anchoredPosition.y;
            Click(Bound<Button>(trainingFoldout, "toggle"));
            for (int i = 0; i < 10; i++)
                trainingFoldout.SendMessage("Update");
            staffDetail.SendMessage("LateUpdate");
            Require(Bound<RectTransform>(trainingFoldout, "panel").sizeDelta.y == 33 &&
                activityPanel.anchoredPosition.y > activityOffset,
                "Collapsing the original training panel must leave its header and lift the activities.");
            Click(rollPlayers);
            Click(rollObserver);
            ValidateStaffDetail(staffDetail, detail, league.Coach.Value, "coach", coach, league);
            Require(Bound<RectTransform>(trainingFoldout, "panel").sizeDelta.y == 33,
                "Other roles' rerolls must not reopen the coach training panel.");
            OpenCoachInfo(activityPanel.GetComponentInChildren<LegacyOpeningCoachRow>());
            Click(rollCoach);
            Require(!activityInfo.gameObject.activeSelf, "Rerolling the coach must dismiss the previous coach's popup.");
            ValidateStaffDetail(staffDetail, detail, league.Coach.Value, "coach", coach, league);
            ValidateCoachOptions(staffDetail, league.Coach.Value.Staff);
            OpenCoachInfo(Bound<RectTransform>(trainingFoldout, "panel").GetComponentInChildren<LegacyOpeningCoachRow>());
            Click(selectObserver);
            Require(!trainingInfo.gameObject.activeSelf, "Changing roles must dismiss the coach popup.");
            ValidateStaffDetail(staffDetail, detail, league.Observer.Value, "observer", observer, league);
            ValidateObserverArea(staffDetail, league.Observer.Value.Staff);
            var area = Bound<LegacyOpeningObserverArea>(staffDetail, "observerArea");
            var scoutingFoldout = Bound<LegacyRosterFoldout>(area, "foldout");
            Click(Bound<Button>(scoutingFoldout, "toggle"));
            for (int i = 0; i < 10; i++)
                scoutingFoldout.SendMessage("Update");
            staffDetail.SendMessage("LateUpdate");
            Require(((RectTransform)area.transform).sizeDelta.y == 33 &&
                Bound<RectTransform>(scoutingFoldout, "arrow").localEulerAngles.z == 0,
                "Collapsing the original scouting section must leave only its 33-unit header.");
            Click(selectObserver);
            ValidateObserverArea(staffDetail, league.Observer.Value.Staff);
            Click(rollObserver);
            ValidateStaffDetail(staffDetail, detail, league.Observer.Value, "observer", observer, league);
            ValidateObserverArea(staffDetail, league.Observer.Value.Staff);
            ValidateObserverTaskTab(staffDetail, selectCoach, selectObserver, rollObserver);
            ValidateObserverArea(staffDetail, league.Observer.Value.Staff);
            Click(targets[3]);
            Require(!staffDetail.gameObject.activeSelf, "Selecting a player must hide the staff panel.");
            ValidatePlayerDetail(detail, Member(3), positions[3], generator);

            Click(abilityTab);
            Click(selectObserver);
            Click(back);
            Require(!roster.gameObject.activeSelf && !modal.gameObject.activeSelf && picker.gameObject.activeInHierarchy &&
                picker.SelectedLeagueId == 231 && next.IsInteractable(), "Roster Back must restore the league picker.");
            Click(next);
            Require(modal.gameObject.activeSelf && welcome.isOn && players.childCount == 5 &&
                players.GetComponentsInChildren<LegacyRosterCard>().Select(Identity).SequenceEqual(identities),
                "Re-entry must restore the same player identities and committed setting without cloning more cards.");
            Require(!staffDetail.gameObject.activeSelf, "Returning to the roster must show the first player rather than the last selected staff member.");
            ValidatePlayerDetail(detail, Member(0), positions[0], generator);
            ValidateAbility(detail, Member(0), cards[0], champions);
            ValidateHeroTieOrder(detail, league, champions);
            Click(confirm);
            Click(overviewTab);
            ValidateOverview(detail, Member(0), cards[0]);
            ValidatePlayerEditor(host.GetComponentInChildren<LegacyOpeningPlayerEditView>(true), detail, cards, rollPlayers, league);
            ValidateStaffEditor(host.GetComponentInChildren<LegacyOpeningStaffEditView>(true), staffDetail, coach, observer, league);
            Click(back);
            ValidateHomeAndMailbox(picker.GetComponentInParent<Canvas>());
            LegacyOpeningPayrollValidation.Run(picker.GetComponentInParent<Canvas>());
            LegacyOpeningRecruitmentValidation.Run(picker.GetComponentInParent<Canvas>());
            LegacyOpeningCupRewardValidation.Run(picker.GetComponentInParent<Canvas>());
            LegacyOpeningCupRegistrationValidation.Run(picker.GetComponentInParent<Canvas>());
            LegacyOpeningContractMarketValidation.Run(picker.GetComponentInParent<Canvas>());
        }

        private static void ValidateLiveFacilityEntry(LegacyOpeningPreview host)
        {
            var roster = host.GetComponentInChildren<LegacyTeamInitView>();
            var league = (LegacyOpeningLeague)typeof(LegacyOpeningPreview)
                .GetField("league", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(host);
            var start = Bound<Button>(roster, "start");
            Click(start);
            var liveHome = host.GetComponentInChildren<LegacyOpeningHomeView>();
            var facility = Object.FindFirstObjectByType<LegacyOpeningFacility>();
            Require(league.Stage == LegacyOpeningLeague.OpeningStage.Confirmed && !roster.gameObject.activeSelf &&
                liveHome != null && liveHome.GetComponentInChildren<LegacyOpeningMailbox>() != null &&
                league.WelcomeMail is { IsRead: true }, "Confirming the lineup must open the real club HUD and welcome mailbox.");
            Require(facility != null && facility.GetComponentsInChildren<LegacyFacilityItem>().Count(item =>
                    item.Type == LegacyFacilityItem.ItemType.Computer) == 10,
                "The original building must contain the recovered level-one training room.");
            foreach (Transform node in facility.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject) == 0,
                    $"Missing facility adapter on {node.name}.");
            var facilityCamera = Bound<Camera>(host, "facilityCamera");
            Require(facilityCamera.orthographic && Mathf.Approximately(facilityCamera.orthographicSize, 7f) &&
                facilityCamera.cullingMask == 1536, "The home must activate the original facility camera settings.");
            var mailbox = liveHome.GetComponentInChildren<LegacyOpeningMailbox>();
            Click(Bound<Button>(mailbox, "close"));
            var continueButton = Bound<Button>(liveHome, "continueButton");
            Require(continueButton.IsInteractable(), "The live opening HUD must allow Continue.");
            Click(continueButton);
            Require(!continueButton.IsInteractable() && Bound<Text>(liveHome, "date").text == "19/01/2017",
                "Continue must begin calendar progression without skipping the opening date or accepting a duplicate click.");
        }

        private static void ValidateHomeAndMailbox(Canvas canvas)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var club = new LegacyOpeningLeague.ClubIdentity("Test Club", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            LegacyOpeningLeague Confirmed(bool welcomeEnabled)
            {
                var opening = new LegacyOpeningLeague(config, club, gameSeed: 17729, unitySeed: 38467);
                opening.SelectLeague(231);
                opening.Settings.SetEmailEnabled(EmailType.Welcome, welcomeEnabled);
                opening.ConfirmTeam();
                return opening;
            }

            var prefab = Resources.Load<LegacyOpeningHomeView>("UI/Club/game_main");
            Require(prefab != null, "The original HUD prefab must be available to the club UI.");
            var home = Object.Instantiate(prefab, canvas.transform, false);
            var league = Confirmed(true);
            Require(!league.WelcomeMail.IsRead, "The welcome letter must be unread before entering the club home.");
            home.Show(league);
            Canvas.ForceUpdateCanvases();
            foreach (Transform child in home.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                    $"Missing home or mailbox script on {child.name}.");
            foreach (var (field, expected) in new[]
                { ("date", "19/01/2017"), ("weekday", "\u661F\u671F\u56DB"), ("funds", "$300,000"), ("credit", "5"), ("cupPoints", "0") })
            {
                var label = Bound<Text>(home, field);
                var size = label.rectTransform.rect.size;
                Require(label.text == expected && label.preferredWidth <= size.x &&
                    (label.preferredHeight <= size.y || label.verticalOverflow == VerticalWrapMode.Overflow),
                    $"The full opening {field} must fit in the original HUD ({label.text}).");
            }
            var badge = Bound<LegacyClubBadgeView>(home, "clubBadge");
            Require(Bound<Text>(badge, "_name").text == league.PlayerClub.Name &&
                Bound<Image>(badge, "_logo").sprite.name == "club_icon_logo_1",
                "The header must use the created club's actual badge and legacy uGUI name label.");
            string[] navNames =
                { "email", "construction", "business", "staff", "scouting", "teamrelationmanager", "training", "communication", "pergame" };
            var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>();
            var email = Bound<Button>(nav[0], "button");
            var continueButton = home.GetComponentsInChildren<Button>().Single(button => button.name == "Btn_Next");
            Require(nav.Select(entry => entry.name).SequenceEqual(navNames) &&
                nav.Select(entry => Bound<Image>(entry, "icon").sprite.name).SequenceEqual(navNames.Select(name => "icon_" + name)) &&
                nav.All(entry => Bound<Button>(entry, "button").IsInteractable()) &&
                continueButton.IsInteractable() && RendersFullLabel(continueButton.GetComponentInChildren<Text>()),
                "The HUD must keep the original navigation and show the enabled opening calendar action.");
            var mailbox = home.GetComponentInChildren<LegacyOpeningMailbox>();
            Require(mailbox != null && !Bound<Text>(nav[0], "unread").gameObject.activeInHierarchy &&
                Bound<Image>(nav[0], "frame").color == new SerializedObject(nav[0]).FindProperty("selectedFrame").colorValue,
                "Auto-opening the welcome letter must select Email and clear its unread badge.");
            Click(Bound<Button>(nav[3], "button"));
            var closeStaff = home.GetComponentsInChildren<Button>().Single(button => button.name == "Close Staff Center");
            Require(!mailbox.gameObject.activeInHierarchy && home.GetComponentInChildren<LegacyTeamInitView>() == null,
                "Staff must open the original staff center, separate from the club badge.");
            Click(closeStaff);
            var teamButton = home.transform.Find("Team/Button").GetComponent<Button>();
            Require(teamButton.IsInteractable() && teamButton.targetGraphic.raycastTarget,
                "The original badge button must remain available outside the tutorial.");
            Click(teamButton);
            Button TeamAction(string name) => home.GetComponentsInChildren<Button>().Single(button => button.name == name);
            var teamPage = home.transform.Find("Club Team Home/UITeam/Home");
            Require(teamPage.gameObject.activeInHierarchy && home.GetComponentInChildren<LegacyTeamInitView>() == null &&
                teamPage.Find("Profile/clubicon/name").GetComponent<Text>().text == league.PlayerClub.Name &&
                TeamAction("Team Open Calendar").IsInteractable() && TeamAction("Team Open Transfers").IsInteractable(),
                "The club badge must enter UITeam.Home without exposing the setup window.");
            Click(TeamAction("Team Member 0"));
            var roster = home.GetComponentInChildren<LegacyTeamInitView>();
            var detail = Bound<LegacyOpeningPlayerDetail>(roster, "playerDetail");
            Require(Bound<TMP_Text>(detail, "heading").text == league.Teams.Single(team => team.ClubId == int.MaxValue)
                .Members[0].Draft.PlayerIdentity.Nickname && Bound<Button>(detail, "edit").IsInteractable() &&
                !roster.transform.Find("Title").gameObject.activeSelf && !Bound<Button>(roster, "start").gameObject.activeSelf,
                "Our confirmed starter must allow identity edits without exposing the team setup controls.");
            Click(Bound<Button>(detail, "edit"));
            var identity = home.transform.parent.GetComponentsInChildren<Button>().Single(b => b.name == "Cancel Player Identity");
            Require(identity.IsInteractable() && !Bound<Button>(roster, "back").IsInteractable(),
                "The roster editor must hold input until confirmed or cancelled.");
            Click(identity);
            Require(!identity.gameObject.activeInHierarchy && Bound<Button>(roster, "back").IsInteractable(),
                "Cancelling an identity edit must return to this player.");
            Click(Bound<Button>(roster, "back"));
            Click(TeamAction("Close Team Home"));
            Require(!home.transform.Find("Club Team Home").gameObject.activeSelf && continueButton.IsInteractable(),
                "Back from a profile must return to the team page, then to the original home controls.");
            var financeButton = Bound<Button>(home, "financeButton");
            Require(financeButton.IsInteractable(), "The original Money button must open Current Finance.");
            Click(financeButton);
            var finance = home.transform.Find("Current Finance");
            var currentReport = finance.Find("Finance Center/Current Report");
            var costs = currentReport.Find("Scroll ViewPay/Viewport/Content");
            var amounts = costs.Cast<Transform>().Where(row => row.gameObject.activeSelf)
                .Select(row => row.Find("Cost").GetComponent<Text>().text).ToArray();
            var players = league.Teams.Single(team => team.ClubId == int.MaxValue).Members;
            var salaries = players.Select(player => player.Contract.MonthlySalary)
                .Concat(new[] { league.Coach.Value.MonthlySalary, league.Observer.Value.MonthlySalary }).ToArray();
            var monthly = salaries.Sum();
            var expectedAmounts = salaries.Select(salary => FormattableString.Invariant($"-${salary:N0}"));
            Require(currentReport.Find("Money/Money Text").GetComponent<Text>().text == "$300,000" &&
                currentReport.Find("Money/icon").GetComponent<Image>().sprite != null &&
                currentReport.Find("Status Text/Status Text").GetComponent<Text>().text.Contains(
                    (league.InitialFunds / monthly).ToString(CultureInfo.InvariantCulture) + " 个月") &&
                amounts.Take(salaries.Length).SequenceEqual(expectedAmounts) && amounts.Contains("-$512") &&
                currentReport.Find("LossCal/Total Cost Value").GetComponent<Text>().text ==
                    FormattableString.Invariant($"-${monthly + 512:N0}") && !mailbox.gameObject.activeSelf,
                "Current finance must split payroll coverage from the estimate including training room upkeep.");
            Click(finance.GetComponentsInChildren<Button>().Single(item => item.name == "Close Finance"));
            Require(!finance.gameObject.activeSelf && continueButton.IsInteractable(),
                "Closing finance must restore the home controls.");
            ValidateOpeningFacility(home, league, nav[1], continueButton, financeButton, Bound<Text>(home, "date"), Bound<Text>(home, "funds"));
            ValidateClubSchedule(home, league);
            ValidateScheduleFromCheckpoint(prefab, canvas, league);
            ValidateOpeningScouting(prefab, canvas, league);
            Click(email);

            var message = Bound<GameObject>(mailbox, "message");
            var unread = Bound<Text>(mailbox, "unreadCount");
            var empty = Bound<Text>(mailbox, "noMessage");
            var category = Bound<Dropdown>(mailbox, "category");
            var mailScroll = Bound<ScrollRect>(mailbox, "messageScroll");
            var groups = Bound<ScrollRect>(mailbox, "list").content.GetComponentsInChildren<LegacyOpeningMailGroup>();
            var row = Bound<Button>(groups[0], "row");
            var icons = message.GetComponentsInChildren<LegacyClubBadgeView>();
            var fixtureTeams = league.FriendlyFixtures.SelectMany(fixture => new[] { fixture.Team1Id, fixture.Team2Id })
                .Select(id => league.Teams.Single(team => team.Id == id)).ToArray();
            var title = Bound<Text>(groups[0], "title");
            Require(league.WelcomeMail.IsRead && unread.text == "0" && !empty.gameObject.activeSelf &&
                message.activeInHierarchy && row.gameObject.activeInHierarchy && category.options.Count == 10 &&
                title.color == Bound<Text>(groups[0], "date").color &&
                Bound<Text>(mailbox, "sender").text.EndsWith("：" + LegacyOpeningLeague.WelcomeLetter.Sender, StringComparison.Ordinal) &&
                message.GetComponentsInChildren<Image>().Any(image => image.sprite != null && image.sprite.name == "mail_sender_icon"),
                "The original mailbox must auto-open the unread welcome letter with the sender icon and mark it read.");
            Require(icons.Length == 4 && icons.Select(icon => Bound<TMP_Text>(icon, "_textMeshName").text)
                    .SequenceEqual(fixtureTeams.Select(team => team.Name)) &&
                icons.Select(icon => Bound<Image>(icon, "_logo").sprite.name)
                    .SequenceEqual(fixtureTeams.Select(team => "club_icon_logo_" + team.BadgeFigure.Split('_')[4])),
                "The two welcome cards must use the scheduled teams in order with their real badges.");
            Require(new[] { "22/01/2017", "26/01/2017" }.All(date =>
                    message.GetComponentsInChildren<Text>().Any(label => label.text == date &&
                        label.preferredWidth <= label.rectTransform.rect.width)),
                "The two welcome cards must display the full original dates without the time of day.");
            var body = Bound<RectTransform>(mailbox, "welcomeLayout");
            Require(body.rect.height > 304 && Mathf.Approximately(mailScroll.content.rect.height, body.rect.height),
                $"The scroll rect must fit the welcome layout, including the 304-unit fixture section " +
                $"(scroll {mailScroll.content.rect.height}, body {body.rect.height}).");

            Click(Bound<Button>(groups[0], "header"));
            mailbox.SendMessage("LateUpdate");
            mailbox.SendMessage("LateUpdate");
            Require(Mathf.Approximately(((RectTransform)groups[0].transform).rect.height,
                ((RectTransform)Bound<Button>(groups[0], "header").transform).rect.height),
                "The first group foldout must shrink to its original header.");
            category.value = 1;
            Require(empty.gameObject.activeSelf && !row.gameObject.activeSelf && message.activeSelf,
                "A non-All filter must hide the row but keep the message that was already open.");
            category.value = 0;
            Require(row.gameObject.activeSelf && !empty.gameObject.activeSelf,
                "Returning to All must restore the welcome row.");
            Click(Bound<Button>(mailbox, "close"));
            Require(!mailbox.gameObject.activeSelf, "The message panel's original close button must hide the mailbox.");
            Click(email);
            Require(message.activeInHierarchy && home.GetComponentsInChildren<LegacyOpeningMailbox>(true).Length == 1,
                "The original Email button must reopen the read welcome letter without cloning the inbox.");

            var blocked = Confirmed(false);
            home.Show(blocked);
            Require(!mailbox.gameObject.activeSelf,
                "Opening the HUD with welcome mail disabled must not automatically open the inbox.");
            Click(email);
            Require(empty.gameObject.activeSelf && !message.activeSelf && unread.text == "0" &&
                !groups.Any(group => Bound<Button>(group, "row").gameObject.activeSelf) &&
                blocked.FriendlyFixtures.Count == 2,
                "Disabling welcome mail must produce an empty mailbox without removing its friendlies.");
            Click(Bound<Button>(mailbox, "close"));
            ValidateMobaPregame(home, nav[^1], blocked);
            home.gameObject.SetActive(false);
            Object.Destroy(home.gameObject);
        }

        private static void ValidateOpeningScouting(LegacyOpeningHomeView prefab, Canvas canvas, LegacyOpeningLeague sourceLeague)
        {
            var home = Object.Instantiate(prefab, canvas.transform, false);
            try
            {
                var date = sourceLeague.OpeningDate;
                var capture = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", BindingFlags.Instance | BindingFlags.NonPublic);
                var state = capture.Invoke(sourceLeague, new object[] { date });
                // The manager tutorial also saves a boolean named scouting. Remove only the assignment array.
                const string field = ",\"scouting\":[]";
                string originalJson = JsonUtility.ToJson(state);
                string legacyJson = originalJson.Replace(field, "");
                Require(legacyJson.Length == originalJson.Length - field.Length && !legacyJson.Contains("\"scouting\":["),
                    "The old checkpoint test must omit only the optional scouting array.");
                var restoredState = JsonUtility.FromJson(legacyJson, state.GetType());
                var restore = state.GetType().GetMethod("Restore", BindingFlags.Instance | BindingFlags.NonPublic);
                var (league, _) = ((LegacyOpeningLeague League, DateTime Day))restore.Invoke(restoredState, null);
                var show = typeof(LegacyOpeningHomeView).GetMethod("Show", BindingFlags.Instance | BindingFlags.NonPublic);
                show.Invoke(home, new object[] { league, date });
                var nav = home.GetComponentsInChildren<LegacyOpeningHomeNav>().Single(entry => entry.name == "scouting");
                void OpenRivals()
                {
                    Click(Bound<Button>(nav, "button"));
                    Click(home.GetComponentsInChildren<Button>().Single(button => button.name == "Browse Rival Clubs"));
                    Require(home.transform.Find("Club Scouting/Scouting Panel").gameObject.activeInHierarchy,
                        "The transfer market must open the live rival roster.");
                }
                OpenRivals();
                var scouting = home.transform.Find("Club Scouting/Scouting Panel");
                Button Control(string key) => scouting.Find(key).GetComponent<Button>();
                Text Label(string key) => scouting.Find(key).GetComponent<Text>();
                var rival = league.Teams.First(team => team.ClubId != int.MaxValue);
                Require(RendersFullLabel(Label("Title/Text")) &&
                    Label("Desk Target/Scouting Candidate").text.StartsWith(rival.Members[0].Draft.PlayerIdentity.Nickname, StringComparison.Ordinal) &&
                    Label("Desk Analyst/Icon/Assigned Observer").text.EndsWith(league.Observer.Value.Staff.Name, StringComparison.Ordinal) &&
                    Label("Investigation Status").text == "考察耗时 7 天",
                    "The scouting panel must use the appointed analyst, a real rival and the original seven-day duration.");
                var tasks = scouting.Find("Active Investigations");
                var assign = Control("Start Investigation");
                var cancel = Control("Cancel Investigation");
                var actor = typeof(LegacyOpeningLeague).GetProperty("Scouting", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(league);
                var getReport = actor.GetType().GetMethod("GetReport", BindingFlags.Instance | BindingFlags.NonPublic);
                int memberId = rival.Members[0].Id;
                float Potential(object model, DateTime today)
                {
                    var report = getReport.Invoke(model, new object[] { memberId, today });
                    return (float)report.GetType().GetField("Potential", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(report);
                }
                float initialPotential = Potential(actor, date);
                Click(assign);
                Require(!assign.IsInteractable() && cancel.IsInteractable() &&
                    Label("Task Capacity").text == "进行中 1 / 3" &&
                    Label("Investigation Status").text == "考察中 · 剩余 7 天",
                    "Starting an investigation must consume a slot and prevent a duplicate task.");
                Click(cancel);
                Require(!cancel.IsInteractable() && Label("Task Capacity").text == "进行中 1 / 3",
                    "The original confirmation owns input and keeps the pending assignment.");
                Click(scouting.parent.Find("Stop Search Confirmation/Animation/btn/Stop Scout Search").GetComponent<Button>());
                Require(assign.IsInteractable() && !cancel.IsInteractable() && Label("Task Capacity").text == "进行中 0 / 3",
                    "Cancelling a pending investigation must free its slot.");
                Click(assign);
                for (int i = 1; i < 3; i++)
                {
                    var candidateButtons = scouting.Find("Rival Players").GetComponentsInChildren<Button>();
                    Click(candidateButtons[i]);
                    Click(assign);
                }
                Click(scouting.Find("Rival Players").GetComponentsInChildren<Button>()[3]);
                Require(!assign.IsInteractable() && !cancel.IsInteractable() &&
                    Label("Task Capacity").text == "进行中 3 / 3" &&
                    tasks.GetComponentsInChildren<Button>().Count(button => button.name == "Active Investigation") == 3 &&
                    tasks.GetComponentsInChildren<Button>().Count(button => button.name.StartsWith("Cancel Scouting Task ")) == 3,
                    "A fourth concurrent investigation must be rejected.");
                state = capture.Invoke(league, new object[] { date.AddDays(3) });
                var (resumed, resumeDate) = ((LegacyOpeningLeague League, DateTime Day))restore.Invoke(
                    JsonUtility.FromJson(JsonUtility.ToJson(state), state.GetType()), null);
                show.Invoke(home, new object[] { resumed, resumeDate });
                OpenRivals();
                Click(tasks.GetComponentsInChildren<Button>().First(button => button.name == "Active Investigation"));
                var taskProfile = scouting.parent.Find("Scouting Player Profile");
                Require(taskProfile != null && taskProfile.gameObject.activeInHierarchy &&
                    taskProfile.Find("Scouting Profile Progress").GetComponent<Text>().text == "考察中 · 剩余 4 天" &&
                    Label("Investigation Status").text == "考察中 · 剩余 4 天" &&
                    Label("Task Capacity").text == "进行中 3 / 3",
                    $"Scouting on {resumeDate:yyyy-MM-dd}: profile={taskProfile?.gameObject.activeInHierarchy}, " +
                    $"detail={taskProfile?.Find("Scouting Profile Progress")?.GetComponent<Text>()?.text}, " +
                    $"status={Label("Investigation Status").text}, slots={Label("Task Capacity").text}.");
                Click(taskProfile.Find("Close Scouting Profile").GetComponent<Button>());
                show.Invoke(home, new object[] { resumed, date.AddDays(7) });
                OpenRivals();
                var resumedActor = typeof(LegacyOpeningLeague).GetProperty("Scouting", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(resumed);
                float expected = Mathf.Min(1f, initialPotential + league.Observer.Value.Staff.Abilities[1] / 100f);
                Require(Label("Investigation Status").text == "已完成 1 次考察" &&
                    Label("Task Capacity").text == "进行中 0 / 3" && !cancel.IsInteractable() &&
                    tasks.GetComponentsInChildren<Button>().Count(button => button.name == "Completed Investigation") == 3 &&
                    Mathf.Approximately(Potential(resumedActor, date.AddDays(6)), initialPotential) &&
                    Mathf.Approximately(Potential(resumedActor, date.AddDays(7)), expected) &&
                    Mathf.Approximately(Potential(resumedActor, date.AddDays(8)), expected),
                    "The original potential gain must apply only on the due day and remain idempotent afterward.");
                Click(Control("Close Scouting"));
                Require(!scouting.gameObject.activeInHierarchy && Bound<Button>(nav, "button").IsInteractable(),
                    "Closing scouting must restore the home controls.");
            }
            finally
            {
                home.gameObject.SetActive(false);
                Object.Destroy(home.gameObject);
            }
        }

        private static void ValidateOpeningFacility(LegacyOpeningHomeView home, LegacyOpeningLeague league, LegacyOpeningHomeNav construction,
            Button advance, Button finance, Text date, Text funds)
        {
            var button = Bound<Button>(construction, "button");
            Click(button);
            Canvas.ForceUpdateCanvases();
            var facility = home.transform.Find("Facility Management");
            var card = facility.Find("Facility Details");
            Button Room(string id) => card.GetComponentsInChildren<Button>().Single(b => b.name == "Room " + id);
            Button Order(string id, bool upgrade = false) => card.Find("Facility " + id + "/LevelUp/" +
                (upgrade ? "BtnLevelUp" : "BtnBuild")).GetComponent<Button>();
            var close = card.Find("UICenter/Close Facility").GetComponent<Button>();
            var summary = card.Find("Facility Home/RoomList/Scroll View/Viewport/Content");
            Require(facility.gameObject.activeInHierarchy && summary.childCount == 3 &&
                card.GetComponentsInChildren<Button>().Count(b => b.name.StartsWith("Room ", StringComparison.Ordinal)) == 9 &&
                summary.Find("Review Room TrainingRoom/Fee").GetComponent<Text>().text == "$512" &&
                !Room("BedRoom").transform.Find("Lock").gameObject.activeSelf &&
                Room("Gym").transform.Find("Lock").gameObject.activeSelf,
                "The original navigation must list nine rooms, three available and five locked besides the base.");
            foreach (var (id, cost, duration, enabled) in new[]
            {
                ("Home", "$20,000", "10 天", false), ("TrainingRoom", "$8,192", "7 天", true),
                ("BedRoom", "$2,500", "3 天", true), ("EntertainmentRoom", "$2,704", "3 天", true),
                ("Gym", "$1,600", "2 天", false), ("DiningRoom", "$1,764", "3 天", false)
            })
            {
                Click(Room(id));
                Canvas.ForceUpdateCanvases();
                var page = card.Find("Facility " + id);
                Require(page.gameObject.activeInHierarchy && page.Find("Info/HomeImage").GetComponent<Image>().sprite != null &&
                    page.Find("LevelUp/Cost").GetComponent<Text>().text == cost &&
                    page.Find("LevelUp/Time").GetComponent<Text>().text == duration &&
                    Order(id, id == "Home" || id == "TrainingRoom").IsInteractable() == enabled &&
                    page.GetComponentsInChildren<Text>().Where(t => t.text.Length > 0).All(RendersFullLabel),
                    "Original panel preview, fees, days, text and eligibility for " + id);
            }
            Click(advance);
            Require(date.text == "19/01/2017" && funds.text == "$300,000", "Reading facility terms cannot change the date or balance.");
            Click(close);
            Require(!facility.gameObject.activeSelf && advance.IsInteractable() && finance.IsInteractable(),
                "Closing facility management must restore the home controls.");
            Click(button);
            Require(home.transform.Cast<Transform>().Count(child => child.name == "Facility Management") == 1,
                "Reopening facility management must reuse the same panel.");
            const BindingFlags internalInstance = BindingFlags.Instance | BindingFlags.NonPublic;
            var openingDay = league.OpeningDate;
            LegacyOpeningLeague Reload(LegacyOpeningLeague state, DateTime day)
            {
                var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", internalInstance)
                    .Invoke(state, new object[] { day });
                var saved = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
                var result = ((LegacyOpeningLeague League, DateTime Day))saved.GetType()
                    .GetMethod("Restore", internalInstance).Invoke(saved, null);
                return result.League;
            }
            object Projects(LegacyOpeningLeague state) =>
                typeof(LegacyOpeningLeague).GetProperty("Construction", internalInstance).GetValue(state);
            int BedRoomLevel(object projects) => (int)projects.GetType().GetMethod("GetLevel", internalInstance)
                .Invoke(projects, new object[] { "BedRoom" });

            var orderBed = Order("BedRoom");
            var orderEntertainment = Order("EntertainmentRoom");
            var confirm = card.Find("Facility Quote/Animation/btn/Confirm Construction").GetComponent<Button>();
            Require(!Order("Home", true).interactable && !Order("Gym").interactable,
                "Construction must respect the original base prerequisites and room unlocks.");
            Click(Room("BedRoom"));
            Click(orderBed);
            var estimate = card.Find("Upkeep Forecast").GetComponent<Text>();
            Require(estimate.text.Contains("$825") && card.Find("Facility Quote/Animation/Facility Status").GetComponent<Text>().text.Contains("$313"),
                "The upkeep preview combines the completed bedroom and training room without base upkeep.");
            Click(card.Find("Facility Quote/Animation/btn/Cancel Construction Quote").GetComponent<Button>());
            Require(estimate.text.Contains("$512") && !confirm.gameObject.activeSelf && funds.text == "$300,000",
                "Canceling the quote must restore the current total without debiting funds.");
            Click(orderBed);
            Require(confirm.gameObject.activeSelf && funds.text == "$300,000", "Choosing construction must wait for confirmation.");
            Click(confirm);
            Click(Room("EntertainmentRoom"));
            Require(funds.text == "$297,500" && !orderEntertainment.IsInteractable() && !confirm.gameObject.activeSelf,
                "Confirming a room must debit the original price once and reserve the only construction slot.");
            var restored = Reload(league, openingDay.AddDays(2));
            var restoredProjects = Projects(restored);
            Require(restored.Balance == 297500 && BedRoomLevel(restoredProjects) == 0,
                "A checkpoint before the completion day must restore the charged order as unfinished.");
            var advanceProjects = restoredProjects.GetType().GetMethod("AdvanceThrough", internalInstance);
            var completionDay = openingDay.AddDays(3);
            advanceProjects.Invoke(restoredProjects, new object[] { completionDay });
            advanceProjects.Invoke(restoredProjects, new object[] { completionDay });
            Require(restored.Balance == 297500 && BedRoomLevel(restoredProjects) == 1,
                "The three-day room must finish exactly once without another charge.");
            var completed = Reload(restored, completionDay);
            Require(completed.Balance == 297500 && BedRoomLevel(Projects(completed)) == 1,
                "Restoring completed construction must retain the level and avoid duplicate deduction.");
            var mailboxPrefab = Resources.Load<LegacyOpeningMailbox>("UI/Club/mailbox");
            var reports = Object.Instantiate(mailboxPrefab, home.transform.parent, false);
            try
            {
                reports.Show(completed, completionDay);
                Text Receipt() => reports.GetComponentsInChildren<Text>().SingleOrDefault(label => label.name == "Facility Completion Details");
                var receipt = Receipt();
                var reportCard = reports.GetComponentsInChildren<RectTransform>().Single(t => t.name == "Content_ClubFacilityRoomLevelUp");
                Require(reportCard.Find("Bg/title/Level").GetComponent<Text>().text.Contains("休息室 · 1 级") &&
                    receipt.text.Contains("22/01/2017") && receipt.text.Contains("$2,500") &&
                    reportCard.Find("Bg/Fee/Text").GetComponent<Text>().text.Contains("$313") &&
                    Bound<Text>(reports, "unreadCount").text == "0",
                    "The original construction category needs a readable receipt with the actual finished room and costs.");
                Bound<Dropdown>(reports, "category").value = 9;
                Require(Receipt() != null && !Bound<GameObject>(reports, "message").activeSelf,
                    "Filtering to construction must show the completion receipt.");
                Bound<Dropdown>(reports, "category").value = 0;
                var welcome = reports.GetComponentsInChildren<LegacyOpeningMailGroup>().Single(group =>
                    Bound<Button>(group, "row").gameObject.activeSelf && !Bound<Text>(group, "title").text.StartsWith("设施建造完成"));
                Click(Bound<Button>(welcome, "row"));
                Require(Bound<GameObject>(reports, "message").activeInHierarchy && Receipt() == null,
                    "The original welcome letter must still be selectable from the same mailbox.");
                var readState = Reload(completed, completionDay);
                reports.Show(readState, completionDay);
                Require(Receipt() != null && Bound<Text>(reports, "unreadCount").text == "0",
                    "Reopening the original inbox must select the latest read mail without marking it unread.");
            }
            finally
            {
                reports.gameObject.SetActive(false);
                Object.Destroy(reports.gameObject);
            }
            Click(close);
        }

        private static void ValidateClubSchedule(LegacyOpeningHomeView home, LegacyOpeningLeague league)
        {
            var dateButton = Bound<Button>(home, "dateButton");
            Require(dateButton.IsInteractable(), "The original date button must open the club schedule.");
            Click(dateButton);
            var panel = home.transform.Find("Club Schedule");
            Require(panel != null && panel.gameObject.activeInHierarchy, "The date control must display the schedule.");
            var dayGrid = panel.Find("Schedule Panel/Days");
            var monthTitle = panel.Find("Schedule Panel/Month").GetComponent<Text>();
            Button PanelButton(string name) => panel.Find("Schedule Panel/" + name).GetComponent<Button>();
            var previous = PanelButton("Previous Month");
            var next = PanelButton("Next Month");
            Canvas.ForceUpdateCanvases();
            var close = PanelButton("Close Schedule");
            Require(((RectTransform)dayGrid).rect.width > 700 && ((RectTransform)dayGrid).rect.height > 350 &&
                RendersFullLabel(monthTitle) && RendersFullLabel(panel.Find("Schedule Panel/Schedule Title").GetComponent<Text>()) &&
                close.IsInteractable() && close.targetGraphic is Image icon && icon.sprite != null && icon.raycastTarget &&
                ((RectTransform)close.transform).rect is { width: > 0, height: > 0 },
                "The calendar layout and its controls must fit the preview canvas.");
            Require(dayGrid.childCount == 42 && !previous.IsInteractable(),
                "The original calendar layout must provide six rows and start at the opening month.");

            int myClub = league.Teams.Single(team => team.ClubId == int.MaxValue).OriginalSlotClubId;
            var regular = league.RegularFixtures
                .Where(fixture => fixture.ScheduledClub1Id == myClub || fixture.ScheduledClub2Id == myClub)
                .ToArray();
            int shownMatches = 0;
            var month = new DateTime(league.OpeningDate.Year, league.OpeningDate.Month, 1);
            do
            {
                Require(monthTitle.text == month.ToString("yyyy年 M月", CultureInfo.InvariantCulture),
                    "Month navigation must follow the actual fixture calendar.");
                var firstCell = month.AddDays(-(int)month.DayOfWeek);
                for (int i = 0; i < dayGrid.childCount; i++)
                {
                    var day = firstCell.AddDays(i);
                    var cell = dayGrid.GetChild(i);
                    var number = cell.Find("Day Number").GetComponent<Text>();
                    var opponent = cell.Find("Opponent").GetComponent<Text>();
                    var kickoff = cell.Find("Kickoff").GetComponent<Text>();
                    Require(number.text == day.Day.ToString(CultureInfo.InvariantCulture),
                        "The day labels must follow the original Sunday-first grid.");
                    var friendly = league.FriendlyFixtures.FirstOrDefault(fixture => fixture.Date.Date == day);
                    var match = regular.FirstOrDefault(fixture => fixture.Date.Date == day);
                    if (day.Month == month.Month && friendly.Team2Id != 0)
                    {
                        var rival = league.Teams.Single(team => team.Id == friendly.Team2Id);
                        Require(opponent.text == rival.Name && kickoff.text == "08:00 · 友谊赛" &&
                            RendersFullLabel(opponent) && RendersFullLabel(kickoff),
                            "The opening month must display the actual friendly opponents and kickoff time.");
                        shownMatches++;
                    }
                    else if (day.Month == month.Month && match.ScheduledClub1Id != 0)
                    {
                        int rivalId = match.ScheduledClub1Id == myClub ? match.ScheduledClub2Id : match.ScheduledClub1Id;
                        Require(opponent.text == league.ResolveFixtureClub(rivalId).Name &&
                            kickoff.text == "11:00 · 联赛第 " + (match.RoundIndex + 1) + " 轮" &&
                            RendersFullLabel(opponent) && RendersFullLabel(kickoff),
                            "The month grid must use the actual round, opponent and kickoff time.");
                        shownMatches++;
                    }
                    else
                        Require(opponent.text.Length == 0 && kickoff.text.Length == 0, "Idle days must remain empty.");
                }
                if (!next.IsInteractable())
                    break;
                Click(next);
                month = month.AddMonths(1);
            } while (shownMatches <= 24 && month <= league.OpeningDate.AddYears(1));

            Require(regular.Length == 22 && shownMatches == 24 && previous.IsInteractable() && !next.IsInteractable(),
                "Browsing across the opening schedule must show all 22 league fixtures and both friendlies.");
            Click(previous);
            Require(next.IsInteractable(), "The calendar must support navigating backward after reaching the last fixture.");
            Click(PanelButton("Close Schedule"));
            Require(!panel.gameObject.activeSelf && dateButton.IsInteractable(), "Closing the schedule must return to the HUD.");
            Click(dateButton);
            Require(monthTitle.text == "2017年 1月" && !previous.IsInteractable(),
                "Reopening the schedule must reset the month to the current club date.");
            Click(PanelButton("Close Schedule"));
        }

        private static void ValidateScheduleFromCheckpoint(LegacyOpeningHomeView prefab, Canvas canvas, LegacyOpeningLeague league)
        {
            var legacyDay = league.FriendlyFixtures[0].Date.Date;
            var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(league, new object[] { legacyDay });
            string versionOne = JsonUtility.ToJson(checkpoint).Replace("\"matchResults\":[],", string.Empty);
            Require(!versionOne.Contains("\"matchResults\""), "The legacy checkpoint fixture must lack the optional results field.");
            var saved = JsonUtility.FromJson(versionOne, checkpoint.GetType());
            var restored = ((LegacyOpeningLeague League, DateTime Day))saved.GetType()
                .GetMethod("Restore", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(saved, null);
            var home = Object.Instantiate(prefab, canvas.transform, false);
            try
            {
                typeof(LegacyOpeningHomeView).GetMethod("Show", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(home, new object[] { restored.League, restored.Day });
                Click(Bound<Button>(home, "dateButton"));
                var button = home.transform.Find("Club Schedule/Schedule Panel/Close Schedule").GetComponent<Button>();
                var displayed = home.GetComponentsInChildren<Text>().Single(label => label.name == "date");
                Require(button.IsInteractable() && displayed.text == "22/01/2017" &&
                    restored.League.FriendlyFixtures.Select(fixture => fixture.Team2Id)
                        .SequenceEqual(league.FriendlyFixtures.Select(fixture => fixture.Team2Id)),
                    "A restored version-one checkpoint must retain its date and both original calendar opponents.");
                Click(button);
            }
            finally
            {
                home.gameObject.SetActive(false);
                Object.Destroy(home.gameObject);
            }
        }

        private static void ValidateMobaPregame(LegacyOpeningHomeView home, LegacyOpeningHomeNav nav, LegacyOpeningLeague league)
        {
            Click(Bound<Button>(nav, "button"));
            var panel = home.GetComponentInChildren<LegacyOpeningMobaOverview>();
            Require(panel != null, "The original pregame navigation item must open the upcoming match.");
            var left = Bound<ScrollRect>(panel, "player.lineup");
            var right = Bound<ScrollRect>(panel, "opponent.lineup");
            var history = Bound<ScrollRect>(panel, "pastRecords");
            var map = panel.GetComponentsInChildren<Image>().Single(image => image.sprite != null && image.sprite.name == "map2");
            string TextValue(string binding) => Bound<Text>(panel, binding).text;
            LegacyOpeningMobaLineupRow[] Rows(ScrollRect list) => list.content.GetComponentsInChildren<LegacyOpeningMobaLineupRow>();

            void ValidateLineups(LegacyOpeningLeague.PlayerFixture fixture)
            {
                foreach (var (list, teamId) in new[] { (left, fixture.Team1Id), (right, fixture.Team2Id) })
                {
                    var team = league.Teams.Single(entry => entry.Id == teamId);
                    var rows = Rows(list);
                    Require(rows.Length == 5 && rows.Select(row => Bound<TMP_Text>(row, "nickname").text)
                            .SequenceEqual(team.Members.Take(5).Select(member => member.Draft.PlayerIdentity.Nickname)) &&
                        rows.Select(row => Bound<Text>(row, "position").text).SequenceEqual(
                            new[] { "\u4E0A\u5355", "\u6253\u91CE", "\u4E2D\u5355", "\u5C04\u624B", "\u8F85\u52A9" }) &&
                        rows.All(row => Bound<Image>(Bound<LegacyRosterFaceView>(row, "face"), "head").sprite != null),
                        $"The original pregame row must display the first five actual members and portraits for {team.Name}.");
                }
            }

            var first = league.GetNextPlayerFixture(league.OpeningDate, _ => false);
            Canvas.ForceUpdateCanvases();
            ValidateLineups(first);
            var body = Bound<RectTransform>(panel, "body");
            var overviewActions = new[] { Bound<Button>(panel, "close"), Bound<Button>(panel, "overviewTab"),
                Bound<Button>(panel, "tacticsTab"), Bound<Button>(panel, "bpTab"), Bound<Button>(panel, "adjust"),
                body.Find("overview/clubicon1/club").GetComponent<Button>(),
                body.Find("overview/clubicon2/club").GetComponent<Button>() };
            Require(TextValue("date") == "22/01/2017" && TextValue("kickoff") == "AM 8:00" &&
                TextValue("format") == "BO1" && TextValue("score") == "0 : 0" &&
                TextValue("competition") == "\u53CB\u8C0A\u8D5B" && TextValue("round") == "" &&
                TextValue("player.rank") == "" && TextValue("opponent.rank") == "" &&
                TextValue("mediaContent").Contains(league.PlayerClub.Name, StringComparison.Ordinal) &&
                TextValue("mediaContent").Contains(league.Teams.Single(team => team.Id == first.Team2Id).Name, StringComparison.Ordinal) &&
                map.rectTransform.rect.width > 290 && history.content.childCount == 0,
                "The first BO1 must render both scheduled clubs, the original map and media, and no fabricated history.");
            var actions = panel.GetComponentsInChildren<Button>().Where(button => button.IsInteractable()).ToHashSet();
            var starters = Rows(left).Concat(Rows(right)).Select(row => row.GetComponent<Button>()).ToArray();
            Require(starters.Length == 10 && starters.All(button => button != null && button.isActiveAndEnabled) &&
                actions.SetEquals(overviewActions.Concat(starters)),
                "Allow only navigation, adjustments, the two club links and all ten starters before kickoff. Found " +
                string.Join(", ", actions.Select(button => button.name)));
            foreach (Transform child in panel.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                    $"Missing original pregame adapter on {child.name}.");
            foreach (string field in new[] { "date", "kickoff", "format", "gameCount" })
            {
                var label = Bound<Text>(panel, field);
                Require(label.preferredWidth <= label.rectTransform.rect.width &&
                    (label.preferredHeight <= label.rectTransform.rect.height || label.verticalOverflow == VerticalWrapMode.Overflow),
                    $"The original pregame {field} label must render in full ({label.text}).");
            }

            ValidateMobaTacticsPanel(panel, league, first);
            ValidateLineups(first);
            ValidateMobaBpPanel(panel, league, first.Team1Id);

            var second = league.GetDuePlayerFixture(new DateTime(2017, 1, 26), _ => false);
            panel.Show(league, second);
            ValidateLineups(second);
            Require(TextValue("date") == "26/01/2017" && TextValue("opponent.title") !=
                league.Teams.Single(team => team.Id == first.Team2Id).Name,
                "Opening the second friendly must refresh the existing opponent rows instead of cloning or keeping stale data.");

            var regular = league.GetDuePlayerFixture(new DateTime(2017, 2, 3), _ => false);
            panel.Show(league, regular);
            ValidateLineups(regular);
            Require(TextValue("date") == "03/02/2017" && TextValue("kickoff") == "AM 11:00" &&
                TextValue("opponent.title") == "Mad Dog" && TextValue("player.rank") == "1st" &&
                TextValue("opponent.rank") == "4th" && TextValue("phase") != "" && TextValue("round") != "",
                "The league fixture must render the original player-first pair, kickoff and opening ranks, not the friendly placeholders.");

            panel.Show(league, null);
            Require(Bound<Text>(panel, "noMatch").gameObject.activeInHierarchy && !left.gameObject.activeInHierarchy,
                "A missing next fixture must hide the previous overview instead of showing stale clubs.");
            Click(Bound<Button>(panel, "close"));
            Require(!panel.gameObject.activeSelf &&
                Bound<Image>(nav, "frame").color == new SerializedObject(nav).FindProperty("frameColor").colorValue,
                "Closing the pregame panel must restore the home navigation.");
            Click(Bound<Button>(nav, "button"));
            Require(home.GetComponentsInChildren<LegacyOpeningMobaOverview>(true).Single() == panel &&
                TextValue("date") == "22/01/2017" && left.gameObject.activeInHierarchy,
                "The original navigation must reopen a single overview on the upcoming opening match.");
            ValidateMatchDayPregame(home, panel, first, regular);
        }

        private static void ValidateMatchDayPregame(LegacyOpeningHomeView home, LegacyOpeningMobaOverview panel,
            LegacyOpeningLeague.PlayerFixture first, LegacyOpeningLeague.PlayerFixture regular)
        {
            var start = Bound<Button>(panel, "startMatch");
            var continueButton = Bound<Button>(home, "continueButton");
            var tacticsTab = Bound<Button>(panel, "tacticsTab");
            var bpTab = Bound<Button>(panel, "bpTab");
            var marker = Bound<RectTransform>(panel, "selectedTab");
            var opened = new List<LegacyOpeningMobaDraft>();

            Require(!home.TryShowMatchDay(first.Date.AddDays(-1), _ => false, opened.Add) &&
                !home.TryShowMatchDay(first.Date, match => match == first, opened.Add) &&
                !start.gameObject.activeInHierarchy && continueButton.gameObject.activeInHierarchy,
                "An upcoming or completed fixture must not gain the match-day Start action.");
            Require(home.TryShowMatchDay(first.Date.Date, _ => false, opened.Add) &&
                start.gameObject.activeInHierarchy && !continueButton.gameObject.activeInHierarchy &&
                Bound<Text>(home, "date").text == "22/01/2017",
                "A due friendly must show Start Match instead of Continue and retain its actual date before kickoff.");
            Canvas.ForceUpdateCanvases();
            Require(RendersFullLabel(start.GetComponentInChildren<Text>()), "The original Start Match label must render in full.");

            Click(bpTab);
            Click(start);
            Require(marker.anchoredPosition == ((RectTransform)tacticsTab.transform).anchoredPosition && opened.Count == 0,
                "The first Start click must open tactics even if the player already viewed BP manually.");
            Click(start);
            Require(marker.anchoredPosition == ((RectTransform)bpTab.transform).anchoredPosition && opened.Count == 0,
                "The second Start click must open the original BP settings before entering the active draft.");
            Click(start);
            Require(opened.Count == 1 && opened[0].Fixture == first && opened[0].RequiresPlayerChoice &&
                !start.gameObject.activeInHierarchy, "The third click must request a single active draft for the due friendly.");

            Require(home.TryShowMatchDay(regular.Date.Date, _ => false, opened.Add),
                "Match-day preparation must also accept the first league fixture.");
            Click(start);
            Require(marker.anchoredPosition == ((RectTransform)tacticsTab.transform).anchoredPosition && opened.Count == 1,
                "A new match-day entry must start its preparation sequence from the overview again.");
            Click(Bound<Button>(panel, "close"));
            Require(!start.gameObject.activeInHierarchy && continueButton.gameObject.activeInHierarchy && opened.Count == 1,
                "Closing match-day preparation must clear Start Match and restore Continue.");

            Require(home.TryShowMatchDay(regular.Date, _ => false, opened.Add),
                "The first league fixture must be available again after closing its pregame screen.");
            Click(start);
            Click(start);
            Click(start);
            Require(opened.Count == 2 && opened[1].Fixture == regular,
                "The first league fixture must open its own ten-starter draft.");
            var leagueDraft = opened[1];
            leagueDraft.PassRemainingTurns();
            var leagueRandom = new System.Random(1729);
            while (!leagueDraft.IsComplete)
                leagueDraft.AdvanceAutomatic(leagueRandom);
            var leagueInput = leagueDraft.CreateMatchInput(1729);
            Require(!leagueInput.Fixture.IsFriendly && leagueInput.Fixture.BestOf == 1 &&
                leagueInput.Fixture.Date.Date == new DateTime(2017, 2, 3) && leagueInput.Seed == 1729 &&
                leagueInput.Player.TeamId == regular.Team1Id && leagueInput.Opponent.TeamId == regular.Team2Id &&
                leagueInput.Player.Starters.Select(starter => starter.MemberId)
                    .SequenceEqual(leagueDraft.PlayerPicks.Select(pick => pick.Value.MemberId)) &&
                leagueInput.Opponent.Starters.Select(starter => starter.MemberId)
                    .SequenceEqual(leagueDraft.OpponentPicks.Select(pick => pick.Value.MemberId)),
                "The Feb 3 league BO1 must use its scheduled teams and their actual drafted starters.");
            ValidateOriginalMobaRandom(leagueDraft.CreateMatchInput(40102));
            LegacyMobaTraceComparison.Run(leagueInput);
            LegacyMobaMatchTickValidation.Run(leagueInput);
            LegacyMobaHeroTravelValidation.Run(leagueInput);

            ValidateActiveMobaDraft(home, start, first);
            ValidateMobaResultSettlement(home, leagueInput);
        }

        private static void ValidateOriginalMobaRandom(LegacyOpeningMobaMatchInput input)
        {
            string baselinePath = Path.Combine(Application.dataPath,
                "../Migration/OriginalBo1/Baseline/random-40102.txt");
            string[] sample = File.ReadAllLines(baselinePath);
            Require(sample.Length == 19 && sample[0] == "seed=40102" &&
                sample[1] == "Next()" && sample[10] == "NextDouble()", "The original MOBA RNG baseline is invalid.");
            var integers = input.CreateSimulationRandom();
            var fractions = input.CreateSimulationRandom();
            for (int draw = 0; draw < 8; draw++)
            {
                int expectedInteger = int.Parse(sample[2 + draw], CultureInfo.InvariantCulture);
                double expectedFraction = double.Parse(sample[11 + draw], CultureInfo.InvariantCulture);
                Require(integers.Next() == expectedInteger &&
                    BitConverter.DoubleToInt64Bits(fractions.NextDouble()) == BitConverter.DoubleToInt64Bits(expectedFraction),
                    $"MOBA simulation random draw {draw} must match the Unity 5 player.");
            }
        }

        private static void ValidateActiveMobaDraft(LegacyOpeningHomeView home, Button start,
            LegacyOpeningLeague.PlayerFixture fixture)
        {
            Require(home.TryShowMatchDay(fixture.Date, _ => false), "The due friendly must have a board destination.");
            Click(start);
            Click(start);
            Require(home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>() == null,
                "The tactics and settings steps must not instantiate the match draft.");
            Click(start);
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            Require(board != null && !start.gameObject.activeInHierarchy &&
                board.GetComponentsInChildren<LegacyOpeningMobaDraftRow>().Length == 10,
                "The third click must swap the preparation screen for the original ten-starter draft board.");
            foreach (Transform child in board.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                    $"Missing draft adapter on {child.name}.");
            Require(Bound<Image>(board, "player.bans.Array.data[0].portrait").transform.parent.gameObject.activeInHierarchy &&
                board.GetComponentsInChildren<Image>().Any(image => image.sprite != null && image.sprite.name == "BG Match"),
                "The draft must use the converted active slots and original match background.");

            var draft = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraftBoard)
                .GetField("draft", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(board);
            RequireInvalidMatchInput(draft);
            Click(Bound<Button>(board, "manual"));
            var card = board.GetComponentsInChildren<LegacyOpeningMobaDraftHero>()
                .First(entry => Bound<Button>(entry, "ban").IsInteractable());
            Canvas.ForceUpdateCanvases();
            Require(RendersFullLabel(Bound<Text>(board, "timer")) &&
                RendersFullLabel(Bound<Text>(board, "turnTip")) &&
                RendersFullLabel(Bound<Text>(board, "player.phase")) &&
                RendersFullLabel(Bound<Text>(board.GetComponentsInChildren<LegacyOpeningMobaDraftRow>()[0], "position")) &&
                RendersFullLabel(Bound<Text>(card, "levelLabel")) &&
                RendersFullLabel(Bound<Button>(card, "ban").GetComponentInChildren<Text>()),
                "The draft countdown, prompts, positions, mastery and actions must fit the converted font.");
            Click(Bound<Button>(card, "ban"));
            Require(draft.Fixture == fixture && draft.PlayerBans.Count == 1 &&
                Bound<Image>(board, "player.bans.Array.data[0].portrait").sprite != null,
                "A recommendation must update the real draft and the original blue ban slot.");
            var pass = Bound<Button>(board, "pass");
            ValidateDraftSkillGuide(board, draft, pass);
            ValidateDraftDetailedChoice(board, draft, pass);
            Click(pass);
            Require(draft.IsComplete && draft.PlayerPicks.All(pick => pick.HasValue) &&
                draft.OpponentPicks.All(pick => pick.HasValue) && !pass.IsInteractable() &&
                !home.TryShowMatchDay(fixture.Date, _ => false),
                "A finished board must not start a match or let the same fixture bypass the active draft.");
            var guideButton = board.GetComponentsInChildren<Button>().Single(button => button.name == "BtnRestraint");
            Click(guideButton);
            Click(ActiveSkillGuide(board).GetComponentsInChildren<Button>().Single(button => button.name == "Btn_Close"));
            Require(draft.IsComplete && !pass.IsInteractable(),
                "The guide must also open after the draft without re-enabling the simulator handoff.");
            var initialMatchInput = draft.CreateMatchInput(73);
            ValidateDraftHeroSwap(board, draft);
            ValidateDraftDetailedSkills(board, draft);
            ValidateMobaMatchInput(board, draft, initialMatchInput);
            var returnToClub = board.GetComponentsInChildren<Button>().Single(button => button.name == "Return To Club");
            var playerHeroes = draft.PlayerPicks.Select(pick => pick.Value.HeroId).ToArray();
            Require(RendersFullLabel(returnToClub.GetComponentInChildren<Text>()),
                "Return To Club must visibly label its completed-draft action.");
            Click(returnToClub);
            var continueButton = Bound<Button>(home, "continueButton");
            Require(!board.gameObject.activeSelf && continueButton.IsInteractable() &&
                continueButton.GetComponentInChildren<Text>().text == "返回选禁",
                "Leaving a completed draft must unlock the club and label its pending fixture.");
            var financeButton = Bound<Button>(home, "financeButton");
            Click(financeButton);
            var finance = home.transform.Find("Current Finance");
            Require(finance.gameObject.activeInHierarchy, "The parked draft must allow club finance.");
            Click(finance.GetComponentsInChildren<Button>().Single(item => item.name == "Close Finance"));
            Click(continueButton);
            Require(board.gameObject.activeInHierarchy && draft.IsComplete &&
                draft.PlayerPicks.Select(pick => pick.Value.HeroId).SequenceEqual(playerHeroes) &&
                Bound<Text>(home, "date").text == fixture.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
                "Resuming a draft must retain the exact picks and fixture day.");
        }

        private static void ValidateMobaResultSettlement(LegacyOpeningHomeView home, LegacyOpeningMobaMatchInput regular)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var board = home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>();
            var league = (LegacyOpeningLeague)typeof(LegacyOpeningMobaDraftBoard).GetField("league", flags).GetValue(board);
            var draft = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraftBoard).GetField("draft", flags).GetValue(board);
            var friendly = draft.CreateMatchInput(73);
            var player = new LegacyOpeningMobaResult.TeamTotals(12, 5, 2);
            var opponent = new LegacyOpeningMobaResult.TeamTotals(9, 3, 1);
            var clock = new LegacyMobaMatchClock(false);
            bool rejected = false;
            try
            {
                home.TryCompleteMobaMatch(friendly, clock, player, opponent);
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }
            Require(rejected && league.GetMobaResult(friendly.Fixture) == null && board.gameObject.activeSelf,
                "The club must reject a running clock and preserve the pending draft and calendar.");

            Require(!clock.BeginTick(false, true, player.Kills, opponent.Kills) &&
                !home.TryCompleteMobaMatch(regular, clock, player, opponent) &&
                home.TryCompleteMobaMatch(friendly, clock, player, opponent) &&
                !home.TryCompleteMobaMatch(friendly, clock, player, opponent),
                "The active draft must accept its own completed clock once.");
            var friendlyResult = league.GetMobaResult(friendly.Fixture);
            Require(friendlyResult.Fixture.IsFriendly && friendlyResult.WinnerTeamId == friendly.Fixture.Team1Id &&
                friendlyResult.FinishedTick == clock.TickCount && friendlyResult.Player.Kills == player.Kills &&
                friendlyResult.Opponent.Towers == opponent.Towers && friendlyResult.Player.Dragons == player.Dragons &&
                !board.gameObject.activeSelf && home.GetComponentInChildren<LegacyOpeningMobaDraftBoard>() == null &&
                Bound<Button>(home, "continueButton").IsInteractable() &&
                !home.TryShowMatchDay(friendly.Fixture.Date, _ => false) &&
                league.GetNextPlayerFixture(friendly.Fixture.Date, _ => false)?.Date.Date == new DateTime(2017, 1, 26),
                "Settling a friendly must unlock Continue, bypass the played match, and preserve the next fixture.");

            Click(Bound<Button>(home, "dateButton"));
            var schedule = home.transform.Find("Club Schedule/Schedule Panel");
            var cells = schedule.Find("Days");
            var played = cells.GetChild(friendly.Fixture.Date.Day - 1);
            var friendlyScore = played.GetComponentsInChildren<Text>().Single(label => label.name == "Text_Score");
            Require(friendlyScore.text == "1-0" && played.Find("Kickoff").GetComponent<Text>().text == "08:00 · 友谊赛" &&
                played.Find("Opponent").GetComponent<Text>().text == league.Teams.Single(team => team.Id == friendly.Fixture.Team2Id).Name,
                "The calendar must retain the played friendly and display the actual BO1 score.");
            Click(schedule.Find("Close Schedule").GetComponent<Button>());

            var original = LegacyMobaReferenceSettlement.Read(regular);
            var regularClock = original?.Clock ?? new LegacyMobaMatchClock(false);
            if (!original.HasValue)
                Require(!regularClock.BeginTick(true, false, player.Kills, opponent.Kills), "The test clock must have ended.");
            var regularBlue = original?.Blue ?? player;
            var regularRed = original?.Red ?? opponent;
            Require(league.TryRecordMobaResult(regular, regularClock, regularBlue, regularRed) &&
                !league.TryRecordMobaResult(regular, clock, player, opponent),
                "The scheduled league fixture must retain its own terminal result after a conflicting retry.");
            var checkpoint = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", flags)
                .Invoke(league, new object[] { regular.Fixture.Date });
            var checkpointType = checkpoint.GetType();
            var restoredCheckpoint = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpointType);
            var (restored, day) = ((LegacyOpeningLeague, DateTime))checkpointType.GetMethod("Restore", flags)
                .Invoke(restoredCheckpoint, null);
            var results = typeof(LegacyOpeningLeague).GetMethod("CaptureMobaResults", flags)
                .Invoke(restored, null) as IEnumerable<LegacyOpeningMobaResult>;
            var settled = results.ToArray();
            Require(day == regular.Fixture.Date.Date && settled.Length == 2 &&
                settled[0].Fixture.IsFriendly && settled[0].WinnerSide == 0 && settled[0].Seed == 73 &&
                !settled[1].Fixture.IsFriendly && settled[1].WinnerSide == regularClock.Result.Value.WinnerSide &&
                settled[1].Seed == 1729 && settled[1].FinishedTick == regularClock.TickCount &&
                settled[1].Player.Kills == regularBlue.Kills && settled[1].Opponent.Kills == regularRed.Kills &&
                settled[1].Player.Towers == regularBlue.Towers && settled[1].Opponent.Towers == regularRed.Towers &&
                settled[1].Player.Dragons == regularBlue.Dragons && settled[1].Opponent.Dragons == regularRed.Dragons &&
                settled[1].Fixture.RegularFixture?.MatchId == regular.Fixture.RegularFixture?.MatchId &&
                settled[1].Fixture.RegularFixture?.SeasonId == regular.Fixture.RegularFixture?.SeasonId &&
                settled.All(result => result.Reason == LegacyMobaMatchClock.EndReason.NexusDestroyed) &&
                restored.GetDuePlayerFixture(regular.Fixture.Date, _ => false) == null &&
                restored.GetNextPlayerFixture(regular.Fixture.Date, _ => false)?.Date > regular.Fixture.Date,
                "A save on the later match day must preserve both results, their original fixture identities and the next match.");
            if (original.HasValue)
                Debug.Log($"Original league trace settled and restored in Unity 6 at tick {regularClock.TickCount}.");
        }

        private static void RequireInvalidMatchInput(LegacyOpeningMobaDraft draft)
        {
            try
            {
                draft.CreateMatchInput(73);
            }
            catch (InvalidOperationException)
            {
                return;
            }
            Require(false, "An incomplete BO1 or stale starting lineup must not produce a match input.");
        }

        private static void ValidateMobaMatchInput(LegacyOpeningMobaDraftBoard board, LegacyOpeningMobaDraft draft,
            LegacyOpeningMobaMatchInput beforeHeroSwap)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
            var league = (LegacyOpeningLeague)typeof(LegacyOpeningMobaDraftBoard).GetField("league", flags).GetValue(board);
            var input = draft.CreateMatchInput(73);
            Require(input.Fixture.IsFriendly && input.Fixture.BestOf == 1 &&
                input.Fixture.Date.Date == new DateTime(2017, 1, 22) && input.Seed == 73 &&
                draft.CreateMatchInput(-73).Seed == -73, "The complete draft must snapshot the actual Jan 22 BO1 and preserve the explicit seed.");
            Require(input.Player.Index == 0 && input.Opponent.Index == 1 &&
                input.Player.TeamId == draft.Fixture.Team1Id && input.Opponent.TeamId == draft.Fixture.Team2Id,
                "The original blue and red indexes must refer to the scheduled clubs.");
            var blueTeam = league.Teams.Single(team => team.Id == input.Player.TeamId);
            var redTeam = league.Teams.Single(team => team.Id == input.Opponent.TeamId);
            ValidateMatchInputSide(input.Player, blueTeam, draft.PlayerPicks);
            ValidateMatchInputSide(input.Opponent, redTeam, draft.OpponentPicks);
            Require(beforeHeroSwap.Player.Starters[0].HeroId == input.Player.Starters[1].HeroId &&
                beforeHeroSwap.Player.Starters[1].HeroId == input.Player.Starters[0].HeroId,
                "An existing input must retain its own assignments while a new input reflects the exchanged champions.");

            var capture = typeof(LegacyOpeningLeague).GetMethod("CaptureCheckpoint", flags);
            var checkpoint = capture.Invoke(league, new object[] { input.Fixture.Date });
            var checkpointType = checkpoint.GetType();
            var draftField = checkpointType.GetField("draft");
            draftField.SetValue(checkpoint, typeof(LegacyOpeningMobaDraft).GetMethod("CaptureCompleted", flags).Invoke(draft, null));
            var saved = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpointType);
            var (restoredLeague, restoredDay) = ((LegacyOpeningLeague, DateTime))checkpointType.GetMethod("Restore", flags).Invoke(saved, null);
            var restoreDraft = typeof(LegacyOpeningMobaDraft).GetMethod("RestoreCompleted", flags);
            var restoredDraft = (LegacyOpeningMobaDraft)restoreDraft.Invoke(null,
                new[] { (object)restoredLeague, restoredDay, draftField.GetValue(saved) });
            var restoredInput = restoredDraft.CreateMatchInput(73);
            Require(restoredInput.Fixture.Date == input.Fixture.Date && restoredInput.Seed == input.Seed &&
                SameMatchSide(input.Player, restoredInput.Player) && SameMatchSide(input.Opponent, restoredInput.Opponent),
                "Checkpoint and completed BP JSON must restore the same starters, hero-skill selections and simulation parameters.");

            restoredLeague.ExchangeMobaStarters(0, 1);
            RequireInvalidMatchInput(restoredDraft);
            var lineup = restoredLeague.Teams.Single(team => team.Id == input.Player.TeamId);
            var attitude = LegacyOpeningMobaTactics.Instruction.TopAttitude;
            int nextAttitude = (lineup.MobaTactics.GetInstructionOption(attitude) + 1) % 3;
            lineup.MobaTactics.SetInstructionOption(attitude, nextAttitude);
            restoredLeague.SetMobaBanPickMode(LegacyOpeningMobaTactics.BanPickMode.FullAuto);
            var redraft = restoredLeague.CreateDueMobaDraft(restoredDay, _ => false);
            var random = new System.Random(73);
            while (!redraft.IsComplete)
                redraft.AdvanceAutomatic(random);
            var swappedInput = redraft.CreateMatchInput(73);
            ValidateMatchInputSide(swappedInput.Player, lineup, redraft.PlayerPicks);
            Require(swappedInput.Player.Starters[0].MemberId == input.Player.Starters[1].MemberId &&
                swappedInput.Player.Starters[1].MemberId == input.Player.Starters[0].MemberId &&
                swappedInput.Player.TeamInstructions[(int)attitude] == nextAttitude &&
                restoredInput.Player.TeamInstructions[(int)attitude] == input.Player.TeamInstructions[(int)attitude] &&
                swappedInput.Player.Starters[0].Abilities.Where((value, index) =>
                    Math.Abs(value - input.Player.Starters[1].Abilities[index] * 0.9f) > 0.0001f).Count() == 0,
                "A new draft must use the exchanged starters and apply the original 0.9 off-role multiplier and new top attitude.");
        }

        private static void ValidateMatchInputSide(LegacyOpeningMobaMatchInput.Side side,
            LegacyOpeningLeague.LeagueTeam team, IReadOnlyList<LegacyOpeningMobaDraft.Pick?> picks)
        {
            var recall = new[] { 0.6f, 0.4f, 0.2f };
            Require(side.Starters.Count == 5 && side.TeamInstructions.SequenceEqual(
                Enumerable.Range(0, 5).Select(index => team.MobaTactics.GetInstruction((LegacyOpeningMobaTactics.Instruction)index))),
                "Each side must have five starters and the original per-team instruction order.");
            for (int lane = 0; lane < 5; lane++)
            {
                var starter = side.Starters[lane];
                var pick = picks[lane].Value;
                float recallHealth = lane == 1 ? 0.5f : recall[side.TeamInstructions[lane == 0 ? 2 : lane == 2 ? 3 : 4]];
                Require(starter.MemberId == team.Members[lane].Id && starter.MemberId == pick.MemberId &&
                    (int)starter.Lane == lane && starter.HeroId == pick.HeroId && starter.SkillIndex == pick.SkillIndex &&
                    starter.SelectedSkillEffectId == pick.SkillEffectId && starter.ActiveSkillEffectId == pick.SkillEffectId &&
                    starter.Abilities.Count == team.Members[lane].Draft.Abilities.Count &&
                    starter.RecallHealthFraction == recallHealth,
                    "Each runner must come from the exact starter, lane, BP selection and configured recall attitude.");
            }
        }

        private static bool SameMatchSide(LegacyOpeningMobaMatchInput.Side left, LegacyOpeningMobaMatchInput.Side right) =>
            left.TeamId == right.TeamId && left.TeamInstructions.SequenceEqual(right.TeamInstructions) &&
            left.Starters.Zip(right.Starters, (a, b) => a.MemberId == b.MemberId && a.Lane == b.Lane && a.HeroId == b.HeroId &&
                a.SkillIndex == b.SkillIndex && a.SelectedSkillEffectId == b.SelectedSkillEffectId &&
                a.ActiveSkillEffectId == b.ActiveSkillEffectId && a.HeroSkillLevel == b.HeroSkillLevel &&
                a.RecallHealthFraction == b.RecallHealthFraction && a.Abilities.SequenceEqual(b.Abilities)).All(equal => equal);

        private static void ValidateDraftDetailedChoice(LegacyOpeningMobaDraftBoard board,
            LegacyOpeningMobaDraft draft, Button pass)
        {
            var detail = Bound<Button>(board, "detail");
            Require(detail.IsInteractable() && draft.RequiresPlayerChoice,
                "Details must enable on the player's manual turn.");
            Click(detail);
            var panel = board.transform.Find("Draft Details");
            var red = panel.Find("Details Frame/Red Details");
            var blue = panel.Find("Details Frame/Blue Details");
            var confirm = NamedButton(panel, "Confirm Selection");
            int fullCount = blue.GetComponentsInChildren<Button>().Count(button => button.name.StartsWith("Hero ", StringComparison.Ordinal));
            Require(fullCount > 6 && fullCount == red.GetComponentsInChildren<Button>()
                .Count(button => button.name.StartsWith("Hero ", StringComparison.Ordinal)) &&
                !pass.IsInteractable() && !confirm.IsInteractable(),
                "The detail overlay must expose both full hero pools and suspend controls below it.");
            var mastery = blue.Find("Mastery Filter").GetComponent<Dropdown>();
            var role = blue.Find("Role Filter").GetComponent<Dropdown>();
            Require(mastery.IsInteractable() && role.IsInteractable() && mastery.options.Count == 7 &&
                role.options.Count == 7, "Both draft filters must offer All and six direct choices.");
            mastery.value = 1;
            Require(blue.GetComponentsInChildren<Button>().Count(button => button.name.StartsWith("Hero ", StringComparison.Ordinal)) < fullCount,
                "The original exact mastery filter must narrow the active hero pool.");
            role.value = 6;
            ClickDraftMember(blue, 1);
            Require(mastery.value == 0 && role.value == 0 && blue.GetComponentsInChildren<Button>().Count(button => button.name.StartsWith("Hero ", StringComparison.Ordinal)) == fullCount,
                "Selecting a different starter must clear both filters.");
            Click(NamedButton(red, "Hero " + draft.OpponentBans[0]));
            Require(!confirm.IsInteractable(), "Already used heroes can be inspected without being selected.");
            int candidate = draft.GetHeroSuggestions(0).First(entry => entry.CanChoose).HeroId;
            Click(NamedButton(red, "Hero " + candidate));
            Require(confirm.IsInteractable() && draft.PlayerBans.Count == 1,
                "Selecting an available opponent-pool hero must wait for confirmation.");
            var target = panel.Find("Details Frame/Target Hero").GetComponent<Image>();
            var pending = target.sprite;
            Click(NamedButton(blue, "Inspect Ban 1"));
            Require(confirm.IsInteractable() && blue.Find("Inspect Ban 1/select").gameObject.activeSelf &&
                target.gameObject.activeInHierarchy && pending != null && target.sprite == pending && draft.PlayerBans.Count == 1,
                "Inspecting our ban must highlight its slot without changing or committing the pending hero.");
            Click(NamedButton(panel, "Close Details"));
            Require(!panel.gameObject.activeSelf && draft.PlayerBans.Count == 1 && pass.IsInteractable(),
                "Closing details must discard the unconfirmed hero.");

            var random = new System.Random(42);
            var begin = typeof(LegacyOpeningMobaDraftBoard).GetMethod("BeginTurn", BindingFlags.Instance | BindingFlags.NonPublic);
            while (draft.CurrentTurn is { StarterPosition: null })
            {
                if (!draft.RequiresPlayerChoice)
                {
                    draft.AdvanceAutomatic(random);
                    begin.Invoke(board, null);
                    continue;
                }
                int ban = draft.GetHeroSuggestions(0).First(entry => entry.CanChoose).HeroId;
                Click(detail);
                Require(!confirm.IsInteractable() && !target.gameObject.activeSelf,
                    "Each reopened ban detail must start without a pending selection.");
                Click(NamedButton(red, "Hero " + ban));
                Click(confirm);
                Require(draft.PlayerBans.Last() == ban && !panel.gameObject.activeSelf && !detail.IsInteractable(),
                    "Confirming details must commit the chosen ban and close the manual-only overlay on the red turn.");
            }
            Require(draft.CurrentTurn?.StarterPosition == 0 && draft.RequiresPlayerChoice,
                "The completed ban phase must reach the first manual hero pick.");
            int pick = draft.GetHeroSuggestions(0).First(entry => entry.CanChoose).HeroId;
            Click(detail);
            Click(NamedButton(blue, "Hero " + pick));
            Require(draft.PlayerPicks[0] == null, "Selecting a hero in pick details must not commit before confirmation.");
            Click(confirm);
            Require(draft.PlayerPicks[0]?.HeroId == pick && !panel.gameObject.activeSelf,
                "Confirming pick details must place the exact selected hero on the current starter.");
        }

        private static void ValidateDraftDetailedSkills(LegacyOpeningMobaDraftBoard board, LegacyOpeningMobaDraft draft)
        {
            Click(Bound<Button>(board, "detail"));
            var panel = board.transform.Find("Draft Details");
            var blue = panel.Find("Details Frame/Blue Details");
            var red = panel.Find("Details Frame/Red Details");
            int lane = Enumerable.Range(0, 5).First(position => draft.GetPlayerSkillSuggestions(position).Count > 0);
            ClickDraftMember(blue, lane);
            var skill = NamedButton(blue, "Hero Skill 1");
            var choices = draft.GetPlayerSkillSuggestions(lane).Select(option => option.Index).OrderBy(index => index).ToArray();
            Require(skill.IsInteractable(), "Finished details must enable applicable skills on the selected blue hero.");
            Click(skill);
            Require(draft.PlayerPicks[lane].Value.SkillIndex == choices[0],
                "Choosing a listed skill must immediately update the real finished draft.");
            ClickDraftMember(red, lane);
            Require(red.GetComponentsInChildren<Button>().Where(button => button.name.StartsWith("Hero Skill ", StringComparison.Ordinal))
                .All(button => !button.IsInteractable()), "Opponent skills in finished details are read-only.");
            Click(NamedButton(panel, "Confirm Selection"));
            Require(!panel.gameObject.activeSelf && draft.IsComplete,
                "Confirming finished skills must return to the same completed draft.");
        }

        private static void ClickDraftMember(Transform side, int lane)
        {
            Click(NamedButton(side, "Member List"));
            Click(side.parent.parent.Find("Member List Layer/AllPanel/Starter " + (lane + 1)).GetComponent<Button>());
        }

        private static Button NamedButton(Transform panel, string button) =>
            panel.GetComponentsInChildren<Button>().Single(control => control.name == button);

        private static void ValidateDraftHeroSwap(LegacyOpeningMobaDraftBoard board, LegacyOpeningMobaDraft draft)
        {
            var content = Bound<RectTransform>(board, "player.content");
            var portraits = content.GetComponentsInChildren<LegacyOpeningMobaDraftRow>()
                .Select(row => Bound<Image>(Bound<LegacyOpeningMobaDraftHero>(row, "hero"), "portrait")).ToArray();
            Canvas.ForceUpdateCanvases();
            Require(portraits.Length == 5 && portraits.All(portrait => portrait.raycastTarget) &&
                RendersFullLabel(Bound<Text>(board, "turnTip")), "All five blue picks must expose a usable swap hint and drag target.");
            var source = portraits[0];
            var target = portraits[1];
            Require(ExecuteEvents.GetEventHandler<IBeginDragHandler>(source.gameObject) == source.gameObject,
                "The active portrait must own the drag event.");

            var before = draft.PlayerPicks.Select(pick => pick.Value).ToArray();
            var opponents = draft.OpponentPicks.Select(pick => pick.Value).ToArray();
            var pointer = new PointerEventData(EventSystem.current)
            {
                button = PointerEventData.InputButton.Left,
                position = RectTransformUtility.WorldToScreenPoint(null, source.rectTransform.position)
            };
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.beginDragHandler);
            pointer.position = new Vector2(-1000, -1000);
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.endDragHandler);
            Require(draft.PlayerPicks.Select(pick => pick.Value).SequenceEqual(before),
                "Dropping away from a blue portrait must leave all heroes unchanged.");

            var sourceSprite = source.sprite;
            var targetSprite = target.sprite;
            pointer.position = RectTransformUtility.WorldToScreenPoint(null, source.rectTransform.position);
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.beginDragHandler);
            pointer.position = RectTransformUtility.WorldToScreenPoint(null, target.rectTransform.position);
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(source.gameObject, pointer, ExecuteEvents.endDragHandler);
            Require(draft.PlayerPicks[0].Value.HeroId == before[1].HeroId &&
                draft.PlayerPicks[1].Value.HeroId == before[0].HeroId &&
                draft.PlayerPicks.Select(pick => pick.Value.MemberId).SequenceEqual(before.Select(pick => pick.MemberId)) &&
                draft.OpponentPicks.Select(pick => pick.Value).SequenceEqual(opponents) &&
                source.sprite == targetSprite && target.sprite == sourceSprite,
                "The drag must only exchange the selected blue heroes and redraw their portraits.");
            foreach (int position in new[] { 0, 1 })
            {
                var best = draft.GetPlayerSkillSuggestions(position).FirstOrDefault();
                Require(draft.PlayerPicks[position].Value.SkillIndex == best.Index &&
                    draft.PlayerPicks[position].Value.SkillEffectId == best.Skill.EffectId,
                    "The exchange must auto-select the highest applicable skill for both starters.");
            }

            var flags = BindingFlags.Static | BindingFlags.Instance | BindingFlags.NonPublic;
            var snapshot = typeof(LegacyOpeningMobaDraft).GetMethod("CaptureCompleted", flags).Invoke(draft, null);
            var league = typeof(LegacyOpeningMobaDraftBoard).GetField("league", flags).GetValue(board);
            var restored = (LegacyOpeningMobaDraft)typeof(LegacyOpeningMobaDraft).GetMethod("RestoreCompleted", flags)
                .Invoke(null, new[] { league, draft.Fixture.Date, snapshot });
            Require(restored.PlayerPicks.SequenceEqual(draft.PlayerPicks),
                "A restored completed draft must retain exchanged heroes and their replacement skills.");
        }

        private static Transform ActiveSkillGuide(LegacyOpeningMobaDraftBoard board) =>
            board.GetComponentsInChildren<LegacyOpeningMobaSkillGuide>().Single().transform;

        private static void ValidateDraftSkillGuide(LegacyOpeningMobaDraftBoard board, LegacyOpeningMobaDraft draft, Button pass)
        {
            var help = board.GetComponentsInChildren<Button>().Single(button => button.name == "BtnRestraint");
            Require(help.IsInteractable(), "The live board must enable its original skill-restraint guide button.");
            Click(help);
            var guide = ActiveSkillGuide(board);
            var close = guide.GetComponentsInChildren<Button>().Single(button => button.name == "Btn_Close");
            Require(!pass.IsInteractable() && !help.IsInteractable() && close.IsInteractable(),
                "The skill guide must own input while the draft is behind it.");
            Require(guide.GetComponentsInChildren<ScrollRect>().Length == 4 &&
                guide.GetComponentsInChildren<Text>().Any(title => title.text == "技巧克制说明" && RendersFullLabel(title)),
                "The guide must use the original header and all four scrollable explanations.");
            foreach (Transform child in guide.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                    $"Missing skill guide adapter on {child.name}.");
            var support = guide.GetComponentsInChildren<TextMeshProUGUI>().Single(label => label.name == "SupportText");
            support.ForceMeshUpdate();
            var icons = support.textInfo.characterInfo.Take(support.textInfo.characterCount)
                .Where(character => character.elementType == TMP_TextElementType.Sprite)
                .Select(character => ((TMP_SpriteCharacter)character.textElement).name);
            Require(icons.Distinct().OrderBy(name => name).SequenceEqual(new[] { "Dart", "MeleeAttack", "RemotePoke" }),
                "The support explanation must render the three original inline counter icons.");
            var examples = Enumerable.Range(1, 3).Select(i =>
                guide.GetComponentsInChildren<Transform>().Single(child => child.name == $"Hero{i}"));
            Require(examples.Select(hero => hero.GetComponentsInChildren<Image>().Single(image => image.name == "Icon").sprite.name)
                .SequenceEqual(new[] { "champion017", "champion023", "champion014" }),
                "The guide must show the first three configured heroes in ascending ID order.");

            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(LegacyOpeningMobaDraftBoard).GetField("timeRemaining", flags).SetValue(board, 0f);
            typeof(LegacyOpeningMobaDraftBoard).GetMethod("Update", flags).Invoke(board, null);
            Require(draft.OpponentBans.Count == 1 && draft.PlayerBans.Count == 1 && draft.RequiresPlayerChoice &&
                ActiveSkillGuide(board) == guide, "The opponent's timed ban must advance without closing the guide.");
            Click(close);
            Require(!guide.gameObject.activeInHierarchy && pass.IsInteractable() && help.IsInteractable() &&
                draft.PlayerBans.Count == 1 && draft.OpponentBans.Count == 1,
                "Closing the guide must return input to the same draft without changing its bans.");
        }

        private static void ValidateMobaTacticsPanel(LegacyOpeningMobaOverview panel, LegacyOpeningLeague league,
            LegacyOpeningLeague.PlayerFixture fixture)
        {
            Click(Bound<Button>(panel, "adjust"));
            var tactics = panel.GetComponentInChildren<LegacyOpeningMobaTacticsPanel>();
            Require(tactics != null && !Bound<RectTransform>(panel, "body").gameObject.activeInHierarchy,
                "Adjust must select the original Tactics tab, not start a match or keep the overview visible.");
            foreach (Transform child in tactics.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                    $"Missing original tactics adapter on {child.name}.");
            var team = league.Teams.Single(entry => entry.Id == fixture.Team1Id);
            var rows = Bound<ScrollRect>(tactics, "lineup").content.GetComponentsInChildren<LegacyOpeningMobaTacticsRow>();
            string Nickname(LegacyOpeningMobaTacticsRow row) =>
                Bound<Text>(Bound<LegacyRosterCard>(row, "card"), "displayName").text;
            Require(rows.Length == 5 && rows.Select(Nickname).SequenceEqual(
                    team.Members.Select(member => member.Draft.PlayerIdentity.Nickname)) &&
                rows.All(row => row.GetComponentsInChildren<Image>().Any(image => image.sprite != null && image.sprite.name == "face_7")),
                "The tactics list must show the actual first five and their opening calm icon.");
            Canvas.ForceUpdateCanvases();
            var firstCard = Bound<LegacyRosterCard>(rows[0], "card");
            Require(RendersFullLabel(Bound<Text>(firstCard, "age")) &&
                RendersFullLabel(Bound<Text>(firstCard, "positions.Array.data[0]")),
                "The tactics age and position tag must not disappear with the migration font.");

            var dropdowns = new SerializedObject(tactics).FindProperty("instructions");
            Dropdown DropdownAt(int i) => (Dropdown)dropdowns.GetArrayElementAtIndex(i).objectReferenceValue;
            var mid = DropdownAt(1);
            Require(DropdownAt(0).options.Count == 5 && mid.options.Count == 4 && mid.value == 2 &&
                mid.options[0].text == "\u6E38\u8D70\u4E0A\u8DEF" && Enumerable.Range(2, 3).All(i => DropdownAt(i).options.Count == 3),
                "The original instructions must populate from the active template, with no mid-lane gank option for mid.");
            mid.value = 0;
            var description = (Text)new SerializedObject(tactics).FindProperty("descriptions").GetArrayElementAtIndex(1).objectReferenceValue;
            Require(team.MobaTactics.GetInstruction(LegacyOpeningMobaTactics.Instruction.MidGank) == 1 &&
                description.text == "\u5C06\u66F4\u591A\u5C1D\u8BD5\u6E38\u8D70\u654C\u65B9\u4E0A\u8DEF",
                "A dropdown change must update the original description and the actual match instruction.");

            Click(Bound<Button>(rows[0], "change"));
            var menu = Bound<RectTransform>(tactics, "swapMenu");
            Require(menu.gameObject.activeInHierarchy && menu.childCount == 5,
                "The position selector must show the five actual swap candidates.");
            Click(menu.GetChild(1).GetComponent<Button>());
            var reordered = league.Teams.Single(entry => entry.Id == fixture.Team1Id);
            Require(!menu.gameObject.activeSelf && reordered.Members[0] == team.Members[1] &&
                Nickname(rows[0]) == team.Members[1].Draft.PlayerIdentity.Nickname &&
                Bound<GameObject>(tactics, "wrongPositionWarning").activeInHierarchy,
                "A selection must swap actual starters, update their row names, and flag off-role positions.");

            Click(Bound<Button>(panel, "overviewTab"));
            var overviewRows = Bound<ScrollRect>(panel, "player.lineup").content.GetComponentsInChildren<LegacyOpeningMobaLineupRow>();
            Require(!tactics.gameObject.activeSelf && Bound<TMP_Text>(overviewRows[0], "nickname").text == Nickname(rows[0]),
                "The overview tab must read the swapped first five rather than the old lineup.");
            Click(Bound<Button>(panel, "tacticsTab"));
            Require(panel.GetComponentsInChildren<LegacyOpeningMobaTacticsPanel>(true).Single() == tactics && mid.value == 0,
                "Returning to Tactics must reuse the panel and keep the edited dropdown state.");
            Click(Bound<Button>(rows[0], "change"));
            Click(menu.GetChild(1).GetComponent<Button>());
            Require(!Bound<GameObject>(tactics, "wrongPositionWarning").activeSelf,
                "Returning both players to their original positions must clear the warning.");
            Click(Bound<Button>(panel, "overviewTab"));
        }

        private static void ValidateMobaBpPanel(LegacyOpeningMobaOverview panel, LegacyOpeningLeague league, int teamId)
        {
            var tab = Bound<Button>(panel, "bpTab");
            Click(tab);
            var settings = panel.GetComponentInChildren<LegacyOpeningMobaBpPanel>();
            Require(settings != null && !Bound<RectTransform>(panel, "body").gameObject.activeSelf &&
                Bound<RectTransform>(panel, "selectedTab").anchoredPosition == ((RectTransform)tab.transform).anchoredPosition,
                "The original third pregame tab must show BP settings instead of the overview and move the tab marker.");
            foreach (Transform child in settings.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                    $"Missing original BP settings adapter on {child.name}.");
            var mask = Bound<GameObject>(settings, "mask");
            var hint = Bound<Text>(settings, "hint");
            var banEdit = settings.GetComponentsInChildren<Button>().Single(button => button.name == "BanOrder");
            var overviewTab = Bound<Button>(panel, "overviewTab");
            var canvas = panel.GetComponentInParent<Canvas>().rootCanvas;
            Toggle ModeToggle(int index) => Bound<Toggle>(settings, $"modes.Array.data[{index}].toggle");
            Canvas.ForceUpdateCanvases();
            Require(Enumerable.Range(0, 3).All(index => RendersFullLabel(ModeToggle(index).GetComponentInChildren<Text>())),
                "All three BP mode labels must be readable, not just the checkboxes.");
            Require(ModeToggle(0).isOn && mask.activeInHierarchy && !banEdit.IsInteractable() &&
                hint.text.StartsWith("\u624B\u52A8", StringComparison.Ordinal),
                "Club BP must default to manual and leave preferences masked.");
            Click(ModeToggle(1));
            Require(league.MobaBanPickMode == LegacyOpeningMobaTactics.BanPickMode.FullAuto &&
                mask.activeInHierarchy && !banEdit.IsInteractable() && !ModeToggle(0).isOn &&
                hint.text.StartsWith("\u5168\u81EA\u52A8", StringComparison.Ordinal),
                "Full Auto must update the match mode but keep preferences masked.");
            Click(ModeToggle(2));
            Require(league.MobaBanPickMode == LegacyOpeningMobaTactics.BanPickMode.CustomAuto &&
                !mask.activeSelf && banEdit.IsInteractable() && !ModeToggle(1).isOn &&
                hint.text.StartsWith("\u81EA\u5B9A\u4E49\u81EA\u52A8", StringComparison.Ordinal) &&
                hint.preferredWidth <= hint.rectTransform.rect.width,
                "Custom Auto must reveal preferences and fit the original mode hint.");

            var team = league.Teams.Single(entry => entry.Id == teamId);
            var content = Bound<ScrollRect>(settings, "lineup").content;
            var rows = content.GetComponentsInChildren<LegacyOpeningMobaBpRow>();
            Button PickEdit(int index) => rows[index].GetComponentsInChildren<Button>().Single(button => button.name == "PickOrder");
            string Nickname(LegacyOpeningMobaBpRow row) => Bound<Text>(row, "nickname").text;
            Require(rows.Length == 5 && rows.Select(Nickname).SequenceEqual(
                team.Members.Select(member => member.Draft.PlayerIdentity.Nickname)) &&
                rows.All(row => RendersFullLabel(Bound<Text>(row, "positions.Array.data[0]"))),
                "The BP preferences must show the current first five with readable role labels in starter order.");
            Require(Bound<Image>(settings, "bans.Array.data[0].portrait").sprite.name == "champion017" &&
                Bound<GameObject>(settings, "bans.Array.data[5].filled").activeInHierarchy,
                "The initial ban preferences must display the original first and sixth portraits.");
            var originalBans = team.MobaTactics.CreateBanDraft();
            Click(banEdit);
            var ban = canvas.GetComponentInChildren<LegacyOpeningMobaBanSelector>();
            Require(ban != null && !overviewTab.IsInteractable() && !ModeToggle(0).IsInteractable() &&
                !PickEdit(0).IsInteractable(), "The original ban priority button must open a modal and lock the pregame controls.");
            Click(Bound<Button>(ban, "slots.Array.data[0].remove"));
            ban.Cancel();
            Require(team.MobaTactics.CreateBanDraft().SequenceEqual(originalBans) && overviewTab.IsInteractable(),
                "Canceling the pregame Ban selector must leave the saved summary unchanged and restore navigation.");
            Click(banEdit);
            Click(Bound<Button>(ban, "slots.Array.data[0].remove"));
            Click(Bound<Button>(ban, "confirm"));
            Require(Bound<GameObject>(settings, "bans.Array.data[0].empty").activeInHierarchy &&
                !Bound<GameObject>(settings, "bans.Array.data[0].filled").activeSelf &&
                Bound<GameObject>(settings, "bans.Array.data[1].filled").activeInHierarchy,
                "A cleared ban must show its numbered empty slot without moving later portraits.");
            Click(Bound<GameObject>(settings, "bans.Array.data[0].empty").GetComponent<Button>());
            Require(ban.gameObject.activeInHierarchy, "The empty ban slot must reopen the Ban selector.");
            panel.gameObject.SetActive(false);
            Require(!ban.gameObject.activeSelf && !ban.transform.parent.gameObject.activeSelf,
                "Hiding pregame must dismiss its root-canvas modal.");
            panel.gameObject.SetActive(true);
            Require(overviewTab.IsInteractable() && banEdit.IsInteractable(),
                "Returning to pregame must not retain the dismissed modal's input lock.");
            team.MobaTactics.ApplyBanDraft(originalBans);
            var oldFirstPick = Bound<Image>(rows[0], "picks.Array.data[0].portrait").sprite;
            Require(oldFirstPick != null && Bound<GameObject>(rows[0], "picks.Array.data[5].filled").activeSelf ==
                (team.MobaTactics.GetPickPreferences(0)[5] != 0),
                "The BP summary must display each starter's inherited preferences and original empty slots.");
            league.ExchangeMobaStarters(0, 1);
            Click(overviewTab);
            Click(tab);
            Require(content.GetComponentsInChildren<LegacyOpeningMobaBpRow>().SequenceEqual(rows) &&
                Nickname(rows[1]) == team.Members[0].Draft.PlayerIdentity.Nickname &&
                Bound<Image>(rows[1], "picks.Array.data[0].portrait").sprite == oldFirstPick &&
                league.MobaBanPickMode == LegacyOpeningMobaTactics.BanPickMode.CustomAuto,
                "Refreshing BP settings must reuse rows and follow the edited starter and preference order.");
            var picks = team.MobaTactics.GetPickPreferences(1).ToArray();
            var otherPicks = team.MobaTactics.GetPickPreferences(0).ToArray();
            Click(PickEdit(1));
            var pick = canvas.GetComponentInChildren<LegacyOpeningMobaPickSelector>();
            Require(pick != null && Bound<Image>(pick, "slots.Array.data[0].portrait").sprite == oldFirstPick &&
                !overviewTab.IsInteractable(), "The swapped row must open its own starter's live Pick preferences as a modal.");
            Click(Bound<Button>(pick, "slots.Array.data[0].remove"));
            Click(Bound<Button>(pick, "close"));
            Require(team.MobaTactics.GetPickPreferences(1).Where(id => id != 0).SequenceEqual(picks.Skip(1).Where(id => id != 0)) &&
                team.MobaTactics.GetPickPreferences(0).SequenceEqual(otherPicks) &&
                Bound<Image>(rows[1], "picks.Array.data[0].portrait").sprite == Bound<Image>(pick, "slots.Array.data[0].portrait").sprite,
                "Returning from Pick must refresh the edited row without changing a teammate.");
            for (int i = 0; i < picks.Length; i++)
                team.MobaTactics.RemovePick(1, 0);
            for (int i = 0; i < picks.Length; i++)
                if (picks[i] != 0)
                    team.MobaTactics.ReplacePick(1, i, picks[i]);
            league.ExchangeMobaStarters(0, 1);
            ValidateMobaBanSelector(panel.transform, league, team.MobaTactics);
            ValidateMobaPickSelector(panel.transform, league, team);
            Click(ModeToggle(0));
            Require(!banEdit.IsInteractable() && !PickEdit(0).IsInteractable(), "Manual mode must relock both edit routes.");
            Click(overviewTab);
            Require(!settings.gameObject.activeSelf && overviewTab.IsInteractable(),
                "Returning to the overview must hide settings and leave no modal input lock.");
        }

        private static void ValidateMobaBanSelector(Transform parent, LegacyOpeningLeague league, LegacyOpeningMobaTactics tactics)
        {
            var prefab = Resources.Load<LegacyOpeningMobaBanSelector>("UI/Club/moba_ban_preferences");
            Require(prefab != null, "The original ban selector is missing.");
            var selector = Object.Instantiate(prefab, parent, false);
            foreach (Transform child in selector.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                    $"Missing original ban selector adapter on {child.name}.");
            selector.Show(league);
            Canvas.ForceUpdateCanvases();

            var grid = Bound<ScrollRect>(selector, "grid");
            LegacyOpeningMobaBanCard[] Cards() => grid.content.GetComponentsInChildren<LegacyOpeningMobaBanCard>();
            Image Portrait(LegacyOpeningMobaBanCard card) => Bound<Image>(card, "portrait");
            T Slot<T>(int index, string field) where T : Object => Bound<T>(selector, $"slots.Array.data[{index}].{field}");
            Toggle Filter(int index) => Bound<Toggle>(selector, $"filters.Array.data[{index}].toggle");
            var cards = Cards();
            Require(cards.Length == 30 && cards.GroupBy(card => card.transform.parent).Select(row => row.Count())
                .SequenceEqual(new[] { 10, 10, 10 }) &&
                cards.Select(Portrait).All(image => image.sprite != null) &&
                cards.Select(card => Portrait(card).sprite).Distinct().Count() == 30,
                "The full ban catalog must show 30 distinct source portraits in three ten-hero rows.");
            Require(Portrait(cards[0]).sprite.name == "champion017" &&
                ((Color32)Portrait(cards[0]).color).a == 30 && !Portrait(cards[0]).raycastTarget &&
                Bound<GameObject>(cards[0], "highlight").activeInHierarchy &&
                Enumerable.Range(0, 6).All(index => Slot<Button>(index, "remove").isActiveAndEnabled),
                "The original six preferences must be filled, and the first catalog hero selected but not draggable.");

            var detail = Bound<LegacyOpeningMobaHeroDetail>(selector, "detail");
            Text TextEntry(string field, int i) => Bound<Text>(detail, $"{field}.Array.data[{i}]");
            Image Related(string field, int i) => Bound<Image>(detail, $"{field}.Array.data[{i}].portrait");
            Text RelatedLabel(string field, int i) => Bound<Text>(detail, $"{field}.Array.data[{i}].label");
            Require(Bound<Text>(detail, "heroName").text == "\u514B\u91CC\u592B" &&
                Bound<RectTransform>(detail, "defense").localScale.x == 0.6f &&
                Bound<RectTransform>(detail, "offense").localScale.x == 0.8f &&
                Bound<RectTransform>(detail, "difficulty").localScale.x == 1f &&
                TextEntry("roles", 0).text == "\u6218\u58EB" && TextEntry("roles", 1).isActiveAndEnabled &&
                !TextEntry("roles", 2).isActiveAndEnabled && TextEntry("strongTerms", 0).text == "\u4E2D\u671F" &&
                Bound<Text>(detail, "equipment").text == "\u4E2D" && Related("partners", 0).sprite.name == "champion029" &&
                RelatedLabel("partners", 0).text == Bound<Text>(cards[24], "heroName").text &&
                !Related("counters", 0).isActiveAndEnabled &&
                Enumerable.Range(0, 3).Select(i => Related("counteredBy", i).sprite.name)
                    .SequenceEqual(new[] { "champion022", "champion010", "champion002" }),
                "The first hero must show original ratings, localized role and phase, partner and the first three reverse counters.");

            int[] roleCounts = { 30, 10, 11, 10, 8, 9, 9 };
            for (int i = 1; i < roleCounts.Length; i++)
            {
                Click(Filter(i));
                Require(Filter(i).isOn && !Filter(i - 1).isOn && Cards().Length == roleCounts[i] &&
                    RendersFullLabel(Filter(i).GetComponentInChildren<Text>()),
                    $"Ban role filter {i} must render its original label and list only matching heroes.");
            }
            Click(Filter(0));
            Require(Cards().SequenceEqual(cards), "Returning to All must restore the complete original grid.");

            void Drop(LegacyOpeningMobaBanCard card, int index, float offset)
            {
                var area = Slot<RectTransform>(index, "area");
                var data = new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Left,
                    pointerPressRaycast = new RaycastResult { gameObject = Portrait(card).gameObject },
                    position = RectTransformUtility.WorldToScreenPoint(null, area.position) + Vector2.down * offset
                };
                ExecuteEvents.Execute(card.gameObject, data, ExecuteEvents.beginDragHandler);
                ExecuteEvents.Execute(card.gameObject, data, ExecuteEvents.endDragHandler);
            }

            var original = tactics.CreateBanDraft();
            Click(Slot<Button>(0, "remove"));
            Require(!Slot<Button>(0, "remove").gameObject.activeSelf && Slot<Button>(1, "remove").isActiveAndEnabled &&
                Portrait(cards[0]).raycastTarget && tactics.CreateBanDraft().SequenceEqual(original),
                "Removing a draft ban must keep its hole, re-enable the portrait and not persist.");
            Click(Bound<Button>(cards[1], "button"));
            Require(Related("counters", 0).sprite.name == "champion020" &&
                RelatedLabel("counters", 0).text == Bound<Text>(cards[18], "heroName").text &&
                Bound<Text>(detail, "heroName").text != "\u514B\u91CC\u592B",
                "Selecting a different catalog card must change the detail and show its real counter portraits.");
            Drop(cards[1], 0, 51f);
            Drop(cards[5], 0, 0f);
            Require(!Slot<Button>(0, "remove").gameObject.activeSelf,
                "A drop 51 screen pixels from a slot or a duplicate ban must not fill it.");
            Drop(cards[1], 0, 50f);
            Drop(cards[2], 1, 0f);
            Require(Slot<Image>(0, "portrait").sprite.name == "champion023" &&
                Slot<Image>(1, "portrait").sprite.name == "champion014" && tactics.CreateBanDraft().SequenceEqual(original),
                "A drop exactly 50 screen pixels away must fill the draft hole; an occupied slot must be replaced only in the draft.");
            selector.Cancel();
            selector.Show(league);
            Require(Slot<Image>(0, "portrait").sprite.name == "champion017" &&
                Slot<Image>(1, "portrait").sprite != Portrait(cards[2]).sprite,
                "Reopening after Cancel must reconstruct the draft from stored preferences.");
            Click(Slot<Button>(0, "remove"));
            Drop(cards[1], 1, 0f);
            Click(Bound<Button>(selector, "confirm"));
            Require(!selector.gameObject.activeSelf && tactics.CreateBanDraft().SequenceEqual(new[] { 0, 2, 12, 16, 21, 26 }),
                "Confirm must persist the ordered draft, including a zero hole, and close the modal.");
            tactics.ApplyBanDraft(original);
            Object.Destroy(selector.gameObject);
        }

        private static void ValidateMobaPickSelector(Transform parent, LegacyOpeningLeague league, LegacyOpeningLeague.LeagueTeam team)
        {
            var prefab = Resources.Load<LegacyOpeningMobaPickSelector>("UI/Club/moba_pick_preferences");
            Require(prefab != null, "The original Pick selector prefab is missing.");
            var selector = Object.Instantiate(prefab, parent, false);
            foreach (Transform child in selector.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                    $"Missing original Pick selector adapter on {child.name}.");
            selector.Show(league, 0);
            Canvas.ForceUpdateCanvases();

            var tactics = team.MobaTactics;
            var original = tactics.GetPickPreferences(0).ToArray();
            var other = tactics.GetPickPreferences(1).ToArray();
            var grid = Bound<ScrollRect>(selector, "grid").content;
            LegacyOpeningMobaPickCard[] Cards() => grid.GetComponentsInChildren<LegacyOpeningMobaPickCard>();
            Image Portrait(LegacyOpeningMobaPickCard card) => Bound<Image>(card, "portrait");
            Text Level(LegacyOpeningMobaPickCard card) => Bound<Text>(card, "levelLabel");
            T Slot<T>(int index, string field) where T : Object => Bound<T>(selector, $"slots.Array.data[{index}].{field}");
            Toggle Filter(string field, int index) => Bound<Toggle>(selector, $"{field}Filters.Array.data[{index}]");
            var cards = Cards();
            Require(cards.Length == 30 && Portrait(cards[0]).sprite.name == "champion017" &&
                Portrait(cards[1]).sprite.name == "champion023" && cards.All(card => RendersFullLabel(Level(card))) &&
                cards.GroupBy(card => card.transform.parent).Select(row => row.Count()).SequenceEqual(new[] { 10, 10, 10 }),
                "The full Pick pool must show all 30 heroes in configuration order with readable mastery labels.");
            Require(original.Length == 9 && Enumerable.Range(0, 9).All(i => Slot<GameObject>(i, "empty").activeSelf == (original[i] == 0)),
                "All nine actual ordered preferences and their empty markers must be represented.");
            var detail = Bound<LegacyOpeningMobaHeroDetail>(selector, "detail");
            Require(Enumerable.Range(0, 3).All(i => RendersFullLabel(Bound<Text>(detail, $"counteredBy.Array.data[{i}].label"))),
                "The full names of all three reverse counters must fit before the skills header.");

            var development = team.Members[0].Draft.Development;
            var detailContent = Bound<ScrollRect>(selector, "detailScroll").content;
            (int Id, string OtherRole)[] anchors = { (1, "Master"), (3, "Assassin"), (5, "Tank"), (7, "Shooter"), (9, "Support") };
            var sample = anchors
                .Select(anchor => (anchor.Id, Skills: development.Skills.Where(skill => skill.HeroId == anchor.Id ||
                    skill.HeroId == 0 && (skill.Character == "Fighters" || skill.Character == anchor.OtherRole)).ToArray()))
                .First(anchor => anchor.Skills.Length > 0);
            var sampleCard = cards[sample.Id - 1];
            Click(Bound<Button>(sampleCard, "button"));
            var skillCards = detailContent.GetComponentsInChildren<LegacyOpeningMobaPickSkill>();
            Require(skillCards.Length == sample.Skills.Length &&
                skillCards.Select(card => Bound<Image>(card, "targetIcon").sprite.name).SequenceEqual(
                    sample.Skills.Select(skill => skill.HeroId == 0 ?
                        $"icon_character_{skill.Character}" : Portrait(sampleCard).sprite.name)) &&
                skillCards.All(card => Bound<Image>(card, "typeIcon").sprite != null && RendersFullLabel(Bound<Text>(card, "skillName"))),
                $"Hero {sample.Id} must show the starter's {sample.Skills.Length} applicable skills in member order: " +
                string.Join(", ", skillCards.Select(card =>
                    $"{Bound<Image>(card, "targetIcon").sprite.name}/{Bound<Text>(card, "skillName").text}/{RendersFullLabel(Bound<Text>(card, "skillName"))}")));
            var relations = Bound<RectTransform>(selector, "relations.panel");
            Click(Bound<Button>(selector, "relations.toggle"));
            Require(relations.rect.height == 36f && Bound<RectTransform>(selector, "skills.panel").anchoredPosition.y > -400f,
                "Collapsing the original relationship panel must move the skills up in the detail scroll.");

            const string novice = "\u8DEF\u4EBA";
            int novices = cards.Count(card => Level(card).text == novice);
            Click(Filter("level", 6));
            Require(novices > 0 && novices < 30 && Cards().Length == novices && Cards().All(card => Level(card).text == novice),
                "Level zero heroes must remain in the pool and be selectable with the original level-zero filter.");
            Click(Filter("role", 4));
            Require(Cards().Length <= novices && Cards().All(card => Level(card).text == novice),
                "Role and level filters must intersect without resetting each other.");
            Click(Filter("level", 0));
            Require(Cards().Length == 8 && Filter("role", 4).isOn, "The original Tank filter must show all eight Tank heroes.");
            Click(Filter("role", 0));

            void Drop(int hero, int slot)
            {
                var card = Cards()[hero - 1];
                var data = new PointerEventData(EventSystem.current)
                {
                    button = PointerEventData.InputButton.Left,
                    pointerPressRaycast = new RaycastResult { gameObject = Portrait(card).gameObject },
                    position = RectTransformUtility.WorldToScreenPoint(null, Slot<RectTransform>(slot, "area").position)
                };
                ExecuteEvents.Execute(card.gameObject, data, ExecuteEvents.beginDragHandler);
                ExecuteEvents.Execute(card.gameObject, data, ExecuteEvents.endDragHandler);
            }

            void LoadPicks(IReadOnlyList<int> values)
            {
                for (int i = 0; i < original.Length; i++)
                    tactics.RemovePick(0, 0);
                for (int i = 0; i < values.Count; i++)
                    if (values[i] != 0)
                        tactics.ReplacePick(0, i, values[i]);
            }

            LoadPicks(new[] { 1, 0, 0, 6, 12 });
            selector.Show(league, 0);
            Drop(2, 8);
            Require(tactics.GetPickPreferences(0)[1] == 2 && tactics.GetPickPreferences(0)[8] == 0 &&
                !Portrait(Cards()[1]).raycastTarget, "Dropping on an empty ninth slot must append to the first gap immediately.");
            Drop(3, 0);
            Drop(2, 8);
            Require(tactics.GetPickPreferences(0)[0] == 3 && tactics.GetPickPreferences(0).Count(id => id == 2) == 1,
                "Dropping on an occupied slot must replace it; a picked portrait cannot be dragged a second time.");
            Click(Slot<Button>(0, "remove"));
            Click(Bound<Button>(selector, "close"));
            selector.Show(league, 0);
            Require(tactics.GetPickPreferences(0).SequenceEqual(new[] { 2, 6, 12, 0, 0, 0, 0, 0, 0 }) &&
                tactics.GetPickPreferences(1).SequenceEqual(other) && Cards().Length == 30,
                "Removing a Pick must compact the starter's preferences; closing and reopening must keep the edit and leave teammates unchanged.");
            LoadPicks(original);
            selector.Close();
            Object.Destroy(selector.gameObject);
        }

        private static void ValidatePlayerEditor(LegacyOpeningPlayerEditView editor, LegacyOpeningPlayerDetail detail,
            LegacyRosterCard[] cards, Button reroll, LegacyOpeningLeague league)
        {
            var edit = Bound<Button>(detail, "edit");
            var nickname = Bound<TMP_InputField>(editor, "nickname");
            var firstName = Bound<TMP_InputField>(editor, "firstName");
            var lastName = Bound<TMP_InputField>(editor, "lastName");
            var continent = Bound<Dropdown>(editor, "continent");
            var nation = Bound<Dropdown>(editor, "nation");
            var apply = Bound<Button>(editor, "apply");
            var cancel = Bound<Button>(editor, "cancel");
            var scroll = Bound<ScrollRect>(editor, "portraits");
            var before = league.CapturePlayerEdits();
            Click(Bound<Button>(cards[3], "selectPlayer"));
            Click(edit);
            Require(editor.gameObject.activeInHierarchy && !reroll.IsInteractable() &&
                nickname.text == before[3].Nickname && Bound<Text>(editor, "page").text == "1/1" &&
                !Bound<Button>(editor, "next").IsInteractable() && !Bound<Button>(editor, "previous").IsInteractable(),
                "The original edit button must open a single modal page on the selected player and block rerolls.");
            var slots = editor.GetComponentsInChildren<LegacyRosterFaceView>();
            var choices = scroll.content.GetComponentsInChildren<LegacyOpeningEditPortrait>();
            var sprites = choices.Select(choice => Bound<Image>(choice, "portrait").sprite).ToArray();
            Require(slots.Length == 5 && scroll.content.childCount == 3 && sprites.Length == 23 &&
                sprites.All(sprite => sprite.texture.width == 128 && sprite.texture.height == 128 &&
                    sprite.rect == new Rect(0, 0, 127, 127) && sprite.pivot == Vector2.zero) &&
                sprites.Select(sprite => sprite.name).SequenceEqual(
                    Enumerable.Range(1, 23).Select(i => i.ToString(CultureInfo.InvariantCulture)).OrderBy(s => s + ".png", StringComparer.Ordinal)),
                "All original portraits must be loaded with the original crop and laid out as 11, 11 and 1.");
            Require(editor.GetComponentsInChildren<Text>().Any(text => text.text == "\u9009\u624B\u7F16\u8F91"),
                "The migrated modal must show the localized original title.");

            nickname.text = "CancelledChange";
            Click(choices[0].GetComponent<Button>());
            Require(Bound<Image>(slots[3], "head").sprite == sprites[0] && !Bound<Image>(slots[3], "hair").gameObject.activeSelf,
                "A custom portrait must preview on the staged selector without the generated layers.");
            Click(cancel);
            Require(!editor.gameObject.activeSelf && reroll.IsInteractable() && league.CapturePlayerEdits().SequenceEqual(before) &&
                Bound<TMP_Text>(detail, "heading").text == before[3].Nickname,
                "Cancel must discard all changes and restore the roster's input.");

            Click(edit);
            nickname.text = "FourthSlot";
            continent.value = continent.options.FindIndex(option => option.text == "\u5317\u7F8E\u6D32");
            nation.value = nation.options.FindIndex(option => option.text == "\u52A0\u62FF\u5927");
            var choice23 = choices[Array.FindIndex(sprites, sprite => sprite.name == "23")];
            Click(choice23.GetComponent<Button>());
            Click(slots[1].GetComponent<Button>());
            nickname.text = "tnnd";
            Click(apply);
            Require(editor.gameObject.activeSelf && nickname.text == "\u5305\u542B\u654F\u611F\u8BCD\u6C47" &&
                league.CapturePlayerEdits().SequenceEqual(before), "A rejected name on an earlier slot must keep the modal open and leave subsequent edits staged.");
            nickname.text = "SecondSlot";
            firstName.text = "Robin";
            lastName.text = "Field";
            Click(slots[3].GetComponent<Button>());
            Require(nickname.text == "FourthSlot" && nation.options[nation.value].text == "\u52A0\u62FF\u5927",
                "Switching between players must retain each player's staged text, nationality and portrait.");
            Click(apply);

            var players = league.ResolveFixtureClub(1043).Members;
            Require(!editor.gameObject.activeSelf && Bound<Text>(cards[1], "displayName").text == "SecondSlot",
                $"Applying staged players must close the editor and update the second roster card. " +
                $"Editor active {editor.gameObject.activeSelf}, card matches {Bound<Text>(cards[1], "displayName").text == "SecondSlot"}.");
            Require(players[1].Draft.PlayerIdentity.Name == "Field Robin" && players[3].Draft.PlayerIdentity.Nation == "CAN" &&
                players[3].Draft.PlayerIdentity.CustomFigure == "23.png",
                "Names, nation and portraits must be saved on the correct roster members.");
            Require(Bound<TMP_Text>(detail, "heading").text == "FourthSlot",
                "Applying edits must refresh the already-selected player detail.");
            Require(Bound<Text>(detail, "nationRegion").text == "\u52A0\u62FF\u5927",
                "The selected player detail must show the new country.");
            Require(Bound<Image>(Bound<LegacyRosterFaceView>(cards[3], "face"), "head").sprite == LegacyRosterPortraits.ResolvePlayer("23.png") &&
                Bound<Image>(Bound<LegacyRosterFaceView>(detail, "face"), "head").sprite == LegacyRosterPortraits.ResolvePlayer("23.png"),
                "Applying edits must update both roster and profile portraits.");
            Click(reroll);
            Require(league.CapturePlayerEdits()[3].CustomFigure == "23.png" &&
                Bound<Text>(cards[3], "displayName").text == "FourthSlot", "The portrait and nickname must survive player rerolls.");
        }

        private static void ValidateCoachOptions(LegacyOpeningStaffDetail detail, LegacyOpeningStaff staff)
        {
            var coach = Bound<LegacyOpeningCoachView>(detail, "coachOptions");
            var training = Bound<RectTransform>(Bound<LegacyRosterFoldout>(coach, "training.foldout"), "panel");
            var activities = Bound<RectTransform>(Bound<LegacyRosterFoldout>(coach, "activities.foldout"), "panel");
            Canvas.ForceUpdateCanvases();
            var plans = training.GetComponentsInChildren<LegacyOpeningCoachRow>();
            var team = activities.GetComponentsInChildren<LegacyOpeningCoachRow>();
            Require(plans.Length == staff.TrainingPlans.Count && team.Length == staff.TeamActivities.Count &&
                training.sizeDelta.y == 37 + 108 * plans.Length && activities.sizeDelta.y == 37 + 108 * team.Length &&
                Mathf.Abs(((RectTransform)activities.parent).rect.height + activities.anchoredPosition.y - activities.sizeDelta.y) < .1f,
                "The coach scroll extent must include both original sections, using the current appointment.");

            var roles = new Dictionary<string, string>
            {
                ["Top"] = "上单", ["Jungle"] = "打野", ["Mid"] = "中单", ["Adc"] = "射手", ["Support"] = "辅助"
            };
            var types = new Dictionary<string, string> { ["Kill"] = "击杀型", ["Team"] = "团队型", ["Lane"] = "线上压制型" };
            var activityNames = new Dictionary<int, string>
            {
                [4] = "看电影", [5] = "看电影3D巨幕", [9] = "音乐酒吧", [102] = "谈论梦想",
                [202] = "相互鼓励 II", [204] = "友好间的目标分享 I "
            };
            for (int i = 0; i < plans.Length; i++)
            {
                var plan = staff.TrainingPlans[i];
                Require(Bound<Image>(plans[i], "icon").sprite.name == plan.Icon &&
                    Bound<Text>(plans[i], "title").text == roles[plan.NamePosition] + "1级特训-" + types[plan.NameType] &&
                    plans[i].GetComponentsInChildren<Text>().Single(label => label.transform.parent.name == "Position1").text ==
                        roles[plan.Positions.Single()] &&
                    Mathf.Approximately(((RectTransform)plans[i].transform).rect.height, 100),
                    $"Coach training row {i} must preserve the localized name, position tag and original logo.");
            }
            for (int i = 0; i < team.Length; i++)
            {
                var activity = staff.TeamActivities[i];
                Require(Bound<Image>(team[i], "icon").sprite.name == activity.Icon &&
                    Bound<Text>(team[i], "title").text == activityNames[activity.Id] &&
                    Bound<Text>(team[i], "description").text.Length > 10 &&
                    Mathf.Approximately(((RectTransform)team[i].transform).rect.height, 100),
                    $"Coach activity row {i} must use its original icon, name and translated description.");
            }

            var trainingInfo = Bound<LegacyOpeningTrainingInfo>(coach, "trainingInfo");
            var activityInfo = Bound<LegacyOpeningActivityInfo>(coach, "activityInfo");
            string[] abilityNames = { "单杀", "团战", "发育", "意识", "判断" };
            Require(!trainingInfo.gameObject.activeSelf && !activityInfo.gameObject.activeSelf,
                "The coach popups must start hidden.");

            int MarkerCount(string field)
            {
                var template = Bound<GameObject>(trainingInfo, field);
                return template.transform.parent.Cast<Transform>().Count(marker => marker.gameObject.activeSelf &&
                    (marker.name == template.name || marker.name == template.name + "(Clone)"));
            }

            for (int i = 0; i < plans.Length; i++)
            {
                var plan = staff.TrainingPlans[i];
                var trigger = OpenCoachInfo(plans[i]);
                Require(trainingInfo.isActiveAndEnabled && !activityInfo.gameObject.activeSelf &&
                    Bound<Text>(trainingInfo, "title").text == Bound<Text>(plans[i], "title").text &&
                    Bound<Text>(trainingInfo, "positionTags.Array.data[0]").text == roles[plan.Positions.Single()] &&
                    Bound<Text>(trainingInfo, "age").text == "14-16" && Bound<Text>(trainingInfo, "duration").text == "7 天" &&
                    MarkerCount("enduranceMarker") == 4 && MarkerCount("experienceMarker") == 2,
                    $"Training popup {plan.Id} must show the plan's position, age, duration and costs.");
                for (int slot = 0; slot < abilityNames.Length; slot++)
                {
                    var label = Bound<Text>(trainingInfo, $"abilities.Array.data[{slot}]");
                    using var generator = new TextGenerator();
                    Require(label.text == abilityNames[slot] &&
                        generator.Populate(label.text, label.GetGenerationSettings(label.rectTransform.rect.size)) &&
                        generator.vertexCount >= 4 * label.text.Length,
                        $"Training popup {plan.Id} must render each MOBA ability name in original order.");
                    ValidateCoachBar(Bound<LegacyRosterSegmentedBar>(trainingInfo, $"effects.Array.data[{slot}]"), plan.Effects[slot]);
                }
                CloseCoachInfo(trigger, trainingInfo);
            }
            string[] relationshipNames = { "恶劣", "冷漠", "普通", "友好", "亲密" };
            for (int i = 0; i < team.Length; i++)
            {
                var activity = staff.TeamActivities[i];
                var trigger = OpenCoachInfo(team[i]);
                Require(activityInfo.isActiveAndEnabled && !trainingInfo.gameObject.activeSelf &&
                    Bound<Text>(activityInfo, "title").text == activityNames[activity.Id] &&
                    Bound<Text>(activityInfo, "description").text == Bound<Text>(team[i], "description").text &&
                    Bound<Text>(activityInfo, "duration").text == $"{activity.Days}天" &&
                    Bound<Text>(activityInfo, "cost").text == FormattableString.Invariant($"${activity.Cost:N0}") &&
                    Bound<Text>(activityInfo, "members").text == (activity.MinMembers == activity.MaxMembers
                        ? $"{activity.MinMembers}" : $"{activity.MinMembers}-{activity.MaxMembers}") &&
                    Bound<Text>(activityInfo, "relationships").text == (activity.Scope.Count == 5
                        ? "所有" : string.Join(", ", activity.Scope.Select(relation => relationshipNames[relation + 2]))),
                    $"Activity popup {activity.Id} must show its actual limits, scope, timing and grouped cost.");
                ValidateCoachBar(Bound<LegacyRosterSegmentedBar>(activityInfo, "effect"), activity.Effect);
                ValidateCoachBar(Bound<LegacyRosterSegmentedBar>(activityInfo, "risk"), activity.Risk);
                CloseCoachInfo(trigger, activityInfo);
            }
        }

        private static GameObject OpenCoachInfo(LegacyOpeningCoachRow row)
        {
            var trigger = row.GetComponentInChildren<LegacyOpeningCoachInfoTrigger>().gameObject;
            Require(trigger.GetComponent<Graphic>().raycastTarget, "The original info icon must accept pointer events.");
            ExecuteEvents.Execute(trigger, new PointerEventData(EventSystem.current), ExecuteEvents.pointerEnterHandler);
            return trigger;
        }

        private static void CloseCoachInfo(GameObject trigger, MonoBehaviour popup)
        {
            Require(!popup.GetComponentsInChildren<Graphic>().Any(graphic => graphic.raycastTarget),
                "Coach popups must never intercept hover events or scrolling.");
            ExecuteEvents.Execute(trigger, new PointerEventData(EventSystem.current), ExecuteEvents.pointerExitHandler);
            Require(!popup.gameObject.activeSelf, "Moving off the info icon must hide the popup.");
        }

        private static void ValidateCoachBar(LegacyRosterSegmentedBar bar, float rating)
        {
            // The original single-precision subtraction crosses the gap at exactly 3/5 and 4/5.
            int index = rating == 3f || rating == 4f ? (int)rating : Mathf.Clamp(Mathf.CeilToInt(rating) - 1, 0, 4);
            var segment = Bound<RectTransform>(bar, $"segments.Array.data[{index}]");
            float expected = segment.anchoredPosition.x + segment.sizeDelta.x * (rating - index);
            float actual = Bound<RectTransform>(bar, "fill").sizeDelta.x;
            Require(Mathf.Abs(actual - expected) < .01f,
                $"Coach rating {rating} should fill {expected} units of the original segmented bar, but filled {actual}.");
        }

        private static void ValidateObserverTaskTab(LegacyOpeningStaffDetail detail, Button selectCoach,
            Button selectObserver, Button rerollObserver)
        {
            var abilitiesTab = Bound<Button>(detail, "observerAbilityTab");
            var tasksTab = Bound<Button>(detail, "observerTaskTab");
            var seek = Bound<GameObject>(detail, "observerTaskSections.Array.data[0]");
            var investigate = Bound<GameObject>(detail, "observerTaskSections.Array.data[1]");
            var area = Bound<LegacyOpeningObserverArea>(detail, "observerArea");
            Require(!abilitiesTab.interactable && tasksTab.IsInteractable() && !seek.activeSelf && !investigate.activeSelf,
                "The appointed observer must open on the original ability tab.");

            Click(tasksTab);
            var search = seek.GetComponentsInChildren<Button>().Single(button => button.name == "btnSeek");
            Require(abilitiesTab.IsInteractable() && !tasksTab.interactable && !area.gameObject.activeSelf &&
                search.gameObject.activeInHierarchy && !search.IsInteractable() &&
                investigate.GetComponentsInChildren<Text>().Count(label => label.text == "无") == 3,
                "The original team setup shows a disabled search button and exactly three empty investigation slots.");

            var seekFoldout = seek.GetComponentInChildren<LegacyRosterFoldout>();
            var investigateFoldout = investigate.GetComponentInChildren<LegacyRosterFoldout>();
            ToggleFoldout(seekFoldout);
            Require(((RectTransform)seek.transform).sizeDelta.y == 33 &&
                ((RectTransform)investigate.transform).sizeDelta.y == 204,
                "The search foldout must collapse independently of investigation.");
            ToggleFoldout(investigateFoldout);
            Require(((RectTransform)investigate.transform).sizeDelta.y == 33,
                "The investigation foldout must return to the original 33-unit header.");
            ToggleFoldout(seekFoldout);
            ToggleFoldout(investigateFoldout);

            Click(selectCoach);
            Click(selectObserver);
            Click(rerollObserver);
            Require(seek.activeInHierarchy && investigate.activeInHierarchy && !search.IsInteractable(),
                "Changing roles or rerolling the appointed observer must not change the selected task tab or enable dispatch.");
            Click(abilitiesTab);
            Require(area.gameObject.activeInHierarchy && !seek.activeSelf && !investigate.activeSelf && tasksTab.IsInteractable(),
                "Switching back to abilities must restore coverage and hide both task sections.");

            void ToggleFoldout(LegacyRosterFoldout foldout)
            {
                Click(Bound<Button>(foldout, "toggle"));
                for (int i = 0; i < 10; i++)
                    foldout.SendMessage("Update");
                detail.SendMessage("LateUpdate");
            }
        }

        private static void ValidateObserverArea(LegacyOpeningStaffDetail detail, LegacyOpeningStaff staff)
        {
            string[] divisions = { "中国", "韩国", "欧洲", "北美", "外卡" };
            string[] levels = { "实用型", "平衡型", "潜力型" };
            var area = Bound<LegacyOpeningObserverArea>(detail, "observerArea");
            var panel = (RectTransform)area.transform;
            var content = (RectTransform)panel.parent;
            Canvas.ForceUpdateCanvases();
            var rows = area.GetComponentsInChildren<LegacyOpeningObserverAreaRow>();
            Require(rows.Length == staff.ScoutingAreas.Count && panel.sizeDelta.y == 67 + 88 * rows.Length &&
                Mathf.Abs(content.rect.height + panel.anchoredPosition.y - panel.sizeDelta.y) < .1f,
                "The scroll extent must include the complete original scouting section at its prefab row height.");
            for (int i = 0; i < rows.Length; i++)
            {
                var scouting = staff.ScoutingAreas[i];
                Require(Bound<Image>(rows[i], "icon").sprite.name == scouting.Icon &&
                    Bound<Text>(rows[i], "competition").text == divisions[scouting.CompetitionId - 231] + "区乙级联赛MOBA" &&
                    Bound<Text>(rows[i], "expertise").text == levels[scouting.Expertise - 1] &&
                    Mathf.Approximately(((RectTransform)rows[i].transform).rect.height, 88),
                    $"Scouting row {i} must show the localized competition, its original logo and the analyst's expertise.");
            }
        }

        private static void ValidateStaffEditor(LegacyOpeningStaffEditView editor, LegacyOpeningStaffDetail detail,
            LegacyRosterCard coach, LegacyRosterCard observer, LegacyOpeningLeague league)
        {
            var before = league.CaptureStaffEdits();
            var selectCoach = Bound<Button>(coach, "selectPlayer");
            var selectObserver = Bound<Button>(observer, "selectPlayer");
            var coachEdit = Bound<Button>(detail, "coach.edit");
            var observerEdit = Bound<Button>(detail, "observer.edit");
            var staffName = Bound<TMP_InputField>(editor, "staffName");
            var continentLocation = Bound<GameObject>(editor, "continentLocation");
            var nationLocation = Bound<GameObject>(editor, "nationLocation");
            var cancel = Bound<Button>(editor, "cancel");
            var apply = Bound<Button>(editor, "apply");
            var roster = new SerializedObject(editor).FindProperty("roster");
            Button Slot(int index) => (Button)roster.GetArrayElementAtIndex(index).FindPropertyRelative("button").objectReferenceValue;
            var scroll = Bound<ScrollRect>(editor, "portraits");
            var heading = Bound<TMP_Text>(detail, "heading");
            LegacyOpeningEditPortrait[] Choices() => scroll.content.GetComponentsInChildren<LegacyOpeningEditPortrait>();
            string SpriteName(LegacyOpeningEditPortrait item) => Bound<Image>(item, "portrait").sprite.name;
            void Pick(string sprite) => Click(Choices().Single(item => SpriteName(item) == sprite).GetComponent<Button>());

            Click(selectCoach);
            Click(coachEdit);
            Require(editor.gameObject.activeSelf && !selectObserver.IsInteractable() && staffName.text == before[1].Name &&
                continentLocation.activeSelf && nationLocation.activeSelf &&
                Choices().Length == 15 && Choices().All(item => SpriteName(item).StartsWith("coach_", StringComparison.Ordinal)),
                "The coach's edit button must open its original modal with the 15 coach portraits and block the roster.");
            Click(Slot(0));
            Require(staffName.text == "\u4FF1\u4E50\u90E8\u79D8\u4E66-\u5E7B\u6708" &&
                !continentLocation.activeSelf && !nationLocation.activeSelf &&
                Choices().Select(SpriteName).SequenceEqual(Enumerable.Range(1, 5).Select(i => "secretary_" + i)),
                "The secretary must have the original localized name, no nation inputs and five original portraits.");
            staffName.text = "CancelledSecretary";
            Pick("secretary_5");
            Click(cancel);
            Require(!editor.gameObject.activeSelf && league.CaptureStaffEdits().SequenceEqual(before) &&
                heading.text == before[1].Name, "Cancel must discard staff drafts and leave the coach detail selected.");

            Click(selectObserver);
            Click(observerEdit);
            Require(editor.gameObject.activeSelf && staffName.text == before[2].Name && continentLocation.activeSelf &&
                Choices().Length == 15 && Choices().All(item => SpriteName(item).StartsWith("observers_", StringComparison.Ordinal)),
                "The analyst edit button must open the same modal on the analyst with its own portrait pool.");
            staffName.text = "CoastScout";
            Pick("observers_15");
            Click(Slot(1));
            staffName.text = "tnnd";
            Click(apply);
            Require(editor.gameObject.activeSelf && staffName.text == "\u5305\u542B\u654F\u611F\u8BCD\u6C47" &&
                league.Observer.Value.Staff.Name == before[2].Name,
                "A rejected coach name must not apply the later analyst row or close the modal.");
            staffName.text = "HarborCoach";
            Pick("coach_15");
            Click(Slot(0));
            staffName.text = "HarborSecretary";
            Pick("secretary_5");
            Click(apply);
            Require(!editor.gameObject.activeSelf && league.Secretary.Name == "HarborSecretary" &&
                league.Secretary.Portrait == "secretary_5.png" &&
                Bound<Text>(coach, "displayName").text == "HarborCoach" &&
                Bound<Image>(coach, "portrait").sprite.name == "coach_15" &&
                heading.text == "CoastScout" && Bound<Image>(detail, "observer.portrait").sprite.name == "observers_15" &&
                selectObserver.IsInteractable(),
                "Apply must refresh both staff cards and the selected analyst detail without leaving the modal open.");
        }

        private static void ValidateStaffDetail(LegacyOpeningStaffDetail detail, LegacyOpeningPlayerDetail player,
            LegacyOpeningStaff.Appointment appointment, string role, LegacyRosterCard card, LegacyOpeningLeague league)
        {
            var other = role == "coach" ? "observer" : "coach";
            var staff = appointment.Staff;
            var scroll = Bound<ScrollRect>(detail, role + ".scroll");
            string Text(string field) => Bound<Text>(detail, role + "." + field).text;
            Require(detail.gameObject.activeInHierarchy && scroll.gameObject.activeInHierarchy &&
                !Bound<ScrollRect>(detail, other + ".scroll").gameObject.activeSelf &&
                !Bound<ScrollRect>(player, "scroll").gameObject.activeSelf &&
                Bound<TMP_Text>(detail, "heading").text == staff.Name && Text("displayName") == staff.Name &&
                Text("age") == (league.OpeningDate.Year - staff.BirthDate.Year).ToString(CultureInfo.InvariantCulture) &&
                Text("birth") == ExpectedProfileDate(staff.BirthDate) &&
                Bound<Image>(detail, role + ".portrait").sprite == Bound<Image>(card, "portrait").sprite &&
                Bound<Image>(detail, role + ".flag").sprite == Bound<Image>(card, "nationFlag").sprite &&
                Text("nation").Length > 0,
                $"The original staff details must match the selected {role} appointment and card.");
            Require(Text("value") == FormattableString.Invariant($"\u8EAB\u4EF7 ${staff.Value:N0}") &&
                Text("salary") == FormattableString.Invariant($"\u85AA\u6C34\u6BCF\u6708${appointment.MonthlySalary:N0}\n\u5408\u540C\u523027/12/2017\u5230\u671F") &&
                Bound<TMP_Text>(Bound<LegacyClubBadgeView>(detail, role + ".badge"), "_textMeshName").text == league.PlayerClub.Name,
                $"The {role} contract must show the assigned club and current staff salary, valuation and expiration.");

            using var generator = new TextGenerator();
            bool Renders(Text label, int lines) =>
                generator.Populate(label.text, label.GetGenerationSettings(label.rectTransform.rect.size)) &&
                generator.lineCount == lines && generator.characterCountVisible >= label.text.Length - (lines - 1);
            var roleLabel = scroll.content.GetComponentsInChildren<Text>()
                .Single(text => text.text == (role == "coach" ? "\u6559\u7EC3" : "\u5206\u6790\u5E08"));
            Require(Renders(roleLabel, 1) && Renders(Bound<Text>(detail, role + ".salary"), 2),
                $"The {role} tag and both contract lines must fit the migrated font.");
            var binding = new SerializedObject(detail).FindProperty(role);
            var values = binding.FindPropertyRelative("abilityValues");
            var sliders = binding.FindPropertyRelative("abilitySliders");
            Require(values.arraySize == staff.Abilities.Count && sliders.arraySize == staff.Abilities.Count,
                $"The {role} panel must have its original ability slots.");
            for (int i = 0; i < staff.Abilities.Count; i++)
            {
                var label = (Text)values.GetArrayElementAtIndex(i).objectReferenceValue;
                Require(label.text == staff.Abilities[i].ToString("G7", CultureInfo.InvariantCulture) && Renders(label, 1) &&
                    Mathf.Approximately(((RectTransform)sliders.GetArrayElementAtIndex(i).objectReferenceValue).localScale.x, staff.Abilities[i] / 100f),
                    $"The {role} ability {i} must render its actual value and proportional bar.");
            }
        }

        private static void ValidateHeroTieOrder(LegacyOpeningPlayerDetail detail, LegacyOpeningLeague league,
            Dictionary<string, (int Id, string[] Roles)> champions)
        {
            const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
            var noSkills = (LegacyStarterRoster.Specialization)typeof(LegacyStarterRoster.Specialization)
                .GetConstructors(instance).Single().Invoke(new object[]
                {
                    Array.Empty<LegacyStarterRoster.HeroSkill>(), 20, 0f, Array.Empty<string>(), Array.Empty<float>(),
                });
            var pool = detail.GetComponentInChildren<LegacyOpeningHeroPool>();
            var catalog = typeof(LegacyOpeningLeague).GetProperty("DevelopmentRules", instance).GetValue(league);
            typeof(LegacyOpeningHeroPool).GetMethod("Show", instance).Invoke(pool, new[] { noSkills, catalog });
            var portraits = pool.GetComponentsInChildren<Image>().Where(image => image.name == "Icon");
            Require(portraits.Select(portrait => champions[portrait.sprite.name].Id).SequenceEqual(new[] { 20, 21, 22, 19 }),
                "When all 30 heroes tie at level zero, the preview must use the Unity 5 comparator sort order.");
        }

        private static Dictionary<string, (int Id, string[] Roles)> ReadChampions()
        {
            using var lua = new LuaEnv();
            var source = Resources.Load<TextAsset>("Configuration/LegacyOpening/CfgMOBASimChampions.lua");
            using var rows = LuaConfigLoader.LoadTable(lua, source, "CfgChampions");
            var champions = new Dictionary<string, (int Id, string[] Roles)>(StringComparer.Ordinal);
            rows.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                using (var roles = row.Get<string, LuaTable>("role"))
                {
                    string image = Path.GetFileNameWithoutExtension(row.Get<string, string>("image"));
                    champions.Add(image, (id, Enumerable.Range(1, roles.Length).Select(roles.Get<int, string>).ToArray()));
                    var sprite = Resources.Load<Sprite>("UI/Club/HeroPortraits/" + image);
                    Require(sprite != null && sprite.pivot == Vector2.zero &&
                        sprite.rect == new Rect(0, 0, sprite.texture.width - 1, sprite.texture.height - 1),
                        $"Champion {id} needs the original cropped portrait.");
                }
            });
            Require(champions.Count == 30, "The original base roster must retain all 30 club champions.");
            return champions;
        }

        private static void ValidateAbility(LegacyOpeningPlayerDetail detail, LegacyOpeningLeague.LeagueMember member, LegacyRosterCard card,
            Dictionary<string, (int Id, string[] Roles)> champions)
        {
            Canvas.ForceUpdateCanvases();
            var scroll = Bound<ScrollRect>(detail, "scroll");
            var sections = scroll.content.Cast<RectTransform>().Where(section => section.gameObject.activeSelf).ToArray();
            Require(Bound<Button>(detail, "overviewTab").interactable && !Bound<Button>(detail, "abilityTab").interactable &&
                sections.Select(section => section.name).SequenceEqual(new[] { "person", "buttonType", "experience", "abilitiesandstates", "heroPool" }) &&
                sections[2].anchoredPosition.y == -274 && sections[3].anchoredPosition.y == -319 &&
                sections[4].anchoredPosition.y == -749 && Mathf.Approximately(scroll.content.rect.height, 1037),
                "The ability tab must preserve identity and restore the original scroll order and dimensions.");

            var ability = Bound<LegacyOpeningPlayerAbility>(detail, "ability");
            var experience = Bound<LegacyRosterExperienceBar>(ability, "experience");
            var front = Bound<GridLayoutGroup>(experience, "front");
            var background = Bound<GridLayoutGroup>(experience, "background");
            Require(front.transform.Cast<Transform>().Count(cell => cell.gameObject.activeSelf) == member.Experience &&
                background.transform.Cast<Transform>().Count(cell => cell.gameObject.activeSelf) == member.Draft.Growth.ExperienceMax &&
                ((RectTransform)front.transform).rect.width == 70,
                "The original experience bar must render five filled cells and each member's exact capacity.");

            var values = new SerializedObject(ability).FindProperty("values");
            var names = new[] { "\u5355\u6740", "\u56E2\u6218", "\u53D1\u80B2", "\u610F\u8BC6", "\u5224\u65AD" };
            for (int i = 0; i < names.Length; i++)
            {
                var text = (Text)values.GetArrayElementAtIndex(i).objectReferenceValue;
                Require(text.transform.parent.GetComponent<Text>().text == names[i] &&
                    text.text == ((int)member.Draft.Abilities[i]).ToString(CultureInfo.InvariantCulture),
                    $"Ability {i} must show the localized name and truncated value for member {member.Id}.");
            }

            var polygon = Bound<LegacyRosterAbilityPolygon>(ability, "polygon");
            Require(polygon.transform.parent.GetComponent<Image>().sprite != null,
                "The original ability graph must retain its grid sprite.");
            var mesh = polygon.canvasRenderer.GetMesh();
            Require(mesh != null && mesh.vertexCount == 6 && mesh.triangles.Length == 15 &&
                Mathf.Abs(mesh.vertices[1].x) < .001f &&
                Mathf.Approximately(mesh.vertices[1].y, 107 * member.Draft.Abilities[0] / 100f),
                "The original ability graph must render all five points at data-scaled distances.");

            var rating = Bound<LegacyRosterStars>(ability, "rating");
            var cardRating = Bound<LegacyRosterStars>(card, "stars");
            foreach (string field in new[] { "currentMask", "potentialMask" })
                Require(Mathf.Approximately(Bound<RectTransform>(rating, field).sizeDelta.x, Bound<RectTransform>(cardRating, field).sizeDelta.x),
                    $"The ability panel's {field} must follow the selected player's rating.");

            var specialization = member.Draft.Development;
            var expectedLevels = champions.ToDictionary(entry => entry.Key, entry =>
                specialization.Skills.Where(skill => skill.HeroId != 0
                        ? skill.HeroId == entry.Value.Id : entry.Value.Roles.Contains(skill.Character))
                    .Select(skill => skill.Stars).DefaultIfEmpty().Max(), StringComparer.Ordinal);
            var heroPool = Bound<LegacyOpeningHeroPool>(ability, "heroPool");
            var heroCards = new SerializedObject(heroPool).FindProperty("cards");
            var levelLabels = new[] { "\u8DEF\u4EBA", "\u666E\u901A\u804C\u4E1A", "\u804C\u4E1A\u9AD8\u624B", "\u804C\u4E1A\u9876\u7EA7", "\u738B\u8005\u7EA7", "\u4F20\u5947\u7EA7" };
            string[] portraits = new string[heroCards.arraySize];
            for (int i = 0; i < portraits.Length; i++)
            {
                var heroCard = heroCards.GetArrayElementAtIndex(i);
                var portrait = (Image)heroCard.FindPropertyRelative("portrait").objectReferenceValue;
                var text = (Text)heroCard.FindPropertyRelative("level").objectReferenceValue;
                var displayName = (Text)heroCard.FindPropertyRelative("displayName").objectReferenceValue;
                Require(portrait.sprite != null && expectedLevels.TryGetValue(portrait.sprite.name, out int level) &&
                    text.text == levelLabels[level] && displayName.text.Length > 0,
                    $"Hero slot {i} must show the localized name, portrait and actual level of an original champion.");
                portraits[i] = portrait.sprite.name;
            }
            Require(portraits.Length == 4 && portraits.Distinct().Count() == 4 &&
                portraits.Select(image => expectedLevels[image]).SequenceEqual(expectedLevels.Values.OrderByDescending(level => level).Take(4)),
                "The original preview must show four distinct champions with the greatest applicable role or specific skill levels.");
            var depth = Bound<LegacyRosterExperienceBar>(heroPool, "depth");
            var depthFront = Bound<GridLayoutGroup>(depth, "front");
            var depthBackground = Bound<GridLayoutGroup>(depth, "background");
            float cost = specialization.SkillCost;
            float width = ((int)cost / 10) * 14 + (cost % 10) * 1.2f;
            Require(Mathf.Approximately(((RectTransform)depthFront.transform).rect.width, width) &&
                depthBackground.transform.Cast<Transform>().Count(cell => cell.gameObject.activeSelf) == Mathf.CeilToInt(specialization.Capacity / 10f),
                "Hero depth must show the exact fractional specialization cost and current capacity.");
        }

        private static void ValidateOverview(LegacyOpeningPlayerDetail detail, LegacyOpeningLeague.LeagueMember member, LegacyRosterCard card)
        {
            var overview = Bound<LegacyOpeningPlayerOverview>(detail, "overview");
            var rating = Bound<LegacyRosterStars>(overview, "currentRating");
            var cardRating = Bound<LegacyRosterStars>(card, "stars");
            foreach (string field in new[] { "currentMask", "potentialMask" })
                Require(Mathf.Approximately(Bound<RectTransform>(rating, field).sizeDelta.x, Bound<RectTransform>(cardRating, field).sizeDelta.x),
                    $"The overview {field} must agree with the corresponding roster card.");

            var goals = member.Draft.Growth.PotentialGoals;
            var rows = Bound<RectTransform>(overview, "goalRows").Cast<RectTransform>().Where(row => row.gameObject.activeSelf).ToArray();
            Require(rows.Length == goals.Count && Bound<GameObject>(overview, "noPotential").activeSelf == (goals.Count == 0),
                $"The overview must show exactly {goals.Count} opening potential goals.");
            for (int i = 0; i < rows.Length; i++)
            {
                var stars = rows[i].GetComponentInChildren<LegacyRosterStars>();
                var labels = rows[i].GetComponentsInChildren<Text>();
                string category = labels.Single(text => text.name == "type").text;
                string difficulty = labels.Single(text => text.name == "difficulty").text;
                Require(rows[i].anchoredPosition.y == -38.5f * i &&
                    Bound<RectTransform>(stars, "currentMask").sizeDelta.x == 0 &&
                    Bound<RectTransform>(stars, "potentialMask").sizeDelta.x > 0 &&
                    category.Length > 0 && difficulty.Length > 0 &&
                    (category == "\u672A\u77E5") == !goals[i].ClaimId.HasValue &&
                    labels.Single(text => text.name == "tip").text == "",
                    "Original potential goals must show spaced rating and localized labels without fictional in-progress tasks.");
            }

            var labelsById = new SerializedObject(overview).FindProperty("traitLabels");
            var traitNames = Enumerable.Range(0, labelsById.arraySize).Select(labelsById.GetArrayElementAtIndex)
                .ToDictionary(row => row.FindPropertyRelative("id").intValue, row => row.FindPropertyRelative("label").stringValue);
            var traits = Bound<RectTransform>(overview, "traitRows").GetComponentsInChildren<Text>();
            Require(traits.Select(text => text.text).SequenceEqual(member.Draft.Growth.Traits.Select(id => traitNames[id])) &&
                traits.Select((text, index) => ((RectTransform)text.transform.parent).anchoredPosition.y == -46.5f * index).All(match => match),
                "The characteristics foldout must show the exact selected member's localized traits in original order and spacing.");
        }

        internal static string ExpectedProfileDate(DateTime day) =>
            day.ToString(PlayerPrefs.GetInt("timeformat", 0) switch
            {
                1 => "MM/dd/yyyy",
                2 => "yyyy/MM/dd",
                _ => "dd/MM/yyyy"
            }, CultureInfo.InvariantCulture);

        private static void ValidatePlayerDetail(LegacyOpeningPlayerDetail detail, LegacyOpeningLeague.LeagueMember member,
            string position, TextGenerator generator)
        {
            var person = member.Draft.PlayerIdentity;
            var contract = member.Contract;
            var tags = new SerializedObject(detail).FindProperty("positions");
            string Text(string field) => Bound<Text>(detail, field).text;
            Require(Bound<TMP_Text>(detail, "heading").text == person.Nickname &&
                Text("fullName") == person.LastName + " " + person.FirstName &&
                Text("age") == (2017 - person.BirthDate.Year).ToString(CultureInfo.InvariantCulture) &&
                Text("birth") == ExpectedProfileDate(person.BirthDate) &&
                Text("fans") == FormattableString.Invariant($"{member.Draft.Fans:N0} \u7C89\u4E1D") &&
                Text("lineup") == "\u9996\u53D1" &&
                Text("nationRegion") == "\u4E2D\u56FD · " + LegacyRegionLabels.Display(person.Nation, person.Region) &&
                    !Text("nationRegion").Contains(person.Region.Trim()) &&
                Bound<Image>(detail, "nationFlag").sprite.name == "chn" &&
                ((Text)tags.GetArrayElementAtIndex(0).objectReferenceValue).text == position,
                $"Original player identity and position fields must follow roster member {member.Id}.");

            var salary = Bound<Text>(detail, "salaryAndExpiration");
            Require(salary.text == FormattableString.Invariant($"\u85AA\u6C34\u6BCF\u6708${contract.MonthlySalary:N0}\n\u5408\u540C\u523027/12/2017\u5230\u671F") &&
                Text("playerValue") == FormattableString.Invariant($"\u8EAB\u4EF7 ${contract.PlayerValue:N0}") &&
                !Bound<GameObject>(detail, "expiringSoon").activeSelf,
                $"The displayed salary, value and expiration must match current opening contract for {member.Id}.");
            Require(generator.Populate(salary.text, salary.GetGenerationSettings(salary.rectTransform.rect.size)) &&
                generator.lineCount == 2 && generator.characterCountVisible >= salary.text.Length - 1,
                $"Both lines of the contract must fit the original summary space: '{salary.text}'.");
            var value = Bound<Text>(detail, "playerValue");
            Require(generator.Populate(value.text, value.GetGenerationSettings(value.rectTransform.rect.size)) &&
                generator.lineCount == 1 && generator.characterCountVisible >= value.text.Length,
                $"The player value must render on one line in the original summary space: '{value.text}'.");

            var status = Bound<LegacyOpeningPlayerStatus>(detail, "status");
            var cell = Bound<RectTransform>(status, "segment");
            var barChildren = cell.parent.Cast<RectTransform>().ToArray();
            var hoverRange = barChildren.Single(t => t.name == "Endurance Range");
            var segments = barChildren.Where(t => t != hoverRange).ToArray();
            int endurance = member.Draft.Growth.Endurance;
            Require(!hoverRange.gameObject.activeSelf ||
                (Mathf.Approximately(hoverRange.sizeDelta.x, cell.sizeDelta.x + (endurance - 1) * 15) &&
                 hoverRange.GetSiblingIndex() == barChildren.Length - 1),
                "The single endurance hover area must span the visible cells without counting as an extra cell.");
            Require(segments.Count(segment => segment.gameObject.activeSelf) == endurance &&
                segments.Take(endurance).Select((segment, index) =>
                    Mathf.Approximately(segment.anchoredPosition.x - segments[0].anchoredPosition.x, index * 15) &&
                    segment.GetChild(0).GetComponent<Image>().color == new Color(0.65f, 0.94f, 0.39f)).All(matches => matches),
                $"Original status must show {endurance} green endurance bars at 15-unit spacing for the selected opening member.");
            var morale = Bound<Image>(status, "moraleIcon");
            Require(morale.sprite.name == "morale" && morale.color == new Color(1, 1, 0) &&
                Mathf.Approximately(morale.rectTransform.localEulerAngles.z, 270) &&
                status.GetComponentsInChildren<Image>().Any(image => image.sprite != null && image.sprite.name == "face_7"),
                "The opening player's calm emotion and normal morale must use the original status icons.");
        }

        private static void ValidateSettings(Transform canvas)
        {
            var prefab = Resources.Load<GameObject>("UI/Club/game_setting")?.GetComponent<LegacyOpeningSettingsView>();
            Require(prefab != null, "The original settings prefab must load with its Unity 6 adapter.");
            var view = Object.Instantiate(prefab, canvas);
            foreach (Transform child in view.GetComponentsInChildren<Transform>(true))
                Require(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(child.gameObject) == 0,
                    $"Missing settings script on {child.name}.");
            var blocked = Bound<GameObject>(view, "blocked.content");
            var automatic = Bound<GameObject>(view, "automatic.content");
            var blockTab = Bound<Toggle>(view, "blocked.tab");
            var autoTab = Bound<Toggle>(view, "automatic.tab");
            var reset = Bound<Button>(view, "reset");
            var confirm = Bound<Button>(view, "confirm");
            var settings = new LegacyOpeningSettings();
            int confirmations = 0;
            view.Confirmed += () => confirmations++;

            view.Show(settings);
            Require(blocked.activeInHierarchy && !automatic.activeSelf && blockTab.isOn,
                "The modal must first show the original blocked-mail tab.");
            // Keep the original grid order. Extra team and scouting receipts follow the authored entries.
            var blockRows = ValidateSettingsRows(blocked, new[] { 1, 800, 901, 902, 1002, 1003, 1001, 1000, 1500, 1501, 903 });
            Require(blockRows.All(row => !row.isOn) && blockRows[0].GetComponentInChildren<Text>().text == "\u6B22\u8FCE\u90AE\u4EF6",
                "The original list must initially show every mail enabled and the Welcome label in Chinese.");
            Click(blockRows[0]);
            Require(blockRows[0].isOn && settings.IsEmailEnabled(EmailType.Welcome),
                "Selecting a blocked option must not write before confirmation.");

            Click(autoTab);
            Require(!blocked.activeSelf && automatic.activeInHierarchy && !blockTab.isOn,
                "Only the selected settings tab may be visible.");
            var autoRows = ValidateSettingsRows(automatic, new[] { 100, 101, 801, 1100, 1101, 1102, 201, 202, 204, 1004, 1200, 1201, 903, 300 });
            Require(autoRows.Select(row => row.isOn).SequenceEqual(Enumerable.Range(0, 14).Select(i => i >= 3 && i < 12)),
                "The original nine automatic mail choices must start checked.");
            Click(reset);
            Require(autoRows.All(row => !row.isOn) && settings.IsEmailAutoConfirmed(EmailType.CupSecretaryEnd),
                "Reset clears the current tab without committing or restoring the nine constructor defaults.");
            Click(autoRows[2]);
            Click(autoRows[10]);
            Click(blockTab);
            Require(blockRows[0].isOn, "Switching tabs must preserve unconfirmed changes.");
            Click(confirm);
            Require(!view.gameObject.activeSelf && confirmations == 1 && !settings.IsEmailEnabled(EmailType.Welcome) &&
                settings.IsEmailAutoConfirmed(EmailType.MatchResult) && !settings.IsEmailAutoConfirmed(EmailType.CupSecretaryEnd),
                "Confirm must apply both visited tabs with their correct meaning and close the modal.");

            view.Show(settings);
            Require(blockRows[0].isOn && settings.IsEmailAutoConfirmed(EmailType.StaffPositionUnlock) &&
                !settings.IsEmailAutoConfirmed(EmailType.StaffRecruitStyleUnlock),
                "Reopening settings must keep both unlock choices independent.");
            settings.SetEmailAutoConfirmed(EmailType.CupSecretaryEnd, true);
            Click(reset);
            Click(confirm);
            Require(confirmations == 2 && settings.IsEmailEnabled(EmailType.Welcome) &&
                settings.IsEmailAutoConfirmed(EmailType.MatchResult) && settings.IsEmailAutoConfirmed(EmailType.CupSecretaryEnd),
                "Resetting and confirming the blocked tab must not overwrite an unvisited automatic tab.");
        }

        private static Toggle[] ValidateSettingsRows(GameObject page, int[] expectedIds)
        {
            Canvas.ForceUpdateCanvases();
            var rows = page.transform.Cast<RectTransform>().ToArray();
            Require(rows.Select(row => (int)Enum.Parse<EmailType>(row.name)).SequenceEqual(expectedIds) &&
                rows.Select(row => row.anchoredPosition).Distinct().Count() == expectedIds.Length,
                "The original settings grid must show each configured mail type once and in the original order.");
            var toggles = rows.Select(row => row.GetComponentInChildren<Toggle>()).ToArray();
            using var generator = new TextGenerator();
            foreach (var toggle in toggles)
            {
                var label = toggle.GetComponentInChildren<Text>();
                Require(toggle.targetGraphic is Image background && background.sprite != null &&
                    toggle.graphic is Image check && check.sprite != null && label.text.Length > 0 &&
                    generator.Populate(label.text, label.GetGenerationSettings(label.rectTransform.rect.size)) &&
                    generator.characterCountVisible >= label.text.Length,
                    $"Mail choice {toggle.transform.parent.name} must render its checkbox and complete label.");
            }
            return toggles;
        }

        private static void Click(Selectable control) =>
            ExecuteEvents.Execute(control.gameObject,
                new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);

        private static bool RendersFullLabel(Text label)
        {
            using var generator = new TextGenerator();
            return label.gameObject.activeInHierarchy && label.text.Length > 0 &&
                generator.Populate(label.text, label.GetGenerationSettings(label.rectTransform.rect.size)) &&
                generator.characterCountVisible >= label.text.Length;
        }

        private static T Bound<T>(Object target, string field) where T : Object =>
            new SerializedObject(target).FindProperty(field).objectReferenceValue as T ??
            throw new InvalidOperationException($"Missing {field} binding on {target.name}.");

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }
    }
}
