using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;
using UnityEngine.Events;

namespace ESportsClub.Editor
{
    // Supply a read-only folder of authorized original copies. No fixture or identifying
    // content is checked in. All writes go to this test's own temporary profile.
    public static class LegacyOriginalStoryImportValidation
    {
        public static void Run() => LegacyOpeningRegularSeasonValidation.ValidateOriginalStoryImport();
    }

    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        private static void ValidateImportedTeammates(object career)
        {
            var checkpoint = ReadRegionalCup(career, "current");
            var initial = ReadRegionalCup(checkpoint, "imported");
            foreach (var member in RegionalCupItems(ReadRegionalCup(initial, "members")))
            {
                int id = (int)ReadRegionalCup(member, "id");
                if (id == 0)
                    continue;
                var (ability, spirit, stress) = ((float[], float, float))InvokeRegionalCup(career, "TeamMemberAttributes", id);
                var skills = RegionalCupItems(InvokeRegionalCup(career, "TeamMemberSkills", id)).ToArray();
                var expected = RegionalCupItems(ReadRegionalCup(member, "skills")).ToArray();
                Require(ability.SequenceEqual((float[])ReadRegionalCup(member, "abilities")) &&
                    spirit == (float)ReadRegionalCup(member, "spiritLimit") &&
                    stress == (float)ReadRegionalCup(member, "stressLimit") &&
                    skills.Length == expected.Length && skills.Select((skill, i) =>
                        (int)ReadRegionalCup(skill, "id") == (int)ReadRegionalCup(expected[i], "attack") &&
                        (int)ReadRegionalCup(skill, "effect") == (int)ReadRegionalCup(expected[i], "effect") &&
                        (int)ReadRegionalCup(skill, "hero") == (int)ReadRegionalCup(expected[i], "hero")).All(equal => equal),
                    "Imported lineup must retain each teammate's abilities, limits and learned techniques.");
            }
        }

