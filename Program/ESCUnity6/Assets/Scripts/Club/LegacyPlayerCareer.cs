using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        internal sealed class Definition
        {
            public int id, startYear, startMonth, startDay, startingMoney, startingStamina, salary, ladderScore, startingCoach;
            public int[] roster;
            public string[] logoNames;
            public Role[] roles;
            public Actor[] npcs;
            public string startNode;
            public StoryNode[] story;
            internal DateTime Starts => new(startYear, startMonth, startDay);
        }

        [Serializable]
        internal sealed class Role
        {
            public int id, position, level;
            public float[] baseAbility, addAbilityPerLevel;
            public Skill[] skills;
            public int[] talents;
        }

        [Serializable]
        internal struct Skill
        {
            public int hero, level, skill, effect, character;
            public bool isCommon;
        }

        [Serializable]
        internal sealed class Actor
        {
            public int id;
            public string name, nickname;
        }

        [Serializable]
        internal class StoryNode
        {
            public string id, text, action;
            public int actor;
            public string[] choices, next;
            internal bool Visible => !string.IsNullOrEmpty(text) || !string.IsNullOrEmpty(action) || choices is { Length: > 0 };
        }

        [Serializable]
        internal struct Checkpoint
        {
            public int version, chapter, position, rosterVersion, starterTalentVersion, teamPressureVersion;
            // Zero keeps the extra tutorial and its receipts in saves made by earlier previews.
            public int openingSchedule;
            public bool releaseSave;
            // One-based position chosen on the dorm computer. Older saves and autosaves have no preference.
            public int manualSlot;
            public bool seenChessTutorial;
            public string node, name, nickname, team, logo, originalCopyId;
            public ImportedStory imported;
            public int freeTimeScene;
            public TrainingProgress training, morningTraining;
            public int researchStep;
            public PracticeProgress practice;
            public DraftPreferences nextDraft;
            // The club keeps its instructions between matches. Draft progress belongs to one match.
            public int[] teamInstructions, teamLanes;
            public PracticeResultProgress practiceResult;
            public ThirdEveningProgress thirdEvening;
            public EveningPracticeProgress eveningPractice;
            public LadderProgress ladder;
            public ResearchProgress research;
            public CareerCalendarProgress calendar;
            public AprilProgress april;
            public MayProgress may;
            public QualifierProgress qualifier;
            public AbilityAllocationProgress abilityAllocation;
            public InterviewProgress interview;
            public bool salaryPaid;
        }

        private static Definition definition;
        private readonly Dictionary<string, StoryNode> story;
        private readonly IReadOnlyDictionary<int, Actor> actors;
        private readonly LegacyPlayerCareerStore store;
        private Checkpoint current;

        internal static Definition Original => definition ??= JsonUtility.FromJson<Definition>(
            Resources.Load<TextAsset>("PlayerCareer/opening").text);
        internal StoryNode Node => SettlementAllocationNode(story[current.node]);
        internal bool InIntroduction => current.node.StartsWith("invite:", StringComparison.Ordinal) ||
            current.node.StartsWith("base:", StringComparison.Ordinal) ||
            current.node is "evening:2" or "evening:4" or "evening:6" or "evening:8" ||
            UsesOpeningSchedule && current.node.StartsWith("morning3:", StringComparison.Ordinal) &&
                string.IsNullOrEmpty(Node.action) && !string.IsNullOrEmpty(Node.text);
        internal bool UsesOpeningSchedule => current.openingSchedule == 1;
        internal bool FirstScrimTransition => UsesOpeningSchedule && current.node == "openingComplete";
        internal string IntroductionText(string id) => story[id].text;
        internal DateTime Date => CareerDateFor(current);
        internal ThirdEveningGoal ActiveLadderGoal => NextThirdEveningLadderGoal(current.thirdEvening);
        internal IReadOnlyList<ThirdEveningPracticeTeam> EveningOpponents => Rosters(current.rosterVersion).Available(current.thirdEvening);
        internal string PlayerName => current.name;
        internal string PlayerNickname => current.nickname;
        internal string SaveFileName => store.FileName;
        internal bool SeenChessTutorial => current.seenChessTutorial;
        // Save at the next regular checkpoint, without touching a pending battle or receipt.
        internal void MarkChessTutorialSeen() => current.seenChessTutorial = true;

        internal void SaveBedroomCopy(string directory, LegacyPlayerCareerStore.Entry target, int number)
        {
            if (number < 1 || (Node.action is not ("Bedroom" or "Rest") && !AtEveningDorm &&
                (!IsNoonFreeTime || InNpcDialogue)) || !CanResume(current) || !CanRestoreSavedLadder(current) ||
                (target != null && (!target.Checkpoint.HasValue || target.Store.FileName == SaveFileName)))
                throw new InvalidDataException("Invalid bedroom save or destination.");

            // Keep autosaving to the active slot. The selected store retains its discovery-time write guard.
            var copy = current;
            copy.manualSlot = number;
            (target?.Store ?? LegacyPlayerCareerStore.New(directory)).Write(copy);
        }

        internal string TeamName => current.team;
        internal string Logo => current.logo;
        internal Role PlayerRole => HasPlayer ? Original.roles[current.position] : null;
        internal bool HasPlayer => !string.IsNullOrEmpty(current.name);

        internal LegacyPlayerCareer(LegacyPlayerCareerStore store, Checkpoint? continuation = null)
        {
            this.store = store;
            story = AllStoryNodes.ToDictionary(node => node.id);
            actors = Original.npcs.Concat(OriginalQualifierStory.actors ?? Array.Empty<Actor>()).ToDictionary(npc => npc.id);
            current = continuation ?? new Checkpoint
            {
                version = 1, rosterVersion = ReleaseRoster, starterTalentVersion = 1, teamPressureVersion = 2,
                chapter = Original.id, node = Original.startNode, openingSchedule = 1
            };
            if (continuation.HasValue && !CanResume(current))
                throw new InvalidDataException("Invalid player career checkpoint.");
        }

        internal static DateTime DateFor(string node) =>
            // The result is settled before the coach dismisses the team on April 9.
            IsFirstScrimReview(node) ? Original.Starts.AddDays(1) :
            IsThirdDay(node) ? Original.Starts.AddDays(2) :
            node.StartsWith("base:", StringComparison.Ordinal) || node == "openingComplete" || IsAfternoon(node) || IsEvening(node) ?
                Original.Starts.AddDays(1) : Original.Starts;

        internal static string TimeLabel(DateTime day, string node)
        {
            // These labels also appear in the load menu. Resolve from this checkpoint,
            // independently of the active career and the rules that advance the clock.
            string noon = LegacyTitleGameSettings.Localize("中午", "Noon");
            string evening = LegacyTitleGameSettings.Localize("晚上", "Evening");
            if (IsOuting(node) && OutingNodesById.Value.TryGetValue(node, out var outing))
                return outing.Evening ? evening : noon;
            if (IsFirstScrimReview(node))
                return LegacyTitleGameSettings.Localize("自由时间", "Free time");
            if (day == Original.Starts || IsEvening(node) || IsCalendarEvening(node))
                return evening;
            if (IsAfternoon(node) || IsCalendarBedroom(node) || IsMealReceipt(node) ||
                node == "qualifier:win:noon" || node.StartsWith("qualifier:win:noon:", StringComparison.Ordinal))
                return noon;
            return LegacyTitleGameSettings.Localize("上午", "Morning");
        }

        internal static bool CanResume(Checkpoint save)
        {
            if (save.version != 1 || save.openingSchedule is not (0 or 1) || save.rosterVersion is not (0 or ReleaseRoster) ||
                save.starterTalentVersion is not (0 or 1) || save.teamPressureVersion is not (0 or 1 or 2) ||
                save.chapter != Original.id || !ValidName(save.name) || !ValidName(save.nickname) ||
                (uint)save.position >= Original.roles.Length || !ValidImportedStory(save) || !ValidFreeTimeScene(save) ||
                !ValidTeamInstructions(save.teamInstructions, save.teamLanes) || !ValidQuizzes(save) ||
                !ValidFoodReceipts(save) || !ValidTrainingPurchases(save) ||
                !ValidSocialNotices(save) || !ValidNpcStories(save) || !ValidateOutingProgress(ref save) ||
                !ValidMerchantSales(save) || !ValidCityActivity(save) ||
                !AllStoryNodes.Any(node => node.id == save.node && node.Visible) ||
                save.node.StartsWith("phone:", StringComparison.Ordinal) ||
                save.node.StartsWith("invite:", StringComparison.Ordinal) && save.node is not ("invite:40" or "invite:42" or "invite:44" or "invite:46") ||
                !ValidTraining(save) || !ValidPractice(save) || !ValidThirdEvening(save.thirdEvening, EveningUnlockedAt(save.node)) ||
                !ValidEveningPractice(save) || !ValidCareerCalendar(save) || !ValidQualifier(save) || !ValidInterview(save) ||
                !ValidApril(save) || !ValidAprilPrelim(save) || !ValidMay(save) || !ValidMayKnockout(save) || !ValidMayAcGame(save) || !ValidMayStream(save) || !ValidJune(save) || !ValidFinal(save) || !ValidLadder(save) || !ValidResearch(save) || !ValidAbilityAllocation(save))
                return false;
            bool teamFounded = IsAfternoon(save.node) || IsEvening(save.node) || IsThirdDay(save.node) ||
                save.node is "base:36" or "base:38" or "base:40" or "base:42" or "base:44" or "openingComplete";
            return teamFounded ? ValidName(save.team) && Original.logoNames.Contains(save.logo) :
                string.IsNullOrEmpty(save.team) && string.IsNullOrEmpty(save.logo);
        }

        internal static bool ValidName(string value) => !string.IsNullOrWhiteSpace(value) && !value.Any(char.IsControl);

        internal string ActorName(int id) => DisplayActor(actors[id].name);

        internal string Substitute(string copy)
        {
            if (string.IsNullOrEmpty(copy))
                return "";
            // The May support drill uses a full-width separator in this token.
            copy = copy.Replace("{player；nickname}", "{player:nickname}")
                .Replace("{player:name}", current.name).Replace("{player:nickname}", current.nickname)
                .Replace("{playerteam:name}", current.team)
                .Replace("{salary:all}", FormatSalary(CareerSalary))
                .Replace("{salary:base}", FormatSalary(Original.salary))
                .Replace("{salary:sns}", FormatSalary(CareerSalary - Original.salary))
                .Replace("{nextmatch:dayleft}", (CareerUpcomingFixture.Date - Date).Days.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Replace("{nextmatch:team}", CareerUpcomingFixture.Team).Replace("{nextmatch:top}", CareerUpcomingFixture.Top)
                .Replace("{base}", LegacyTitleGameSettings.Localize("战队基地", "Team base"))
                .Replace("{training:hero}", TrainedHero?.DisplayName)
                .Replace("{training:stamina}", ActiveCareerTrainingPlan.stamina.ToString(System.Globalization.CultureInfo.InvariantCulture));
            foreach (var actor in actors.Values)
                copy = copy.Replace($"{{npc:{actor.id}:name}}", DisplayActor(actor.name))
                    .Replace($"{{npc:{actor.id}:nickname}}", DisplayActor(actor.nickname));
            for (int index = 0; index < TraitNames.Length; index++)
                copy = copy.Replace($"{{ability:{index}}}", (LegacyTitleGameSettings.English ? EnglishTraits : TraitNames)[index]);
            return copy;
        }

        internal IReadOnlyList<int> TeamMembers()
        {
            return current.practice.lineup is { Length: > 0 } ? Array.AsReadOnly(current.practice.lineup) : InitialTeamMembers();
        }

        private int[] InitialTeamMembers()
        {
            var roster = Original.roster.Append(0).ToArray();
            if (HasPlayer)
                (roster[current.position], roster[^1]) = (roster[^1], roster[current.position]);
            return roster;
        }

        internal bool Advance(int choice = 0)
        {
            if (InEveningDorm)
                return choice == 0 && AdvanceEveningDorm();
            if (InQuiz)
                return false;
            if (InNpcDialogue)
                return AdvanceNpcDialogue(choice);
            var node = Node;
            if (node.action == SettlementLevelUpAction)
                return choice == 0 && OpenSettlementAllocation();
            if (node is InterviewNode interview)
                return AdvanceInterview(interview, choice);
            if (node is AprilStoryNode april)
                return AdvanceApril(april, choice);
            if (node is OutingNode outing)
                return AdvanceOuting(outing, choice);
            if (choice == 0)
            {
                if (node.action == "QualifierNextDay")
                    return TryAdvanceQualifierNextDay();
                if (node.action == "CalendarTrainingAward")
                    return TryAdvanceCalendarTrainingAward();
                if (node.action is "ThirdEveningFree" or "CalendarFriendlyClose")
                    return TryAdvanceEveningCalendar();
            }
            if ((uint)choice >= node.next.Length || node.action is "OpenUICreatePlayer" or "OpenUICreateTeam" or
                "TrainingPlan" or "TrainingHero" or "TrainingResult" or "ResearchTutorial" or
                "PracticeOpponent" or "PracticeLineup" or "PracticePreferences" or "PracticeTutorial" or "PracticeDuty" or "PracticeTalents" or "PracticeTactics" or "PracticeChess" or
                "PracticeResult" or "PracticeNextMorning" or "PracticeNextNoon" or "PracticeNextEvening" or
                "CareerCalendarTransition" or "QualifierEndingOptions" or "QualifierAllocatePoints")
                return false;
            if (FirstScrimTransition)
                return ContinueThirdDayTransition();
            if (node.next[choice] == QualifierLineup)
                return BeginQualifier();
            if (node.next[choice] == "qualifier:win:next")
                return TryAdvanceQualifierNextDay();
            Commit(current, node.next[choice]);
            return true;
        }

        internal bool CreatePlayer(string name, string nickname, int position)
        {
            if (Node.action != "OpenUICreatePlayer" || HasPlayer || !ValidName(name) || !ValidName(nickname) ||
                (uint)position >= Original.roles.Length)
                return false;
            var next = current;
            (next.name, next.nickname, next.position) = (name, nickname, position);
            Commit(next, Node.next[0]);
            return true;
        }

        internal bool CreateTeam(string team, string logo)
        {
            if (Node.action != "OpenUICreateTeam" || !ValidName(team) || !Original.logoNames.Contains(logo))
                return false;
            var next = current;
            (next.team, next.logo) = (team, logo);
            Commit(next, Node.next[0]);
            return true;
        }

        private void Commit(Checkpoint next, string destination, AllocationSource allocation = AllocationSource.None)
        {
            while (true)
            {
                if (story[destination].action == SalaryReceipt)
                    PayScheduledSalary(ref next);
                else if (!ApplyAprilStoryAction(ref next, destination) && story[destination].Visible)
                    break;
                destination = story[destination].next.Single();
            }
            if (destination == "training:result")
                next.training.charged = true;
            else if (destination == "morning3:result")
                next.morningTraining.charged = true;
            ChargeCalendarTraining(ref next, destination);
            if (destination == "calendar:noon:rest-stress")
                RecordNoonRest(ref next, dorm: current.node == "calendar:noon:rest-computer-relaxed"
                    ? DormActivity.Computer : DormActivity.Nap);
            if (destination == "evening3:free")
                next.thirdEvening = UnlockThirdEvening(next.thirdEvening);
            if (destination != current.node)
                next.freeTimeScene = 0;
            next.node = destination;
            RecordCareerSocialNotices(current, ref next);
            if (destination == MayStreamTrainingReceipt && !current.may.stream.trainingPaid)
                allocation = AllocationSource.MayStream;
            if (destination == JuneStreamReceipt && !current.may.june.stream.trainingPaid)
                allocation = AllocationSource.JuneStream;
            OfferSettlementAllocation(ref next, allocation);
            if (!string.IsNullOrEmpty(next.name))
                store.Write(next);
            current = next;
            NpcArrival = 0;
        }
    }

    internal sealed class LegacyPlayerCareerStore
    {
        private const string Prefix = "legacy-player-career.";
        private const string Extension = ".json";
        internal readonly string FileName;
        private readonly string path;
        private string previous;
        private bool previousReleaseSave;

        internal sealed class Entry
        {
            internal readonly LegacyPlayerCareerStore Store;
            internal readonly LegacyPlayerCareer.Checkpoint? Checkpoint;
            internal readonly DateTime Modified;
            internal Entry(LegacyPlayerCareerStore store, LegacyPlayerCareer.Checkpoint? checkpoint, DateTime modified) =>
                (Store, Checkpoint, Modified) = (store, checkpoint, modified);
        }

        private LegacyPlayerCareerStore(string directory, string fileName) =>
            (FileName, path) = (fileName, Path.Combine(directory, fileName));

        internal static LegacyPlayerCareerStore New(string directory) =>
            new(directory, Prefix + Guid.NewGuid().ToString("N") + Extension);

        internal static Entry ImportOriginal(string directory, string source, string expected)
        {
            string folder = Path.GetFullPath(Path.Combine(directory, "OriginalCopies"));
            string fullPath = Path.GetFullPath(source);
            if (!string.Equals(Path.GetDirectoryName(fullPath), folder, StringComparison.OrdinalIgnoreCase) ||
                (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0 ||
                !LegacyPlayerCareer.TryConvertOriginal(fullPath, out var checkpoint, out _) ||
                checkpoint.originalCopyId != expected)
                throw new InvalidDataException("The selected original copy is no longer available.");
            // Repeating an import reopens the progressed slot. Write() uses a lock and a
            // non-replacing move for first creation, even across concurrent game instances.
            var store = new LegacyPlayerCareerStore(directory, Prefix + expected.Substring(0, 32) + Extension);
            if (!File.Exists(store.path))
                store.Write(checkpoint);
            var saved = store.Load();
            if (saved.originalCopyId != expected)
                throw new InvalidDataException("An unrelated story already occupies the target slot.");
            return new Entry(store, saved, File.GetLastWriteTimeUtc(store.path));
        }

        internal static IReadOnlyList<Entry> Discover(string directory)
        {
            if (!Directory.Exists(directory))
                return Array.Empty<Entry>();
            return Directory.EnumerateFiles(directory, Prefix + "*" + Extension)
                .Select(Path.GetFileName).Where(IsSlot)
                .Select(name => new LegacyPlayerCareerStore(directory, name))
                .Select(store => store.Describe()).OrderByDescending(entry => entry.Modified)
                .ThenBy(entry => entry.Store.FileName, StringComparer.Ordinal).ToArray();
        }

        private static bool IsSlot(string name) => name.Length == Prefix.Length + 32 + Extension.Length &&
            name.StartsWith(Prefix, StringComparison.Ordinal) && name.EndsWith(Extension, StringComparison.Ordinal) &&
            Guid.TryParseExact(name.Substring(Prefix.Length, 32), "N", out _);

        private Entry Describe()
        {
            try
            {
                var data = Load();
                return new Entry(this, data, File.GetLastWriteTimeUtc(path));
            }
            catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                return new Entry(this, null, File.GetLastWriteTimeUtc(path));
            }
        }

        internal LegacyPlayerCareer.Checkpoint Load()
        {
            string json = File.ReadAllText(path);
            var data = JsonUtility.FromJson<LegacyPlayerCareer.Checkpoint>(json);
            if (!LegacyPlayerCareer.CanResume(data) || !LegacyPlayerCareer.CanRestoreSavedLadder(data))
                throw new InvalidDataException("Invalid player career checkpoint.");
            previous = json;
            previousReleaseSave = data.releaseSave;
            return data;
        }

        private FileStream Lock() =>
            File.Open(path + ".lock", FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);

        internal void Delete(DateTime expectedModified)
        {
            // Only the enumerated local slot is eligible. Never follow an original-copy path or remove a backup.
            if (!IsSlot(FileName) || previous == null)
                throw new InvalidDataException("This story save cannot be deleted.");
            using var writeLock = Lock();
            if (File.GetLastWriteTimeUtc(path) != expectedModified || File.ReadAllText(path) != previous)
                throw new IOException("The player career has changed in another game instance.");
            File.Delete(path);
        }

        internal void Write(LegacyPlayerCareer.Checkpoint checkpoint)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var writeLock = Lock();
            string onDisk = File.Exists(path) ? File.ReadAllText(path) : null;
            if (onDisk != previous)
                throw new IOException("The player career has changed in another game instance.");
            checkpoint.releaseSave = true;
            string json = JsonUtility.ToJson(checkpoint);
            string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, json);
                if (previous == null)
                    File.Move(temporary, path);
                else
                    LegacyCheckpointFile.Replace(temporary, path, previous, previousReleaseSave);
                previous = json;
                previousReleaseSave = true;
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }
    }
}
