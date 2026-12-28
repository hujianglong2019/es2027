using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace ESportsClub.Club
{
    // EMGame_A4 SaveLoad/SaveSystem and Career/SaveLoad/SaveSystem. Preview only.
    // Never construct a type named by a save. The game graph is not a Unity 6 checkpoint.
    internal sealed class LegacyOriginalSavePreview
    {
        private const int Signature = 1932684653;
        private const int Version = 5;
        private const int GameLimit = 268435456;
        private const int BodyPreviewLimit = 64 * 1024;
        private const int SummaryLimit = 1024 * 1024;
        private const string Folder = "OriginalCopies";
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        // Game/Define/EMNation.cs uses explicit numbers, not alphabetical or dropdown order.
        private static readonly string[] NationCodes =
        {
            "NONE", "AFG", "ARG", "AUS", "AUT", "BLR", "BEL", "BIH", "BRA", "CAN", "CHI",
            "CHN", "COL", "CRO", "CZE", "DEN", "EGY", "FIN", "FRA", "GER", "GRE",
            "HKG", "HUN", "IND", "IDN", "IRE", "ISR", "ITA", "JPN", "JOR", "KAZ",
            "PRK", "KOR", "MEX", "MGL", "NED", "NZL", "NOR", "PER", "PHI", "POL",
            "POR", "ROU", "RUS", "KSA", "SVK", "ESP", "RSA", "SIN", "SWE", "SUI",
            "TUN", "TPE", "THA", "TUR", "UKR", "UAE", "UK", "USA", "URU", "VIE"
        };
        private static readonly string[] StoryPositions = { "Top", "Jungle", "Mid", "Adc", "Support" };

        internal string Name { get; private set; }
        internal DateTime Day { get; private set; }
        internal long Funds { get; private set; }
        internal int Level { get; private set; }
        internal int Followers { get; private set; }
        internal int SaveIndex { get; private set; }
        internal string Competition { get; private set; }
        internal string TimeBlock { get; private set; }
        internal bool Story { get; private set; }
        internal DateTime BodyDay { get; private set; }
        internal DateTime StartDay { get; private set; }
        internal int PlayerClubId { get; private set; }
        internal int StoryDayIndex { get; private set; }
        internal int ScheduleIndex { get; private set; }
        internal int EventIndex { get; private set; }
        internal int Stamina { get; private set; }
        internal int StaminaLimit { get; private set; }
        internal int LadderScore { get; private set; }
        internal int Salary { get; private set; }
        internal int CharacterPoints { get; private set; }
        internal int GamerPoints { get; private set; }
        internal int SkillLimit { get; private set; }
        internal int TeamIndex { get; private set; }
        internal bool HasManagerFinance { get; private set; }
        internal bool HasFinanceStatus { get; private set; }
        internal long SalaryBudget { get; private set; }
        internal long SalaryUsed { get; private set; }
        internal long TransferBudget { get; private set; }
        internal long TransferUsed { get; private set; }
        internal long SpentFunds { get; private set; }
        internal int Credit { get; private set; }
        internal int CupPoints { get; private set; }
        internal int FinanceStatusCode { get; private set; }
        internal int? SponsorContractId { get; private set; }
        internal int SponsorContractLevel { get; private set; }
        internal DateTime SponsorStart { get; private set; }
        internal DateTime SponsorEnd { get; private set; }
        internal int? CoachSlots { get; private set; }
        internal int? AnalystSlots { get; private set; }
        internal int[] CoachIds { get; private set; }
        internal int[] AnalystIds { get; private set; }
        internal int[] HeroBans { get; private set; }
        internal int[] JoinedCupIds { get; private set; }
        internal int[] CooperativeGroups { get; private set; }
        internal int[] OpposingGroups { get; private set; }
        internal int? RecoveryLevel { get; private set; }
        internal int? TransferPoolLimit { get; private set; }
        internal int FacilityLevel { get; private set; }
        internal int ConstructionRoom { get; private set; }
        internal int ConstructionDays { get; private set; }
        internal int NationId { get; private set; }
        internal string NationCode { get; private set; }
        internal string Region { get; private set; }
        internal string CurrentNation { get; private set; }
        internal string CurrentRegion { get; private set; }
        internal string GameVersion { get; private set; }
        internal int SaveType { get; private set; }
        internal bool Tutorial { get; private set; }
        private bool hasTutorial;
        internal string StoryTeam { get; private set; }
        internal string StoryTeamTitle { get; private set; }
        internal long[] DirectoryIds { get; private set; }
        // Local NRBF object numbers are meaningful only within this block. A key match
        // does not certify the referenced object's contents or make the copy playable.
        private Dictionary<long, int> directoryTargets;
        internal uint? CoachId { get; private set; }
        internal uint? PlayerRoleId { get; private set; }
        internal int? CoachReference { get; private set; }
        internal readonly struct NpcRole
        {
            internal readonly uint Id, RoleId;
            internal readonly int Level;
            internal NpcRole(uint id, uint role, int level) => (Id, RoleId, Level) = (id, role, level);
        }
        internal NpcRole[] NpcRoles { get; private set; }
        internal int? PlayerClubReference { get; private set; }
        internal int?[] MemberReferences { get; private set; }
        internal int?[] InvitationReferences { get; private set; }

        private void LinkDirectory()
        {
            if (directoryTargets == null)
                return;
            int? Lookup(long key) => directoryTargets.TryGetValue(key, out int id) ? id : null;
            if (!Story)
            {
                // A club can carry both projects. Validate every decoded lineup, even
                // when this save will only display the other project's settings.
                foreach (var pair in settingSlots)
                    if (pair.Key.Element == "FpsTacticSetting" && pair.Value.All(fpsSlots.ContainsKey) &&
                        pair.Value.Select(id => fpsSlots[id].Index).Distinct().Count() != pair.Value.Length)
                        throw new InvalidDataException("Duplicate FPS player slot.");
                PlayerClubReference = Lookup(PlayerClubId);
                if (StaffIds != null)
                {
                    var staff = new HashSet<long>(StaffIds);
                    UnlistedCoachIds = CoachIds?.Where(id => !staff.Contains(id)).ToArray();
                    UnlistedAnalystIds = AnalystIds?.Where(id => !staff.Contains(id)).ToArray();
                    // A directory key alone cannot prove club ownership. A profile may
                    // be queued beyond the prefix even if the staff list was decoded.
                    bool OtherClub(int id) => StaffProfiles.TryGetValue(id, out var profile) && profile.Club != PlayerClubId;
                    OtherClubCoachIds = CoachIds?.Where(OtherClub).ToArray();
                    OtherClubAnalystIds = AnalystIds?.Where(OtherClub).ToArray();
                }
                // EMGame.GetPlayerTeam indexes ClubData.teams. The global player directory
                // includes other clubs and retired IDs have a separate table.
                if (PlayerClubTeams != null && (uint)TeamIndex < PlayerClubTeams.Length)
                {
                    int selected = PlayerClubTeams[TeamIndex];
                    CurrentTeamId = selected;
                    // A reference array may fit the preview while its rows do not.
                    // Only expose a complete collection for this club and project.
                    if (playerTeamProfiles.Contains(selected))
                    {
                        if (Project == "FPS")
                        {
                            ResolveFpsLineup(selected);
                            if (settingSlots.TryGetValue((selected, "FpsTacticsData"), out var maps) && maps.All(mapDetails.ContainsKey))
                            {
                                CurrentFpsMaps = maps.Select(id => mapDetails[id]).ToArray();
                                CurrentFpsMapIds = CurrentFpsMaps.Select(map => map.MapId).ToArray();
                                foreach (var map in CurrentFpsMaps)
                                    map.Groups = ResolveActionGroups(map.TacticObject);
                            }
                            if (settingSlots.TryGetValue((selected, "FpsTacticDataPower"), out var ratings) && ratings.All(powers.ContainsKey))
                                CurrentFpsPowers = ratings.Select(id => powers[id]).ToArray();
                        }
                        else if (settingSlots.TryGetValue((selected, "MobaTacticSetting"), out var settings) &&
                            settings.All(id => id == 0 || mentalities.ContainsKey(id)))
                            CurrentMobaMentalities = settings.Select(id => id == 0 ? (int?)null : mentalities[id]).ToArray();
                    }
                    if (playerTeamProfiles.Contains(selected) && teamTactics.TryGetValue(selected, out var tactics))
                        CurrentTeamTactics = tactics;
                    if (playerTeamProfiles.Contains(selected) && benchPicks.TryGetValue(selected, out var rows) && rows.All(row => row != null))
                        CurrentBenchPicks = rows;
                    if (Project == "MOBA" && playerTeamProfiles.Contains(selected))
                    {
                        // Missing rows differ from stored empty arrays. Keep lane order and raw IDs.
                        var draft = DraftFields.Select(field =>
                            lineups.TryGetValue((selected, Project, field), out var values) ? values : null).ToArray();
                        if (draft.Any(row => row != null))
                            CurrentMobaDraft = draft;
                    }
                    if (lineups.TryGetValue((selected, Project, "lineup"), out var starters))
                        CurrentLineup = starters;
                    if (lineups.TryGetValue((selected, Project, "teamInstruction"), out var instructions))
                        CurrentInstructions = instructions;
                    // These are template inputs. They cannot replace the team's current members list.
                    int[] Template(string field) => lineups.TryGetValue((selected, "TeamData", field), out var data) ? data : null;
                    CurrentTeamCount = Template("count");
                    CurrentFixedMembers = Template("fixedMembers");
                    CurrentRandomMembers = Template("randomMembers");
                    if (clubRosters.TryGetValue(selected, out var roster))
                    {
                        CurrentTeamRoster = roster;
                        if (PlayerIds != null)
                        {
                            var active = new HashSet<long>(PlayerIds);
                            MatchedRosterCount = roster.Count(member => active.Contains(member));
                            // Compare the current runtime team only. TeamMemberData.teamId can
                            // legitimately refer to a previous team after a transfer.
                            DifferentTeamIds = roster.Where(member => active.Contains(member) &&
                                MemberStates.TryGetValue(member, out var state) && state.Team != selected).ToArray();
                            // A truncated retired directory cannot prove that an ID is absent.
                            if (RetiredPlayerIds != null)
                            {
                                var retired = new HashSet<long>(RetiredPlayerIds);
                                RetiredRosterIds = roster.Where(id => retired.Contains(id)).ToArray();
                                UnlistedRosterIds = roster.Where(id => !active.Contains(id) && !retired.Contains(id)).ToArray();
                            }
                        }
                    }
                }
                return;
            }
            if (CoachId.HasValue)
                CoachReference = Lookup(CoachId.Value);
            // Character ID zero denotes the player wherever it occurs in the roster.
            MemberReferences = TeamMemberIds?.Select(id => id == 0 ? (int?)null : Lookup(id)).ToArray();
            InvitationReferences = PendingInvitations?.Ids?.Select(id => Lookup(id)).ToArray();
        }

        internal KeyValuePair<long, int>[] Appointments { get; private set; }
        internal KeyValuePair<long, int>[] BagItems { get; private set; }
        internal KeyValuePair<uint, float>[] Relations { get; private set; }
        internal KeyValuePair<long, int>[] RelationLevels { get; private set; }
        internal sealed class SkillGroup
        {
            internal int Character;
            internal int? Count;
            internal int[] Levels;
        }
        internal SkillGroup[] SpecificSkills { get; private set; }
        internal SkillGroup[] CommonSkills { get; private set; }
        internal long[] LeagueIds { get; private set; }
        internal long[] CupCompetitionIds { get; private set; }
        internal long[] TeamIds { get; private set; }
        internal long[] PlayerIds { get; private set; }
        internal long[] RetiredPlayerIds { get; private set; }
        internal long[] StaffIds { get; private set; }
        internal KeyValuePair<long, int>[] CupSponsorScores { get; private set; }
        internal int[] PlayerClubTeams { get; private set; }
        internal int? CurrentTeamId { get; private set; }
        internal int[] CurrentTeamRoster { get; private set; }
        internal int[] CurrentTeamCount { get; private set; }
        internal int[] CurrentFixedMembers { get; private set; }
        internal int[] CurrentRandomMembers { get; private set; }
        internal enum QueueStop { None, UnsupportedRecord, PrefixLimit, FieldLimit, MissingNotices }
        internal QueueStop QueueStopReason { get; private set; }
        internal bool ManagerQueueIncomplete => !Story && QueueStopReason != QueueStop.None;
        internal string[] CurrentTeamTactics { get; private set; }
        private readonly HashSet<int> playerTeamProfiles = new();
        private readonly Dictionary<int, string[]> teamTactics = new();
        internal sealed class FpsLineupPlan
        {
            internal int Id;
            internal string Name;
            internal bool Used, HasPlayerList;
            internal float Experience;
            internal int[] PlayerIndices;
            internal FpsSlot[] Slots;
        }

        internal sealed class FpsSlot
        {
            internal int Index, Position, Area, Weapon, Duty, Mentality, FireStyle, PushStyle;
        }

        internal FpsLineupPlan[] CurrentFpsPlans { get; private set; }
        internal (int Position, int[] Settings)[] CurrentFpsPositions { get; private set; }
        private readonly Dictionary<(int Team, string Field), int[]> fpsDirectories = new();
        private readonly Dictionary<int, (int Position, int[] Settings)> fpsPositions = new();
        private readonly Dictionary<int, FpsLineupPlan> fpsPlans = new();
        private readonly Dictionary<int, FpsSlot> fpsSlots = new();

        private void ResolveFpsLineup(int team)
        {
            if (fpsDirectories.TryGetValue((team, "_positionSetitng"), out var positions) &&
                positions.All(fpsPositions.ContainsKey))
                CurrentFpsPositions = positions.Select(id => fpsPositions[id]).ToArray();
            if (!fpsDirectories.TryGetValue((team, "_fpsTactics"), out var plans))
                return;
            foreach (int id in plans)
            {
                if (!fpsPlans.TryGetValue(id, out var plan) || plan.HasPlayerList && plan.PlayerIndices == null ||
                    !settingSlots.TryGetValue((id, "FpsTacticSetting"), out var slots) || !slots.All(fpsSlots.ContainsKey))
                    return;
                plan.Slots = slots.Select(slot => fpsSlots[slot]).ToArray();
            }
            CurrentFpsPlans = plans.Select(id => fpsPlans[id]).ToArray();
        }

        internal sealed class FpsAction
        {
            internal int X, Y, Wait, Kind;
            internal bool HasParameters;
            internal float[] Parameters;
        }

        internal sealed class FpsActionGroup
        {
            internal int PlayerIndex;
            internal FpsAction[] Actions;
            internal (int X, int Y)[] ExecutionPositions;
        }

        private readonly Dictionary<int, FpsActionGroup> actionGroups = new();
        private readonly Dictionary<int, FpsAction> tacticActions = new();

        internal sealed class FpsMapDetail
        {
            internal int MapId;
            internal int? TacticId;
            internal int TacticObject;
            internal FpsActionGroup[] Groups;
            internal KeyValuePair<long, int>[] StarRequirements;
            internal string[] Statistics;
            internal bool[] Settings;
        }

        internal FpsMapDetail[] CurrentFpsMaps { get; private set; }
        internal int[] CurrentFpsMapIds { get; private set; }
        internal (int Map, int Tactic, float Power, float Cost, float Current)[] CurrentFpsPowers { get; private set; }
        internal int?[] CurrentMobaMentalities { get; private set; }
        private readonly Dictionary<(int Team, string Element), int[]> settingSlots = new();
        private readonly Dictionary<int, FpsMapDetail> mapDetails = new();
        private readonly Dictionary<int, int> mentalities = new();
        private readonly Dictionary<int, (int Map, int Tactic, float Power, float Cost, float Current)> powers = new();
        private static readonly string[] DraftFields =
            { "banList", "topPickList", "jugPickList", "midPickList", "adcPickList", "supPickList" };
        internal int[][] CurrentMobaDraft { get; private set; }
        internal int[][] CurrentBenchPicks { get; private set; }
        private readonly Dictionary<int, int[][]> benchPicks = new();
        internal int[] CurrentLineup { get; private set; }
        internal int[] CurrentInstructions { get; private set; }
        private readonly Dictionary<(int Team, string Project, string Field), int[]> lineups = new();
        // A member and staff record may use the same numeric ID. Keep the declaring type
        // and field as well as the directory key, without deriving a current rating.
        private readonly Dictionary<(int Key, string Type, string Field), int[]> personnelValues = new();
        internal int[] PersonnelValues(int key, string type, string field) =>
            personnelValues.TryGetValue((key, type, field), out var values) ? values : null;
        private readonly Dictionary<(int Key, string Type, string Field), float[]> personnelAbilities = new();
        internal float[] PersonnelAbility(int key, string type, string field) =>
            personnelAbilities.TryGetValue((key, type, field), out var values) ? values : null;

        internal readonly Dictionary<int, string[]> MemberPositions = new();
        internal readonly Dictionary<int, string[]> MemberStyles = new();
        internal readonly Dictionary<int, (int Team, int Fans, int Potential, string Nation, string Game)> MemberProfiles = new();
        internal readonly Dictionary<int, (int Club, long Salary, string Nation, string Game, int? RoleCode)> StaffProfiles = new();
        internal float? ClubRelationValue { get; private set; }
        internal int? ClubRelationGroup { get; private set; }
        internal int? MatchedRosterCount { get; private set; }
        internal int[] RetiredRosterIds { get; private set; }
        internal int[] UnlistedRosterIds { get; private set; }
        internal int[] DifferentTeamIds { get; private set; }
        internal int[] OtherClubCoachIds { get; private set; }
        internal int[] OtherClubAnalystIds { get; private set; }
        internal int[] UnlistedCoachIds { get; private set; }
        internal int[] UnlistedAnalystIds { get; private set; }
        internal readonly Dictionary<int, (int Team, bool PlayerMember, int? Emotion, int? ContractStatus, int? Response)> MemberStates = new();
        internal readonly Dictionary<int, (bool Retire, int Days, int? Response)> StaffStates = new();
        private readonly Dictionary<int, int[]> clubRosters = new();
        internal float? PlayerClubLevelValue { get; private set; }
        internal long? PlayerCommunicationMoney { get; private set; }
        internal long? PlayerCommunicationLimit { get; private set; }
        internal float[] PlayerCommunicationExperienceLimits { get; private set; }
        internal int[] PlayerCommunicationSkillLimits { get; private set; }
        internal (int Competition, int Year, int DayIndex)[] RecentSeasons { get; private set; }
        internal (long Key, int Season, int Index, long Capital)[] SeasonFinances { get; private set; }
        internal int? RecentSeasonCount { get; private set; }
        internal long[] FinanceSeasonIds { get; private set; }
        internal KeyValuePair<long, int>[] RoomLevels { get; private set; }
        internal uint[] TeamMemberIds { get; private set; }
        internal sealed class StoryList
        {
            internal int Count;
            internal uint[] Ids;
        }
        internal int? SocialNoticeCount { get; private set; }
        internal long? SocialFanChange { get; private set; }
        internal StoryList PendingInvitations { get; private set; }
        internal StoryList PracticeTeams { get; private set; }
        internal StoryList RewardedTeams { get; private set; }
        internal StoryList TrainingPlans { get; private set; }
        internal StoryList ActivatedEffects { get; private set; }
        internal StoryList Talents { get; private set; }
        internal StoryList Bans { get; private set; }
        internal StoryList Picks { get; private set; }
        internal int[] AvailableLadderGoals { get; private set; }
        internal int[] RewardedLadderGoals { get; private set; }
        internal int[] ConsumedGoods { get; private set; }
        internal sealed class Store
        {
            internal string Key;
            internal KeyValuePair<long, int>[] Items;
        }
        internal Store[] Stores { get; private set; }
        internal int? StoreCount => Stores?.Length;
        internal KeyValuePair<string, int>[] HeroKnowledge { get; private set; }
        internal int[] TeamInstructions { get; private set; }
        internal int[] CharacterAbilities { get; private set; }
        internal float[] GamerAbilities { get; private set; }
        internal string StoryPosition { get; private set; }
        internal int TeamMemberCount { get; private set; }
        internal uint SceneId { get; private set; }
        internal int DraftStep { get; private set; }
        internal float CharacterExperience { get; private set; }
        internal float? GamerExperience { get; private set; }
        internal int? Fans { get; private set; }
        internal float? Spirit { get; private set; }
        internal float? SpiritLimit { get; private set; }
        internal float? Stress { get; private set; }
        internal float? StressLimit { get; private set; }
        internal LegacyOpeningConfig.Finance OpeningFinance { get; private set; }
        internal int LeagueOption { get; private set; }
        internal string Project { get; private set; }

        internal static string[] Copies(string directory)
        {
            string folder = Path.Combine(directory, Folder);
            try
            {
                if (!Directory.Exists(folder) || (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0)
                    return Array.Empty<string>();
                return Directory.EnumerateFiles(folder).Where(path =>
                    path.EndsWith(".sav", StringComparison.OrdinalIgnoreCase) ||
                    path.EndsWith(".savCareer", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return Array.Empty<string>();
            }
        }

        internal static LegacyOriginalSavePreview Read(string path)
        {
            bool story = path.EndsWith(".savCareer", StringComparison.OrdinalIgnoreCase);
            if (!story && !path.EndsWith(".sav", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unknown save extension.");
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Expected a local copy.");
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var input = new BinaryReader(file, Utf8, true);
            if (input.ReadInt32() != Signature || input.ReadInt32() != Version)
                throw new InvalidDataException("Unsupported original save header.");
            int summarySize = input.ReadInt32(), gameSize = input.ReadInt32();
            if (summarySize <= 0 || summarySize > SummaryLimit || gameSize < 18 || gameSize > GameLimit ||
                file.Length != 16L + summarySize + gameSize)
                throw new InvalidDataException("Invalid original save block sizes.");

            byte[] summary = input.ReadBytes(summarySize);
            using var source = new MemoryStream(summary, false);
            using var decoded = new MemoryStream();
            using (var block = OpenBlock(source))
            {
                byte[] buffer = new byte[4096];
                int size;
                while ((size = block.Read(buffer, 0, buffer.Length)) != 0)
                {
                    if (decoded.Length + size > SummaryLimit)
                        throw new InvalidDataException("Original save summary too large.");
                    decoded.Write(buffer, 0, size);
                }
            }
            decoded.Position = 0;
            using var reader = new BinaryReader(decoded, Utf8, true);
            var result = new SummaryReader(reader).Read(story);

            // Only inspect a bounded prefix. Never allocate arrays from a serialized collection size.
            using var game = OpenBlock(file);
            byte[] prefix = new byte[BodyPreviewLimit];
            int length = 0;
            while (length < prefix.Length)
            {
                int read = game.Read(prefix, length, prefix.Length - length);
                if (read == 0)
                    break;
                length += read;
            }
            using var body = new BinaryReader(new MemoryStream(prefix, 0, length, false), Utf8);
            result.ReadBody(body);
            result.LinkDirectory();
            return result;
        }

        private void ReadBody(BinaryReader body)
        {
            int root = ReadHeader(body);
            var ids = new BodyObjects();
            var game = ReadFields(body, root, Story ? "EMCareerGame" : "EMGame", ids);
            void RegisterTable(string name, BodyFields owner = null)
            {
                if ((owner ?? game).References.TryGetValue(name, out int id) &&
                    (!ids.Tables.TryAdd(id, name) || ids.Used.Contains(id) ||
                     ids.Declared[id] is { } type && !type.StartsWith("System.Collections.Generic.Dictionary`2[[", StringComparison.Ordinal)))
                    throw new InvalidDataException("Original tables cannot share a dictionary.");
            }
            RegisterTable(Story ? "_npcs" : "_club");
            if (!Story)
            {
                RegisterTable("_competition");
                RegisterTable("_competitionCup");
                RegisterTable("_cupSponsorScore");
                RegisterTable("_team");
                RegisterTable("_teamMember");
                RegisterTable("_retiredMember");
                RegisterTable("_staff");
                RegisterTable("_roomLevel");
                game.References.TryGetValue("_last3CompetionData", out ids.SeasonList);
                RegisterTable("_recordSeasonID");
                if (ids.SeasonList != 0 && !IsListOf(ids.Declared[ids.SeasonList], "EMSeason, Assembly-CSharp"))
                    throw new InvalidDataException("Unexpected season history type.");
                foreach (var field in game.References)
                    if (ManagerType(field.Key) is { } type &&
                        (!ids.Declared.TryGetValue(field.Value, out string declared) || declared != type ||
                         !ids.Managers.TryAdd(field.Value, type)))
                        throw new InvalidDataException("Invalid manager object reference.");
            }
            if (Story)
            {
                RegisterTable("_npcAppointments");
                RegisterTable("_bagItems");
                RegisterTable("_skillLevelSpecific");
                RegisterTable("_skillLevelCommon");
                RegisterTable("_stores");
            }
            BodyDay = game.Get<DateTime>(Story ? "_currentDate" : "_currentData");
            // SaveImplementation strips the manager time. Story SaveFileInfo copies the full timestamp.
            if ((Story ? BodyDay : BodyDay.Date) != Day)
                throw new InvalidDataException("Original summary and game dates disagree.");
            if (Story)
            {
                StoryDayIndex = game.Get<int>("_dayIndex");
                ScheduleIndex = game.Get<int>("_dayScheduleIndex");
                EventIndex = game.Get<int>("_dayScheduleEventIndex");
                DraftStep = game.Get<int>("_bpStep");
                if (DraftStep is < 0 or > 2)
                    throw new InvalidDataException("Invalid original draft mode.");
                SceneId = game.Get<uint>("_sceneID");
                StoryTeam = game.Get<string>("_playerTeamName");
                StoryTeamTitle = game.Values.ContainsKey("_playerTeamTitle") ? game.Get<string>("_playerTeamTitle") : "";
                if (StoryTeam.Length > 256 || StoryTeam.Any(char.IsControl) ||
                    StoryTeamTitle.Length > 256 || StoryTeamTitle.Any(char.IsControl))
                    throw new InvalidDataException("Invalid original story team name.");
                if (TimeBlock != ScheduleIndex.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    throw new InvalidDataException("Original schedule and summary disagree.");
                var player = ReadFields(body, game.Reference("_player"), "EMCareerPlayer", ids);
                RegisterTable("_relations", player);
                RegisterTable("_relationLevels", player);
                RegisterTable("_heroUnderstands", player);
                // The misspelled field is serialized verbatim by EMCareerPlayer.
                if (player.Values.ContainsKey("_cocahID"))
                    CoachId = player.Get<uint>("_cocahID");
                if (player.Values.ContainsKey("_roleID"))
                    PlayerRoleId = player.Get<uint>("_roleID");
                Stamina = player.Get<int>("_staminaCurrent");
                StaminaLimit = player.Get<int>("_staminaLimit");
                Salary = player.Get<int>("_salary");
                CharacterPoints = player.Get<int>("_characterPoints");
                // EMCareerRole contributes these scalars inline, before any deferred arrays.
                // Keep absent fields distinct from an actual zero in a shorter declaration.
                float? Metric(string field)
                {
                    if (!player.Values.ContainsKey(field))
                        return null;
                    float value = player.Get<float>(field);
                    if (float.IsNaN(value) || float.IsInfinity(value))
                        throw new InvalidDataException("Invalid original career metric.");
                    return value;
                }
                CharacterExperience = Metric("_characterExp") ?? throw new InvalidDataException("Missing character experience.");
                GamerExperience = Metric("_gamerExp");
                Spirit = Metric("_spiritCurrent");
                SpiritLimit = Metric("_spiritLimit");
                Stress = Metric("_stressCurrent");
                StressLimit = Metric("_stressLimit");
                if (player.Values.ContainsKey("<Fans>k__BackingField"))
                    Fans = player.Get<int>("<Fans>k__BackingField");
                GamerPoints = player.Get<int>("_gamerPoints");
                SkillLimit = player.Get<int>("_skillLimit");
                Funds = player.Get<int>("_money");
                LadderScore = player.Get<int>("<_ladderScore>k__BackingField");
                // Career.SaveLoad.SaveFileInfo copies these inherited EMCareerRole fields verbatim.
                if (player.Get<string>("_nickName") != Name || player.Get<int>("_level") != Level)
                    throw new InvalidDataException("Story player and summary disagree.");
                int position = player.Get<int>("_position");
                if ((uint)position >= StoryPositions.Length)
                    throw new InvalidDataException("Unknown original story position.");
                StoryPosition = StoryPositions[position];
                if (game.References.TryGetValue("_playerTeamMembers", out int rosterId))
                {
                    var roster = ReadFields(body, rosterId, game.RosterType, ids, teamList: true);
                    TeamMemberCount = roster.Get<int>("_size");
                    int items = roster.Reference("_items");
                    if (TeamMemberCount < 0 || TeamMemberCount > GameLimit / sizeof(uint) || ids.Used.Contains(items))
                        throw new InvalidDataException("Invalid original team list.");
                    ReadStoryQueue(body, ids, game, player, items);
                }
            }
            else
            {
                StartDay = game.Get<DateTime>("_startDate");
                PlayerClubId = game.Get<int>("_playerClubId");
                TeamIndex = game.Get<int>("_currentTeam");
                // Early manager saves predate both tutorial flags. Reject a flag missing on only one side.
                if (hasTutorial != game.Values.ContainsKey("_tutorial") ||
                    hasTutorial && Tutorial != game.Get<bool>("_tutorial"))
                    throw new InvalidDataException("Manager tutorial flag and summary disagree.");
                var opening = ReadFields(body, game.Reference("_newData"), "NewGameData", ids);
                NationId = opening.Get<int>("nation");
                NationCode = OriginalNation(NationId);
                Region = opening.Get<string>("region");
                if (Region.Length > 256 || Region.Any(char.IsControl))
                    throw new InvalidDataException("Invalid original region.");
                Project = OriginalGame(opening.Get<int>("gameType"));
                // LuaManager.GetInitialFinance indexes Poor, Normal, Rich, independently of current funds.
                OpeningFinance = opening.Get<int>("financeLevel") switch
                {
                    0 => LegacyOpeningConfig.Finance.Poor,
                    1 => LegacyOpeningConfig.Finance.Normal,
                    2 => LegacyOpeningConfig.Finance.Rich,
                    _ => throw new InvalidDataException("Unknown original finance level.")
                };
                LeagueOption = opening.Get<int>("leagueLevel");
                if (game.Values.ContainsKey("_facilityLevel"))
                {
                    FacilityLevel = game.Get<int>("_facilityLevel");
                    ConstructionRoom = game.Get<int>("_roomBuilding");
                    ConstructionDays = game.Get<int>("_roomBuildingDays");
                    if (ConstructionDays < 0 || ConstructionDays > 0 && (ConstructionRoom is < 1 or > 9))
                        throw new InvalidDataException("Unexpected original construction state.");
                }
                if (game.References.TryGetValue("_finance", out int financeId))
                    ReadOptionalQueue(body, ids, () => ReadManagerFinance(body, ids, financeId));
            }
        }

        // Only the optional FIFO may run out of preview bytes. A shorter stream,
        // invalid metadata or a malformed required header still rejects the copy.
        private void ReadOptionalQueue(BinaryReader body, BodyObjects ids, Action read)
        {
            try
            {
                read();
            }
            catch (EndOfStreamException) when (body.BaseStream.Length == BodyPreviewLimit)
            {
                QueueStopReason = ids.RemainingFields < 0 ? QueueStop.FieldLimit : QueueStop.PrefixLimit;
            }
        }

        private void ReadManagerFinance(BinaryReader body, BodyObjects ids, int financeId)
        {
            if (ids.Used.Contains(financeId))
                throw new InvalidDataException("Unexpected finance reference.");
            while (ids.Pending.Count > 0 && ids.Pending.Peek() != financeId)
                if (!ReadQueuedContainer(body, ids))
                {
                    QueueStopReason = QueueStop.UnsupportedRecord;
                    return;
                }
            var finance = ReadFields(body, financeId, "EMFinance", ids);
            // SaveFileInfo records CirculatingFund, not TotalMoney (which also includes both budgets).
            if (finance.Get<long>("_circulatingFund") != Funds)
                throw new InvalidDataException("Manager funds and summary disagree.");
            SpentFunds = finance.Get<long>("_spentCirculatingFund");
            SalaryBudget = finance.Get<long>("_budgetSalary");
            SalaryUsed = finance.Get<long>("_budgetSalaryUsed");
            TransferBudget = finance.Get<long>("_budgetTransfer");
            TransferUsed = finance.Get<long>("_budgetTransferUsed");
            // The pre-tutorial FPS format only has cash and budgets. Never display absent counters as zero.
            if (hasTutorial || finance.Values.ContainsKey("_credit") || finance.Values.ContainsKey("_cupPoints") ||
                finance.Values.ContainsKey("_status"))
            {
                Credit = finance.Get<int>("_credit");
                CupPoints = finance.Get<int>("_cupPoints");
                FinanceStatusCode = finance.Get<int>("_status");
                if (FinanceStatusCode is < 0 or > 2)
                    throw new InvalidDataException("Unknown original finance status.");
                HasFinanceStatus = true;
            }
            HasManagerFinance = true;
            while (ids.Pending.Count > 0)
                if (!ReadDirectoryRecord(body, ids))
                {
                    if (!ManagerQueueIncomplete)
                        QueueStopReason = QueueStop.UnsupportedRecord;
                    break;
                }
        }

        // Record IDs are local to this block. Only previously validated string and enum records
        // may supply inline values. Object references are kept separate for queued classes.
        private sealed class BodyObjects
        {
            internal readonly HashSet<int> Used = new();
            internal readonly Queue<int> Pending = new();
            internal readonly HashSet<int> Scheduled = new();
            internal readonly Dictionary<int, string> Declared = new();
            internal readonly Dictionary<int, BodyLayout> Layouts = new();
            internal readonly Dictionary<int, string> Tables = new();
            internal readonly Dictionary<int, Store> Inventories = new();
            internal readonly Dictionary<int, string> Managers = new();
            internal readonly Dictionary<int, uint> NpcKeys = new();
            internal readonly List<NpcRole> Roles = new();
            internal readonly Dictionary<int, TableLayout> Comparers = new();
            internal readonly Dictionary<int, TableLayout> PairArrays = new();
            internal readonly Dictionary<int, string> PairLayouts = new();
            internal readonly Dictionary<int, SkillGroup> SkillLists = new();
            internal readonly Dictionary<int, List<SkillGroup>> SkillStorage = new();
            internal readonly Dictionary<int, byte> PrimitiveLists = new();
            internal readonly Dictionary<int, string> NumberFields = new();
            internal readonly Dictionary<int, List<string>> NumberStorage = new();
            internal readonly HashSet<int> TutorialContainers = new();
            internal readonly Dictionary<int, (byte Code, int Count)> PrimitiveStorage = new();
            internal int SeasonList, SeasonStorage, CupChoices;
            internal int CommunicationExperience, CommunicationSkills;
            internal readonly Dictionary<int, (string Type, int Key)> DirectoryObjects = new();
            internal readonly Dictionary<int, (int Key, string Type, string Field)> PersonnelArrays = new();
            internal readonly Dictionary<int, (int Member, string Field)> MemberLabels = new();
            internal readonly Dictionary<int, (int Team, string Project, string Field)> LineupArrays = new();
            internal readonly Dictionary<int, (int Team, string Element)> MapLists = new();
            internal readonly Dictionary<int, int> LineupTables = new();
            internal readonly Dictionary<int, (int Id, int Position)> PositionArrays = new();
            internal readonly Dictionary<int, FpsLineupPlan> PlayerIndexLists = new();
            internal readonly Dictionary<int, List<FpsLineupPlan>> PlayerIndexArrays = new();
            internal readonly Dictionary<int, List<FpsMapDetail>> StarOwners = new();
            internal readonly Dictionary<int, List<int>> SharedEmptyLists = new();
            internal readonly Dictionary<int, FpsAction> ParameterLists = new();
            internal readonly Dictionary<int, List<FpsAction>> ParameterArrays = new();
            internal readonly Dictionary<int, (int Team, string Element, int? Count)> SettingStorage = new();
            internal readonly Dictionary<int, string> SettingRows = new();
            internal readonly Dictionary<int, List<FpsMapDetail>> MapTactics = new();
            internal readonly Dictionary<int, FpsMapDetail> FlagLists = new(), FlagStorage = new();
            internal readonly Dictionary<int, (int Team, FpsMapDetail Map)> TacticLists = new();
            internal readonly Dictionary<int, (int Team, FpsMapDetail Map, int Count)> TacticStorage = new();
            internal readonly Dictionary<int, int> BenchLists = new();
            internal readonly Dictionary<int, (int Team, int Count)> BenchStorage = new();
            internal readonly Dictionary<int, List<(int Team, int Index)>> BenchRows = new();
            internal readonly HashSet<int> DirectArrays = new();
            internal readonly Dictionary<int, int> RosterLists = new();
            internal readonly Dictionary<int, List<int>> RosterArrays = new();
            internal readonly Dictionary<int, long> Clubs = new();
            internal readonly Dictionary<int, long> ClubRelations = new();
            internal readonly Dictionary<int, long> ClubProfiles = new();
            internal readonly List<int> History = new();
            internal readonly HashSet<int> PendingSeasons = new();
            internal readonly Dictionary<int, (int Competition, int Year, int DayIndex)> Seasons = new();
            internal readonly Dictionary<int, long> FinanceKeys = new();
            internal readonly Dictionary<long, (long Key, int Season, int Index, long Capital)> Finances = new();
            internal int NoticeStorage;
            internal readonly Dictionary<int, int> NoticeCopies = new();
            internal long FanChange;
            internal int RemainingFields = 4096;
            internal readonly Dictionary<int, string> Strings = new();
            internal readonly Dictionary<int, string> EnumTypes = new();
        }

        private sealed class TableLayout
        {
            internal string Field, PairType, ComparerType, ComparerInterface;
            internal Store Inventory;
            internal int HashSize, ComparerId, LineupTeam;
            internal bool Unsigned => Field is "_npcs" or "_npcAppointments" or "_relations" or "_relationLevels";
            internal List<FpsMapDetail> StarOwners;
            internal string EnumKey => Skill ? "EMCharacter" : Field is "_playerStarRequire" or "_positionSetitng" ? "EMGamePositionFPS" : null;
            internal bool Skill => Field is "_skillLevelSpecific" or "_skillLevelCommon";
            internal bool StringKey => Field is "_stores" or "_heroUnderstands";
            internal string ListType;
            internal string ReferenceType => Field switch
            {
                "_positionSetitng" => "FpsPositionSetting", "_fpsTactics" => "FpsTacticData",
                "_competition" or "_competitionCup" => "EMCompetition",
                "_team" => "EMTeam", "_staff" => "EMStaff",
                "_teamMember" or "_retiredMember" => "EMTeamMember",
                "_npcs" => "EMCareerRole", "_club" => "EMClub", "_recordSeasonID" => "SeasonFinance", _ => null
            };
        }

        // Root and player references precede the roster's backing store in the original FIFO.
        // Stop at unknown queue entries. NPCs are read only when they reach the head of the FIFO.
        private void ReadStoryQueue(BinaryReader body, BodyObjects ids, BodyFields game, BodyFields player, int items)
        {
            game.References.TryGetValue("_teamInstruction", out int instruction);
            game.References.TryGetValue("_SNSNotices", out int notices);
            player.References.TryGetValue("_characterAbility", out int character);
            player.References.TryGetValue("_gamerAbility", out int gamer);
            void RegisterPrimitive(BodyFields owner, string field, byte code)
            {
                if (!owner.References.TryGetValue(field, out int listId))
                    return;
                if (!ids.PrimitiveLists.TryAdd(listId, code))
                    throw new InvalidDataException("Aliased career list.");
                if (field is not ("_questionAnswer" or "_questionID"))
                    ids.NumberFields.Add(listId, field);
            }
            RegisterPrimitive(game, "_questionAnswer", 1);
            RegisterPrimitive(game, "_questionID", 8);
            RegisterPrimitive(game, "_comsumedGoods", 8);
            RegisterPrimitive(player, "_ladderAvaliableGoalScores", 8);
            RegisterPrimitive(player, "_ladderRewardedGoalScores", 8);
            var lists = new Dictionary<int, StoryList>();
            var arrays = new Dictionary<int, List<StoryList>>();
            StoryList Register(string field, BodyFields owner = null)
            {
                if (!(owner ?? game).References.TryGetValue(field, out int list))
                    return null;
                if (!ids.Declared.TryGetValue(list, out var type) || type != game.RosterType ||
                    ids.Used.Contains(list) || lists.ContainsKey(list))
                    throw new InvalidDataException("Unexpected career activity list reference.");
                return lists[list] = new StoryList { Count = -1 };
            }
            var invitations = Register("_npcAppointmentWait");
            var practice = Register("_practiceTeams");
            var rewarded = Register("_rewardedTeams");
            var plans = Register("_trainPlans");
            var effects = Register("_activedSkillEffect", player);
            var talents = Register("_talents", player);
            var bans = Register("_banList", player);
            var picks = Register("_pickList", player);
            ReadOptionalQueue(body, ids, () =>
            {
                while (ids.Pending.Count > 0)
                {
                    int id = ids.Pending.Peek();
                    if (id == items)
                    {
                        TeamMemberIds = ReadIdArray(body, ids, items, TeamMemberCount);
                        continue;
                    }
                    if (TeamMemberIds != null)
                    {
                        if (ReadDirectoryRecord(body, ids))
                            continue;
                        if (!arrays.TryGetValue(id, out var owners))
                        {
                            if (QueueStopReason == QueueStop.None)
                                QueueStopReason = QueueStop.UnsupportedRecord;
                            break;
                        }
                        var values = ReadIdArray(body, ids, id, owners.Max(owner => owner.Count));
                        foreach (var owner in owners)
                            owner.Ids = values.Take(owner.Count).ToArray();
                        continue;
                    }
                    if (id == notices)
                    {
                        const string noticeList = "System.Collections.Generic.List`1[[EMCareerSNSNotice, Assembly-CSharp";
                        string type = ids.Declared[id];
                        if (type == null || !(type == noticeList + "]]" ||
                            type.StartsWith(noticeList + ", ", StringComparison.Ordinal) && type.EndsWith("]]", StringComparison.Ordinal)))
                            throw new InvalidDataException("Unexpected social notice list.");
                        var fields = ReadFields(body, id, type, ids);
                        int storage = fields.Reference("_items");
                        int count = fields.Get<int>("_size");
                        if (count < 0 || count > GameLimit / sizeof(int) || ids.Used.Contains(storage) ||
                            ids.Declared[storage] != "EMCareerSNSNotice[]")
                            throw new InvalidDataException("Invalid social notice storage.");
                        SocialNoticeCount = count;
                        ids.NoticeStorage = storage;
                        continue;
                    }
                    if (lists.TryGetValue(id, out var list))
                    {
                        var fields = ReadFields(body, id, game.RosterType, ids);
                        int storage = fields.Reference("_items");
                        list.Count = fields.Get<int>("_size");
                        if (list.Count < 0 || list.Count > GameLimit / sizeof(uint) || ids.Used.Contains(storage) ||
                            storage == instruction || storage == character || storage == gamer || lists.ContainsKey(storage))
                            throw new InvalidDataException("Invalid career activity list.");
                        // Empty List<uint> instances can share their backing array.
                        if (storage == items)
                        {
                            if (list.Count != 0 || TeamMemberCount != 0)
                                throw new InvalidDataException("A nonempty activity list aliases the roster.");
                            list.Ids = Array.Empty<uint>();
                            continue;
                        }
                        if (!arrays.TryGetValue(storage, out var linked))
                            arrays.Add(storage, linked = new List<StoryList>());
                        else if (list.Count != 0 || linked[0].Count != 0)
                            throw new InvalidDataException("A nonempty activity list aliases another list.");
                        linked.Add(list);
                        continue;
                    }
                    if (id == instruction || id == character || id == gamer)
                    {
                        // Released v05 careers contain both nine and ten team instructions.
                        // Player ability arrays always have exactly five entries.
                        if (NextRecord(body) != 15 || body.ReadInt32() != id || !ids.Used.Add(id))
                            throw new InvalidDataException("Unexpected original career array identity.");
                        int length = body.ReadInt32();
                        if ((id == instruction ? length is not (9 or 10) : length != 5) ||
                            body.ReadByte() != (id == gamer ? 11 : 8))
                            throw new InvalidDataException("Unexpected original career array.");
                        ids.Pending.Dequeue();
                        if (id == gamer)
                        {
                            var abilities = new float[length];
                            for (int i = 0; i < length; i++)
                            {
                                float value = body.ReadSingle();
                                if (!float.IsFinite(value))
                                    throw new InvalidDataException("Invalid original player ability.");
                                abilities[i] = value;
                            }
                            GamerAbilities = abilities;
                        }
                        else
                        {
                            var values = new int[length];
                            for (int i = 0; i < length; i++)
                                values[i] = body.ReadInt32();
                            if (id == instruction)
                                TeamInstructions = values;
                            else
                                CharacterAbilities = values;
                        }
                        continue;
                    }
                    if (!ReadQueuedContainer(body, ids))
                    {
                        QueueStopReason = QueueStop.UnsupportedRecord;
                        break;
                    }
                }
            });
            PendingInvitations = invitations is { Count: >= 0 } ? invitations : null;
            PracticeTeams = practice is { Count: >= 0 } ? practice : null;
            RewardedTeams = rewarded is { Count: >= 0 } ? rewarded : null;
            TrainingPlans = plans is { Count: >= 0 } ? plans : null;
            ActivatedEffects = effects is { Count: >= 0 } ? effects : null;
            Talents = talents is { Count: >= 0 } ? talents : null;
            Bans = bans is { Count: >= 0 } ? bans : null;
            Picks = picks is { Count: >= 0 } ? picks : null;
        }

        private bool ReadQueuedContainer(BinaryReader body, BodyObjects ids)
        {
            int id = ids.Pending.Peek();
            if (!ids.Declared.TryGetValue(id, out string type) || type == null ||
                !(type.StartsWith("System.Collections.Generic.List`1[[", StringComparison.Ordinal) ||
                  type.StartsWith("System.Collections.Generic.Dictionary`2[[", StringComparison.Ordinal) ||
                  type == "EMTutorialManager"))
                return false;
            var fields = ReadFields(body, id, type, ids);
            if (type == "EMTutorialManager")
            {
                // Only the headers of these three direct children precede the store and
                // relationship arrays. Their own children stay opaque in the FIFO.
                foreach (var field in fields.References)
                    if (field.Key is "_tutorialUI" or "_tutorialCheck" or "_tutorialDone" &&
                        !ids.Used.Contains(field.Value) && ids.Declared[field.Value] is { } child &&
                        (field.Key == "_tutorialDone" ? IsListOf(child, "TutorialType, Assembly-CSharp") :
                            child.StartsWith("System.Collections.Generic.Dictionary`2[[", StringComparison.Ordinal)))
                        ids.TutorialContainers.Add(field.Value);
            }
            if (ids.PrimitiveLists.TryGetValue(id, out byte code))
            {
                string element = code == 1 ? "System.Boolean" : "System.Int32";
                if (!IsListOf(type, element + ", mscorlib"))
                    throw new InvalidDataException("Unexpected career list type.");
                RegisterStorage(fields, ids, code, null);
                if (ids.PlayerIndexLists.TryGetValue(id, out var plan))
                {
                    int array = fields.Reference("_items");
                    if (!ids.PlayerIndexArrays.TryGetValue(array, out var plans))
                        ids.PlayerIndexArrays.Add(array, plans = new List<FpsLineupPlan>());
                    plans.Add(plan);
                }
                if (ids.RosterLists.TryGetValue(id, out int teamId))
                {
                    int items = fields.Reference("_items");
                    if (!ids.RosterArrays.TryGetValue(items, out var teams))
                        ids.RosterArrays.Add(items, teams = new List<int>());
                    teams.Add(teamId);
                }
                if (ids.NumberFields.TryGetValue(id, out string fieldName))
                {
                    int array = fields.Reference("_items");
                    if (!ids.NumberStorage.TryGetValue(array, out var owners))
                        ids.NumberStorage.Add(array, owners = new List<string>());
                    owners.Add(fieldName);
                }
                return true;
            }
            if (!ids.Tables.TryGetValue(id, out string name))
                return true;
            const string dictionary = "System.Collections.Generic.Dictionary`2";
            var table = new TableLayout { Field = name };
            ids.Inventories.TryGetValue(id, out table.Inventory);
            ids.StarOwners.TryGetValue(id, out table.StarOwners);
            ids.LineupTables.TryGetValue(id, out table.LineupTeam);
            string key = table.EnumKey != null ? table.EnumKey + ", Assembly-CSharp" :
                table.StringKey ? "System.String, mscorlib" :
                table.Unsigned ? "System.UInt32, mscorlib" : "System.Int32, mscorlib";
            string value = table.ReferenceType != null ? table.ReferenceType + ", Assembly-CSharp" :
                name == "_relations" ? "System.Single, mscorlib" : "System.Int32, mscorlib";
            if (!type.StartsWith(dictionary + "[[", StringComparison.Ordinal) || !type.EndsWith("]]", StringComparison.Ordinal))
                throw new InvalidDataException("Unexpected table type.");
            string arguments = type.Substring(dictionary.Length);
            string[] parts = arguments.Substring(2, arguments.Length - 4).Split(new[] { "],[" }, 2, StringSplitOptions.None);
            static bool IsType(string part, string expected) => part == expected ||
                part.StartsWith(expected + ", ", StringComparison.Ordinal) && part.IndexOfAny(new[] { '[', ']' }, expected.Length) < 0;
            if (parts.Length != 2 || !IsType(parts[0], key))
                throw new InvalidDataException("Unexpected table key or value type.");
            if (name == "_stores")
            {
                const string prefix = dictionary + "[[";
                int end = parts[1].IndexOf("]], mscorlib", StringComparison.Ordinal);
                if (!parts[1].StartsWith(prefix, StringComparison.Ordinal) || end <= prefix.Length ||
                    !IsType(parts[1], parts[1].Substring(0, end + 2) + ", mscorlib"))
                    throw new InvalidDataException("Invalid original store type.");
                string[] goods = parts[1].Substring(prefix.Length, end - prefix.Length)
                    .Split(new[] { "],[" }, StringSplitOptions.None);
                if (goods.Length != 2 || goods.Any(part => !IsType(part, "System.Int32, mscorlib")))
                    throw new InvalidDataException("Invalid original store inventory.");
                table.ListType = parts[1].Substring(0, end + 2);
            }
            else if (table.Skill)
            {
                int end = parts[1].IndexOf("]], mscorlib", StringComparison.Ordinal);
                if (end < 0 || !IsListOf(parts[1].Substring(0, end + 2), "System.Int32, mscorlib") ||
                    !IsType(parts[1], parts[1].Substring(0, end + 2) + ", mscorlib"))
                    throw new InvalidDataException("Invalid skill list type.");
                table.ListType = parts[1].Substring(0, end + 2);
            }
            else if (!IsType(parts[1], value))
                throw new InvalidDataException("Unexpected table value type.");

            table.HashSize = fields.Get<int>("HashSize");
            if (table.HashSize < 0)
                throw new InvalidDataException("Negative dictionary capacity.");
            table.PairType = "System.Collections.Generic.KeyValuePair`2" + arguments;
            string keyArguments = "[[" + parts[0] + "]]";
            table.ComparerType = (table.EnumKey != null ? "System.Collections.Generic.EnumEqualityComparer`1" :
                "System.Collections.Generic.GenericEqualityComparer`1") + keyArguments;
            table.ComparerInterface = "System.Collections.Generic.IEqualityComparer`1" + keyArguments;
            fields.References.TryGetValue("Comparer", out table.ComparerId);
            fields.References.TryGetValue("KeyValuePairs", out int pairs);
            if (table.ComparerId != 0)
            {
                // A deferred store dictionary can reference the bag comparer already consumed in FIFO order.
                bool known = ids.Comparers.TryGetValue(table.ComparerId, out var other);
                if (ids.PairArrays.ContainsKey(table.ComparerId) || (known ?
                    other.ComparerType != table.ComparerType : ids.Used.Contains(table.ComparerId)))
                    throw new InvalidDataException("Incompatible table comparer.");
                ids.Comparers[table.ComparerId] = table;
            }
            if (pairs != 0 && (table.HashSize == 0 || ids.Comparers.ContainsKey(pairs) || ids.Used.Contains(pairs) ||
                ids.Declared[pairs] != table.PairType + "[]" || !ids.PairArrays.TryAdd(pairs, table)))
                throw new InvalidDataException("Unexpected directory pair reference.");
            if (table.HashSize == 0)
                StoreTable(table, Array.Empty<KeyValuePair<long, int>>());
            return true;
        }

        private void StoreTable(TableLayout table, KeyValuePair<long, int>[] entries)
        {
            switch (table.Field)
            {
                case "_positionSetitng":
                case "_fpsTactics":
                    fpsDirectories.Add((table.LineupTeam, table.Field), entries.Select(entry => entry.Value).ToArray());
                    break;
                case "_playerStarRequire":
                    foreach (var owner in table.StarOwners)
                        owner.StarRequirements = entries;
                    break;
                case "_npcAppointments": Appointments = entries; break;
                case "_bagItems": BagItems = entries; break;
                case "_competition": LeagueIds = entries.Select(entry => entry.Key).ToArray(); break;
                case "_competitionCup": CupCompetitionIds = entries.Select(entry => entry.Key).ToArray(); break;
                case "_cupSponsorScore": CupSponsorScores = entries; break;
                case "_team": TeamIds = entries.Select(entry => entry.Key).ToArray(); break;
                case "_teamMember": PlayerIds = entries.Select(entry => entry.Key).ToArray(); break;
                case "_retiredMember": RetiredPlayerIds = entries.Select(entry => entry.Key).ToArray(); break;
                case "_staff": StaffIds = entries.Select(entry => entry.Key).ToArray(); break;
                case "_roomLevel": RoomLevels = entries; break;
                case "_recordSeasonID":
                    FinanceSeasonIds = entries.Select(entry => entry.Key).ToArray();
                    if (entries.Length == 0)
                        SeasonFinances = Array.Empty<(long, int, int, long)>();
                    break;
                case "_relationLevels": RelationLevels = entries; break;
                case "_relations": Relations = Array.Empty<KeyValuePair<uint, float>>(); break;
                case "_stores": Stores = Array.Empty<Store>(); break;
                case "_storeInventory": table.Inventory.Items = entries; break;
                case "_heroUnderstands": HeroKnowledge = Array.Empty<KeyValuePair<string, int>>(); break;
                case "_skillLevelSpecific": SpecificSkills = Array.Empty<SkillGroup>(); break;
                case "_skillLevelCommon": CommonSkills = Array.Empty<SkillGroup>(); break;
                default:
                    if (table.Field == "_npcs" && entries.Length == 0)
                        NpcRoles = Array.Empty<NpcRole>();
                    DirectoryIds = entries.Select(entry => entry.Key).ToArray();
                    directoryTargets = entries.ToDictionary(entry => entry.Key, entry => entry.Value);
                    break;
            }
        }

        // Only direct EMGame fields can introduce these records. Their child references
        // stay in FIFO order. Do not search later bytes for a matching class name.
        private static string ManagerType(string field) => field switch
        {
            "_sponsorManager" => "EMSponsorManager",
            "_peripheralProductManager" => "EMPeripheralProductManager",
            "_mediaPublicityManager" => "EMMediaPublicityManager",
            "_trainingManager" => "EMTrainingManager",
            "_transferManager" => "EMTransferManager",
            "_emailManager" => "EMEmail",
            "_dialogEventManager" => "EMDialogEventManager",
            "_gameSetting" => "EMGameSetting",
            "_fpsTacticDevelopManager" => "EMFPSTacticDevelopManager",
            "_gameAdvise" => "EMGameAdvise",
            "_tutorialManager" => "EMTutorialManager",
            "_heroManager" => "HeroManager",
            "_tacticManager" => "EMTacticManager",
            "_worldEventManager" => "EMEventManager",
            "_staffManager" => "EMStaffManager",
            "__researchManager" => "EMResearchManager",
            "_communication" => "EMCommunication",
            _ => null
        };

        private static bool IsListOf(string type, string element)
        {
            const string prefix = "System.Collections.Generic.List`1[[";
            if (type == null || !type.StartsWith(prefix, StringComparison.Ordinal) || !type.EndsWith("]]", StringComparison.Ordinal))
                return false;
            string argument = type.Substring(prefix.Length, type.Length - prefix.Length - 2);
            return argument == element || argument.StartsWith(element + ", ", StringComparison.Ordinal) &&
                argument.IndexOfAny(new[] { '[', ']' }, element.Length) < 0;
        }

        private static void RegisterStorage(BodyFields fields, BodyObjects ids, byte code, SkillGroup group)
        {
            int count = fields.Get<int>("_size");
            int storage = fields.Reference("_items");
            if (count < 0 || count > GameLimit / (code == 1 ? 1 : sizeof(int)) || ids.Used.Contains(storage) ||
                ids.DirectArrays.Contains(storage) ||
                ids.Declared[storage] != null || ids.PrimitiveStorage.TryGetValue(storage, out var other) &&
                (code != other.Code || count != 0 || other.Count != 0))
                throw new InvalidDataException("Invalid original primitive list storage.");
            ids.PrimitiveStorage[storage] = (code, count);
            if (group == null)
                return;
            group.Count = count;
            if (!ids.SkillStorage.TryGetValue(storage, out var owners))
                ids.SkillStorage.Add(storage, owners = new List<SkillGroup>());
            owners.Add(group);
        }

        private void ReadPrimitiveStorage(BinaryReader body, BodyObjects ids, int id, byte code, int count)
        {
            if (NextRecord(body) != 15 || body.ReadInt32() != id || !ids.Used.Add(id))
                throw new InvalidDataException("Invalid career list backing array.");
            int capacity = body.ReadInt32();
            if (capacity < count || capacity > GameLimit / (code == 1 ? 1 : sizeof(int)) || body.ReadByte() != code)
                throw new InvalidDataException("Unexpected career list capacity or element type.");
            long bytes = (long)capacity * (code == 1 ? 1 : sizeof(int));
            if (bytes > body.BaseStream.Length - body.BaseStream.Position)
                throw new EndOfStreamException();
            long end = body.BaseStream.Position + bytes;
            // Direct arrays have no spare list slots. Only publish complete records.
            int[] ReadValues()
            {
                var entries = new int[capacity];
                for (int i = 0; i < capacity; i++)
                    entries[i] = body.ReadInt32();
                return entries;
            }
            float[] ReadFiniteValues()
            {
                var values = new float[capacity];
                for (int i = 0; i < capacity; i++)
                {
                    values[i] = body.ReadSingle();
                    if (!float.IsFinite(values[i]))
                        throw new InvalidDataException("Nonfinite original profile value.");
                }
                return values;
            }
            if (id == ids.CommunicationExperience)
                PlayerCommunicationExperienceLimits = ReadFiniteValues();
            else if (id == ids.CommunicationSkills)
                PlayerCommunicationSkillLimits = ReadValues();
            else if (ids.PersonnelArrays.TryGetValue(id, out var person))
            {
                bool added = code == 8 ? personnelValues.TryAdd(person, ReadValues()) :
                    personnelAbilities.TryAdd(person, ReadFiniteValues());
                if (!added)
                    throw new InvalidDataException("Duplicate original personnel array.");
            }
            if (ids.PositionArrays.TryGetValue(id, out var position))
            {
                // FpsPositionSetting allocates exactly six entries for each FPS role.
                if (capacity != 6)
                    throw new InvalidDataException("Unexpected FPS position setting count.");
                var values = new int[capacity];
                for (int i = 0; i < capacity; i++)
                    values[i] = body.ReadInt32();
                fpsPositions.Add(position.Id, (position.Position, values));
            }
            if (ids.PlayerIndexArrays.TryGetValue(id, out var indexOwners))
            {
                if (count > ids.RemainingFields || indexOwners.Count > 1 && capacity != 0)
                    throw new InvalidDataException("Invalid FPS index storage.");
                ids.RemainingFields -= count;
                var indices = new int[count];
                for (int i = 0; i < count; i++)
                    indices[i] = body.ReadInt32();
                foreach (var plan in indexOwners)
                    plan.PlayerIndices = indices;
            }
            if (ids.ParameterArrays.TryGetValue(id, out var actions))
            {
                if (count > ids.RemainingFields || actions.Count > 1 && capacity != 0)
                    throw new InvalidDataException("Invalid action parameter storage.");
                ids.RemainingFields -= count;
                var values = new float[count];
                for (int i = 0; i < count; i++)
                {
                    values[i] = body.ReadSingle();
                    if (!float.IsFinite(values[i]))
                        throw new InvalidDataException("Nonfinite FPS action parameter.");
                }
                foreach (var action in actions)
                {
                    if (action.Kind != 0 && count < 2)
                        throw new InvalidDataException("Incomplete FPS action target.");
                    action.Parameters = values;
                }
            }
            if (ids.BenchRows.TryGetValue(id, out var benchOwners))
            {
                // Several unused slots may point at one empty Int32[]. Never
                // allow a populated row to stand in for another slot.
                if (benchOwners.Count > 1 && capacity != 0)
                    throw new InvalidDataException("Shared nonempty bench row.");
                var picks = new int[capacity];
                for (int i = 0; i < picks.Length; i++)
                    picks[i] = body.ReadInt32();
                foreach (var row in benchOwners)
                    benchPicks[row.Team][row.Index] = picks;
            }
            if (ids.LineupArrays.TryGetValue(id, out var lineup))
            {
                if (!lineups.TryAdd(lineup, ReadValues()))
                    throw new InvalidDataException("Duplicate team lineup field.");
            }
            if (ids.RosterArrays.TryGetValue(id, out var teamIds))
            {
                var members = new int[count];
                for (int i = 0; i < count; i++)
                    members[i] = body.ReadInt32();
                foreach (int teamId in teamIds)
                    if (!clubRosters.TryAdd(teamId, members))
                        throw new InvalidDataException("Duplicate original team roster.");
            }
            if (ids.NumberStorage.TryGetValue(id, out var names))
            {
                var values = new int[count];
                for (int i = 0; i < count; i++)
                    values[i] = body.ReadInt32();
                foreach (string field in names)
                    switch (field)
                    {
                        case "ClubData.teams": PlayerClubTeams = values; break;
                        case "coaches": CoachIds = values; break;
                        case "observers": AnalystIds = values; break;
                        case "_banList": HeroBans = values; break;
                        case "<joinCupID>k__BackingField": JoinedCupIds = values; break;
                        case "coGroups": CooperativeGroups = values; break;
                        case "opGroups": OpposingGroups = values; break;
                        case "_comsumedGoods": ConsumedGoods = values; break;
                        case "_ladderAvaliableGoalScores": AvailableLadderGoals = values; break;
                        case "_ladderRewardedGoalScores": RewardedLadderGoals = values; break;
                    }
            }
            if (ids.SkillStorage.TryGetValue(id, out var owners))
            {
                var levels = new int[count];
                for (int i = 0; i < count; i++)
                    levels[i] = body.ReadInt32();
                foreach (var owner in owners)
                    owner.Levels = levels;
            }
            body.BaseStream.Position = end;
            ids.Pending.Dequeue();
        }

        private static void RegisterManagerList(BodyFields fields, BodyObjects ids, string name, bool display)
        {
            if (!fields.References.TryGetValue(name, out int list))
                return;
            if (ids.Used.Contains(list) || !IsListOf(ids.Declared[list], "System.Int32, mscorlib") ||
                !ids.PrimitiveLists.TryAdd(list, 8))
                throw new InvalidDataException("Invalid original manager list.");
            if (display)
                ids.NumberFields.Add(list, name);
        }

        internal static string OriginalNation(int id) => (uint)id < NationCodes.Length ? NationCodes[id] :
            throw new InvalidDataException("Unknown original nation.");

        private static string OriginalGame(int id) => id switch
        {
            0 => "FPS", 1 => "MOBA", _ => throw new InvalidDataException("Unknown original project.")
        };

        private bool ReadManagerObject(BinaryReader body, BodyObjects ids, int id)
        {
            // Only follow targets supplied by the manager collections. Their children
            // join the tail of the queue. Never skip an unrecognized child to reach a season.
            if (ids.DirectoryObjects.TryGetValue(id, out var owner))
            {
                var item = ReadFields(body, id, owner.Type, ids);
                // Older profiles may omit these fields. A club can employ people from
                // different games and nations, so never substitute the opening settings.
                int? OptionalCode(string field) => item.Values.ContainsKey(field) ? item.Get<int>(field) : null;
                string ProfileNation()
                {
                    if (!item.Values.ContainsKey("nation"))
                        return null;
                    int nation = item.Get<int>("nation");
                    return (uint)nation < NationCodes.Length ? OriginalNation(nation) : $"#{nation}";
                }
                string ProfileGame()
                {
                    if (!item.Values.ContainsKey("game"))
                        return null;
                    int game = item.Get<int>("game");
                    return game is 0 or 1 ? OriginalGame(game) : $"#{game}";
                }
                void FollowProfile(string type, string field = "_data")
                {
                    if (item.References.TryGetValue(field, out int target) &&
                        (ids.Used.Contains(target) || ids.Declared[target] != type ||
                         !ids.DirectoryObjects.TryAdd(target, (type, owner.Key))))
                        throw new InvalidDataException("Invalid or shared personnel profile.");
                }
                void FollowPersonnelArray(string field, byte code = 11)
                {
                    if (item.References.TryGetValue(field, out int array) &&
                        (!ids.PrimitiveStorage.TryGetValue(array, out var storage) || storage.Code != code ||
                         !ids.PersonnelArrays.TryAdd(array, (owner.Key, owner.Type, field))))
                        throw new InvalidDataException("Invalid personnel array reference.");
                }
                switch (owner.Type)
                {
                    case "EMCompetition":
                        if (item.Get<int>("competitionId") != owner.Key)
                            throw new InvalidDataException("Competition and directory key disagree.");
                        break;
                    case "EMTeam":
                        int data = item.Reference("_data");
                        if (ids.Used.Contains(data) || ids.Declared[data] != "TeamData" ||
                            !ids.DirectoryObjects.TryAdd(data, ("TeamData", owner.Key)))
                            throw new InvalidDataException("Invalid original team profile.");
                        break;
                    case "TeamData":
                        if (item.Get<int>("id") != owner.Key)
                            throw new InvalidDataException("Team and directory key disagree.");
                        RegisterManagerList(item, ids, "members", false);
                        foreach (var (field, element) in MapFields)
                            if (item.References.TryGetValue(field, out int listId) &&
                                (ids.Used.Contains(listId) || !IsListOf(ids.Declared[listId], element + ", Assembly-CSharp") ||
                                 !ids.MapLists.TryAdd(listId, (owner.Key, element))))
                                throw new InvalidDataException("Invalid FPS map list reference.");
                        // TeamData.tactics is List<string>, separate from the numeric lineup instructions.
                        if (item.References.TryGetValue("tactics", out int tactics) &&
                            (ids.Used.Contains(tactics) || !IsListOf(ids.Declared[tactics], "System.String, mscorlib") ||
                             !ids.TacticLists.TryAdd(tactics, (owner.Key, null))))
                            throw new InvalidDataException("Invalid team tactics reference.");
                        if (item.References.TryGetValue("benchPickList", out int bench) &&
                            (ids.Used.Contains(bench) || !IsListOf(ids.Declared[bench], "System.Int32[], mscorlib") ||
                             !ids.BenchLists.TryAdd(bench, owner.Key)))
                            throw new InvalidDataException("Invalid team bench list reference.");
                        if (item.Get<int>("clubId") == PlayerClubId)
                        {
                            playerTeamProfiles.Add(owner.Key);
                            foreach (string field in new[] { "count", "fixedMembers", "randomMembers" })
                                if (item.References.TryGetValue(field, out int templateArray))
                                    ids.LineupArrays.Add(templateArray, (owner.Key, owner.Type, field));
                            foreach (string draftField in DraftFields)
                                if (item.References.TryGetValue(draftField, out int draftArray))
                                    ids.LineupArrays.Add(draftArray, (owner.Key, "MOBA", draftField));
                            if (item.References.TryGetValue("members", out int members))
                                ids.RosterLists.Add(members, owner.Key);
                        }
                        // Opponent lineups also occupy the FIFO before later club records.
                        FollowProfile("MobaLineupData", "mobaLineupData");
                        FollowProfile("FpsLineupData", "fpsLineupData");
                        break;
                    case "FpsPositionSetting":
                        if ((uint)owner.Key >= 5 || item.Get<int>("pos") != owner.Key ||
                            !ids.PositionArrays.TryAdd(item.Reference("posSetting"), (id, owner.Key)))
                            throw new InvalidDataException("Invalid FPS position or position array.");
                        break;
                    case "FpsTacticData":
                    {
                        float experience = item.Get<float>("_tacticExperience");
                        if (item.Get<int>("_id") != owner.Key || !float.IsFinite(experience))
                            throw new InvalidDataException("Invalid FPS lineup tactic.");
                        var plan = new FpsLineupPlan
                        {
                            Id = owner.Key, Experience = experience, Used = item.Get<bool>("_used"),
                            Name = item.Get<string>("_name")
                        };
                        fpsPlans.Add(id, plan);
                        RegisterManagerList(item, ids, "_playerIndexList", false);
                        if (item.References.TryGetValue("_playerIndexList", out int players))
                        {
                            plan.HasPlayerList = true;
                            ids.PlayerIndexLists.Add(players, plan);
                        }
                        RegisterActionList(ids, item, id, "_tacticSetting", "FpsTacticSetting");
                        break;
                    }
                    case "MobaLineupData":
                    case "FpsLineupData":
                        if (owner.Type == "FpsLineupData")
                            foreach (string key in new[] { "_positionSetitng", "_fpsTactics" })
                                if (item.References.TryGetValue(key, out int tableId) &&
                                    (ids.Used.Contains(tableId) || !ids.Tables.TryAdd(tableId, key) ||
                                     !ids.LineupTables.TryAdd(tableId, owner.Key)))
                                    throw new InvalidDataException("Invalid FPS lineup table reference.");
                        if (owner.Type == "MobaLineupData" && item.References.TryGetValue("tacticSetting", out int settings) &&
                            (ids.Used.Contains(settings) || ids.Declared[settings] != "MobaTacticSetting[]" ||
                             !ids.SettingStorage.TryAdd(settings, (owner.Key, "MobaTacticSetting", null))))
                            throw new InvalidDataException("Invalid MOBA settings reference.");
                        // Read and validate all direct arrays, but retain only our club's values.
                        if (!playerTeamProfiles.Contains(owner.Key))
                            break;
                        foreach (string field in new[] { "lineup", "teamInstruction" })
                            if (item.References.TryGetValue(field, out int array))
                                ids.LineupArrays.Add(array, (owner.Key, owner.Type == "MobaLineupData" ? "MOBA" : "FPS", field));
                        break;
                    case "EMTeamMember":
                        MemberStates.Add(owner.Key, (item.Get<int>("_teamId"), item.Get<bool>("_isPlayerMember"),
                            OptionalCode("_emotion"), OptionalCode("_mContractStatus"), OptionalCode("_contractResponse")));
                        FollowProfile("TeamMemberData");
                        FollowPersonnelArray("abilityBase");
                        FollowPersonnelArray("abilityAging");
                        FollowPersonnelArray("abilityAgingLast");
                        FollowPersonnelArray("_appearanceTimes", 8);
                        break;
                    case "TeamMemberData":
                        FollowPersonnelArray("ability");
                        FollowPersonnelArray("_ability");
                        FollowPersonnelArray("characteristic", 8);
                        FollowPersonnelArray("teamClaim", 8);
                        FollowPersonnelArray("upgradeClaim", 8);
                        FollowPersonnelArray("upgradePotential", 8);
                        // teamId is the data record's team, not necessarily the current roster.
                        if (item.Get<int>("id") != owner.Key ||
                            !MemberProfiles.TryAdd(owner.Key, (item.Get<int>("teamId"), item.Get<int>("fans"),
                                item.Get<int>("potential"), ProfileNation(), ProfileGame())))
                            throw new InvalidDataException("Member profile and directory disagree.");
                        foreach (string field in new[] { "position", "style" })
                            if (item.References.TryGetValue(field, out int labels))
                                ids.MemberLabels.Add(labels, (owner.Key, field));
                        break;
                    case "EMStaff":
                        StaffStates.Add(owner.Key, (item.Get<bool>("_retire"), item.Get<int>("_retireDays"),
                            OptionalCode("responseType")));
                        FollowProfile("StaffData");
                        break;
                    case "StaffData":
                        FollowPersonnelArray("ability");
                        FollowPersonnelArray("skillPool", 8);
                        FollowPersonnelArray("functionPool", 8);
                        FollowPersonnelArray("teamClaim", 8);
                        if (item.Get<int>("id") != owner.Key ||
                            !StaffProfiles.TryAdd(owner.Key, (item.Get<int>("clubID"), item.Get<long>("salary"),
                                ProfileNation(), ProfileGame(), item.Values.ContainsKey("type") ? item.Get<int>("type") : (int?)null)))
                            throw new InvalidDataException("Staff profile and directory disagree.");
                        break;
                }
                return true;
            }
            if (ids.Clubs.TryGetValue(id, out long clubKey))
            {
                var club = ReadFields(body, id, "EMClub", ids);
                long money = club.Get<long>("_communiactionMoney");
                long limit = club.Get<long>("_maxCommunicationMoney");
                if (club.References.TryGetValue("_data", out int profileId) &&
                    (ids.Used.Contains(profileId) || ids.Declared[profileId] != "ClubData" ||
                     !ids.ClubProfiles.TryAdd(profileId, clubKey)))
                    throw new InvalidDataException("Invalid club profile reference.");
                if (club.References.TryGetValue("_relationData", out int relation) &&
                    (ids.Used.Contains(relation) || ids.Declared[relation] != "ClubRelation" ||
                     !ids.ClubRelations.TryAdd(relation, clubKey)))
                    throw new InvalidDataException("Invalid club relationship reference.");
                RegisterManagerList(club, ids, "<joinCupID>k__BackingField", clubKey == PlayerClubId);
                if (clubKey == PlayerClubId)
                {
                    PlayerCommunicationMoney = money;
                    PlayerCommunicationLimit = limit;
                    club.References.TryGetValue("_maxCommunicationExp", out ids.CommunicationExperience);
                    club.References.TryGetValue("_maxCommunicationSkill", out ids.CommunicationSkills);
                }
                return true;
            }
            if (ids.ClubRelations.TryGetValue(id, out long relationKey))
            {
                var relation = ReadFields(body, id, "ClubRelation", ids);
                float value = relation.Get<float>("<relationValue>k__BackingField");
                int group = relation.Get<int>("_relationGroup");
                if (!float.IsFinite(value) || group is < -1 or > 1)
                    throw new InvalidDataException("Invalid club relationship value or group.");
                RegisterManagerList(relation, ids, "coGroups", relationKey == PlayerClubId);
                RegisterManagerList(relation, ids, "opGroups", relationKey == PlayerClubId);
                if (relationKey == PlayerClubId)
                {
                    ClubRelationValue = value;
                    ClubRelationGroup = group;
                }
                return true;
            }
            if (ids.ClubProfiles.TryGetValue(id, out long profileKey))
            {
                var profile = ReadFields(body, id, "ClubData", ids);
                int nation = profile.Get<int>("nation");
                float progress = profile.Get<float>("levelValue");
                if (profile.Get<int>("id") != profileKey || (uint)nation >= NationCodes.Length || !float.IsFinite(progress))
                    throw new InvalidDataException("Invalid original club profile.");
                if (profileKey == PlayerClubId)
                {
                    // SaveFileInfo.Create reads the current club, not NewGameData.
                    if (profile.Get<string>("name") != Name || profile.Get<int>("level") != Level ||
                        NationCodes[nation] != CurrentNation || profile.Get<string>("region") != CurrentRegion)
                        throw new InvalidDataException("Current club and save summary disagree.");
                    PlayerClubLevelValue = progress;
                }
                if (profile.References.TryGetValue("teams", out int teams))
                {
                    if (ids.Used.Contains(teams) || !IsListOf(ids.Declared[teams], "System.Int32, mscorlib") ||
                        !ids.PrimitiveLists.TryAdd(teams, 8))
                        throw new InvalidDataException("Invalid club team list.");
                    if (profileKey == PlayerClubId)
                        ids.NumberFields.Add(teams, "ClubData.teams");
                }
                return true;
            }
            if (ids.PendingSeasons.Remove(id))
            {
                var season = ReadFields(body, id, "EMSeason", ids);
                ids.Seasons.Add(id, (season.Get<int>("_competitionId"), season.Get<int>("_startYear"),
                    season.Get<int>("_startDayIndex")));
                if (ids.PendingSeasons.Count == 0)
                    RecentSeasons = ids.History.Select(target => ids.Seasons[target]).ToArray();
                return true;
            }
            if (ids.FinanceKeys.TryGetValue(id, out long financeKey))
            {
                var finance = ReadFields(body, id, "SeasonFinance", ids);
                ids.Finances.Add(financeKey, (financeKey, finance.Get<int>("ThisSeasonId"), finance.Get<int>("SeasonIndex"),
                    finance.Get<long>("OriginalCapital")));
                if (ids.Finances.Count == FinanceSeasonIds.Length)
                    SeasonFinances = FinanceSeasonIds.Select(number => ids.Finances[number]).ToArray();
                return true;
            }
            return false;
        }

        private static readonly (string Field, string Element)[] MapFields =
        {
            ("fpsMapTacticData", "FpsTacticsData"), ("fpsMapTacticDataPower", "FpsTacticDataPower")
        };

        // Keep partially read action graphs private when the bounded prefix ends between rows.
        private FpsActionGroup[] ResolveActionGroups(int tactic)
        {
            if (!settingSlots.TryGetValue((tactic, "TacticsActionGroup"), out var groups))
                return null;
            var result = new FpsActionGroup[groups.Length];
            for (int i = 0; i < groups.Length; i++)
            {
                int id = groups[i];
                if (!actionGroups.TryGetValue(id, out var group) ||
                    !settingSlots.TryGetValue((id, "TacticsAction"), out var actions) ||
                    !actions.All(key => tacticActions.TryGetValue(key, out var entry) &&
                        (!entry.HasParameters || entry.Parameters != null)))
                    return null;
                if (group.Actions == null)
                {
                    group.Actions = actions.Select(key => tacticActions[key]).ToArray();
                    // CSTeamTactic.GetPlayerActionGroup carries the last move forward
                    // for aim and utility. Keep the raw record intact across shared actions.
                    group.ExecutionPositions = new (int X, int Y)[actions.Length];
                    (int X, int Y) waypoint = default;
                    for (int index = 0; index < group.Actions.Length; index++)
                    {
                        var order = group.Actions[index];
                        if (order.Kind == 0)
                            waypoint = (order.X, order.Y);
                        group.ExecutionPositions[index] = waypoint;
                    }
                }
                result[i] = group;
            }
            return result;
        }

        private static void RegisterActionList(BodyObjects ids, BodyFields fields, int id, string field, string element)
        {
            if (fields.References.TryGetValue(field, out int list) &&
                (ids.Used.Contains(list) || !IsListOf(ids.Declared[list], element + ", Assembly-CSharp") ||
                 !ids.MapLists.TryAdd(list, (id, element))))
                throw new InvalidDataException("Invalid FPS action list reference.");
        }

        private bool ReadTeamSettings(BinaryReader body, BodyObjects ids, int id)
        {
            if (ids.ParameterLists.TryGetValue(id, out var action))
            {
                var fields = ReadFields(body, id, ids.Declared[id], ids);
                RegisterStorage(fields, ids, 11, null);
                int array = fields.Reference("_items");
                if (!ids.ParameterArrays.TryGetValue(array, out var targets))
                    ids.ParameterArrays.Add(array, targets = new List<FpsAction>());
                targets.Add(action);
                return true;
            }
            if (ids.MapLists.TryGetValue(id, out var list))
            {
                var fields = ReadFields(body, id, ids.Declared[id], ids);
                int size = fields.Get<int>("_size");
                int array = fields.Reference("_items");
                if (ids.Used.Contains(array) || ids.Declared[array] != list.Element + "[]" ||
                    size < 0 || size > ids.RemainingFields || list.Element == "FpsTacticSetting" && size != 5)
                    throw new InvalidDataException("Invalid map list reference or size.");
                if (ids.SettingStorage.TryGetValue(array, out var prior))
                {
                    if (size != 0 || prior.Count != 0 || prior.Element != list.Element)
                        throw new InvalidDataException("Shared nonempty or mismatched tactic array.");
                    if (!ids.SharedEmptyLists.TryGetValue(array, out var emptyOwners))
                        ids.SharedEmptyLists.Add(array, emptyOwners = new List<int>());
                    emptyOwners.Add(list.Team);
                }
                else if (!ids.DirectArrays.Add(array) ||
                    !ids.SettingStorage.TryAdd(array, (list.Team, list.Element, size)))
                    throw new InvalidDataException("Invalid map list storage.");
                return true;
            }
            if (ids.SettingStorage.TryGetValue(id, out var storage))
            {
                if (NextRecord(body) != 7 || body.ReadInt32() != id || !ids.Used.Add(id) ||
                    body.ReadByte() != 0 || body.ReadInt32() != 1)
                    throw new InvalidDataException("Invalid tactic array shape.");
                int capacity = body.ReadInt32();
                // The MOBA field is a direct array. Null slots are meaningful, unlike spare FPS list capacity.
                int count = storage.Count ?? capacity;
                if (count < 0 || count > ids.RemainingFields || capacity < count || capacity > GameLimit / sizeof(int) ||
                    body.ReadByte() != 4 || Text(body) != storage.Element || body.ReadInt32() <= 0)
                    throw new InvalidDataException("Invalid tactic array type or length.");
                ids.Pending.Dequeue();
                ids.RemainingFields -= count;
                var slots = new int[count];
                for (int i = 0; i < count;)
                {
                    byte record = NextRecord(body);
                    if (record != 9)
                    {
                        int run = record switch { 10 => 1, 13 => body.ReadByte(), 14 => body.ReadInt32(), _ => 0 };
                        if (storage.Count.HasValue || run <= 0 || run > count - i)
                            throw new InvalidDataException("Invalid tactic setting null run.");
                        i += run;
                        continue;
                    }
                    int target = body.ReadInt32();
                    if (target <= 0 || ids.Used.Contains(target) ||
                        ids.Scheduled.Contains(target) && (!ids.SettingRows.TryGetValue(target, out string prior) || prior != storage.Element))
                        throw new InvalidDataException("Invalid tactic setting reference.");
                    slots[i++] = target;
                    if (ids.Scheduled.Add(target))
                    {
                        ids.Pending.Enqueue(target);
                        ids.Declared.Add(target, storage.Element);
                        ids.SettingRows.Add(target, storage.Element);
                    }
                }
                ReadNullPadding(body, capacity - count);
                if (ids.SharedEmptyLists.TryGetValue(id, out var shared))
                {
                    if (capacity != 0)
                        throw new InvalidDataException("Shared tactic backing array must be empty.");
                    foreach (int owner in shared)
                        if (!settingSlots.TryAdd((owner, storage.Element), slots))
                            throw new InvalidDataException("Duplicate empty tactic array.");
                }
                if (!settingSlots.TryAdd((storage.Team, storage.Element), slots))
                    throw new InvalidDataException("Duplicate team tactic array.");
                return true;
            }
            if (ids.MapTactics.TryGetValue(id, out var owners))
            {
                var fields = ReadFields(body, id, "CSTeamTactic", ids);
                RegisterActionList(ids, fields, id, "_playerActionGroupList", "TacticsActionGroup");
                if (fields.References.TryGetValue("_playerStarRequire", out int stars))
                {
                    if (ids.Used.Contains(stars) || !ids.Tables.TryAdd(stars, "_playerStarRequire") ||
                        ids.Declared[stars] == null || !ids.Declared[stars].StartsWith("System.Collections.Generic.Dictionary`2[[", StringComparison.Ordinal))
                        throw new InvalidDataException("Invalid FPS star table reference.");
                    ids.StarOwners.Add(stars, owners);
                }
                foreach (var owner in owners)
                {
                    owner.TacticObject = id;
                    owner.TacticId = fields.Get<int>("_id");
                }
                return true;
            }
            if (ids.FlagLists.TryGetValue(id, out var plan))
            {
                var fields = ReadFields(body, id, ids.Declared[id], ids, teamList: true);
                // InitTacticData allocates Active, PistolRound, EcoRound, ForceBuyRound, FullBuyRound.
                if (fields.Get<int>("_size") != 5 || !ids.FlagStorage.TryAdd(fields.Reference("_items"), plan))
                    throw new InvalidDataException("Invalid map tactic settings list.");
                return true;
            }
            if (ids.FlagStorage.TryGetValue(id, out var flags))
            {
                if (NextRecord(body) != 15 || body.ReadInt32() != id || !ids.Used.Add(id))
                    throw new InvalidDataException("Invalid map tactic settings array.");
                int capacity = body.ReadInt32();
                if (capacity < 5 || capacity > GameLimit || body.ReadByte() != 1)
                    throw new InvalidDataException("Invalid map tactic settings capacity or type.");
                if (capacity > body.BaseStream.Length - body.BaseStream.Position)
                    throw new EndOfStreamException();
                var values = new bool[5];
                for (int i = 0; i < values.Length; i++)
                    values[i] = body.ReadByte() switch
                    {
                        0 => false, 1 => true, _ => throw new InvalidDataException("Invalid map tactic flag.")
                    };
                body.BaseStream.Position += capacity - values.Length;
                flags.Settings = values;
                ids.Pending.Dequeue();
                return true;
            }
            if (!ids.SettingRows.TryGetValue(id, out string element))
                return false;
            var row = ReadFields(body, id, element, ids);
            if (element == "FpsTacticSetting")
            {
                int index = row.Get<int>("playerIndex");
                if ((uint)index >= 5)
                    throw new InvalidDataException("Invalid FPS player slot.");
                fpsSlots.Add(id, new FpsSlot
                {
                    Index = index, Position = row.Get<int>("position"), Area = row.Get<int>("area"),
                    Weapon = row.Get<int>("weapon"), Duty = row.Get<int>("duty"), Mentality = row.Get<int>("mentality"),
                    FireStyle = row.Get<int>("fireStyle"), PushStyle = row.Get<int>("pushStyle")
                });
            }
            else if (element == "TacticsActionGroup")
            {
                RegisterActionList(ids, row, id, "_actions", "TacticsAction");
                actionGroups.Add(id, new FpsActionGroup { PlayerIndex = row.Get<int>("_playerIndex") });
            }
            else if (element == "TacticsAction")
            {
                var entry = new FpsAction
                {
                    X = row.Get<int>("_targetPositionX"), Y = row.Get<int>("_targetPositionY"),
                    Wait = row.Get<int>("_waitTickTime"), Kind = row.Get<int>("_action")
                };
                if (row.References.TryGetValue("_params", out int parameters) &&
                    (ids.Used.Contains(parameters) || !IsListOf(ids.Declared[parameters], "System.Single, mscorlib") ||
                     !ids.ParameterLists.TryAdd(parameters, entry)))
                    throw new InvalidDataException("Invalid FPS action parameters.");
                entry.HasParameters = parameters != 0;
                if ((uint)entry.Kind > 4 || entry.Kind != 0 && !entry.HasParameters)
                    throw new InvalidDataException("Unknown FPS action or missing target parameters.");
                tacticActions.Add(id, entry);
            }
            else if (element == "MobaTacticSetting")
                mentalities.Add(id, row.Get<int>("mentality"));
            else if (element == "FpsTacticsData")
            {
                var detail = new FpsMapDetail { MapId = row.Get<int>("mapId") };
                mapDetails.Add(id, detail);
                if (row.References.TryGetValue("tactic", out int tactic))
                {
                    if (ids.Used.Contains(tactic) || ids.Declared[tactic] != "CSTeamTactic")
                        throw new InvalidDataException("Invalid team tactic reference.");
                    if (!ids.MapTactics.TryGetValue(tactic, out var references))
                        ids.MapTactics.Add(tactic, references = new List<FpsMapDetail>());
                    references.Add(detail);
                }
                if (row.References.TryGetValue("tacticData", out int stats) &&
                    (ids.Used.Contains(stats) || !IsListOf(ids.Declared[stats], "System.String, mscorlib") ||
                     !ids.TacticLists.TryAdd(stats, (0, detail))))
                    throw new InvalidDataException("Invalid map statistics reference.");
                if (row.References.TryGetValue("tacticSettings", out int options) &&
                    (ids.Used.Contains(options) || !IsListOf(ids.Declared[options], "System.Boolean, mscorlib") ||
                     !ids.FlagLists.TryAdd(options, detail)))
                    throw new InvalidDataException("Invalid map settings reference.");
            }
            else
            {
                float power = row.Get<float>("power"), cost = row.Get<float>("cost"), current = row.Get<float>("currentPower");
                if (!float.IsFinite(power) || !float.IsFinite(cost) || !float.IsFinite(current))
                    throw new InvalidDataException("Nonfinite FPS tactic data.");
                powers.Add(id, (row.Get<int>("mapID"), row.Get<int>("tacticID"), power, cost, current));
            }
            return true;
        }

        // Only decode recognized queue heads, never scan for a matching record.
        private bool ReadDirectoryRecord(BinaryReader body, BodyObjects ids)
        {
            int id = ids.Pending.Peek();
            if (!Story && ReadTeamSettings(body, ids, id))
                return true;
            if (ids.TacticLists.TryGetValue(id, out var tacticTeam))
            {
                var fields = ReadFields(body, id, ids.Declared[id], ids, teamList: true);
                int size = fields.Get<int>("_size");
                if (size < 0 || size > ids.RemainingFields || tacticTeam.Map != null && size != 3 ||
                    !ids.TacticStorage.TryAdd(fields.Reference("_items"), (tacticTeam.Team, tacticTeam.Map, size)))
                    throw new InvalidDataException("Invalid team tactics storage.");
                return true;
            }
            bool isTactics = ids.TacticStorage.TryGetValue(id, out var tacticList);
            if (ids.MemberLabels.TryGetValue(id, out var labels) || isTactics)
            {
                if (NextRecord(body) != 17 || body.ReadInt32() != id || !ids.Used.Add(id))
                    throw new InvalidDataException("Unexpected player label array.");
                int capacity = body.ReadInt32();
                int labelCount = isTactics ? tacticList.Count : capacity;
                if (labelCount < 0 || capacity < labelCount || capacity > GameLimit / sizeof(int) ||
                    labelCount > ids.RemainingFields)
                    throw new InvalidDataException("Invalid player label or team tactics capacity.");
                ids.RemainingFields -= labelCount;
                var values = new string[labelCount];
                // A single null run can include both the last logical item and unused capacity.
                for (int i = 0; i < capacity;)
                {
                    byte record = NextRecord(body);
                    if (record is 6 or 9)
                    {
                        if (i >= labelCount)
                            throw new InvalidDataException("Unexpected team tactic in spare capacity.");
                        values[i++] = ReadTableKey(body, ids, record);
                        continue;
                    }
                    int run = record switch { 10 => 1, 13 => body.ReadByte(), 14 => body.ReadInt32(), _ => 0 };
                    if (run <= 0 || run > capacity - i)
                        throw new InvalidDataException("Invalid player label null run.");
                    i += run;
                }
                // The original parses these strings in the save's locale. Preserve
                // proficiency, wins and uses verbatim instead of normalizing numbers.
                if (isTactics && tacticList.Map != null)
                    tacticList.Map.Statistics = values;
                else
                {
                    var destination = isTactics ? teamTactics : labels.Field == "position" ? MemberPositions : MemberStyles;
                    if (!destination.TryAdd(isTactics ? tacticList.Team : labels.Member, values))
                        throw new InvalidDataException("Duplicate player labels.");
                }
                ids.Pending.Dequeue();
                return true;
            }
            if (ids.BenchLists.TryGetValue(id, out int benchTeam))
            {
                var list = ReadFields(body, id, ids.Declared[id], ids, teamList: true);
                int benchCount = list.Get<int>("_size");
                if (benchCount < 0 || benchCount > GameLimit / sizeof(int) ||
                    !ids.BenchStorage.TryAdd(list.Reference("_items"), (benchTeam, benchCount)))
                    throw new InvalidDataException("Invalid bench list storage.");
                return true;
            }
            if (ids.BenchStorage.TryGetValue(id, out var bench))
            {
                // NRBF Jagged, rank one, PrimitiveArray of Int32. The rows are queued
                // after all earlier references, never inline or found by byte search.
                if (NextRecord(body) != 7 || body.ReadInt32() != id || !ids.Used.Add(id) ||
                    body.ReadByte() != 1 || body.ReadInt32() != 1)
                    throw new InvalidDataException("Invalid bench array shape.");
                int capacity = body.ReadInt32();
                if (capacity < bench.Count || capacity > GameLimit / sizeof(int) ||
                    body.ReadByte() != 7 || body.ReadByte() != 8)
                    throw new InvalidDataException("Invalid bench row type or capacity.");
                ids.Pending.Dequeue();
                if (bench.Count > ids.RemainingFields)
                    throw new InvalidDataException("Too many team bench rows.");
                ids.RemainingFields -= bench.Count;
                if (bench.Count > (body.BaseStream.Length - body.BaseStream.Position) / 5)
                    throw new EndOfStreamException();
                if (!benchPicks.TryAdd(bench.Team, new int[bench.Count][]))
                    throw new InvalidDataException("Duplicate bench selection.");
                for (int i = 0; i < bench.Count; i++)
                {
                    if (NextRecord(body) != 9)
                        throw new InvalidDataException("Expected bench row reference.");
                    int target = body.ReadInt32();
                    if (!ids.BenchRows.TryGetValue(target, out var owners))
                    {
                        if (target <= 0 || ids.Used.Contains(target) || !ids.Scheduled.Add(target))
                            throw new InvalidDataException("Invalid bench row reference.");
                        ids.Pending.Enqueue(target);
                        ids.Declared.Add(target, null);
                        ids.DirectArrays.Add(target);
                        ids.PrimitiveStorage.Add(target, (8, 0));
                        ids.BenchRows.Add(target, owners = new List<(int Team, int Index)>());
                    }
                    else if (ids.Used.Contains(target))
                    {
                        var first = owners[0];
                        if (benchPicks[first.Team][first.Index] is not { Length: 0 } empty)
                            throw new InvalidDataException("Shared nonempty bench row.");
                        benchPicks[bench.Team][i] = empty;
                    }
                    owners.Add((bench.Team, i));
                }
                ReadNullPadding(body, capacity - bench.Count);
                return true;
            }
            if (ids.PrimitiveStorage.TryGetValue(id, out var storage))
            {
                ReadPrimitiveStorage(body, ids, id, storage.Code, storage.Count);
                return true;
            }
            if (ids.SkillLists.TryGetValue(id, out var group))
            {
                RegisterStorage(ReadFields(body, id, ids.Declared[id], ids), ids, 8, group);
                return true;
            }
            if (id == ids.SeasonList)
            {
                var history = ReadFields(body, id, ids.Declared[id], ids);
                int countSeasons = history.Get<int>("_size");
                ids.SeasonStorage = history.Reference("_items");
                if (countSeasons < 0 || countSeasons > GameLimit / sizeof(int) ||
                    ids.Used.Contains(ids.SeasonStorage) || ids.Declared[ids.SeasonStorage] != "EMSeason[]")
                    throw new InvalidDataException("Invalid season history list.");
                RecentSeasonCount = countSeasons;
                return true;
            }
            if (id == ids.SeasonStorage)
            {
                ReadReferenceArray(body, ids, id, RecentSeasonCount.Value, "EMSeason");
                if (ids.History.Count == 0)
                    RecentSeasons = Array.Empty<(int, int, int)>();
                return true;
            }
            if (!Story && ReadManagerObject(body, ids, id))
                return true;
            if (id == ids.CupChoices)
            {
                ReadPrimitiveStorage(body, ids, id, 1, 0);
                return true;
            }
            if (ids.Tables.ContainsKey(id) || ids.TutorialContainers.Contains(id) ||
                !Story && ids.PrimitiveLists.ContainsKey(id))
                return ReadQueuedContainer(body, ids);
            if (ids.Managers.TryGetValue(id, out string type))
            {
                var manager = ReadFields(body, id, type, ids);
                switch (type)
                {
                    case "EMSponsorManager":
                        manager.References.TryGetValue("_firstChooseCup", out ids.CupChoices);
                        SponsorContractLevel = manager.Get<int>("_sponsorContractLevel");
                        SponsorStart = manager.Get<DateTime>("_sponsorStartDate");
                        SponsorEnd = manager.Get<DateTime>("_sponsorEndDate");
                        SponsorContractId = manager.Get<int>("_sponsorContractId");
                        break;
                    case "EMStaffManager":
                        int coaches = manager.Get<int>("_coachPositionNum");
                        int analysts = manager.Get<int>("_observerPositionNum");
                        if (coaches < 0 || analysts < 0)
                            throw new InvalidDataException("Invalid staff slot counts.");
                        RegisterManagerList(manager, ids, "coaches", true);
                        RegisterManagerList(manager, ids, "observers", true);
                        RegisterManagerList(manager, ids, "_teamBuildingAvaliable", false);
                        CoachSlots = coaches;
                        AnalystSlots = analysts;
                        break;
                    case "HeroManager":
                        RegisterManagerList(manager, ids, "_banList", true);
                        break;
                    case "EMTrainingManager":
                        RecoveryLevel = manager.Get<int>("_recoverLevel");
                        break;
                    case "EMTransferManager":
                        TransferPoolLimit = manager.Get<int>("_transferPoolLimit");
                        break;
                }
                return true;
            }
            if (id == ids.NoticeStorage)
            {
                ReadReferenceArray(body, ids, id, SocialNoticeCount.Value, "EMCareerSNSNotice");
                if (SocialNoticeCount == 0)
                    SocialFanChange = 0;
                return true;
            }
            if (ids.NoticeCopies.TryGetValue(id, out int copies))
            {
                // The optional prefix may finish before the queued notice bodies.
                // Do not expose text or a partial fan total, or seek past an unknown object.
                if (ids.RemainingFields < 5)
                {
                    QueueStopReason = QueueStop.FieldLimit;
                    return false;
                }
                if (body.BaseStream.Length - body.BaseStream.Position == 1)
                {
                    if (body.ReadByte() == 11)
                    {
                        QueueStopReason = QueueStop.MissingNotices;
                        return false;
                    }
                    if (body.BaseStream.Length == BodyPreviewLimit)
                        throw new EndOfStreamException();
                    throw new InvalidDataException("Truncated social notice.");
                }
                var notice = ReadFields(body, id, "EMCareerSNSNotice", ids);
                notice.Get<int>("_type");
                notice.Get<DateTime>("_date");
                notice.Get<string>("_content");
                notice.Get<int>("_level");
                ids.FanChange += (long)copies * notice.Get<int>("_fansChange");
                ids.NoticeCopies.Remove(id);
                if (ids.NoticeCopies.Count == 0)
                    SocialFanChange = ids.FanChange;
                return true;
            }
            if (ids.NpcKeys.TryGetValue(id, out uint npcKey))
            {
                // InitNPC inserts EMCareerNPC under CfgCareerNPC.ID. Its inherited
                // EMCareerRole._id refers to CfgCareerRole and need not equal the NPC ID.
                var npc = ReadFields(body, id, "EMCareerNPC", ids);
                if (npc.Get<uint>("ID") != npcKey)
                    throw new InvalidDataException("NPC object and directory key disagree.");
                ids.Roles.Add(new NpcRole(npcKey, npc.Get<uint>("_id"), npc.Get<int>("_level")));
                if (ids.Roles.Count == ids.NpcKeys.Count)
                    NpcRoles = ids.Roles.ToArray();
                return true;
            }
            if (ids.Comparers.TryGetValue(id, out var comparer))
            {
                string declaration = ids.Declared[id];
                string alternate = comparer.EnumKey != null ? comparer.ComparerType.Replace("EnumEqualityComparer", "ObjectEqualityComparer") : null;
                if (declaration != comparer.ComparerType && declaration != comparer.ComparerInterface &&
                    (comparer.EnumKey == null || declaration != alternate))
                    return false;
                if (NextRecord(body) != 4 || body.ReadInt32() != id || !ids.Used.Add(id))
                    throw new InvalidDataException("Invalid directory comparer reference.");
                string concrete = Text(body);
                if (declaration == comparer.ComparerInterface && concrete != comparer.ComparerType && concrete != alternate)
                    return false; // Do not interpret custom comparers or the records following them.
                if ((declaration != comparer.ComparerInterface && concrete != declaration) || body.ReadInt32() != 0)
                    throw new InvalidDataException("Invalid directory comparer.");
                ids.Pending.Dequeue();
                return true;
            }
            if (!ids.PairArrays.TryGetValue(id, out var table) || table.ComparerId == 0 || !ids.Used.Contains(table.ComparerId))
                return false;
            if (NextRecord(body) != 7 || body.ReadInt32() != id || !ids.Used.Add(id) ||
                body.ReadByte() != 0 || body.ReadInt32() != 1)
                throw new InvalidDataException("Invalid directory array.");
            ids.Pending.Dequeue();
            int count = body.ReadInt32();
            if (count < 0 || count > table.HashSize || count > GameLimit / sizeof(int) ||
                body.ReadByte() != 3 || Text(body) != table.PairType)
                throw new InvalidDataException("Invalid directory array length or type.");
            // A worldwide roster can exceed the bounded preview. Never allocate or
            // publish a partial directory, even if its declared hash capacity is huge.
            if (count > ids.RemainingFields / 2)
            {
                if (!Story && body.BaseStream.Length == BodyPreviewLimit &&
                    table.Field is "_team" or "_teamMember" or "_retiredMember" or "_staff")
                {
                    QueueStopReason = QueueStop.FieldLimit;
                    return false;
                }
                throw new InvalidDataException("Original directory exceeds the field budget.");
            }
            ids.RemainingFields -= count * 2;
            var entries = new KeyValuePair<long, int>[count];
            var relations = table.Field == "_relations" ? new KeyValuePair<uint, float>[count] : null;
            var groups = table.Skill ? new SkillGroup[count] : null;
            var textKeys = table.StringKey ? new HashSet<string>(StringComparer.Ordinal) : null;
            var knowledge = table.Field == "_heroUnderstands" ? new KeyValuePair<string, int>[count] : null;
            var shops = table.Field == "_stores" ? new Store[count] : null;
            var seen = new HashSet<long>();
            for (int i = 0; i < count; i++)
            {
                byte record = NextRecord(body);
                int instance = body.ReadInt32();
                // Mono v05 can give an inline KeyValuePair a positive object id. Do not
                // let a value record consume a queued object's id or reuse a previous one.
                if (instance == 0 || ids.Scheduled.Contains(instance) || !ids.Used.Add(instance))
                    throw new InvalidDataException("Invalid directory entry identifier.");
                if (record == 4)
                {
                    ids.PairLayouts.Add(instance, table.PairType);
                    if (Text(body) != table.PairType || body.ReadInt32() != 2 ||
                        Text(body) != "key" || Text(body) != "value")
                        throw new InvalidDataException("Invalid directory entry layout.");
                    if (table.StringKey)
                    {
                        if (body.ReadByte() != 1 || (knowledge == null
                            ? body.ReadByte() != 3 || Text(body) != table.ListType
                            : body.ReadByte() != 0 || body.ReadByte() != 8))
                            throw new InvalidDataException("Invalid string-keyed directory layout.");
                    }
                    else if (table.EnumKey != null)
                    {
                        if (body.ReadByte() != 4 || body.ReadByte() != (table.Skill ? 3 : table.ReferenceType != null ? 4 : 0) ||
                            Text(body) != table.EnumKey || body.ReadInt32() <= 0 ||
                            (table.Skill ? Text(body) != table.ListType : table.ReferenceType != null ?
                                Text(body) != table.ReferenceType || body.ReadInt32() <= 0 : body.ReadByte() != 8))
                            throw new InvalidDataException("Invalid enum-keyed table layout.");
                    }
                    else if (body.ReadByte() != 0 || body.ReadByte() != (table.ReferenceType == null ? 0 : 4) ||
                        body.ReadByte() != (table.Unsigned ? 15 : 8))
                        throw new InvalidDataException("Invalid directory entry primitives.");
                    else if (table.ReferenceType == null)
                    {
                        if (body.ReadByte() != (relations == null ? 8 : 11))
                            throw new InvalidDataException("Invalid numeric table value type.");
                    }
                    else if (Text(body) != table.ReferenceType || body.ReadInt32() <= 0)
                        throw new InvalidDataException("Invalid directory value declaration.");
                }
                else if (record != 1 || !ids.PairLayouts.TryGetValue(body.ReadInt32(), out string layout) || layout != table.PairType)
                    throw new InvalidDataException("Unknown directory entry metadata.");
                if (table.StringKey)
                {
                    string label = ReadTableKey(body, ids);
                    if (!textKeys.Add(label))
                        throw new InvalidDataException("Duplicate original string key.");
                    if (knowledge != null)
                        knowledge[i] = new KeyValuePair<string, int>(label, body.ReadInt32());
                    else
                    {
                        if (NextRecord(body) != 9)
                            throw new InvalidDataException("Missing store inventory.");
                        int inventory = body.ReadInt32();
                        if (inventory <= 0 || ids.Used.Contains(inventory) || !ids.Scheduled.Add(inventory))
                            throw new InvalidDataException("Invalid store inventory reference.");
                        ids.Pending.Enqueue(inventory);
                        ids.Declared.Add(inventory, table.ListType);
                        shops[i] = new Store { Key = label };
                        ids.Inventories.Add(inventory, shops[i]);
                        ids.Tables.Add(inventory, "_storeInventory");
                    }
                    continue;
                }
                long key = table.EnumKey != null ? ReadEnumKey(body, ids, table.EnumKey) : table.Unsigned ? (long)body.ReadUInt32() : body.ReadInt32();
                if (!seen.Add(key))
                    throw new InvalidDataException("Duplicate table key.");
                if (relations != null)
                {
                    float score = body.ReadSingle();
                    if (!float.IsFinite(score))
                        throw new InvalidDataException("Invalid relationship score.");
                    relations[i] = new KeyValuePair<uint, float>((uint)key, score);
                    continue;
                }
                if (table.Skill)
                {
                    if (NextRecord(body) != 9)
                        throw new InvalidDataException("Missing skill levels.");
                    int list = body.ReadInt32();
                    if (list <= 0 || ids.Used.Contains(list) || !ids.Scheduled.Add(list))
                        throw new InvalidDataException("Invalid skill list reference.");
                    groups[i] = new SkillGroup { Character = (int)key };
                    ids.SkillLists.Add(list, groups[i]);
                    ids.Declared.Add(list, table.ListType);
                    ids.Pending.Enqueue(list);
                    continue;
                }
                string valueType = table.ReferenceType;
                if (valueType == null)
                {
                    entries[i] = new KeyValuePair<long, int>(key, body.ReadInt32());
                    continue;
                }
                if (NextRecord(body) != 9)
                    throw new InvalidDataException("Missing directory value.");
                int target = body.ReadInt32();
                if (target <= 0 || ids.Used.Contains(target) ||
                    ids.Declared.TryGetValue(target, out string declared) && declared != valueType)
                    throw new InvalidDataException("Invalid directory object reference.");
                if (table.Field == "_club" && !ids.Clubs.TryAdd(target, key) ||
                    table.Field == "_recordSeasonID" && !ids.FinanceKeys.TryAdd(target, key))
                    throw new InvalidDataException("Duplicate manager directory object.");
                if (table.Field == "_npcs" && !ids.NpcKeys.TryAdd(target, (uint)key))
                    throw new InvalidDataException("Two NPC keys point to the same character.");
                if (valueType is "FpsPositionSetting" or "FpsTacticData" &&
                    !ids.DirectoryObjects.TryAdd(target, (valueType, (int)key)))
                    throw new InvalidDataException("Shared FPS lineup dictionary value.");
                if (valueType is "EMCompetition" or "EMTeam" or "EMTeamMember" or "EMStaff")
                {
                    if (ids.DirectoryObjects.TryGetValue(target, out var priorObject) && priorObject != (valueType, (int)key))
                        throw new InvalidDataException("Inconsistent manager directory reference.");
                    ids.DirectoryObjects[target] = (valueType, (int)key);
                }
                if (ids.Scheduled.Add(target))
                {
                    ids.Pending.Enqueue(target);
                    ids.Declared.Add(target, valueType);
                }
                entries[i] = new KeyValuePair<long, int>(key, target);
            }
            if (knowledge != null)
                HeroKnowledge = knowledge;
            else if (shops != null)
                Stores = shops;
            else if (relations != null)
                Relations = relations;
            else if (table.Field == "_skillLevelSpecific")
                SpecificSkills = groups;
            else if (table.Field == "_skillLevelCommon")
                CommonSkills = groups;
            else
                StoreTable(table, entries);
            return true;
        }

        private static string ReadTableKey(BinaryReader body, BodyObjects ids) => ReadTableKey(body, ids, NextRecord(body));

        private static string ReadTableKey(BinaryReader body, BodyObjects ids, byte record)
        {
            int id = body.ReadInt32();
            string key;
            if (record == 6 && id > 0 && !ids.Scheduled.Contains(id) && ids.Used.Add(id))
            {
                key = Text(body);
                ids.Strings.Add(id, key);
            }
            else if (record != 9 || !ids.Strings.TryGetValue(id, out key))
                throw new InvalidDataException("Invalid string table key.");
            if (key.Length > 256 || key.Any(char.IsControl))
                throw new InvalidDataException("Invalid original catalog label.");
            return key;
        }

        private static int ReadEnumKey(BinaryReader body, BodyObjects ids, string expected)
        {
            byte record = NextRecord(body);
            int id = body.ReadInt32();
            if (id >= 0 || !ids.Used.Add(id))
                throw new InvalidDataException("Invalid table enum identifier.");
            if (record == 5)
            {
                if (Text(body) != expected || body.ReadInt32() != 1 || Text(body) != "value__" ||
                    body.ReadByte() != 0 || body.ReadByte() != 8 || body.ReadInt32() <= 0)
                    throw new InvalidDataException("Invalid table enum.");
                ids.EnumTypes.Add(id, expected);
            }
            else if (record != 1 || !ids.EnumTypes.TryGetValue(body.ReadInt32(), out string type) || type != expected)
                throw new InvalidDataException("Invalid table enum metadata.");
            return body.ReadInt32();
        }

        // Only skip a typed array in FIFO order. The list count excludes spare nulls.
        // Keep list order even when multiple slots point to the same queued object.
        private static void ReadReferenceArray(BinaryReader body, BodyObjects ids, int id, int count, string element)
        {
            if (NextRecord(body) != 7 || body.ReadInt32() != id || !ids.Used.Add(id) ||
                body.ReadByte() != 0 || body.ReadInt32() != 1)
                throw new InvalidDataException("Invalid original reference array.");
            int capacity = body.ReadInt32();
            if (capacity < count || capacity > GameLimit / sizeof(int) || body.ReadByte() != 4 ||
                Text(body) != element || body.ReadInt32() <= 0)
                throw new InvalidDataException("Invalid reference array type or capacity.");
            ids.Pending.Dequeue();
            for (int i = 0; i < count; i++)
            {
                if (NextRecord(body) != 9)
                    throw new InvalidDataException("Expected an original object reference.");
                int target = body.ReadInt32();
                if (target <= 0 || ids.Used.Contains(target) || ids.Declared.TryGetValue(target, out string type) &&
                    type != element)
                    throw new InvalidDataException("Invalid original array reference.");
                if (element == "EMSeason")
                {
                    ids.History.Add(target);
                    ids.PendingSeasons.Add(target);
                }
                if (element == "EMCareerSNSNotice")
                {
                    ids.NoticeCopies.TryGetValue(target, out int copies);
                    ids.NoticeCopies[target] = copies + 1;
                }
                if (ids.Scheduled.Add(target))
                {
                    ids.Pending.Enqueue(target);
                    ids.Declared.Add(target, element);
                }
            }
            ReadNullPadding(body, capacity - count);
        }

        private static void ReadNullPadding(BinaryReader body, int remaining)
        {
            while (remaining > 0)
            {
                int run = NextRecord(body) switch
                {
                    10 => 1,
                    13 => body.ReadByte(),
                    14 => body.ReadInt32(),
                    _ => throw new InvalidDataException("Expected null reference array padding.")
                };
                if (run <= 0 || run > remaining)
                    throw new InvalidDataException("Invalid reference array null run.");
                remaining -= run;
            }
        }

        private static uint[] ReadIdArray(BinaryReader body, BodyObjects ids, int items, int size)
        {
            if (NextRecord(body) != 15 || body.ReadInt32() != items || ids.Pending.Dequeue() != items ||
                !ids.Used.Add(items))
                throw new InvalidDataException("Unexpected original ID array.");
            int capacity = body.ReadInt32();
            if (capacity < size || capacity > GameLimit / sizeof(uint) || body.ReadByte() != 15)
                throw new InvalidDataException("Invalid original ID array.");
            if (capacity > (body.BaseStream.Length - body.BaseStream.Position) / sizeof(uint))
                throw new EndOfStreamException();
            // Only the active prefix belongs to the List. Keep zero (the player) and original order.
            var members = new uint[size];
            for (int i = 0; i < size; i++)
                members[i] = body.ReadUInt32();
            body.BaseStream.Position += (capacity - size) * sizeof(uint);
            return members;
        }

        private sealed class BodyFields
        {
            internal string RosterType;
            internal readonly Dictionary<string, object> Values = new();
            internal readonly Dictionary<string, int> References = new();
            internal T Get<T>(string name) => Values.TryGetValue(name, out var value) && value is T typed
                ? typed : throw new InvalidDataException("Missing or mistyped game field.");
            internal int Reference(string name) => References.TryGetValue(name, out int id)
                ? id : throw new InvalidDataException("Missing game reference.");
        }

        private sealed class BodyLayout
        {
            internal string Type;
            internal string[] Names, Types;
            internal byte[] Kinds, Codes;
        }

        private static BodyLayout ReadLayout(BinaryReader body, int expectedId, string type, BodyObjects ids)
        {
            byte record = NextRecord(body);
            if (record is not (1 or 4 or 5) || body.ReadInt32() != expectedId || expectedId <= 0 ||
                !ids.Used.Add(expectedId))
                throw new InvalidDataException("Unexpected original game object.");
            if (record == 1)
            {
                if (!ids.Layouts.TryGetValue(body.ReadInt32(), out var layout) || layout.Type != type)
                    throw new InvalidDataException("Unexpected original class metadata.");
                return layout;
            }
            if ((record == 4) != type.StartsWith("System.Collections.Generic.", StringComparison.Ordinal) || Text(body) != type)
                throw new InvalidDataException("Unexpected original class declaration.");
            int count = body.ReadInt32();
            if (count <= 0 || count > 512)
                throw new InvalidDataException("Invalid original game field count.");
            var names = new string[count];
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < count; i++)
                if (!seen.Add(names[i] = Text(body)))
                    throw new InvalidDataException("Duplicate original game field.");
            var kinds = body.ReadBytes(count);
            if (kinds.Length != count)
                throw new EndOfStreamException();
            var codes = new byte[count];
            var types = new string[count];
            for (int i = 0; i < count; i++)
                switch (kinds[i])
                {
                    case 0: case 7: codes[i] = body.ReadByte(); break;
                    case 1: case 2: case 5: case 6: break;
                    case 3: types[i] = Text(body); break;
                    case 4: types[i] = Text(body); body.ReadInt32(); break;
                    default: throw new InvalidDataException("Unknown game member type.");
                }
            if (record == 5)
                body.ReadInt32(); // library ID
            var result = new BodyLayout { Type = type, Names = names, Kinds = kinds, Types = types, Codes = codes };
            ids.Layouts.Add(expectedId, result);
            return result;
        }

        private static BodyFields ReadFields(BinaryReader body, int expectedId, string type, BodyObjects ids, bool teamList = false)
        {
            if (type is not ("EMGame" or "EMCareerGame") &&
                (ids.Pending.Count == 0 || ids.Pending.Dequeue() != expectedId))
                throw new InvalidDataException("Unexpected original object queue order.");
            var layout = ReadLayout(body, expectedId, type, ids);
            var names = layout.Names;
            var kinds = layout.Kinds;
            var types = layout.Types;
            var codes = layout.Codes;
            int count = names.Length;
            ids.RemainingFields -= count;
            if (ids.RemainingFields < 0)
            {
                if (body.BaseStream.Length == BodyPreviewLimit && (ids.DirectoryObjects.ContainsKey(expectedId) ||
                    ids.Clubs.ContainsKey(expectedId) || ids.ClubRelations.ContainsKey(expectedId) || ids.ClubProfiles.ContainsKey(expectedId)))
                    throw new EndOfStreamException();
                throw new InvalidDataException("Too many leading game fields.");
            }
            bool roster = type.StartsWith("System.Collections.Generic.List`1[[System.UInt32,", StringComparison.Ordinal);
            var fields = new BodyFields();
            for (int i = 0; i < count; i++)
            {
                string expectedType = (type, names[i]) switch
                {
                    ("EMGame", "_newData") => "NewGameData",
                    ("FpsTacticsData", "tactic") => "CSTeamTactic",
                    ("TacticsAction", "_action") => "TacticsAction+ActionType",
                    ("FpsPositionSetting", "pos") => "EMGamePositionFPS",
                    ("EMGame", "_finance") => "EMFinance",
                    ("EMGame", "_bpStep") => "BPStepType",
                    ("EMGame", _) => ManagerType(names[i]),
                    ("EMFinance", "_status") => "FinanceStatus",
                    ("EMClub", "_data") => "ClubData",
                    ("EMTeam", "_data") => "TeamData",
                    ("TeamData", "mobaLineupData") => "MobaLineupData",
                    ("TeamData", "fpsLineupData") => "FpsLineupData",
                    ("TeamData" or "TeamMemberData" or "StaffData", "game") => "EMGameType",
                    ("StaffData", "type") => "EMStaffType",
                    ("ClubRelation", "_relationGroup") => "ClubRelation+RelationGroup",
                    ("EMTeamMember", "_data") => "TeamMemberData",
                    ("EMStaff", "_data") => "StaffData",
                    ("EMTeamMember", "_contractResponse") or ("EMStaff", "responseType") => "NegotiateContractResponseType",
                    ("EMTeamMember", "_emotion") => "EmotionState",
                    ("EMTeamMember", "_mContractStatus") => "ContractStatus",
                    ("EMClub", "_relationData") => "ClubRelation",
                    ("EMCareerGame", "_player") => "EMCareerPlayer",
                    ("EMCareerGame", "_bpStep") => "BPStepType",
                    ("EMCareerSNSNotice", "_type") => "EMCareerSNSNotice+Type",
                    ("EMCareerPlayer" or "EMCareerNPC", "_position") => "EMGamePositionMoba",
                    ("NewGameData" or "ClubData" or "TeamMemberData" or "StaffData", "nation") => "EMNation",
                    ("NewGameData", "gameType") => "EMGameType",
                    _ => null
                };
                if (expectedType != null && (kinds[i] != 4 || types[i] != expectedType))
                    throw new InvalidDataException("Unexpected original member declaration.");
                if (type == "EMCareerPlayer" &&
                    names[i] is "_gamerExp" or "_spiritCurrent" or "_spiritLimit" or "_stressCurrent" or "_stressLimit" or "<Fans>k__BackingField" &&
                    (kinds[i] != 0 || codes[i] != (names[i] == "<Fans>k__BackingField" ? 8 : 11)))
                    throw new InvalidDataException("Unexpected player metric declaration.");
                if ((type == "EMCareerPlayer" && names[i] is "_roleID" or "_cocahID" ||
                    type == "EMCareerNPC" && names[i] is "ID" or "_id") && (kinds[i] != 0 || codes[i] != 15))
                    throw new InvalidDataException("Expected an unsigned character identifier.");
                if (type == "EMCareerGame" && names[i] == "_playerTeamMembers")
                {
                    if (kinds[i] != 3 || !types[i].StartsWith("System.Collections.Generic.List`1[[System.UInt32, mscorlib,", StringComparison.Ordinal) ||
                        !types[i].EndsWith("]]", StringComparison.Ordinal))
                        throw new InvalidDataException("Unexpected original team member list type.");
                    fields.RosterType = types[i];
                }
                if (type == "FpsLineupData" && names[i] is "_positionSetitng" or "_fpsTactics" &&
                    (kinds[i] != 3 || !types[i].StartsWith("System.Collections.Generic.Dictionary`2[[", StringComparison.Ordinal)))
                    throw new InvalidDataException("Unexpected FPS lineup dictionary declaration.");
                if (type == "CSTeamTactic" && names[i] == "_playerStarRequire" &&
                    (kinds[i] != 3 || !types[i].StartsWith("System.Collections.Generic.Dictionary`2[[EMGamePositionFPS, Assembly-CSharp", StringComparison.Ordinal)))
                    throw new InvalidDataException("Unexpected tactic position table declaration.");
                string actionElement = (type, names[i]) switch
                {
                    ("CSTeamTactic", "_playerActionGroupList") => "TacticsActionGroup, Assembly-CSharp",
                    ("TacticsActionGroup", "_actions") => "TacticsAction, Assembly-CSharp",
                    ("TacticsAction", "_params") => "System.Single, mscorlib",
                    ("FpsTacticData", "_playerIndexList") => "System.Int32, mscorlib",
                    ("FpsTacticData", "_tacticSetting") => "FpsTacticSetting, Assembly-CSharp",
                    _ => null
                };
                if (actionElement != null && (kinds[i] != 3 || !IsListOf(types[i], actionElement)) ||
                    names[i] == "_items" && ids.ParameterLists.ContainsKey(expectedId) && (kinds[i] != 7 || codes[i] != 11))
                    throw new InvalidDataException("Invalid FPS action collection declaration.");
                if (type == "TeamData")
                    foreach (var (field, element) in MapFields)
                        if (names[i] == field && (kinds[i] != 3 || !IsListOf(types[i], element + ", Assembly-CSharp")))
                            throw new InvalidDataException("Unexpected FPS map declaration.");
                if (names[i] == "_items" && ids.MapLists.TryGetValue(expectedId, out var mapList) &&
                    (kinds[i] != 4 || types[i] != mapList.Element + "[]") ||
                    type == "MobaLineupData" && names[i] == "tacticSetting" && (kinds[i] != 4 || types[i] != "MobaTacticSetting[]"))
                    throw new InvalidDataException("Unexpected team settings array declaration.");
                if (type == "TeamData" && names[i] == "tactics" &&
                    (kinds[i] != 3 || !IsListOf(types[i], "System.String, mscorlib")))
                    throw new InvalidDataException("Unexpected team tactics declaration.");
                if (type == "FpsTacticsData" && names[i] is "tacticData" or "tacticSettings" &&
                    (kinds[i] != 3 || !IsListOf(types[i], names[i] == "tacticData" ? "System.String, mscorlib" : "System.Boolean, mscorlib")))
                    throw new InvalidDataException("Unexpected map tactic declaration.");
                if (ids.FlagLists.ContainsKey(expectedId) && names[i] == "_items" && (kinds[i] != 7 || codes[i] != 1))
                    throw new InvalidDataException("Expected a boolean array for map settings.");
                if (ids.TacticLists.ContainsKey(expectedId) && names[i] == "_items" && kinds[i] != 6)
                    throw new InvalidDataException("Expected a string array for team tactics.");
                if (type == "TeamData" && names[i] == "benchPickList" &&
                    (kinds[i] != 3 || !IsListOf(types[i], "System.Int32[], mscorlib")))
                    throw new InvalidDataException("Unexpected bench list declaration.");
                if (ids.BenchLists.ContainsKey(expectedId) && names[i] == "_items" &&
                    (kinds[i] != 3 || types[i] != "System.Int32[][]"))
                    throw new InvalidDataException("Unexpected bench storage declaration.");
                if (roster && names[i] == "_items" && (kinds[i] != 7 || codes[i] != 15))
                    throw new InvalidDataException("Expected unsigned team member IDs.");
                if (names[i] == "_items" && (ids.SkillLists.ContainsKey(expectedId) || ids.PrimitiveLists.ContainsKey(expectedId)) &&
                    (kinds[i] != 7 || codes[i] != (ids.SkillLists.ContainsKey(expectedId) ? 8 : ids.PrimitiveLists[expectedId])))
                    throw new InvalidDataException("Invalid primitive list declaration.");
                // These arrays are direct fields, not List<T> backing stores. Only consume
                // a complete typed record at the head of the queue. Decode selected fields only.
                int managerArray = (type, names[i]) switch
                {
                    ("MobaLineupData" or "FpsLineupData", "teamInstruction" or "lineup") => 8,
                    ("FpsPositionSetting", "posSetting") => 8,
                    ("EMClub", "_maxCommunicationExp") => 11,
                    ("EMClub", "_maxCommunicationSkill") => 8,
                    ("EMTeamMember", "abilityBase" or "abilityAging" or "abilityAgingLast") => 11,
                    ("EMTeamMember", "_appearanceTimes") => 8,
                    ("TeamData", "count" or "fixedMembers" or "randomMembers" or "banList" or
                        "topPickList" or "jugPickList" or "midPickList" or "adcPickList" or "supPickList") => 8,
                    ("TeamMemberData", "ability" or "_ability") or ("StaffData", "ability") => 11,
                    ("TeamMemberData", "characteristic" or "teamClaim" or "upgradeClaim" or "upgradePotential") => 8,
                    ("StaffData", "skillPool" or "functionPool" or "teamClaim") => 8,
                    _ => 0
                };
                bool labelArray = type == "TeamMemberData" && names[i] is "position" or "style";
                if (labelArray && kinds[i] != 6)
                    throw new InvalidDataException("Unexpected player label declaration.");
                int arrayCode = (type, names[i]) switch
                {
                    ("EMSponsorManager", "_firstChooseCup") => 1,
                    ("EMCareerGame", "_teamInstruction") or ("EMCareerPlayer", "_characterAbility") => 8,
                    ("EMCareerPlayer", "_gamerAbility") => 11,
                    _ => managerArray
                };
                if (arrayCode != 0 && (kinds[i] != 7 || codes[i] != arrayCode))
                    throw new InvalidDataException("Unexpected original career array declaration.");
                if ((type == "EMCareerGame" && (names[i] == "_playerTeamName" || names[i] == "_playerTeamTitle") ||
                    type == "FpsTacticData" && names[i] == "_name" ||
                    type == "EMCareerPlayer" && names[i] == "_nickName" ||
                    type == "EMCareerSNSNotice" && names[i] == "_content" ||
                    type == "ClubData" && names[i] is "name" or "region" ||
                    type == "NewGameData" && names[i] == "region") && kinds[i] != 1)
                    throw new InvalidDataException("Unexpected original string declaration.");
                if (kinds[i] == 0)
                {
                    fields.Values.Add(names[i], codes[i] switch
                    {
                        1 => body.ReadBoolean(),
                        8 => body.ReadInt32(),
                        9 => body.ReadInt64(),
                        11 => body.ReadSingle(),
                        13 => new DateTime(body.ReadInt64() & 0x3fffffffffffffffL),
                        15 => body.ReadUInt32(),
                        _ => throw new InvalidDataException("Unsupported leading game primitive.")
                    });
                }
                else
                {
                    byte record = NextRecord(body);
                    if ((type is "TeamMemberData" or "StaffData" && names[i] is "nation" or "game" ||
                         type == "StaffData" && names[i] == "type" ||
                         type == "EMTeamMember" && names[i] is "_emotion" or "_mContractStatus" or "_contractResponse" ||
                         type == "EMStaff" && names[i] == "responseType") && record is not (1 or 5))
                        throw new InvalidDataException("Expected an inline personnel enum.");
                    switch (record)
                    {
                        case 9:
                            int id = body.ReadInt32();
                            if (id <= 0)
                                throw new InvalidDataException("Invalid game reference.");
                            if (kinds[i] == 1)
                            {
                                if (!ids.Strings.TryGetValue(id, out var text))
                                    throw new InvalidDataException("Unknown game string reference.");
                                fields.Values.Add(names[i], text);
                            }
                            else
                            {
                                if ((arrayCode != 0 || labelArray || teamList && names[i] == "_items") &&
                                    (ids.Used.Contains(id) || ids.Scheduled.Contains(id)))
                                    throw new InvalidDataException("Aliased original career array.");
                                if (!ids.Used.Contains(id) && ids.Scheduled.Add(id))
                                {
                                    ids.Pending.Enqueue(id);
                                    ids.Declared.Add(id, types[i]);
                                }
                                if (managerArray != 0 || labelArray || teamList && names[i] == "_items")
                                    ids.DirectArrays.Add(id);
                                if (managerArray != 0)
                                    ids.PrimitiveStorage.Add(id, ((byte)managerArray, 0));
                                fields.References.Add(names[i], id);
                            }
                            break;
                        case 10:
                            if (kinds[i] == 1)
                                fields.Values.Add(names[i], string.Empty);
                            break;
                        case 6:
                            int textId = body.ReadInt32();
                            if (kinds[i] is not (1 or 2) || textId <= 0 || ids.Scheduled.Contains(textId) || !ids.Used.Add(textId))
                                throw new InvalidDataException("Invalid game string identifier.");
                            string value = Text(body);
                            ids.Strings.Add(textId, value);
                            fields.Values.Add(names[i], value);
                            break;
                        case 1: // ClassWithId reuses an earlier enum's member declaration.
                            int instance = body.ReadInt32(), metadata = body.ReadInt32();
                            if (instance == 0 || ids.Scheduled.Contains(instance) || !ids.Used.Add(instance) ||
                                !ids.EnumTypes.TryGetValue(metadata, out var declared) || types[i] != declared)
                                throw new InvalidDataException("Invalid original enum metadata reference.");
                            fields.Values.Add(names[i], body.ReadInt32());
                            break;
                        case 5 when types[i] is "BPStepType" or "EMNation" or "EMGameType" or "EMGamePositionMoba" or "FinanceStatus" or "EMCareerSNSNotice+Type"
                            or "NegotiateContractResponseType" or "EmotionState" or "ContractStatus" or "EMStaffType" or "ClubRelation+RelationGroup" or "TacticsAction+ActionType" or "EMGamePositionFPS":
                            int enumId = body.ReadInt32();
                            if (enumId == 0 || ids.Scheduled.Contains(enumId) || !ids.Used.Add(enumId) || Text(body) != types[i] ||
                                body.ReadInt32() != 1 || Text(body) != "value__" ||
                                body.ReadByte() != 0 || body.ReadByte() != 8)
                                throw new InvalidDataException("Invalid original enum.");
                            body.ReadInt32();
                            ids.EnumTypes.Add(enumId, types[i]);
                            fields.Values.Add(names[i], body.ReadInt32());
                            break;
                        default: throw new InvalidDataException("Unsupported leading game record.");
                    }
                }
            }
            return fields;
        }

        internal static Stream OpenBlock(Stream source)
        {
            long offset = source.Position;
            bool gzip = source.ReadByte() == 31 && source.ReadByte() == 139;
            source.Position = offset;
            return gzip ? new GZipStream(source, CompressionMode.Decompress, true) : source;
        }

        private static int ReadHeader(BinaryReader reader)
        {
            if (reader.ReadByte() != 0)
                throw new InvalidDataException("Missing binary stream header.");
            int root = reader.ReadInt32();
            if (root <= 0 || reader.ReadInt32() != -1 || reader.ReadInt32() != 1 || reader.ReadInt32() != 0)
                throw new InvalidDataException("Unsupported binary stream.");
            return root;
        }

        private static byte NextRecord(BinaryReader reader)
        {
            // Skip BinaryLibrary names as data only.
            for (int count = 0; count < 8; count++)
            {
                byte record = reader.ReadByte();
                if (record != 12)
                    return record;
                reader.ReadInt32();
                Text(reader);
            }
            throw new InvalidDataException("Too many library records.");
        }

        private static string Text(BinaryReader reader)
        {
            int size = 0;
            for (int shift = 0; shift <= 14; shift += 7)
            {
                byte part = reader.ReadByte();
                size |= (part & 127) << shift;
                if (size > 16384)
                    break;
                if (part < 128)
                {
                    byte[] data = reader.ReadBytes(size);
                    if (data.Length != size)
                        throw new EndOfStreamException();
                    return Utf8.GetString(data);
                }
            }
            throw new InvalidDataException("Invalid original save string length.");
        }

        // Restricted NRBF subset for SaveFileInfo. No arrays, type resolution or serialization callbacks.
        private sealed class SummaryReader
        {
            private sealed class Fields : Dictionary<string, object>
            {
                internal readonly string Type;
                internal Fields(string type) => Type = type;
            }

            private readonly struct Reference
            {
                internal readonly int Id;
                internal Reference(int id) => Id = id;
            }

            private readonly BinaryReader reader;
            private readonly Dictionary<int, object> objects = new();
            private int records;

            internal SummaryReader(BinaryReader reader) => this.reader = reader;

            internal LegacyOriginalSavePreview Read(bool story)
            {
                int root = ReadHeader(reader);
                byte record;
                while ((record = NextRecord(reader)) != 11)
                    Value(record, 0);
                string prefix = story ? "Career.SaveLoad." : "";
                if (reader.BaseStream.Position != reader.BaseStream.Length ||
                    !objects.TryGetValue(root, out object entry) || entry is not Fields info ||
                    info.Type != prefix + "SaveFileInfo")
                    throw new InvalidDataException("Invalid original save summary.");
                var data = Get<Fields>(info, "_gameInfo");
                if (data.Type != prefix + "GameSaveData")
                    throw new InvalidDataException("Unexpected summary type.");
                string name = Get<string>(data, story ? "playerName" : "clubName");
                string context = Get<string>(data, story ? "gameTimeBlock" : "competitionName");
                if (string.IsNullOrWhiteSpace(name) || name.Length > 256 || name.Any(char.IsControl) ||
                    context.Length > 256 || context.Any(char.IsControl))
                    throw new InvalidDataException("Invalid original display text.");
                var preview = new LegacyOriginalSavePreview
                {
                    Name = name, Story = story, Day = Get<DateTime>(data, "gameTime"),
                    hasTutorial = story || data.ContainsKey("tutorial"),
                    Tutorial = (story || data.ContainsKey("tutorial")) && Get<bool>(data, "tutorial"),
                    Level = Get<int>(data, story ? "playerLevel" : "clubLevel"),
                    Followers = story ? 0 : Get<int>(data, "followers"),
                    Competition = story ? null : context,
                    SaveIndex = story ? Get<int>(data, "saveIndex") : 0,
                    TimeBlock = story ? context : null,
                    Funds = story ? 0 : Get<long>(data, "fund")
                };
                if (!story)
                {
                    // SaveFileInfo captures the current club. NewGameData describes its original setup.
                    preview.CurrentNation = Get<string>(data, "nation");
                    preview.CurrentRegion = Get<string>(data, "region");
                    if (!NationCodes.Contains(preview.CurrentNation) || preview.CurrentRegion.Length > 256 ||
                        preview.CurrentRegion.Any(char.IsControl))
                        throw new InvalidDataException("Invalid current club location.");
                    var header = Get<Fields>(info, "_saveInfo");
                    var kind = Get<Fields>(header, "type");
                    if (header.Type != "SaveFileInfo+SaveInfo" || kind.Type != "SaveType")
                        throw new InvalidDataException("Unexpected original save metadata.");
                    preview.SaveType = Get<int>(kind, "value__");
                    if (preview.SaveType is < 0 or > 2)
                        throw new InvalidDataException("Unknown original save type.");
                    if (header.TryGetValue("version", out var version) && version != null)
                    {
                        var number = Get<Fields>(header, "version");
                        if (number.Type != "VersionNumber")
                            throw new InvalidDataException("Unknown original version record.");
                        // VersionNumber.CreateVersionString composes the suffixes from these fields.
                        // The serialized string cache can be stale and is never authoritative.
                        preview.GameVersion = FormattableString.Invariant(
                            $"{Get<int>(number, "_major")}.{Get<int>(number, "_minor")}.{Get<int>(number, "_patch")}") +
                            VersionSuffix(number, "_preReleaseVersion", "-") + VersionSuffix(number, "_buildMetadata", "+");
                    }
                }
                return preview;
            }

            private string VersionSuffix(Fields number, string key, string separator)
            {
                if (!number.TryGetValue(key, out var raw) || raw == null)
                    return "";
                string value = Get<string>(number, key);
                if (value.Length > 256 || value.Any(char.IsControl))
                    throw new InvalidDataException("Invalid original version suffix.");
                return value.Length == 0 ? "" : separator + value;
            }

            private T Get<T>(Fields fields, string key)
            {
                fields.TryGetValue(key, out object value);
                if (value is Reference reference)
                    objects.TryGetValue(reference.Id, out value);
                return value is T typed ? typed : throw new InvalidDataException("Missing original summary field.");
            }

            private object Value(byte record, int depth)
            {
                if (++records > 256 || depth > 8)
                    throw new InvalidDataException("Original summary exceeds record limits.");
                switch (record)
                {
                    case 5: return ReadClass(depth);
                    case 6: return Register(reader.ReadInt32(), Text(reader));
                    case 9: return new Reference(reader.ReadInt32());
                    case 10: return null;
                    default: throw new InvalidDataException("Unsupported original summary record.");
                }
            }

            private object Register(int id, object value)
            {
                if (id == 0 || !objects.TryAdd(id, value))
                    throw new InvalidDataException("Invalid original object identifier.");
                return value;
            }

            private Fields ReadClass(int depth)
            {
                int id = reader.ReadInt32();
                string type = Text(reader);
                if (type is not ("SaveFileInfo" or "SaveFileInfo+SaveInfo" or "VersionNumber" or "SaveType" or
                    "GameSaveData" or "Career.SaveLoad.SaveFileInfo" or "Career.SaveLoad.GameSaveData"))
                    throw new InvalidDataException("Unsupported original summary class.");
                var fields = new Fields(type);
                Register(id, fields);
                int count = reader.ReadInt32();
                if (count < 0 || count > 64)
                    throw new InvalidDataException("Invalid original field count.");
                var names = new string[count];
                for (int i = 0; i < count; i++)
                    names[i] = Text(reader);
                var kinds = reader.ReadBytes(count);
                if (kinds.Length != count)
                    throw new EndOfStreamException();
                var primitive = new byte[count];
                for (int i = 0; i < count; i++)
                    switch (kinds[i])
                    {
                        case 0: primitive[i] = reader.ReadByte(); break;
                        case 1: case 2: break;
                        case 4: Text(reader); reader.ReadInt32(); break;
                        default: throw new InvalidDataException("Unsupported summary member.");
                    }
                reader.ReadInt32(); // library ID
                for (int i = 0; i < count; i++)
                {
                    object value = kinds[i] == 0 ? Primitive(primitive[i]) : Value(NextRecord(reader), depth + 1);
                    if (!fields.TryAdd(names[i], value))
                        throw new InvalidDataException("Duplicate summary member.");
                }
                return fields;
            }

            private object Primitive(byte code) => code switch
            {
                1 => reader.ReadBoolean(),
                8 => reader.ReadInt32(),
                9 => reader.ReadInt64(),
                13 => new DateTime(reader.ReadInt64() & 0x3fffffffffffffffL),
                _ => throw new InvalidDataException("Unsupported summary primitive.")
            };
        }
    }
}
