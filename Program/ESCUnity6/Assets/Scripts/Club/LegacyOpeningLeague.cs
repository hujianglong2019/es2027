using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using ESportsClub.Simulation;
using Save = ESportsClub.Club.LegacyOpeningSave;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        public enum OpeningStage { LeagueSelection, TeamSetup, Confirmed }

        [Flags]
        public enum PlayerEditRejection { None = 0, Nickname = 1, FirstName = 2, LastName = 4 }

        public readonly struct PlayerEdit
        {
            public readonly string Nickname, FirstName, LastName, Nation, CustomFigure;

            public PlayerEdit(string nickname, string firstName, string lastName, string nation, string customFigure)
            {
                Nickname = nickname ?? throw new ArgumentNullException(nameof(nickname));
                FirstName = firstName ?? throw new ArgumentNullException(nameof(firstName));
                LastName = lastName ?? throw new ArgumentNullException(nameof(lastName));
                Nation = nation ?? throw new ArgumentNullException(nameof(nation));
                CustomFigure = customFigure ?? throw new ArgumentNullException(nameof(customFigure));
            }

            internal PlayerEdit(LegacyStarterRoster.Identity identity)
                : this(identity.Nickname, identity.FirstName, identity.LastName, identity.Nation, identity.CustomFigure)
            {
            }
        }

        public sealed class ClubIdentity
        {
            public readonly string Name, ManagerNickname, BadgeFigure, Nation, Region;

            public ClubIdentity(string name, string managerNickname, string badgeFigure, string nation, string region)
            {
                Name = Required(name, nameof(name));
                ManagerNickname = managerNickname ?? throw new ArgumentNullException(nameof(managerNickname));
                BadgeFigure = Required(badgeFigure, nameof(badgeFigure));
                Nation = Required(nation, nameof(nation));
                Region = Required(region, nameof(region));
            }

            private static string Required(string value, string parameter) =>
                !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException("Club identity is incomplete.", parameter);
        }

        public sealed class LeagueMember
        {
            public readonly int Id, TeamId;
            public readonly float Experience;
            public LegacyStarterRoster.Starter Draft { get; private set; }
            public readonly LegacyOpeningContracts.Terms Contract;
            public readonly float Personality;
            public readonly IReadOnlyList<int> TeamClaims;
            public readonly IReadOnlyDictionary<int, float> Relations;

            internal LeagueMember(int id, int teamId, LegacyStarterRoster.Starter draft, LegacyOpeningContracts.Terms contract,
                float experience, float personality, IReadOnlyList<int> claims, IReadOnlyDictionary<int, float> relations)
            {
                Id = id;
                TeamId = teamId;
                Draft = draft;
                Contract = contract;
                Experience = experience;
                Personality = personality;
                TeamClaims = claims;
                Relations = relations;
            }

            // Auctions and active quotes retain this member. Appearance edits must keep those references.
            internal void SetExternalAppearance(LegacyStarterRoster.Identity identity) =>
                Draft = Draft.WithIdentity(identity);

            internal LeagueMember WithDraft(LegacyStarterRoster.Starter draft) =>
                new(Id, TeamId, draft, Contract, Experience, Personality, TeamClaims, Relations);

            internal LeagueMember WithDevelopment(float experience, LegacyStarterRoster.Starter draft) =>
                new(Id, TeamId, draft, Contract, experience, Personality, TeamClaims, Relations);
        }

        public sealed class LeagueTeam
        {
            public readonly int Id, ClubId, OriginalSlotClubId;
            public readonly string Nation, Region;
            public string Name { get; private set; }
            public string BadgeFigure { get; private set; }

            internal void SetClubAppearance(string name, string badge) => (Name, BadgeFigure) = (name, badge);
            public readonly IReadOnlyList<LeagueMember> Members;
            public readonly LegacyOpeningMobaTactics MobaTactics;

            internal LeagueTeam(int id, int clubId, int originalSlotClubId, string name, string badgeFigure,
                string nation, string region, LeagueMember[] members, LegacyOpeningMobaTactics mobaTactics)
            {
                Id = id;
                ClubId = clubId;
                OriginalSlotClubId = originalSlotClubId;
                Name = name;
                BadgeFigure = badgeFigure;
                Nation = nation;
                Region = region;
                Members = Array.AsReadOnly(members);
                MobaTactics = mobaTactics;
            }

            internal LeagueTeam WithMembers(LeagueMember[] members) =>
                new(Id, ClubId, OriginalSlotClubId, Name, BadgeFigure, Nation, Region, members, MobaTactics);
        }

        public readonly struct FriendlyFixture
        {
            public readonly int Team1Id, Team2Id;
            public readonly DateTime Date;

            internal FriendlyFixture(int team1Id, int team2Id, DateTime date)
            {
                Team1Id = team1Id;
                Team2Id = team2Id;
                Date = date;
            }
        }

        public sealed class PlayerFixture
        {
            public readonly int Team1Id, Team2Id, BestOf;
            public readonly DateTime Date;
            public readonly LegacyRegularSchedule.Fixture? RegularFixture;
            public int CompetitionId { get; }
            internal int SeasonId { get; }
            internal int MatchId { get; }
            public bool IsPromotionPlayoff { get; }
            public bool IsRelegationPlayoff { get; }
            public bool IsWorldCup { get; }
            internal string PlayoffName => IsRelegationPlayoff ? LegacyTitleGameSettings.Localize("保级附加赛", "Relegation playoff") :
                LegacyTitleGameSettings.Localize("晋级附加赛", "Promotion playoff");
            public int CupRound { get; } = -1;
            public bool IsCup => CupRound >= 0;
            public bool IsFriendly => !RegularFixture.HasValue && !IsPromotionPlayoff && !IsCup;

            internal PlayerFixture(FriendlyFixture fixture)
            {
                Team1Id = fixture.Team1Id;
                Team2Id = fixture.Team2Id;
                Date = fixture.Date;
                BestOf = 1; // Welcome friendlies retain the original EMMatch constructor's BO1.
            }

            internal PlayerFixture(LegacyRegularSchedule.Fixture fixture, int team1Id, int team2Id)
            {
                Team1Id = team1Id;
                Team2Id = team2Id;
                Date = fixture.Date;
                BestOf = fixture.MatchType;
                RegularFixture = fixture;
                SeasonId = fixture.SeasonId;
                MatchId = fixture.MatchId;
                CompetitionId = fixture.SeasonId % 1000;
            }

            internal PlayerFixture(DateTime date, int team1Id, int team2Id, int bestOf, int competitionId, int seasonId, int matchId,
                int cupRound = -1, bool isRelegationPlayoff = false, bool isWorldCup = false)
            {
                (Date, Team1Id, Team2Id, BestOf) = (date, team1Id, team2Id, bestOf);
                (CompetitionId, SeasonId, MatchId) = (competitionId, seasonId, matchId);
                CupRound = cupRound;
                IsWorldCup = isWorldCup;
                IsPromotionPlayoff = !IsCup;
                IsRelegationPlayoff = isRelegationPlayoff;
            }
        }

        public sealed class WelcomeLetter
        {
            public const string Sender = "CraftsmanGames";
            public const string TitleKey = "STRINGS.UI.EMAIL.WELCOME.TITLE";
            public const string ContentKey = "STRINGS.UI.EMAIL.WELCOME.CONTENT";
            public readonly DateTime Date;
            public bool IsRead { get; private set; }

            internal WelcomeLetter(DateTime date) => Date = date;

            public void MarkRead() => IsRead = true;
        }

        private const int PlayerClubId = int.MaxValue;
        public const int InitialCupPoints = 0;
        internal const string DefaultSecretaryName = "STRINGS.UI.STAFF.CLUBSECRETARY";
        private static readonly IReadOnlyDictionary<int, float> NoRelations =
            new ReadOnlyDictionary<int, float>(new Dictionary<int, float>());
        private readonly LegacyOpeningConfig config;
        private readonly LegacyStarterRoster bottomGenerator;
        private LegacyStarterRoster generator;
        private readonly LeagueTeam[] slots;
        private readonly IReadOnlyList<LegacyRegularSchedule.Fixture> bottomFixtures;
        private LegacyOpeningConfig openingConfig;
        private PromotionLeague openingCompanion;
        private LeagueTeam replacedTeam;
        private readonly int firstPlayerMemberId;
        private readonly LegacyOpeningStaff[] bottomCoaches, bottomObservers;
        private LegacyOpeningStaff[] coaches, observers;
        private IReadOnlyList<LegacyStarterRoster.Starter> playerDraft;
        private LegacyOpeningMobaTactics playerMobaTactics;
        private IReadOnlyDictionary<DateTime, PlayerFixture> firstPlayerFixtureByDay;
        private readonly Dictionary<PlayerFixture, LegacyOpeningMobaResult> matchResults = new();
        internal LegacyOpeningMobaDraft RunningMobaDraft { get; private set; }
        // Returning to the club keeps the picks and skill indices bound to this starting five.
        internal LegacyOpeningMobaDraft PreparedMobaDraft { get; set; }
        internal bool MobaLineupLocked => PreparedMobaDraft != null || RunningMobaDraft != null;
        private string[] entryPlayerNames;
        private LegacyCreateClubConfig editConfig;
        private readonly int gameSeed, unitySeed;
        private readonly List<Save.SetupStep> setupSteps = new();
        private LegacyOpeningScouting scouting;

        public ClubIdentity PlayerClub { get; private set; }
        private readonly IReadOnlyList<LeagueTeam> bottomTeams;
        public IReadOnlyList<LeagueTeam> Teams => openingCompanion?.TeamList ?? bottomTeams;
        public IReadOnlyList<LegacyRegularSchedule.Fixture> RegularFixtures => openingCompanion?.Fixtures ?? bottomFixtures;
        public IReadOnlyList<FriendlyFixture> FriendlyFixtures { get; private set; } = Array.Empty<FriendlyFixture>();
        public WelcomeLetter WelcomeMail { get; private set; }
        public LegacyOpeningSettings Settings { get; } = new();
        public LegacyOpeningMobaTactics.BanPickMode MobaBanPickMode { get; private set; } = LegacyOpeningMobaTactics.BanPickMode.Hand;
        public bool CanEditMobaPreferences => MobaBanPickMode == LegacyOpeningMobaTactics.BanPickMode.CustomAuto;
        public OpeningStage Stage { get; private set; }
        public LegacyOpeningStaff.Appointment? Coach { get; private set; }
        public LegacyOpeningStaff.Appointment? Observer { get; private set; }
        public LegacyOpeningStaff.IdentityEdit Secretary { get; private set; } =
            new(0, LegacyOpeningStaff.Role.Secretary, DefaultSecretaryName, "NONE", "secretary_1.png");
        public DateTime OpeningDate => LegacyOpeningConfig.StartDate;
        public long InitialFunds => OriginalManager?.funds ?? config.InitialFunds;
        public long Balance { get; private set; }
        private LegacyOpeningConstruction construction;
        internal LegacyOpeningConstruction Construction => construction ??= new LegacyOpeningConstruction(this);
        internal LegacyOpeningConstruction.Project FacilityMail =>
            Settings.IsEmailEnabled(LegacyOpeningSettings.EmailType.ClubFacilityRomeLevelUp) ? construction?.LastCompleted : null;
        private LegacyOpeningPayroll payroll;
        internal LegacyOpeningPayroll Payroll => payroll ??= new LegacyOpeningPayroll(this);
        internal bool MandatoryClubMailPending => (financeLedger?.HasPendingRisk ?? false) ||
            (facilityMaintenance?.HasPending ?? false) || publicity?.HasPending == true || endorsements?.HasPending == true || Payroll.HasPending || championAwards?.Pending == true || HasPendingCupRewards || HasPendingCupRegistration || HasPendingCupNotices ||
            HasPendingWinterTransfer || training?.HasPending == true || injuries?.HasPending == true ||
            mobaResearch?.HasPending == true || fpsResearch?.HasPending == true ||
            HasPendingTeamRelations || communication?.HasPending == true || matchMail?.HasPending == true || HasPendingSponsorMail ||
            staffRecruitment?.HasPending == true || leagueResultMail?.HasPendingTeamSeason == true || scouting?.HasPendingSeek == true ||
            memberEvents?.HasPending == true || HasPendingRetirementMail || HasPendingContractDeparture || UnpaidOutgoingSaleReceipts != 0 || UnconfirmedContractReminders != 0;
        internal int UnreadMailCount => (WelcomeMail is { IsRead: false } ? 1 : 0) +
            (FacilityMail is { ReportRead: false } ? 1 : 0) + (payroll?.UnreadCount ?? 0) + (financeLedger?.UnreadRiskCount ?? 0) +
            (facilityMaintenance?.UnreadCount ?? 0) + (publicity?.UnreadCount ?? 0) + (endorsements?.UnreadCount ?? 0) +
            (championAwards?.Unread ?? 0) + CupRewardsUnread + CupRegistrationUnread + CupNoticeUnread +
            WinterTransferUnread + LeagueSponsorUnread + (training?.UnreadCount ?? 0) + (injuries?.UnreadCount ?? 0) + (mobaResearch?.UnreadCount ?? 0) +
            (fpsResearch?.UnreadCount ?? 0) +
            TeamRelationsUnread + (communication?.UnreadCount ?? 0) + (memberEvents?.UnreadCount ?? 0) +
            (staffRecruitment?.Unread ?? 0) + (staffRecruitment?.ContractUnread ?? 0) + (scouting?.UnreadSeeks ?? 0) +
            (leagueResultMail?.UnreadCount ?? 0) + (matchMail?.UnreadCount ?? 0) + RetirementUnread + UnreadContractDepartures + UnpaidOutgoingSaleReceipts + UnconfirmedContractReminders;

        internal long MonthlyPayroll => AllPlayerMembers.Sum(member => member.Contract.MonthlySalary) +
            CoachesOn(staffPayDate).Concat(ObserversOn(staffPayDate)).Sum(staff => staff.MonthlySalary);
        private DateTime staffPayDate = LegacyOpeningConfig.StartDate;
        public int InitialCredit => OriginalManager is { hasCredit: true } ? OriginalManager.credit : config.InitialCredit;
        public int SupportedLeagueId => config.LeagueId;
        public int StartingLeagueId => openingConfig.LeagueId;
        internal bool StartsInHigherLeague => openingCompanion != null;
        private LeagueTeam[] OpeningSlots => openingCompanion?.Teams ?? slots;
        private ref LeagueTeam PlayerSlot => ref OpeningSlots[ActivePlayerSlot];
        public LegacyOpeningConfig.Game GameType => config.GameType;
        internal LegacyOpeningConfig.Finance FinanceLevel => config.FinanceLevel;
        internal LegacyOpeningScouting Scouting => scouting ??= new LegacyOpeningScouting(this, config.Scouting, gameSeed);
        public IReadOnlyList<LegacyOpeningConfig.LeagueOption> LeagueOptions => config.LeagueOptions;
        internal float RatingMagnification => config.Contracts.RatingMagnification;
        internal LegacyStarterGrowthRules.Catalog GrowthRules => config.StarterRules.Growth;
        internal LegacyStarterDevelopmentRules.Catalog DevelopmentRules => config.StarterRules.Development;
        internal LegacyOpeningMobaMatchInput.Rules MobaMatchRules => config.MobaMatchRules;
        internal LegacyCreateClubConfig IdentityEditConfig => editConfig ??= new LegacyCreateClubConfig();
        internal LeagueTeam PlayerTeam
        {
            get
            {
                if (Stage == OpeningStage.LeagueSelection)
                    throw new InvalidOperationException("Select the original league before reading the player lineup.");
                return PlayerSlot;
            }
        }

        public LegacyOpeningLeague(LegacyOpeningConfig config, ClubIdentity club, int gameSeed, int unitySeed)
        {
            this.gameSeed = gameSeed;
            this.unitySeed = unitySeed;
            this.config = config ?? throw new ArgumentNullException(nameof(config));
            Balance = config.InitialFunds;
            PlayerClub = club ?? throw new ArgumentNullException(nameof(club));
            if (club.Nation != config.Nation)
                throw new ArgumentException("The selected league configuration does not match the club's nation.", nameof(club));
            openingConfig = config;
            generator = bottomGenerator = new LegacyStarterRoster(config, gameSeed, unitySeed);
            if (!config.StarterRules.PlayerRegions.Any(region => region.Trim() == club.Region.Trim()))
                throw new ArgumentException($"'{club.Region}' is not an original region for '{club.Nation}'.", nameof(club));
            var clubIdentities = generator.CreateLeagueClubIdentity();
            (coaches, observers) = generator.CreateStaffPools();
            (bottomCoaches, bottomObservers) = (coaches, observers);
            var rosters = generator.CreateAiRosters();
            slots = new LeagueTeam[rosters.Length];
            int nextMemberId = 1;
            for (int i = 0; i < rosters.Length; i++)
            {
                var slot = config.ClubSlots[i];
                // Team and member IDs are local to the migrated league, not Unity 5 global save IDs.
                int teamId = i + 1;
                var members = rosters[i].Select(entry => new LeagueMember(nextMemberId++, teamId, entry.Member,
                    entry.Contract, 0, entry.Member.Growth.Personality, entry.Member.Growth.TeamClaims, NoRelations)).ToArray();
                slots[i] = new LeagueTeam(teamId, slot.ClubId, slot.ClubId, slot.Name, clubIdentities[i].Badge,
                    slot.Nation, clubIdentities[i].Region, members, CreateMobaTactics(config, slot, members.Length));
            }
            replacedTeam = slots[config.PlayerSlotIndex];
            firstPlayerMemberId = nextMemberId;
            bottomTeams = Array.AsReadOnly(slots);
            bottomFixtures = LegacyRegularSchedule.BuildFirstSeason(config, OpeningDate);
        }

        internal bool CanStartInLeague(int leagueId) => LeagueOptions.Any(option => option.Id == leagueId);

        internal IReadOnlyList<LeagueTeam> GetOpeningLeagueTeams(int leagueId) => leagueId == config.LeagueId ? bottomTeams :
            (leagueId == config.HigherLeagueId ? GetMiddleRoster() : GetTopRoster()).TeamList;

        public void SelectLeague(int leagueId) => SelectOpeningLeague(leagueId, null);

        internal void SelectOpeningLeague(int leagueId, IReadOnlyList<PlayerEdit> savedIdentities)
        {
            RequireStage(OpeningStage.LeagueSelection);
            if (!CanStartInLeague(leagueId))
                throw new NotSupportedException($"Team setup for league {leagueId} is not migrated.");
            if (leagueId != StartingLeagueId)
            {
                if (leagueId == config.LeagueId)
                {
                    openingConfig = config;
                    openingCompanion = null;
                    generator = bottomGenerator;
                    (coaches, observers) = (bottomCoaches, bottomObservers);
                }
                else
                {
                    var division = leagueId == config.HigherLeagueId ? GetMiddleRoster() : GetTopRoster();
                    openingConfig = LegacyOpeningConfig.Load(config.Nation, GameType, division.Config.Level, FinanceLevel);
                    openingCompanion = division;
                    generator = new LegacyStarterRoster(openingConfig, gameSeed ^ leagueId, unitySeed ^ leagueId);
                    (coaches, observers) = generator.CreateStaffPools();
                }
                replacedTeam = PlayerSlot;
                playerMobaTactics = null;
            }
            bool firstSelection = playerDraft == null;
            playerDraft = firstSelection ? generator.CreateTeamInitDraft() : generator.Reroll(playerDraft);
            if (savedIdentities != null)
            {
                if (!firstSelection || savedIdentities.Count != playerDraft.Count ||
                    savedIdentities.Any(identity => identity.Nation != config.Nation))
                    throw new InvalidDataException("Saved opening identities do not match the first roster selection.");
                playerDraft = Array.AsReadOnly(playerDraft.Select((member, index) =>
                    member.WithIdentity(member.PlayerIdentity.WithEdits(savedIdentities[index]))).ToArray());
            }
            PlayerSlot = MakePlayerTeam(confirmed: false);
            entryPlayerNames = playerDraft.Select(member => member.PlayerIdentity.Name).ToArray();
            Stage = OpeningStage.TeamSetup;
            Coach = DrawStaff(coaches);
            Observer = DrawStaff(observers);
            setupSteps.Add(new Save.SetupStep
            {
                operation = Save.Operation.Select,
                selectedLeagueId = leagueId,
                // The first name draw depends on the Lua nation pool's enumeration order.
                players = firstSelection
                    ? CapturePlayerEdits().Select(edit => new Save.PlayerEdit(edit)).ToArray() : null
            });
        }

        public (IReadOnlyList<float> RoleWidths, float TotalWidth) GetLeagueSkillChart(int leagueId, float maxWidth)
        {
            RequireStage(OpeningStage.LeagueSelection);
            if (!CanStartInLeague(leagueId))
                throw new NotSupportedException($"AI rosters for league {leagueId} are not migrated.");
            if (maxWidth < 0 || float.IsNaN(maxWidth) || float.IsInfinity(maxWidth))
                throw new ArgumentOutOfRangeException(nameof(maxWidth));

            var teams = GetOpeningLeagueTeams(leagueId);
            var widths = new float[5];
            for (int i = 0; i < widths.Length; i++)
            {
                float cost = 0;
                foreach (LeagueTeam team in teams)
                    if (i < team.Members.Count)
                        cost += team.Members[i].Draft.Development.SkillCost;
                widths[i] = maxWidth * cost / 100f / teams.Count;
            }
            return (Array.AsReadOnly(widths), widths.Aggregate(0f, (sum, width) => sum + width) / widths.Length);
        }

        public void Reroll()
        {
            RequireStage(OpeningStage.TeamSetup);
            playerDraft = generator.Reroll(playerDraft);
            PlayerSlot = MakePlayerTeam(confirmed: false);
            RecordSetup(Save.Operation.Reroll);
        }

        public void BackToLeagueSelection()
        {
            RequireStage(OpeningStage.TeamSetup);
            // UITeamInit.Back restores the AI IDs first, then writes the recorded names to those slots.
            var restoredMembers = replacedTeam.Members.ToArray();
            for (int i = 0; i < Math.Min(restoredMembers.Length, entryPlayerNames.Length); i++)
            {
                var member = restoredMembers[i];
                restoredMembers[i] = member.WithDraft(member.Draft.WithIdentity(
                    member.Draft.PlayerIdentity.WithName(entryPlayerNames[i])));
            }
            replacedTeam = replacedTeam.WithMembers(restoredMembers);
            PlayerSlot = replacedTeam;
            Coach = null;
            Observer = null;
            Stage = OpeningStage.LeagueSelection;
            RecordSetup(Save.Operation.Back);
        }

        public PlayerEdit[] CapturePlayerEdits()
        {
            RequireStage(OpeningStage.TeamSetup);
            return playerDraft.Select(member => new PlayerEdit(member.PlayerIdentity)).ToArray();
        }

        public PlayerEditRejection ApplyPlayerEdits(IReadOnlyList<PlayerEdit> edits)
        {
            RequireStage(OpeningStage.TeamSetup);
            if (edits == null || edits.Count != playerDraft.Count)
                throw new ArgumentException("Player edits must cover the current opening roster.", nameof(edits));

            var editConfig = IdentityEditConfig;
            foreach (var edit in edits)
            {
                if (edit.Nickname == null || edit.FirstName == null || edit.LastName == null || edit.CustomFigure == null ||
                    !editConfig.Nations.Any(nation => nation.Code == edit.Nation) ||
                    (edit.CustomFigure.Length > 0 && !LegacyRosterPortraits.IsPlayerPortrait(edit.CustomFigure)))
                    throw new ArgumentException("A player edit is incomplete or has an unknown nationality or portrait.", nameof(edits));
            }

            var draft = playerDraft.ToArray();
            var members = PlayerTeam.Members.ToArray();
            var rejection = PlayerEditRejection.None;
            for (int i = 0; i < edits.Count; i++)
            {
                var edit = edits[i];
                if (editConfig.IsSensitive(edit.Nickname))
                    rejection |= PlayerEditRejection.Nickname;
                if (editConfig.IsSensitive(edit.FirstName))
                    rejection |= PlayerEditRejection.FirstName;
                if (editConfig.IsSensitive(edit.LastName))
                    rejection |= PlayerEditRejection.LastName;
                if (rejection != PlayerEditRejection.None)
                    break; // The original leaves the already-applied rows committed.

                draft[i] = draft[i].WithIdentity(draft[i].PlayerIdentity.WithEdits(edit));
                members[i] = members[i].WithDraft(draft[i]);
            }
            playerDraft = Array.AsReadOnly(draft);
            PlayerSlot = PlayerTeam.WithMembers(members);
            setupSteps.Add(new Save.SetupStep
            {
                operation = Save.Operation.EditPlayers,
                players = edits.Select(edit => new Save.PlayerEdit(edit)).ToArray()
            });
            return rejection;
        }

        public void RerollCoach()
        {
            RequireStage(OpeningStage.TeamSetup);
            Coach = DrawStaff(coaches);
            RecordSetup(Save.Operation.Coach);
        }

        public void RerollObserver()
        {
            RequireStage(OpeningStage.TeamSetup);
            Observer = DrawStaff(observers);
            RecordSetup(Save.Operation.Observer);
        }

        private LegacyOpeningStaff.Appointment DrawStaff(LegacyOpeningStaff[] pool) =>
            new(generator.DrawStaff(pool), replacedTeam.Id, openingConfig.Contracts);

        private void RecordSetup(Save.Operation operation) => setupSteps.Add(new Save.SetupStep { operation = operation });

        public LegacyOpeningStaff.IdentityEdit[] CaptureStaffEdits()
        {
            RequireStage(OpeningStage.TeamSetup);
            return new[]
            {
                Secretary,
                Coach.Value.Staff.CaptureIdentity(LegacyOpeningStaff.Role.Coach),
                Observer.Value.Staff.CaptureIdentity(LegacyOpeningStaff.Role.Observer),
            };
        }

        public bool ApplyStaffEdits(IReadOnlyList<LegacyOpeningStaff.IdentityEdit> edits)
        {
            var current = CaptureStaffEdits();
            if (edits == null || edits.Count != current.Length)
                throw new ArgumentException("Staff edits must cover the current opening appointments.", nameof(edits));

            var editConfig = IdentityEditConfig;
            for (int i = 0; i < edits.Count; i++)
            {
                var edit = edits[i];
                if (edit.StaffId != current[i].StaffId || edit.StaffRole != current[i].StaffRole ||
                    edit.Name == null || (edit.Nation != current[i].Nation && !editConfig.Nations.Any(n => n.Code == edit.Nation)) ||
                    !LegacyRosterPortraits.IsStaffPortrait(edit.StaffRole, edit.Portrait))
                    throw new ArgumentException("A staff edit is stale or has an invalid identity.", nameof(edits));
            }

            setupSteps.Add(new Save.SetupStep
            {
                operation = Save.Operation.EditStaff,
                staff = edits.Select(edit => new Save.StaffEdit(edit)).ToArray()
            });
            for (int i = 0; i < edits.Count; i++)
            {
                var edit = edits[i];
                if (editConfig.IsSensitive(edit.Name))
                    return false; // As in the player editor, earlier accepted identities remain applied.

                switch (edit.StaffRole)
                {
                    case LegacyOpeningStaff.Role.Secretary:
                        Secretary = edit;
                        break;
                    case LegacyOpeningStaff.Role.Coach:
                        Coach.Value.Staff.ApplyIdentity(edit);
                        break;
                    case LegacyOpeningStaff.Role.Observer:
                        Observer.Value.Staff.ApplyIdentity(edit);
                        break;
                }
            }
            return true;
        }

        public void ConfirmTeam()
        {
            RequireStage(OpeningStage.TeamSetup);
            var lineup = MakePlayerTeam(confirmed: true);
            var friendlyFixtures = AlignOriginalFriendlies(BuildWelcomeFriendlies(lineup.Id));
            firstPlayerFixtureByDay = IndexPlayerFixtures(RegularFixtures, lineup.OriginalSlotClubId, friendlyFixtures);
            PlayerSlot = lineup;
            FriendlyFixtures = friendlyFixtures;
            if (OriginalManager == null && Settings.IsEmailEnabled(LegacyOpeningSettings.EmailType.Welcome))
                WelcomeMail = new WelcomeLetter(OpeningDate);
            Stage = OpeningStage.Confirmed;
            if (OriginalManager != null)
                ApplyOriginalTeam();
        }

        internal Save.Checkpoint CaptureCheckpoint(DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            return Save.Capture(this, day, gameSeed, unitySeed, setupSteps);
        }

        internal bool TryLockMobaDraft(LegacyOpeningMobaDraft draft)
        {
            if (RunningMobaDraft != null)
                return false;
            RunningMobaDraft = draft;
            return true;
        }

        internal void UnlockMobaDraft(LegacyOpeningMobaDraft draft)
        {
            if (RunningMobaDraft == draft)
                RunningMobaDraft = null;
        }

        public bool TryRecordMobaResult(LegacyOpeningMobaMatchInput input, LegacyMobaMatchClock clock,
            LegacyOpeningMobaResult.TeamTotals player, LegacyOpeningMobaResult.TeamTotals opponent,
            LegacyOpeningMobaResult.Scorecard statistics = null)
        {
            if (GameType != LegacyOpeningConfig.Game.MOBA)
                return false;
            if (input == null)
                throw new ArgumentNullException(nameof(input));
            if (clock == null)
                throw new ArgumentNullException(nameof(clock));
            if (!GetScheduledPlayerFixtures(input.Fixture.Date).Contains(input.Fixture))
                throw new ArgumentException("The simulated fixture does not belong to this opening league.", nameof(input));
            if (FindUnfinishedPlayerFixture(input.Fixture.Date, _ => false) != input.Fixture ||
                input.GameNumber != GetNextMobaGameNumber(input.Fixture))
                return false;
            if (clock.Result is not { } finish)
                throw new InvalidOperationException("The simulator must finish before recording a result.");
            if (input.Fixture.IsCup)
                CupSponsors.Lock(input.Fixture);
            var result = new LegacyOpeningMobaResult(input.Fixture, input.Seed,
                finish.WinnerSide, clock.TickCount, finish.Reason, player, opponent, statistics, input.GameNumber)
            {
                FirstClub = new RecordedClub(GetMatchTeam(input.Fixture.Team1Id)),
                SecondClub = new RecordedClub(GetMatchTeam(input.Fixture.Team2Id))
            };
            bool recorded = RecordMobaGame(result);
            if (recorded && statistics != null)
            {
                var gains = MobaResearch.RecordGame(input, finish.WinnerSide);
                result.Development = Training.RecordGame(result).Select(entry =>
                    gains.TryGetValue(entry.MemberId, out var gain) ? entry.WithUnderstanding(gain) : entry).ToArray();
                if (matchResults.ContainsKey(input.Fixture))
                {
                    Injuries.RecordSeries(input.Fixture);
                    bool won = result.WinnerTeamId == PlayerTeam.Id;
                    if (GetMobaGames(input.Fixture).All(game => game.Statistics != null))
                        result.MatchMorale = TeamRelations.RecordSeriesMorale(input.Fixture, won);
                    else
                        // A totals-only game cannot establish first appearances. Keep the legacy decider rule.
                        TeamRelations.RecordMatchMorale(input.Fixture, won, statistics.Player.Select(line =>
                            (line.MemberId, LegacyOpeningTraining.MatchRating(line.Kills, line.Deaths, line.Assists))));
                }
            }
            if (recorded && input.Fixture.IsWorldCup && matchResults.ContainsKey(input.Fixture))
                RecordWorldCupPlayerResult(input.Fixture);
            else if (recorded && input.Fixture.IsCup && !input.Fixture.IsWorldCup)
                AdvanceOpeningCupThrough(input.Fixture.Date);
            if (recorded && input.Fixture.IsPromotionPlayoff && !input.Fixture.IsRelegationPlayoff &&
                matchResults.TryGetValue(input.Fixture, out var completed) && completed.WinnerTeamId == PlayerTeam.Id)
                leagueSponsors?.RecordPlayoffWin(input.Fixture.Date.Date);
            return recorded;
        }

        public LegacyOpeningMobaResult GetMobaResult(PlayerFixture fixture)
        {
            RequireStage(OpeningStage.Confirmed);
            if (fixture == null)
                throw new ArgumentNullException(nameof(fixture));
            return matchResults.TryGetValue(fixture, out var result) ? result : null;
        }

        internal PlayerFixture GetScheduledPlayerFixture(DateTime day) => GetScheduledPlayerFixtures(day).FirstOrDefault();

        internal IEnumerable<PlayerFixture> GetScheduledPlayerFixtures(DateTime day)
        {
            RequireStage(OpeningStage.Confirmed);
            if (GetLeagueOrFriendlyFixture(day.Date) is { } leagueFixture)
                yield return leagueFixture;
            foreach (var fixture in GetOpeningCupFixtures(day.Date).Concat(GetWorldCupPlayerFixtures(day.Date))
                .OrderBy(match => match.SeasonId).ThenBy(match => match.MatchId))
                yield return fixture;
        }

        internal PlayerFixture FindScheduledPlayerFixture(DateTime date, int seasonId, int matchId) =>
            GetScheduledPlayerFixtures(date).SingleOrDefault(fixture =>
                fixture.Date == date && fixture.SeasonId == seasonId && fixture.MatchId == matchId);

        private PlayerFixture GetLeagueOrFriendlyFixture(DateTime day)
        {
            if (firstPlayerFixtureByDay.TryGetValue(day, out var fixture))
                return fixture;
            if (GameType == LegacyOpeningConfig.Game.FPS && day < NextSeasonStartDate)
                return day > RegularSeasonEndDate && GetPromotionPlayoff() is { } openingPlayoff &&
                    day == openingPlayoff.Date.Date ? openingPlayoff : null;
            if (day >= FirstCareerSeasonStartDate)
                return GetCareerSeasonPlayerFixture(day);
            if (day >= Summer2023StartDate)
                return GetSummer2023PlayerFixture(day) ??
                    (GetSummer2023PlayoffDate(day)?.Date == day ? GetSummer2023Playoff() : null);
            if (day >= Spring2023StartDate)
                return GetSpring2023PlayerFixture(day) ??
                    (GetSpring2023PlayoffDate(day)?.Date == day ? GetSpring2023Playoff() : null);
            if (day >= Summer2022StartDate)
                return GetSummer2022PlayerFixture(day) ??
                    (GetSummer2022PlayoffDate(day)?.Date == day ? GetSummer2022Playoff() : null);
            if (day >= Spring2022StartDate)
                return GetSpring2022PlayerFixture(day) ??
                    (GetSpring2022PlayoffDate(day)?.Date == day ? GetSpring2022Playoff() : null);
            if (day >= Summer2021StartDate)
                return GetSummer2021PlayerFixture(day) ??
                    (GetSummer2021PlayoffDate(day)?.Date == day ? GetSummer2021Playoff() : null);
            if (day >= Spring2021StartDate)
                return GetSpring2021PlayerFixture(day) ??
                    (GetSpring2021PlayoffDate(day)?.Date == day ? GetSpring2021Playoff() : null);
            if (day >= Summer2020StartDate)
                return GetSummer2020PlayerFixture(day) ??
                    (GetSummer2020PlayoffDate(day)?.Date == day ? GetSummer2020Playoff() : null);
            if (day >= Spring2020StartDate)
                return GetSpring2020PlayerFixture(day) ??
                    (GetSpring2020PlayoffDate(day)?.Date == day ? GetSpring2020Playoff() : null);
            if (day >= Summer2019StartDate)
                return GetSummer2019PlayerFixture(day) ??
                    (GetSummer2019PlayoffDate(day)?.Date == day ? GetSummer2019Playoff() : null);
            if (day >= Spring2019StartDate)
                return GetSpring2019PlayerFixture(day) ??
                    (GetSpring2019PlayoffDate(day)?.Date == day ? GetSpring2019Playoff() : null);
            if (day >= Summer2018StartDate)
                return GetSummer2018PlayerFixture(day) ??
                    (GetSummer2018PlayoffDate(day)?.Date == day ? GetSummer2018Playoff() : null);
            if (day >= WinterSeasonStartDate)
                return GetSpring2018PlayerFixture(day) ??
                    (GetSpring2018PlayoffDate(day)?.Date == day ? GetSpring2018Playoff() : null);
            if (day >= NextSeasonStartDate)
            {
                if (GetNextSeasonFixtures(day).Count > 0 && secondSeasonPlayerFixtures.TryGetValue(day, out fixture))
                    return fixture;
                return GetWinterPlayoffDate(day)?.Date == day ? GetWinterPlayoff() : null;
            }
            return day >= RegularSeasonEndDate && GetPromotionPlayoff() is { } playoff && playoff.Date.Date == day
                ? playoff : null;
        }

        internal bool RestoreMobaResult(LegacyOpeningMobaResult result)
        {
            bool recorded = RecordMobaGame(result);
            if (recorded && result.Fixture.IsWorldCup && matchResults.ContainsKey(result.Fixture))
                RecordWorldCupPlayerResult(result.Fixture);
            return recorded;
        }

        public PlayerFixture GetDuePlayerFixture(DateTime currentDate, Predicate<PlayerFixture> isFinished)
        {
            RequireStage(OpeningStage.Confirmed);
            if (isFinished == null)
                throw new ArgumentNullException(nameof(isFinished));
            return FindUnfinishedPlayerFixture(currentDate.Date, isFinished);
        }

        public LegacyOpeningMobaDraft CreateDueMobaDraft(DateTime currentDate, Predicate<PlayerFixture> isFinished)
        {
            if (GameType != LegacyOpeningConfig.Game.MOBA)
                throw new InvalidOperationException("This opening league does not use a MOBA draft.");
            if (NeedsStartingPlayers)
                throw new InvalidOperationException("A competitive lineup requires five registered players.");
            var fixture = GetDuePlayerFixture(currentDate, isFinished);
            if (fixture == null)
                throw new InvalidOperationException("There is no unfinished opening MOBA fixture on this day.");
            return new LegacyOpeningMobaDraft(this, fixture);
        }

        public void SetMobaBanPickMode(LegacyOpeningMobaTactics.BanPickMode mode)
        {
            RequireStage(OpeningStage.Confirmed);
            if (!Enum.IsDefined(typeof(LegacyOpeningMobaTactics.BanPickMode), mode))
                throw new ArgumentOutOfRangeException(nameof(mode));
            MobaBanPickMode = mode;
        }

        public void ExchangeMobaStarters(int first, int second)
        {
            RequireStage(OpeningStage.Confirmed);
            if (MobaLineupLocked)
                throw new InvalidOperationException("The starting lineup is locked during the draft and match.");
            if (first < 0 || first >= PlayerTeam.Members.Count)
                throw new ArgumentOutOfRangeException(nameof(first));
            if (second < 0 || second >= PlayerTeam.Members.Count)
                throw new ArgumentOutOfRangeException(nameof(second));
            if (first == second)
                return;

            var team = PlayerTeam;
            var members = team.Members.ToArray();
            (members[first], members[second]) = (members[second], members[first]);
            team.MobaTactics?.ExchangeMembers(first, second);
            PlayerSlot = team.WithMembers(members);
        }

        public PlayerFixture GetNextPlayerFixture(DateTime currentDate, Predicate<PlayerFixture> isFinished)
        {
            RequireStage(OpeningStage.Confirmed);
            if (isFinished == null)
                throw new ArgumentNullException(nameof(isFinished));
            var day = currentDate.Date;
            var lastDay = GetCalendarEndDate(day);
            if (day < NextSeasonStartDate && lastDay >= NextSeasonStartDate)
                lastDay = NextSeasonStartDate.AddDays(-1);
            while (day <= lastDay)
            {
                var match = FindUnfinishedPlayerFixture(day, isFinished);
                if (match != null)
                    return match;
                day = day.AddDays(1);
            }
            return null;
        }

        public (string MediaKey, string DescriptionKey, bool PrefersPlayer) GetMobaMediaPrediction(PlayerFixture fixture)
        {
            RequireStage(OpeningStage.Confirmed);
            if (fixture == null)
                throw new ArgumentNullException(nameof(fixture));
            if (!GetScheduledPlayerFixtures(fixture.Date).Contains(fixture))
                throw new ArgumentException("The selected fixture does not belong to this opening league.", nameof(fixture));
            var opponent = GetMatchTeam(fixture.Team2Id);
            return config.MatchMedia.Predict(fixture.Date, PlayerTeam, opponent);
        }

        private PlayerFixture FindUnfinishedPlayerFixture(DateTime day, Predicate<PlayerFixture> isFinished) =>
            GetScheduledPlayerFixtures(day).FirstOrDefault(match => !matchResults.ContainsKey(match) &&
                !fpsPlayerResults.ContainsKey(match) && !isFinished(match));

        private IReadOnlyDictionary<DateTime, PlayerFixture> IndexPlayerFixtures(
            IReadOnlyList<LegacyRegularSchedule.Fixture> schedule, int playerSlotClubId, IReadOnlyList<FriendlyFixture> friendlies)
        {
            var byDay = new Dictionary<DateTime, PlayerFixture>();
            // EMTeam appends friendlies after league fixtures, then the day gate considers only the first entry.
            foreach (var fixture in schedule)
            {
                var (club1, club2) = fixture.GetClubModeSides(playerSlotClubId);
                if (club1 == playerSlotClubId)
                    byDay.TryAdd(fixture.Date.Date,
                        new PlayerFixture(fixture, ResolveFixtureClub(club1).Id, ResolveFixtureClub(club2).Id));
            }
            foreach (var fixture in friendlies)
                byDay.TryAdd(fixture.Date.Date, new PlayerFixture(fixture));
            return byDay;
        }

        private IReadOnlyList<FriendlyFixture> BuildWelcomeFriendlies(int playerTeamId)
        {
            var candidates = new List<int>();
            foreach (int clubId in config.FriendlyOpponentClubIds)
            {
                var team = OpeningSlots.FirstOrDefault(entry => entry.ClubId == clubId);
                if (team != null && team.Id != playerTeamId && !candidates.Contains(team.Id))
                    candidates.Add(team.Id);
            }
            if (candidates.Count < 2)
            {
                // The first season signs the league teams up in reverse configuration order.
                for (int i = OpeningSlots.Length - 1; i >= 0; i--)
                    if (OpeningSlots[i].Id != playerTeamId && !candidates.Contains(OpeningSlots[i].Id))
                        candidates.Add(OpeningSlots[i].Id);
            }

            var (first, second) = generator.DrawFriendlyOpponents(candidates);
            return Array.AsReadOnly(new[]
            {
                new FriendlyFixture(playerTeamId, first, OpeningDate.AddDays(3).AddHours(8)),
                new FriendlyFixture(playerTeamId, second, OpeningDate.AddDays(7).AddHours(8)),
            });
        }

        public LeagueTeam ResolveFixtureClub(int originalSlotClubId) =>
            slots.FirstOrDefault(team => team.OriginalSlotClubId == originalSlotClubId) ??
            promotionLeague?.Teams.FirstOrDefault(team => team.OriginalSlotClubId == originalSlotClubId) ??
            topLeague?.Teams.FirstOrDefault(team => team.OriginalSlotClubId == originalSlotClubId) ??
            throw new ArgumentOutOfRangeException(nameof(originalSlotClubId), originalSlotClubId, "No league slot for this club.");

        private LeagueTeam MakePlayerTeam(bool confirmed)
        {
            var members = new LeagueMember[playerDraft.Count];
            float captain = playerDraft[0].Growth.Personality;
            float[] personalities = playerDraft.Select((member, index) =>
                confirmed && index > 0 ? generator.DrawTeammatePersonality(captain) : member.Growth.Personality).ToArray();
            for (int i = 0; i < members.Length; i++)
            {
                LegacyStarterRoster.Starter draft = playerDraft[i];
                IReadOnlyList<int> claims = draft.Growth.TeamClaims;
                IReadOnlyDictionary<int, float> relations = NoRelations;
                if (confirmed)
                {
                    claims = Array.AsReadOnly(claims.Where(id => !config.StarterRules.Growth.IsTeammateClaim(id)).ToArray());
                    var values = new Dictionary<int, float>();
                    for (int j = 0; j < members.Length; j++)
                    {
                        if (j == i)
                            continue;
                        float delta = Math.Abs(personalities[i] - personalities[j]);
                        float wrap = Math.Min(personalities[i], personalities[j]) + 150f -
                            Math.Max(personalities[i], personalities[j]);
                        values.Add(firstPlayerMemberId + j, Math.Min(delta, wrap));
                    }
                    relations = new ReadOnlyDictionary<int, float>(values);
                }
                members[i] = new LeagueMember(firstPlayerMemberId + i, replacedTeam.Id, draft,
                    openingConfig.Contracts.CreatePlayer(draft, OpeningDate), 5, personalities[i], claims, relations);
            }
            // The original reuses the AI team object and replaces its members, not its tactics or preferences.
            playerMobaTactics ??= CreateMobaTactics(openingConfig, openingConfig.ClubSlots[ActivePlayerSlot], members.Length);
            return new LeagueTeam(replacedTeam.Id, PlayerClubId, replacedTeam.OriginalSlotClubId, PlayerClub.Name,
                PlayerClub.BadgeFigure, PlayerClub.Nation, PlayerClub.Region, members, playerMobaTactics);
        }

        private static LegacyOpeningMobaTactics CreateMobaTactics(LegacyOpeningConfig definition,
            LegacyOpeningConfig.ClubSlot slot, int rosterSize) =>
            definition.GameType == LegacyOpeningConfig.Game.FPS ? null :
                new(definition.MobaTactics[slot.TeamTemplateId], rosterSize, definition.StarterRules.Development);

        private void RequireStage(OpeningStage expected)
        {
            if (Stage != expected)
                throw new InvalidOperationException($"Opening stage is {Stage}; expected {expected}.");
        }
    }
}