        internal static void ValidateOriginalStoryImport()
        {
            string fixtures = Environment.GetEnvironmentVariable("ES2027_STORY_COPIES");
            if (!Directory.Exists(fixtures))
                throw new InvalidOperationException("Set ES2027_STORY_COPIES to a folder of v05 story copies.");
            string profile = Path.Combine(Path.GetTempPath(), "ESC-Story-Import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profile);
            try
            {
                var assembly = typeof(LegacyOpeningLeague).Assembly;
                const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Static;
                var storeType = assembly.GetType("ESportsClub.Club.LegacyPlayerCareerStore", true);
                var careerType = assembly.GetType("ESportsClub.Club.LegacyPlayerCareer", true);
                var title = assembly.GetType("ESportsClub.Club.LegacyOpeningTitleSaves", true).GetMethod("OriginalSlot", hidden);
                var import = storeType.GetMethod("ImportOriginal", hidden);
                var discover = storeType.GetMethod("Discover", hidden);
                object[] Slots() => ((IEnumerable)discover.Invoke(null, new object[] { profile })).Cast<object>().ToArray();
                object Resume(object record)
                {
                    var store = ReadRegionalCup(record, "Store");
                    var data = InvokeRegionalCup(store, "Load");
                    return Activator.CreateInstance(careerType, BindingFlags.NonPublic | BindingFlags.Instance,
                        null, new[] { store, data }, null);
                }

                string copies = Directory.CreateDirectory(Path.Combine(profile, "OriginalCopies")).FullName;
                int converted = 0, unsupported = 0, total = 0, matchCount = 0;
                var readPreview = assembly.GetType("ESportsClub.Club.LegacyOriginalSavePreview", true).GetMethod("Read", hidden);
                bool advanced = false;
                foreach (string original in Directory.EnumerateFiles(fixtures, "*.savCareer").OrderBy(path => path))
                {
                    int count = Slots().Length;
                    string path = Path.Combine(copies, $"Story{++total}.savCareer");
                    File.Copy(original, path);
                    byte[] before = File.ReadAllBytes(path);
                    object entry = null;
                    string identity = null;
                    Action<string, string> open = (file, signature) =>
                    {
                        identity = signature;
                        entry = import.Invoke(null, new object[] { profile, file, identity });
                    };
                    object Preview() => title.Invoke(null, new object[] { path, open });
                    object slot = Preview();
                    Require(ReadRegionalCup(slot, "Delete") == null && ReadRegionalCup(slot, "Overwrite") == null &&
                        Slots().Length == count, "Preview may not create, overwrite or delete a game.");
                    if (ReadRegionalCup(slot, "Open") is not UnityAction selected)
                    {
                        unsupported++;
                        Require(before.SequenceEqual(File.ReadAllBytes(path)), "Unsupported story copies must remain unchanged.");
                        continue;
                    }

                    selected.Invoke();
                    var resumed = Resume(entry);
                    DateTime date = (DateTime)ReadRegionalCup(resumed, "Date");
                    Require(date == (DateTime)ReadRegionalCup(slot, "Day") && Slots().Length == count + 1 &&
                        ((IEnumerable)InvokeRegionalCup(resumed, "TeamMembers")).Cast<int>().Count() == 6,
                        "Imported story must reopen in a new slot at the original date with a full roster.");
                    if (ReadRegionalCup(ReadRegionalCup(resumed, "Node"), "id") as string == "rest")
                    {
                        Require((bool)InvokeRegionalCup(resumed, "Advance", 0), "Resume must reach the next morning.");
                        date = date.AddDays(1);
                        advanced = true;
                    }
                    else
                    {
                        var preview = readPreview.Invoke(null, new object[] { original });
                        Require((int)ReadRegionalCup(resumed, "Money") == (long)ReadRegionalCup(preview, "Funds") &&
                            (int)ReadRegionalCup(resumed, "Stamina") == (int)ReadRegionalCup(preview, "Stamina") &&
                            (int)ReadRegionalCup(resumed, "LadderScore") == (int)ReadRegionalCup(preview, "LadderScore") &&
                            (int)ReadRegionalCup(resumed, "AvailableAbilityPoints") == (int)ReadRegionalCup(preview, "GamerPoints") &&
                            (int)InvokeRegionalCup(resumed, "SettledMemberLevel", 0) == (int)ReadRegionalCup(preview, "Level"),
                            "The original money, stamina, ladder, unspent points and level must match the new slot.");
                        ValidateImportedTeammates(resumed);
                        Require((bool)InvokeRegionalCup(resumed, "TryAdvanceEveningCalendar") &&
                            (bool)InvokeRegionalCup(Resume(entry), "TryContinueCareerCalendarTransition"),
                            "A saved evening must reopen and advance to match day.");
                        date = date.AddDays(1);
                        string file = Path.Combine(profile, (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName"));
                        LegacyPlayerCareerLiveValidation.VerifyImportedMatch(file, date);
                        matchCount++;
                    }
                    string fileName = (string)ReadRegionalCup(ReadRegionalCup(entry, "Store"), "FileName");
                    byte[] progress = File.ReadAllBytes(Path.Combine(profile, fileName));
                    selected.Invoke();
                    Require(Slots().Length == count + 1 && (DateTime)ReadRegionalCup(Resume(entry), "Date") == date &&
                        progress.SequenceEqual(File.ReadAllBytes(Path.Combine(profile, fileName))) &&
                        before.SequenceEqual(File.ReadAllBytes(path)) && before.SequenceEqual(File.ReadAllBytes(original)),
                        "Repeat import must preserve the new progress and the input bytes.");

                    // Corrupt only this test's disposable copy, never the supplied fixture.
                    File.WriteAllBytes(path, before.Take(before.Length - 1).ToArray());
                    Require(ReadRegionalCup(Preview(), "Open") == null, "A truncated story cannot be imported.");
                    bool rejected = false;
                    try { selected.Invoke(); }
                    catch (TargetInvocationException error) when (error.InnerException is InvalidDataException) { rejected = true; }
                    Require(rejected && Slots().Length == count + 1 && progress.SequenceEqual(File.ReadAllBytes(Path.Combine(profile, fileName))),
                        "A stale confirmation must not overwrite a good slot after its source changes.");
                    converted++;
                }
                Require(advanced && converted > 0, "No original opening copy survived import, reload and advance.");
                Debug.Log($"Original story import passed: {converted} resumed, {unsupported} unsupported, {total} copies, {matchCount} live fixtures.");
            }
            finally
            {
                Directory.Delete(profile, true);
            }
        }
    }
}
