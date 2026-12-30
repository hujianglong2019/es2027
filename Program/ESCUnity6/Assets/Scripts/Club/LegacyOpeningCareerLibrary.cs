using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningCareerLibrary
    {
        internal const string OriginalFile = "legacy-opening.json";
        private const string Prefix = "legacy-opening.";
        private const string Extension = ".json";
        private const string AutomaticMarker = "auto.", RecoveryMarker = "resume.";

        internal sealed class Entry
        {
            internal string FileName { get; }
            internal string Club { get; }
            private string displayName;
            internal string DisplayName
            {
                get => string.IsNullOrWhiteSpace(displayName) ? Club : displayName;
                set => displayName = value;
            }
            internal DateTime? Day { get; }
            internal DateTime ModifiedAtUtc { get; }
            internal bool Available => Day.HasValue;
            internal bool Automatic => IsAutomaticFile(FileName);
            internal int PendingTacticsGame { get; set; }
            internal string Figure, Region, Nation;
            internal int LeagueId;
            internal long Balance, FileBytes;
            internal DateTime CreatedAtUtc;
            internal FileInfo ListedFile { private get; set; }

            // A row can stay on screen while another instance updates or removes its file.
            // The store still performs its own locked checks on every write and delete.
            internal bool MatchesListing()
            {
                if (ListedFile == null)
                    return true;
                try
                {
                    ListedFile.Refresh();
                    return ListedFile.Exists && ListedFile.LastWriteTimeUtc == ModifiedAtUtc &&
                        (!Available || ListedFile.Length == FileBytes);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException)
                {
                    return false;
                }
            }

            internal Entry(string fileName, string club, DateTime? day, DateTime modifiedAtUtc) =>
                (FileName, Club, Day, ModifiedAtUtc) = (fileName, club, day, modifiedAtUtc);
        }

        private readonly string directory;

        internal LegacyOpeningCareerLibrary(string directory) => this.directory = directory;

        // Unity 5's GameConst.CareerUnlock is sticky. Keep it local to this save library
        // so an editor fixture or a separate profile cannot unlock another player's chapter.
        private string StoryFlag => Path.Combine(directory, "legacy-story-unlocked");
        private bool storyUnlocked;

        internal bool CanStartStory()
        {
            if (storyUnlocked || File.Exists(StoryFlag))
                return true;
            if (!Entries().Any(item => item.Available))
                return false;
            UnlockStory();
            return true;
        }

        internal void UnlockStory()
        {
            if (storyUnlocked)
                return;
            storyUnlocked = true;
            try
            {
                if (!File.Exists(StoryFlag))
                {
                    Directory.CreateDirectory(directory);
                    using var marker = new FileStream(StoryFlag, FileMode.CreateNew, FileAccess.Write);
                    marker.WriteByte(1);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // Read-only media must not interrupt settlement or block a valid save this session.
                if (!File.Exists(StoryFlag))
                    UnityEngine.Debug.LogWarning("Chapter unlock is only available this session.");
            }
        }

        internal string[] OriginalCopies() => LegacyOriginalSavePreview.Copies(directory);

        internal string ImportManager(string path, string fingerprint)
        {
            string folder = Path.GetFullPath(Path.Combine(directory, "OriginalCopies"));
            string file = Path.GetFullPath(path);
            if (!string.Equals(Path.GetDirectoryName(file), folder, StringComparison.OrdinalIgnoreCase) ||
                (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0 ||
                (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 ||
                !LegacyOriginalManager.TryRead(file, out var source) || source.originalCopyId != fingerprint)
                throw new InvalidDataException("The selected original manager copy has changed.");
            string name = Prefix + fingerprint.Substring(0, 32) + Extension;
            string destination = Path.Combine(directory, name);
            if (File.Exists(destination) && (File.GetAttributes(destination) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Expected a local manager slot.");
            var slot = Open(name);
            var previous = slot.Load();
            if (previous != null)
            {
                if (previous.originalManager?.originalCopyId != fingerprint)
                    throw new InvalidDataException("Another career already occupies the import slot.");
                return name;
            }
            var league = LegacyOpeningLeague.FromOriginal(source);
            var day = new DateTime(source.day);
            var checkpoint = league.CaptureCheckpoint(day);
            // Reject a conversion that the ordinary title loader could not resume.
            var restored = UnityEngine.JsonUtility.FromJson<LegacyOpeningSave.Checkpoint>(
                UnityEngine.JsonUtility.ToJson(checkpoint)).Restore();
            if (restored.Day != day || restored.League.Balance != league.Balance ||
                restored.League.CupPoints != league.CupPoints || restored.League.StartingLeagueId != league.StartingLeagueId ||
                restored.League.OriginalManager?.originalCopyId != fingerprint)
                throw new InvalidDataException("The imported manager checkpoint did not round-trip.");
            slot.WriteNamed(checkpoint, source.clubName + " · " + day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
            return name;
        }

        internal LegacyOpeningSave NewSlot() =>
            Open(Prefix + Guid.NewGuid().ToString("N") + Extension);

        internal LegacyOpeningSave Open(string fileName)
        {
            if (!IsCareerSlot(fileName))
                throw new ArgumentException("Unknown career slot.", nameof(fileName));
            return new LegacyOpeningSave(directory, fileName);
        }

        internal void Delete(Entry entry) => Open(entry.FileName).Delete(entry.ModifiedAtUtc);

        internal void OpenDirectory()
        {
            Directory.CreateDirectory(directory);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = Path.GetFullPath(directory),
                UseShellExecute = true
            });
        }

        internal static string CleanDisplayName(string value) => new string(value.Where(character =>
            !char.IsControl(character) && ":*\\/\"<>|?".IndexOf(character) < 0).ToArray()).Trim();

        internal IReadOnlyList<Entry> Entries() => ListFiles(false);

        internal Entry LatestRecoveryOrSave() => ListFiles(true).FirstOrDefault(item => item.Available);

        private IReadOnlyList<Entry> ListFiles(bool includeRecovery)
        {
            if (!Directory.Exists(directory))
                return Array.Empty<Entry>();
            return Directory.EnumerateFiles(directory, "legacy-opening*.json")
                .Where(path =>
                {
                    string file = Path.GetFileName(path);
                    if (!IsCareerSlot(file))
                        return false;
                    return !IsRecoveryFile(file) || includeRecovery && File.Exists(Path.Combine(directory, SourceFileFor(file)));
                })
                .Select(Describe).OrderByDescending(item => item.ModifiedAtUtc)
                .ThenByDescending(item => IsRecoveryFile(item.FileName))
                .ThenBy(item => item.FileName, StringComparer.Ordinal).ToArray();
        }

        internal static bool IsRecoveryFile(string file) => file != null &&
            file.StartsWith(Prefix + RecoveryMarker, StringComparison.Ordinal);

        internal static bool IsAutomaticFile(string file) => file != null &&
            SourceFileFor(file).StartsWith(Prefix + AutomaticMarker, StringComparison.Ordinal);

        internal static string SourceFileFor(string file) => RemoveMarker(file, RecoveryMarker);

        internal static string ManualFileFor(string file) => RemoveMarker(SourceFileFor(file), AutomaticMarker);

        internal static string AutomaticFileFor(string file) => Prefix + AutomaticMarker + ManualFileFor(file).Substring(Prefix.Length);

        internal static string RecoveryFileFor(string file) => Prefix + RecoveryMarker + SourceFileFor(file).Substring(Prefix.Length);

        private static string RemoveMarker(string file, string marker) =>
            file.StartsWith(Prefix + marker, StringComparison.Ordinal) ? Prefix + file.Substring(Prefix.Length + marker.Length) : file;

        private Entry Describe(string path)
        {
            string name = Path.GetFileName(path);
            DateTime modified = File.GetLastWriteTimeUtc(path);
            string club = name == OriginalFile
                ? LegacyTitleGameSettings.Localize("原有生涯", "Legacy career")
                : LegacyTitleGameSettings.Localize("俱乐部存档", "Club save");
            try
            {
                var checkpoint = Open(name).Load();
                if (checkpoint is { version: 1, days: >= 0, setup: { Length: > 0 }, lineup: { Length: > 0 } } &&
                    !string.IsNullOrWhiteSpace(checkpoint.clubName))
                {
                    club = checkpoint.clubName;
                    var day = LegacyOpeningConfig.StartDate.AddDays(checkpoint.days);
                    var preparation = checkpoint.mobaPreparation;
                    // A slot label describes the stored proposal. Only the live calendar can authorize resuming it.
                    bool editing = (string.IsNullOrEmpty(checkpoint.game) || checkpoint.game == nameof(LegacyOpeningConfig.Game.MOBA)) &&
                        preparation.fixtureTicks / TimeSpan.TicksPerDay == day.Ticks / TimeSpan.TicksPerDay &&
                        preparation.MatchesTacticsLineup(checkpoint.lineup);
                    var file = new FileInfo(path);
                    return new Entry(name, club, day, modified)
                    {
                        ListedFile = file,
                        DisplayName = checkpoint.saveName,
                        Figure = checkpoint.badge, Region = checkpoint.region, Nation = checkpoint.nation,
                        LeagueId = checkpoint.previewLeagueId, Balance = checkpoint.previewBalance,
                        CreatedAtUtc = file.CreationTimeUtc, FileBytes = file.Length,
                        PendingTacticsGame = editing ? preparation.gameNumber : 0
                    };
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // A damaged or inaccessible slot stays visible so the other careers can still be loaded.
            }
            return new Entry(name, club, null, modified) { ListedFile = new FileInfo(path) };
        }

        private static bool IsCareerSlot(string name)
        {
            if (name == null || !name.StartsWith(Prefix, StringComparison.Ordinal))
                return false;
            string manual = ManualFileFor(name);
            return manual == OriginalFile || manual.Length == Prefix.Length + 32 + Extension.Length &&
                manual.EndsWith(Extension, StringComparison.Ordinal) &&
                Guid.TryParseExact(manual.AsSpan(Prefix.Length, 32), "N", out _);
        }
    }
}
