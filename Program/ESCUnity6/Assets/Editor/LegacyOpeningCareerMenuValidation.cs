using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Linq;
using ESportsClub.Club;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ESportsClub.Editor
{
    internal static partial class LegacyOpeningRegularSeasonValidation
    {
        // Handwritten NRBF records, never a serialized object graph or a real player's save.
        private static (string Path, byte[] Data)[] CreateOriginalSaveCopies(string directory)
        {
            string folder = Directory.CreateDirectory(Path.Combine(directory, "OriginalCopies")).FullName;
            byte[] Block(bool story, bool summary, bool gzip, string fault = "")
            {
                using var raw = new MemoryStream();
                using (var writer = new BinaryWriter(raw, Encoding.UTF8, true))
                {
                    void StartClass(int id, string name, params string[] fields)
                    {
                        writer.Write((byte)5);
                        writer.Write(id);
                        writer.Write(name);
                        writer.Write(fields.Length);
                        foreach (string field in fields)
                            writer.Write(field);
                    }
                    // Four ordinary library records bring the following class header to
                    // the preview boundary without changing the object reference queue.
                    void PadPrefix(int remaining)
                    {
                        for (int i = 4; i > 0; i--)
                        {
                            int size = (65536 - remaining - (int)raw.Position) / i - 7;
                            Require(size is >= 128 and < 16384, "Expected a two-byte library name length.");
                            writer.Write((byte)12);
                            writer.Write(500 + i);
                            writer.Write(new string('L', size));
                        }
                    }
                    void ReusedEnum(int id, int declaration, int value)
                    {
                        writer.Write((byte)1);
                        writer.Write(id);
                        writer.Write(declaration);
                        writer.Write(value);
                    }
                    void EnumValue(int id, string type, int value)
                    {
                        StartClass(id, type, "value__");
                        writer.Write(new byte[] { 0, 8 });
                        writer.Write(2);
                        writer.Write(value);
                    }
                    writer.Write((byte)0);
                    writer.Write(1);
                    writer.Write(-1);
                    writer.Write(1);
                    writer.Write(0);
                    writer.Write((byte)12);
                    writer.Write(2);
                    writer.Write("Assembly-CSharp");
                    if (!summary)
                    {
                        var day = new DateTime(2017, 4, fault == "date" ? 9 : 8, story ? 0 : 12, 0, 0);
                        string keyType = story ? "System.UInt32" : "System.Int32";
                        string valueType = story ? "EMCareerRole" : "EMClub";
                        string comparer = $"System.Collections.Generic.GenericEqualityComparer`1[[{keyType}, mscorlib]]";
                        string pair = $"System.Collections.Generic.KeyValuePair`2[[{keyType}, mscorlib],[{valueType}, Assembly-CSharp]]";
                        void DirectoryHeader()
                        {
                            writer.Write(4);
                            writer.Write("Version");
                            writer.Write("Comparer");
                            writer.Write("HashSize");
                            writer.Write("KeyValuePairs");
                            writer.Write(new byte[] { 0, 3, 0, 3, 8 });
                            writer.Write(story ? comparer : comparer.Replace("GenericEqualityComparer", "IEqualityComparer"));
                            writer.Write((byte)8);
                            writer.Write(pair + "[]");
                            writer.Write(2);
                            writer.Write((byte)9);
                            writer.Write(fault == "comparerAlias" ? 7 : 24);
                            writer.Write(fault == "negativeHash" ? -1 : 7);
                            writer.Write((byte)9);
                            writer.Write(fault == "pairAlias" ? 24 : 25);
                        }
                        void DirectoryEntries()
                        {
                            writer.Write((byte)4);
                            writer.Write(24);
                            writer.Write(fault == "customComparer" ? "System.Collections.Generic.CustomComparer" : comparer);
                            writer.Write(fault == "comparerFields" ? 1 : 0);
                            writer.Write((byte)7);
                            writer.Write(25);
                            writer.Write((byte)0);
                            writer.Write(fault == "pairRank" ? 2 : 1);
                            writer.Write(fault == "pairCount" ? int.MaxValue : 2);
                            writer.Write((byte)3);
                            writer.Write(fault == "pairType" ? comparer : pair);
                            writer.Write((byte)4);
                            writer.Write(-30);
                            writer.Write(pair);
                            writer.Write(2);
                            writer.Write("key");
                            writer.Write("value");
                            writer.Write(new byte[] { 0, 4, (byte)(fault == "keyType" ? 9 : story ? 15 : 8) });
                            writer.Write(fault == "valueType" ? (story ? "EMClub" : "EMCareerRole") : valueType);
                            writer.Write(fault == "valueLibrary" ? 0 : 2);
                            writer.Write(story ? 23 : 314);
                            writer.Write((byte)9);
                            writer.Write(fault == "pairTarget" ? 25 : 32);
                            writer.Write((byte)1);
                            writer.Write(-31);
                            writer.Write(fault == "pairMetadata" ? -20 : -30);
                            writer.Write(fault == "duplicateKey" ? (story ? 23 : 314) : -1);
                            writer.Write((byte)9);
                            writer.Write(fault == "invalidValue" ? 0 : fault == "npcAlias" ? 32 : 33);
                        }
                        if (story)
                        {
                            const string listType = "System.Collections.Generic.List`1[[System.UInt32, mscorlib, Version=2.0.0.0, Culture=neutral]]";
                            const string dictionaryType = "System.Collections.Generic.Dictionary`2[[System.UInt32, mscorlib],[EMCareerRole, Assembly-CSharp]]";
                            const string appointments = "System.Collections.Generic.Dictionary`2[[System.UInt32, mscorlib],[System.Int32, mscorlib]]";
                            const string noticesType = "System.Collections.Generic.List`1[[EMCareerSNSNotice, Assembly-CSharp]]";
                            const string inventory = "System.Collections.Generic.Dictionary`2[[System.Int32, mscorlib],[System.Int32, mscorlib]]";
                            const string relations = "System.Collections.Generic.Dictionary`2[[System.UInt32, mscorlib],[System.Single, mscorlib]]";
                            const string levels = "System.Collections.Generic.List`1[[System.Int32, mscorlib]]";
                            const string skills = "System.Collections.Generic.Dictionary`2[[EMCharacter, Assembly-CSharp],[" + levels + ", mscorlib]]";
                            const string traits = "System.Collections.Generic.EnumEqualityComparer`1[[EMCharacter, Assembly-CSharp]]";
                            const string stores = "System.Collections.Generic.Dictionary`2[[System.String, mscorlib],[" + inventory + ", mscorlib]]";
                            const string heroes = "System.Collections.Generic.Dictionary`2[[System.String, mscorlib],[System.Int32, mscorlib]]";
                            const string tutorials = "System.Collections.Generic.List`1[[TutorialType, Assembly-CSharp]]";
                            string stringComparer = comparer.Replace("UInt32", "String");
                            bool stock = fault is "stock" or "stockKey" or "stockComparer" or "stockArray";
                            bool posts = fault is "posts" or "samePost" or "postKind" or "postLayout" or "postMetric";
                            bool empty = fault == "emptyActivities" || stock;
                            bool hasStore = !empty || stock;
                            // The store value is itself a dictionary. Only the outer type changes.
                            string PairName(string type) => "System.Collections.Generic.KeyValuePair`2" +
                                type.Substring(type.IndexOf('['));
                            void Reference(int id)
                            {
                                writer.Write((byte)9);
                                writer.Write(id);
                            }
                            StartClass(1, "EMCareerGame", "_bUseMod", "_modName", "_bpStep", "_currentDate",
                                "_dayIndex", fault == "duplicate" ? "_dayIndex" : "_dayScheduleIndex",
                                "_dayScheduleEventIndex", "_player", "_playerTeamName", "_playerTeamTitle", "_playerTeamMembers",
                                "_sceneID", "anotherStep", "_npcs", "_npcAppointmentWait", "_npcAppointments", "_bagItems", "_SNSNotices", "_teamInstruction",
                                "_practiceTeams", "_rewardedTeams", "_trainPlans", "_skillLevelSpecific", "_skillLevelCommon", "_questionID",
                                "_tutorialManager", "_stores", "_comsumedGoods");
                            writer.Write(new byte[] { 0, 1, 4, 0, 0, 0, 0, 4, 1, 1, 3, 0, 4, (byte)(fault == "shared" ? 2 : 3), 3, 3, 3, 3, 7, 3, 3, 3, 3, 3, 3, 4, 3, 3, 1 });
                            writer.Write("BPStepType");
                            writer.Write(2);
                            writer.Write(new byte[] { 13, 8, 8, 8 });
                            writer.Write("EMCareerPlayer");
                            writer.Write(2);
                            writer.Write(fault == "listType" ? listType.Replace("UInt32", "Int32") : listType);
                            writer.Write((byte)(fault == "scene" ? 8 : 15));
                            writer.Write(fault == "stepType" ? "EMNation" : "BPStepType");
                            writer.Write(2);
                            if (fault != "shared")
                                writer.Write(dictionaryType);
                            writer.Write(listType);
                            writer.Write(appointments);
                            writer.Write(inventory);
                            writer.Write(noticesType);
                            writer.Write((byte)8);
                            writer.Write(listType);
                            writer.Write(listType);
                            writer.Write(fault == "plansType" ? listType.Replace("UInt32", "Int32") : listType);
                            writer.Write(fault == "skillType" ? skills.Replace("Int32", "Single") : skills);
                            writer.Write(skills);
                            writer.Write(levels);
                            writer.Write("EMTutorialManager");
                            writer.Write(2);
                            writer.Write(stores);
                            writer.Write(levels);
                            writer.Write(2);
                            writer.Write(false);
                            if (fault == "shared")
                            {
                                writer.Write((byte)6);
                                writer.Write(5);
                                writer.Write("Test Team");
                            }
                            else
                                writer.Write((byte)10);
                            EnumValue(-3, "BPStepType", fault == "draft" ? 3 : 0);
                            writer.Write(day.Ticks);
                            writer.Write(17);
                            writer.Write(fault == "period" ? 1 : 3);
                            writer.Write(8);
                            writer.Write((byte)9);
                            writer.Write(4);
                            if (fault is "shared" or "unknownTeam")
                            {
                                writer.Write((byte)9);
                                writer.Write(fault == "shared" ? 5 : 4);
                            }
                            else
                            {
                                writer.Write((byte)6);
                                writer.Write(5);
                                writer.Write(fault == "team" ? "bad\nteam" : "Test Team");
                            }
                            writer.Write((byte)6);
                            writer.Write(fault == "collision" ? 4 : 11);
                            writer.Write(fault == "badTitle" ? "bad\ntitle" : "STRINGS.UI.CAREERUI.TEAM.TEAMTITLE0");
                            writer.Write((byte)9);
                            writer.Write(7);
                            writer.Write(1u);
                            writer.Write((byte)1);
                            writer.Write(-6);
                            writer.Write(fault == "metadata" ? -8 : -3);
                            writer.Write(1);
                            Reference(12);
                            Reference(13);
                            Reference(40);
                            Reference(fault == "tableAlias" ? 40 : 41);
                            Reference(45);
                            Reference(14);
                            Reference(18);
                            Reference(fault == "rewardAlias" ? 18 : 19);
                            Reference(20);
                            Reference(60);
                            Reference(fault == "skillAlias" ? 60 : 61);
                            Reference(62);
                            Reference(82);
                            if (!hasStore)
                                writer.Write((byte)10);
                            else
                                Reference(84);
                            Reference(87);
                            StartClass(fault == "reference" ? 7 : 4, "EMCareerPlayer", "_characterPoints", "_characterExp",
                                "_gamerPoints", "_staminaCurrent", "_staminaLimit", "_skillLimit", "_salary", "_money",
                                "<_ladderScore>k__BackingField", "_nickName", "_level", "_position", "_characterAbility", "_gamerAbility", "_cocahID", "_roleID",
                                "_gamerExp", "<Fans>k__BackingField", "_spiritLimit", "_spiritCurrent", "_stressLimit", "_stressCurrent",
                                "_relations", "_relationLevels", "_heroUnderstands", "_activedSkillEffect", "_talents", "_banList", "_pickList",
                                "_ladderAvaliableGoalScores", "_ladderRewardedGoalScores");
                            writer.Write(new byte[] { 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 4, 7, 7, 0, 0, 0, 0, 0, 0, 0, 0,
                                3, 3, 3, 3, 3, 3, 3, 3, 3, 8, 11, 8, 8, 8, 8, (byte)(fault == "salary" ? 15 : 8), 8, 8, 8 });
                            writer.Write("EMGamePositionMoba");
                            writer.Write(2);
                            writer.Write((byte)8);
                            writer.Write((byte)(fault == "abilityType" ? 8 : 11));
                            writer.Write((byte)(fault == "coachType" ? 8 : 15));
                            writer.Write((byte)15);
                            writer.Write(new byte[] { 11, (byte)(fault == "fansType" ? 15 : 8), 11, 11, 11, 11 });
                            writer.Write(fault == "relationType" ? appointments : relations);
                            writer.Write(appointments);
                            writer.Write(heroes);
                            for (int i = 0; i < 4; i++)
                                writer.Write(listType);
                            writer.Write(levels);
                            writer.Write(levels);
                            writer.Write(2);
                            writer.Write(6);
                            writer.Write(fault == "experience" ? float.NaN : 3.5f);
                            writer.Write(4);
                            writer.Write(57);
                            writer.Write(100);
                            writer.Write(9);
                            writer.Write(1200);
                            writer.Write(2500);
                            writer.Write(3812);
                            writer.Write((byte)6);
                            writer.Write(8);
                            writer.Write(fault == "nickname" ? "Other" : "Test Story");
                            writer.Write(fault == "level" ? 8 : 7);
                            EnumValue(-9, "EMGamePositionMoba", fault == "position" ? 5 : 4);
                            Reference(15);
                            Reference(fault == "arrayAlias" ? 15 : 16);
                            writer.Write(23u);
                            writer.Write(820u);
                            writer.Write(fault == "gamerExp" ? float.NaN : 42.25f);
                            writer.Write(2050);
                            writer.Write(fault == "spiritLimit" ? float.PositiveInfinity : 90f);
                            writer.Write(fault == "spiritValue" ? float.NegativeInfinity : 61.5f);
                            writer.Write(fault == "stressLimit" ? float.NaN : 100f);
                            writer.Write(fault == "stressValue" ? float.PositiveInfinity : 0f);
                            Reference(63);
                            Reference(fault == "relationAlias" ? 40 : 64);
                            Reference(89);
                            for (int id = 91; id <= 96; id++)
                                Reference(fault == "talentAlias" && id == 92 ? 91 : id);
                            writer.Write((byte)4); // SystemClassWithMembersAndTypes
                            writer.Write(fault == "roster" ? 8 : 7);
                            writer.Write(listType);
                            writer.Write(3);
                            writer.Write("_items");
                            writer.Write("_size");
                            writer.Write("_version");
                            writer.Write(new byte[] { 7, 0, 0, (byte)(fault == "items" ? 8 : 15), 8, 8 });
                            writer.Write((byte)9);
                            writer.Write(fault == "alias" ? 4 : 10);
                            writer.Write(fault == "size" ? -1 : 6);
                            writer.Write(6);
                            if (fault == "shared")
                            {
                                StartClass(12, "PendingObject", "value");
                                writer.Write(new byte[] { 0, 8 });
                                writer.Write(2);
                                writer.Write(0);
                            }
                            else
                            {
                                writer.Write((byte)4);
                                writer.Write(12);
                                writer.Write(dictionaryType);
                                if (fault == "comparer")
                                {
                                    writer.Write(3);
                                    writer.Write("Version");
                                    writer.Write("Comparer");
                                    writer.Write("HashSize");
                                    writer.Write(new byte[] { 0, 2, 0, 8, 8 });
                                    writer.Write(1);
                                    Reference(24);
                                    writer.Write(0);
                                }
                                else
                                    DirectoryHeader();
                            }
                            void Activity(int id, int storage, int count)
                            {
                                writer.Write((byte)1); // Reuse the roster's List<uint> layout.
                                writer.Write(id);
                                writer.Write(fault == "classId" ? 12 : 7);
                                Reference(storage);
                                writer.Write(count);
                                writer.Write(0);
                            }
                            Activity(13, 17, empty ? 0 : 2);
                            void Table(int id, string type, int comparison, int array)
                            {
                                writer.Write((byte)4);
                                writer.Write(id);
                                writer.Write(type);
                                writer.Write(4);
                                foreach (string field in new[] { "Version", "Comparer", "HashSize", "KeyValuePairs" })
                                    writer.Write(field);
                                writer.Write(new byte[] { 0, 3, 0, 3, 8 });
                                writer.Write(type == skills ? traits : type == inventory ? comparer.Replace("UInt32", "Int32") :
                                    type == stores || type == heroes ? stringComparer : comparer);
                                writer.Write((byte)8);
                                writer.Write(PairName(type) + "[]");
                                writer.Write(2);
                                Reference(comparison);
                                writer.Write(3);
                                Reference(array);
                            }
                            Table(40, appointments, 24, fault == "arrayCollision" ? 25 : 42);
                            Table(41, inventory, fault == "wrongComparer" ? 24 : 43, 44);
                            writer.Write((byte)4);
                            writer.Write(45);
                            writer.Write(noticesType);
                            writer.Write(3);
                            writer.Write("_items");
                            writer.Write("_size");
                            writer.Write("_version");
                            writer.Write(new byte[] { 4, 0, 0 });
                            writer.Write("EMCareerSNSNotice[]");
                            writer.Write(2);
                            writer.Write(new byte[] { 8, 8 });
                            Reference(fault == "noticeAlias" ? 42 : 46);
                            writer.Write(empty ? 0 : 2);
                            writer.Write(2);
                            writer.Write((byte)15);
                            writer.Write(fault == "queueOrder" ? 15 : 14);
                            writer.Write(fault == "tacticCount" ? 8 : 9);
                            writer.Write((byte)8);
                            for (int order = 0; order < 9; order++)
                                writer.Write(order % 3);
                            Activity(18, 21, fault == "practiceCount" ? -1 : 3);
                            Activity(19, empty ? 17 : fault == "rewardStorage" ? 21 : 22, empty ? 0 : 1);
                            Activity(20, 23, 2);
                            Table(60, skills, 65, 66);
                            Table(61, skills, 65, 67);
                            writer.Write((byte)4);
                            writer.Write(62);
                            writer.Write(levels);
                            writer.Write(2);
                            writer.Write("_items");
                            writer.Write("_size");
                            writer.Write(new byte[] { 7, 0, 8, 8 });
                            Reference(68);
                            writer.Write(1);
                            StartClass(82, "EMTutorialManager", "_tutorialDone");
                            writer.Write((byte)3);
                            writer.Write(tutorials);
                            writer.Write(2);
                            Reference(83);
                            if (hasStore)
                                Table(84, stores, 85, 86);
                            void NumberList(int id, int array, int count)
                            {
                                writer.Write((byte)1);
                                writer.Write(id);
                                writer.Write(62);
                                Reference(array);
                                writer.Write(count);
                            }
                            NumberList(87, 88, 1);
                            writer.Write((byte)15);
                            writer.Write(15);
                            writer.Write(5);
                            writer.Write((byte)8);
                            for (int value = 1; value <= 5; value++)
                                writer.Write(value);
                            if (fault == "prefixAbility")
                                PadPrefix(18);
                            writer.Write((byte)15);
                            writer.Write(16);
                            writer.Write(5);
                            writer.Write((byte)11);
                            for (int i = 0; i < 5; i++)
                                writer.Write(fault == "abilityValue" ? float.PositiveInfinity : 25.5f + i);
                            Table(63, relations, 24, 69);
                            Table(64, appointments, 24, 70);
                            Table(89, heroes, 85, 90);
                            Activity(91, 101, 2);
                            Activity(92, 102, 1);
                            Activity(93, 103, 1);
                            Activity(94, 104, 1);
                            NumberList(95, 105, 2);
                            NumberList(96, fault == "goalAlias" ? 105 : 106, 1);
                            if (fault is "prefixRoster" or "prefixBadCapacity")
                                PadPrefix(22);
                            writer.Write((byte)(fault == "record" ? 16 : 15));
                            writer.Write(fault == "arrayId" ? 13 : 10);
                            writer.Write(fault == "capacity" ? 5 : fault is "oversize" or "prefixBadCapacity" ? int.MaxValue : 8);
                            writer.Write((byte)(fault == "element" ? 8 : 15));
                            foreach (uint member in new uint[] { 23, 14, 0, 32, 27, uint.MaxValue, 90, 91 }.Take(fault == "short" ? 5 : 8))
                                writer.Write(member);
                            void Backing(int id, params uint[] values)
                            {
                                writer.Write((byte)15);
                                writer.Write(id);
                                writer.Write(values.Length);
                                writer.Write((byte)15);
                                foreach (uint value in values)
                                    writer.Write(value);
                            }
                            if (fault != "short")
                            {
                                if (fault == "comparer")
                                {
                                    // A queued comparer is not a list. The arrays after it must not be scanned.
                                    writer.Write((byte)4);
                                    writer.Write(24);
                                    writer.Write("System.Collections.Generic.GenericEqualityComparer`1[[System.UInt32, mscorlib]]");
                                    writer.Write(0);
                                }
                                else if (fault != "shared")
                                    DirectoryEntries();
                                if (fault == "prefixInvites")
                                    PadPrefix(12);
                                if (empty)
                                    Backing(17);
                                else
                                    Backing(17, 8, 2, 0, 0);
                                void Integers(int id, string type, int first, int second)
                                {
                                    writer.Write((byte)7);
                                    writer.Write(id);
                                    writer.Write((byte)0);
                                    writer.Write(1);
                                    writer.Write(2);
                                    writer.Write((byte)3);
                                    writer.Write(PairName(type));
                                    writer.Write((byte)4);
                                    writer.Write(-id);
                                    writer.Write(PairName(type));
                                    writer.Write(2);
                                    writer.Write("key");
                                    writer.Write("value");
                                    writer.Write(new byte[] { 0, 0, (byte)(type == inventory ? 8 : 15),
                                        (byte)(type == relations && fault != "relationCode" || fault == "bagValue" && type == inventory ? 11 : 8) });
                                    writer.Write(first);
                                    if (type == relations)
                                        writer.Write(fault == "relationValue" ? float.NaN : 3.25f);
                                    else
                                        writer.Write(3);
                                    writer.Write((byte)1);
                                    // Consecutive pair arrays (relations and levels) must not share object IDs.
                                    writer.Write(fault == "relationInstance" && type == relations ? -70 : -1000 - id);
                                    writer.Write(fault == "crossTable" && type == inventory ? -42 : -id);
                                    writer.Write(fault == "repeatAppointment" && type == appointments ? first : second);
                                    writer.Write(0);
                                }
                                Integers(42, appointments, 23, -1);
                                writer.Write((byte)4);
                                writer.Write(43);
                                writer.Write(comparer.Replace("UInt32", "Int32"));
                                writer.Write(0);
                                Integers(44, inventory, 101, 102);
                                writer.Write((byte)7);
                                writer.Write(46);
                                writer.Write((byte)0);
                                writer.Write(1);
                                writer.Write(empty ? 512 : fault == "noticeCapacity" ? 1 : 5);
                                writer.Write((byte)4);
                                writer.Write(fault == "noticeType" ? "EMCareerNPC" : "EMCareerSNSNotice");
                                writer.Write(2);
                                if (empty)
                                {
                                    writer.Write((byte)14);
                                    writer.Write(512);
                                }
                                else
                                {
                                    Reference(47);
                                    Reference(fault == "noticeTarget" ? 32 : fault == "samePost" ? 47 : 48);
                                    writer.Write((byte)10);
                                    writer.Write((byte)13);
                                    writer.Write((byte)(fault == "noticePadding" ? 3 : fault == "noticeZero" ? 0 : 2));
                                }
                                Backing(21, 301, 304, 307, 0);
                                if (!empty)
                                    Backing(22, 304);
                                Backing(fault == "planStorage" ? 24 : 23, 101, 105);
                                writer.Write((byte)4);
                                writer.Write(65);
                                writer.Write(traits);
                                writer.Write(0);
                                void SkillPair(int id, int list)
                                {
                                    writer.Write((byte)7);
                                    writer.Write(id);
                                    writer.Write((byte)0);
                                    writer.Write(1);
                                    writer.Write(1);
                                    writer.Write((byte)3);
                                    writer.Write(PairName(skills));
                                    if (id == 66)
                                    {
                                        writer.Write((byte)4);
                                        writer.Write(-66);
                                        writer.Write(PairName(skills));
                                        writer.Write(2);
                                        writer.Write("key");
                                        writer.Write("value");
                                        writer.Write(new byte[] { 4, 3 });
                                        writer.Write("EMCharacter");
                                        writer.Write(2);
                                        writer.Write(levels);
                                        EnumValue(-80, fault == "skillEnum" ? "EMNation" : "EMCharacter", 2);
                                    }
                                    else
                                    {
                                        writer.Write((byte)1);
                                        writer.Write(-67);
                                        writer.Write(fault == "skillLayout" ? -42 : -66);
                                        writer.Write((byte)1);
                                        writer.Write(-81);
                                        writer.Write(fault == "traitLayout" ? -9 : -80);
                                        writer.Write(4);
                                    }
                                    Reference(list);
                                }
                                SkillPair(66, 71);
                                SkillPair(67, fault == "skillListAlias" ? 71 : 72);
                                void IntArray(int id, params int[] values)
                                {
                                    writer.Write((byte)15);
                                    writer.Write(id);
                                    writer.Write(values.Length);
                                    writer.Write((byte)(id == 68 && fault == "questionCode" ? 15 : 8));
                                    foreach (int value in values)
                                        writer.Write(value);
                                }
                                IntArray(68, 201, 0);
                                writer.Write((byte)4);
                                writer.Write(83);
                                writer.Write(tutorials);
                                writer.Write(1);
                                writer.Write("_size");
                                writer.Write(new byte[] { 0, 8 });
                                writer.Write(0);
                                void WriteStringComparer()
                                {
                                    writer.Write((byte)4);
                                    writer.Write(85);
                                    writer.Write(stringComparer);
                                    writer.Write(0);
                                }
                                void StringEntry(int id, string type, string key)
                                {
                                    writer.Write((byte)7);
                                    writer.Write(id);
                                    writer.Write((byte)0);
                                    writer.Write(1);
                                    writer.Write(1);
                                    writer.Write((byte)3);
                                    writer.Write(PairName(type));
                                    writer.Write((byte)4);
                                    writer.Write(-id);
                                    writer.Write(PairName(type));
                                    writer.Write(2);
                                    writer.Write("key");
                                    writer.Write("value");
                                    if (type == stores)
                                    {
                                        writer.Write(new byte[] { 1, 3 });
                                        writer.Write(fault == "storeType" ? heroes : inventory);
                                    }
                                    else
                                        writer.Write(new byte[] { 1, 0, (byte)(fault == "knowledgeCode" ? 11 : 8) });
                                    writer.Write((byte)6);
                                    writer.Write(fault == "knowledgeKey" && type == heroes ? 85 : 100 + id);
                                    writer.Write(key);
                                }
                                if (hasStore)
                                {
                                    WriteStringComparer();
                                    StringEntry(86, stores, "cafe");
                                    Reference(fault == "storeAlias" ? 60 : 200);
                                }
                                IntArray(88, 3, 0);
                                Integers(69, relations, -1, fault == "relationKey" ? -1 : 23);
                                Integers(70, appointments, 23, -1);
                                if (!hasStore)
                                    WriteStringComparer();
                                StringEntry(90, heroes, fault == "knowledgeControl" ? "bad\nkey" : "hero28");
                                writer.Write(45);
                                Backing(101, 50004, 10001, 0);
                                Backing(102, 30009, 0);
                                Backing(103, 12, 0);
                                Backing(104, 28, 0);
                                IntArray(105, 4000, 4500, 0);
                                IntArray(106, 3500, 0);
                                StartClass(fault == "npcQueue" ? 33 : 32, fault == "npcClass" ? "EMCareerPlayer" : "EMCareerNPC",
                                    "ID", "_id", "_level", "_position");
                                writer.Write(new byte[] { 0, 0, 0, 4, 15, (byte)(fault == "roleType" ? 8 : 15), 8 });
                                writer.Write("EMGamePositionMoba");
                                writer.Write(2);
                                writer.Write(2);
                                writer.Write(fault == "npcKey" ? 800u : 23u);
                                writer.Write(800u);
                                writer.Write(14);
                                writer.Write((byte)1);
                                writer.Write(-51);
                                writer.Write(-9);
                                writer.Write(2);
                                writer.Write((byte)1);
                                writer.Write(33);
                                writer.Write(fault == "npcLayout" ? 4 : 32);
                                writer.Write(fault == "npcLast" ? 23u : uint.MaxValue);
                                writer.Write(801u);
                                writer.Write(7);
                                writer.Write((byte)1);
                                writer.Write(-52);
                                writer.Write(-9);
                                writer.Write(1);
                                if (posts)
                                {
                                    const string kind = "EMCareerSNSNotice+Type";
                                    StartClass(47, "EMCareerSNSNotice", "_type", "_date", "_content", "_fansChange", "_level");
                                    writer.Write(new byte[] { 4, 0, 1, 0, 0 });
                                    writer.Write(fault == "postKind" ? "EMGamePositionMoba" : kind);
                                    writer.Write(2);
                                    writer.Write(new byte[] { 13, (byte)(fault == "postMetric" ? 15 : 8), 8 });
                                    writer.Write(2);
                                    EnumValue(-220, kind, 0);
                                    writer.Write(day.Ticks);
                                    writer.Write((byte)6);
                                    writer.Write(221);
                                    writer.Write("Synthetic notice");
                                    writer.Write(11);
                                    writer.Write(1);
                                    if (fault != "samePost")
                                    {
                                        writer.Write((byte)1);
                                        writer.Write(48);
                                        writer.Write(fault == "postLayout" ? 32 : 47);
                                        writer.Write((byte)1);
                                        writer.Write(-222);
                                        writer.Write(-220);
                                        writer.Write(2);
                                        writer.Write(day.Ticks);
                                        Reference(221);
                                        writer.Write(-4);
                                        writer.Write(1);
                                    }
                                }
                                if (empty || posts)
                                {
                                    foreach (int id in new[] { 71, 72 })
                                    {
                                        writer.Write((byte)1);
                                        writer.Write(id);
                                        writer.Write(62);
                                        Reference(id + 2);
                                        writer.Write(id == 71 ? 2 : 1);
                                    }
                                    if (stock || posts)
                                        Table(200, inventory, fault == "stockComparer" ? 85 : 43,
                                            fault == "stockArray" ? 44 : 201);
                                    IntArray(73, 3, 0, 999);
                                    IntArray(74, 5, 999);
                                    if (stock || posts)
                                        Integers(201, inventory, 301, fault == "stockKey" ? 301 : 302);
                                }
                            }
                        }
                        else
                        {
                            const string clubs = "System.Collections.Generic.Dictionary`2[[System.Int32, mscorlib],[EMClub, Assembly-CSharp]]";
                            const string seasons = "System.Collections.Generic.List`1[[EMSeason, Assembly-CSharp]]";
                            const string financeYears = "System.Collections.Generic.Dictionary`2[[System.Int32, mscorlib],[SeasonFinance, Assembly-CSharp]]";
                            const string rooms = "System.Collections.Generic.Dictionary`2[[System.Int32, mscorlib],[System.Int32, mscorlib]]";
                            StartClass(1, "EMGame", "_tutorial", "_newData", "_startDate", "_currentData", "_playerClubId", "_currentTeam",
                                "_club", "_competition", "_competitionCup", "_cupSponsorScore", "_team", "_teamMember",
                                "_retiredMember", "_staff", "_finance", "_sponsorManager", "_peripheralProductManager", "_mediaPublicityManager",
                                "_trainingManager", "_transferManager", "_emailManager", "_dialogEventManager", "_gameSetting",
                                "_facilityLevel", "_roomBuilding", "_roomBuildingDays", "_last3CompetionData",
                                "_recordSeasonID", "_fpsTacticDevelopManager", "_gameAdvise", "_roomLevel", "_heroManager", "_staffManager");
                            string[] managerTypes = { "EMSponsorManager", "EMPeripheralProductManager", "EMMediaPublicityManager",
                                "EMTrainingManager", "EMTransferManager", "EMEmail", "EMDialogEventManager", "EMGameSetting" };
                            const string mapsType = "System.Collections.Generic.List`1[[FpsTacticsData, Assembly-CSharp]]";
                            const string powersType = "System.Collections.Generic.List`1[[FpsTacticDataPower, Assembly-CSharp]]";
                            bool catalog = fault == "fps" || fault.StartsWith("catalog", StringComparison.Ordinal);
                            string[] values = { "EMCompetition", "EMCompetition", null, "EMTeam", "EMTeamMember", "EMTeamMember", "EMStaff" };
                            string[] tables = values.Select(value => value == null ? rooms : clubs.Replace("EMClub", value)).ToArray();
                            writer.Write(new byte[] { 0, 4, 0, 0, 0, 0, 3, 3, 3, 3, 3, 3, 3, 3,
                                4, 4, 4, 4, 4, 4, 4, 4, 4, 0, 0, 0, 3, 3, 4, 4, 3, 4, 4, 1 });
                            writer.Write("NewGameData");
                            writer.Write(2);
                            writer.Write(new byte[] { 13, 13, (byte)(fault == "type" ? 1 : 8), 8 });
                            writer.Write(clubs);
                            foreach (string table in tables)
                                writer.Write(table);
                            writer.Write(fault == "financeType" ? "EMClub" : "EMFinance");
                            writer.Write(2);
                            foreach (string managerType in managerTypes)
                            {
                                writer.Write(fault == "sponsorType" && managerType == "EMSponsorManager" ? "EMClub" : managerType);
                                writer.Write(2);
                            }
                            writer.Write(new byte[] { 8, 8, 8 });
                            writer.Write(fault == "historyType" ? seasons.Replace("EMSeason", "EMClub") : seasons);
                            writer.Write(financeYears);
                            writer.Write("EMFPSTacticDevelopManager");
                            writer.Write(2);
                            writer.Write("EMGameAdvise");
                            writer.Write(2);
                            writer.Write(rooms);
                            writer.Write("HeroManager");
                            writer.Write(2);
                            writer.Write(fault == "catalogStaffManager" ? "EMStaff" : "EMStaffManager");
                            writer.Write(2);
                            writer.Write(2);
                            writer.Write(true);
                            writer.Write((byte)9);
                            writer.Write(3);
                            writer.Write(new DateTime(2017, 1, 1).Ticks);
                            writer.Write(day.Ticks);
                            writer.Write(314);
                            writer.Write(1);
                            writer.Write((byte)9);
                            writer.Write(7);
                            for (int i = 0; i < tables.Length; i++)
                            {
                                writer.Write((byte)(catalog ? 9 : 10));
                                if (catalog)
                                    writer.Write(fault == "catalogAlias" && i == 5 ? 84 : 80 + i);
                            }
                            if (fault == "suffix")
                                writer.Write((byte)10);
                            else
                            {
                                writer.Write((byte)9);
                                writer.Write(fault == "financeAlias" ? 3 : 8);
                            }
                            for (int i = 0; i < managerTypes.Length; i++)
                            {
                                if (fault == "suffix")
                                    writer.Write((byte)10);
                                else
                                {
                                    writer.Write((byte)9);
                                    writer.Write(fault == "managerAlias" && i == 3 ? 8 : 11 + i);
                                }
                            }
                            writer.Write(3);
                            writer.Write(fault == "room" ? 10 : 2);
                            writer.Write(fault == "days" ? -1 : 4);
                            for (int id = 19; id <= 23; id++)
                            {
                                writer.Write((byte)9);
                                writer.Write(id == 23 && fault == "roomAlias" ? 20 : id);
                            }
                            void OptionalReference(int id)
                            {
                                writer.Write((byte)(catalog ? 9 : 10));
                                if (catalog)
                                    writer.Write(id);
                            }
                            OptionalReference(120);
                            OptionalReference(121);
                            StartClass(3, "NewGameData", "nation", "region", "gameType", "financeLevel", "leagueLevel");
                            writer.Write(new byte[] { 4, 1, 4, 0, 0 });
                            writer.Write("EMNation");
                            writer.Write(2);
                            writer.Write(fault == "enum" ? "EMNation" : "EMGameType");
                            writer.Write(2);
                            writer.Write(new byte[] { 8, 8 });
                            writer.Write(2);
                            EnumValue(-4, "EMNation", fault == "nation" ? 61 : fault == "fps" ? 19 : 11);
                            writer.Write((byte)6);
                            writer.Write(6);
                            writer.Write(fault == "region" ? "Test\nRegion" : fault == "fps" ? "Berlin" : "Zhejiang");
                            EnumValue(-5, fault == "enum" ? "EMNation" : "EMGameType",
                                fault == "project" ? 2 : fault == "fps" ? 0 : 1);
                            writer.Write(fault == "finance" ? 3 : fault == "fps" ? 0 : 2);
                            writer.Write(2);
                            if (fault == "prefixClub")
                                PadPrefix(3);
                            writer.Write((byte)4);
                            writer.Write(7);
                            writer.Write(clubs);
                            DirectoryHeader();
                            if (fault != "suffix")
                            {
                                if (catalog)
                                    for (int i = 0; i < tables.Length; i++)
                                        ManagerTable(80 + i, tables[i], 90 + i);
                                if (fault == "prefixFinance")
                                    PadPrefix(10);
                                StartClass(fault == "financeId" ? 9 : 8, "EMFinance", "_circulatingFund", "_spentCirculatingFund",
                                    "_budgetSalary", "_budgetSalaryUsed", "_budgetTransfer", "_budgetTransferUsed", "_status", "_credit", "_cupPoints");
                                writer.Write(new byte[] { 0, 0, 0, 0, 0, 0, 4, 0, 0, 9, 9, 9, 9, (byte)(fault == "budget" ? 8 : 9), 9 });
                                writer.Write("FinanceStatus");
                                writer.Write(2);
                                writer.Write(new byte[] { 8, 8 });
                                writer.Write(2);
                                writer.Write(fault == "balance" ? 4000000001L : 4000000000L);
                                writer.Write(5100000000L);
                                writer.Write(250000L);
                                writer.Write(12500L);
                                if (fault == "budget")
                                    writer.Write(450000);
                                else
                                    writer.Write(450000L);
                                writer.Write(35000L);
                                EnumValue(-10, "FinanceStatus", fault == "status" ? 3 : 1);
                                writer.Write(81);
                                writer.Write(123);
                                if (fault == "prefixSponsor")
                                    PadPrefix(0);
                                if (fault == "shortSponsor")
                                    return raw.ToArray();
                                StartClass(fault == "managerQueue" ? 12 : 11, fault == "managerClass" ? "EMEmail" : managerTypes[0],
                                    "_sponsorContractLevel", "_sponsorContractId", "_sponsorStartDate", "_sponsorEndDate", "_firstChooseCup");
                                writer.Write(new byte[] { 0, 0, 0, 0, 7, 8, 8, (byte)(fault == "contractDate" ? 9 : 13), 13, 1 });
                                writer.Write(2);
                                writer.Write(3);
                                writer.Write(910);
                                writer.Write(new DateTime(2017, 1, 1).Ticks);
                                writer.Write(new DateTime(2017, 12, 31).Ticks);
                                writer.Write((byte)9);
                                writer.Write(60); // The sponsor's own array follows the club pairs in the queue.
                                void EmptyListField(int index, string field, string element)
                                {
                                    StartClass(11 + index, managerTypes[index], field);
                                    writer.Write((byte)3);
                                    writer.Write("System.Collections.Generic.List`1[[" + element + ", Assembly-CSharp]]");
                                    writer.Write(2);
                                    writer.Write((byte)10);
                                }
                                EmptyListField(1, "_peripheralProduct", "PeripheralProductData");
                                StartClass(13, managerTypes[2], "_mediaImpression");
                                writer.Write(new byte[] { 7, 8 });
                                writer.Write(2);
                                writer.Write((byte)10);
                                StartClass(14, managerTypes[3], "_recoverLevel");
                                writer.Write(new byte[] { 0, (byte)(fault == "recoveryType" ? 15 : 8) });
                                writer.Write(2);
                                writer.Write(4);
                                StartClass(15, managerTypes[4], "_transferPoolLimit");
                                writer.Write(new byte[] { 0, (byte)(fault == "poolType" ? 11 : 8) });
                                writer.Write(2);
                                writer.Write(96);
                                EmptyListField(5, "_email", "EmailData");
                                EmptyListField(6, "_dialogEvents", "EMDialogEvent");
                                StartClass(18, managerTypes[7], "_emailAuto");
                                writer.Write((byte)3);
                                writer.Write("System.Collections.Generic.Dictionary`2[[EmailType, Assembly-CSharp],[System.Boolean, mscorlib]]");
                                writer.Write(2);
                                writer.Write((byte)10);
                                writer.Write((byte)4);
                                writer.Write(19);
                                writer.Write(seasons);
                                writer.Write(2);
                                writer.Write("_items");
                                writer.Write("_size");
                                writer.Write(new byte[] { 4, 0 });
                                writer.Write("EMSeason[]");
                                writer.Write(2);
                                writer.Write((byte)8);
                                writer.Write((byte)9);
                                writer.Write(61);
                                writer.Write(fault == "historySize" ? -1 : 1);
                                string PairOf(string name) => name.Replace("Dictionary`2", "KeyValuePair`2");
                                void ManagerTable(int id, string name, int pairs, string comparerName = null, int comparerId = 24)
                                {
                                    writer.Write((byte)4);
                                    writer.Write(id);
                                    writer.Write(name);
                                    writer.Write(3);
                                    writer.Write("Comparer");
                                    writer.Write("HashSize");
                                    writer.Write("KeyValuePairs");
                                    writer.Write(new byte[] { 3, 0, 3 });
                                    writer.Write(comparerName ?? comparer);
                                    writer.Write((byte)8);
                                    writer.Write(PairOf(name) + "[]");
                                    writer.Write((byte)9);
                                    writer.Write(comparerId);
                                    writer.Write(fault == "catalogFieldLimit" && pairs == 93 ? 4096 : 3);
                                    writer.Write((byte)9);
                                    writer.Write(pairs);
                                }
                                ManagerTable(20, financeYears, 62);
                                StartClass(21, "EMFPSTacticDevelopManager", "_mapTacticExp");
                                writer.Write((byte)3);
                                writer.Write(rooms);
                                writer.Write(2);
                                writer.Write((byte)10);
                                StartClass(22, "EMGameAdvise", "_clubAdvises");
                                writer.Write((byte)3);
                                writer.Write("System.Collections.Generic.List`1[[EMGameAdvise+ClubAdvise, Assembly-CSharp]]");
                                writer.Write(2);
                                writer.Write((byte)10);
                                ManagerTable(23, rooms, 63);
                                const string teamType = "System.Collections.Generic.List`1[[System.Int32, mscorlib]]";
                                if (catalog)
                                {
                                    StartClass(120, "HeroManager", "_banList");
                                    writer.Write((byte)3);
                                    writer.Write(teamType);
                                    writer.Write(2);
                                    OptionalReference(123);
                                    StartClass(121, "EMStaffManager", "_coachPositionNum", "_observerPositionNum", "coaches", "observers");
                                    writer.Write(new byte[] { 0, 0, 3, 3, 8, 8 });
                                    writer.Write(teamType);
                                    writer.Write(fault == "catalogAnalystType" ? teamType.Replace("Int32", "UInt32") : teamType);
                                    writer.Write(2);
                                    writer.Write(fault == "catalogCoachSlots" ? -1 : 2);
                                    writer.Write(3);
                                    OptionalReference(124);
                                    OptionalReference(fault == "catalogCoachAlias" ? 124 : 125);
                                }
                                DirectoryEntries();
                                if (catalog)
                                {
                                    int[] keys = { 231, 902, 7, 103, 501, -3, 401 };
                                    for (int i = 0; i < tables.Length; i++)
                                    {
                                        ManagerPair(90 + i, tables[i]);
                                        if (values[i] == null)
                                        {
                                            writer.Write(new byte[] { 0, 0, 8, (byte)(fault == "catalogScore" ? 15 : 8) });
                                            writer.Write(keys[i]);
                                            writer.Write(75);
                                            continue;
                                        }
                                        writer.Write(new byte[] { 0, 4, 8 });
                                        writer.Write(fault == "catalogStaff" && i == 6 ? "EMTeamMember" : values[i]);
                                        writer.Write(2);
                                        writer.Write(keys[i]);
                                        writer.Write((byte)9);
                                        writer.Write(fault == "catalogTarget" && i == 3 ? 32 : 100 + i);
                                    }
                                }
                                writer.Write((byte)15);
                                writer.Write(60);
                                writer.Write(2);
                                writer.Write(new byte[] { (byte)(fault == "cupChoice" ? 8 : 1), 1, 0 });
                                writer.Write((byte)7);
                                writer.Write(61);
                                writer.Write((byte)0);
                                writer.Write(1);
                                writer.Write(2);
                                writer.Write((byte)4);
                                writer.Write("EMSeason");
                                writer.Write(2);
                                writer.Write((byte)9);
                                writer.Write(fault == "historyTarget" ? 32 : 64);
                                writer.Write((byte)10);
                                void ManagerPair(int id, string name)
                                {
                                    writer.Write((byte)7);
                                    writer.Write(id);
                                    writer.Write((byte)0);
                                    writer.Write(1);
                                    writer.Write(fault == "catalogFieldLimit" && id == 93 ? 4096 : 1);
                                    writer.Write((byte)3);
                                    writer.Write(PairOf(name));
                                    writer.Write((byte)4);
                                    writer.Write(-id);
                                    writer.Write(PairOf(name));
                                    writer.Write(2);
                                    writer.Write("key");
                                    writer.Write("value");
                                }
                                ManagerPair(62, financeYears);
                                writer.Write(new byte[] { 0, 4, 8 });
                                writer.Write(fault == "seasonValue" ? "EMSeason" : "SeasonFinance");
                                writer.Write(2);
                                writer.Write(2017);
                                writer.Write((byte)9);
                                writer.Write(65);
                                ManagerPair(63, rooms);
                                writer.Write(new byte[] { 0, 0, 8, (byte)(fault == "roomCode" ? 15 : 8) });
                                writer.Write(4);
                                writer.Write(2);
                                void IntList(int id, int storage, int size)
                                {
                                    if (id == 123)
                                    {
                                        writer.Write((byte)4);
                                        writer.Write(id);
                                        writer.Write(teamType);
                                        writer.Write(2);
                                        writer.Write("_items");
                                        writer.Write("_size");
                                        writer.Write(new byte[] { 7, 0, 8, 8 });
                                    }
                                    else
                                    {
                                        writer.Write((byte)1);
                                        writer.Write(id);
                                        writer.Write(123);
                                    }
                                    OptionalReference(storage);
                                    writer.Write(size);
                                }
                                void AbilityArray(int id, params float[] data)
                                {
                                    writer.Write((byte)15);
                                    writer.Write(id);
                                    writer.Write(data.Length);
                                    writer.Write((byte)11);
                                    foreach (float value in data)
                                        writer.Write(value);
                                }
                                void IntValues(int id, params int[] data)
                                {
                                    writer.Write((byte)(id == 148 && fault == "catalogBenchRowRecord" ? 17 : 15));
                                    writer.Write(id);
                                    writer.Write(id == 140 && fault is "catalogLineupCapacity" or "catalogOpponentCapacity" ? -1 :
                                        id == 248 && fault == "catalogRandomLength" ? -1 :
                                        id == 264 && fault == "catalogCommunicationLength" ? int.MaxValue :
                                        id == 261 && fault == "catalogUpgradeLength" ? int.MaxValue :
                                        id == 255 && fault == "catalogAppearanceLength" ? -1 :
                                        id == 258 && fault == "catalogClaimLength" ? int.MaxValue :
                                        id == 149 && fault == "catalogBenchRowLength" ? int.MaxValue : data.Length);
                                    writer.Write((byte)(id == 247 && fault == "catalogFixedCode" ? 11 :
                                        id == 262 && fault == "catalogPotentialCode" ? 11 :
                                        id == 257 && fault == "catalogFunctionCode" ? 11 :
                                        id == 148 && fault == "catalogBenchRowCode" ? 15 : 8));
                                    foreach (int value in data)
                                        writer.Write(value);
                                }
                                if (catalog)
                                {
                                    IntList(123, 126, 2);
                                    IntList(124, 127, 1);
                                    IntList(125, 128, fault is "catalogUnlisted" or "catalogAnalystClub" ? 1 : 0);
                                }
                                // Directory entries introduced 32 and 33 before history 64 and finance 65.
                                // The club's own profile (66) must remain behind both season objects.
                                StartClass(fault == "clubQueue" ? 64 : 32, "EMClub",
                                    "_data", "_communiactionMoney", "_maxCommunicationMoney", "_relationData", "<joinCupID>k__BackingField",
                                    "_maxCommunicationExp", "_maxCommunicationSkill");
                                writer.Write(new byte[] { 4, 0, 0, 4, 3, 7, 7 });
                                writer.Write(fault == "clubData" ? "SeasonFinance" : "ClubData");
                                writer.Write(2);
                                writer.Write(new byte[] { (byte)(fault == "clubFunds" ? 13 : 9), 9 });
                                writer.Write(fault == "catalogRelationType" ? "ClubData" : "ClubRelation");
                                writer.Write(2);
                                writer.Write(teamType);
                                writer.Write(new byte[] { (byte)(fault == "catalogCommunicationType" ? 8 : 11), 8 });
                                writer.Write(2);
                                writer.Write((byte)9);
                                writer.Write(66);
                                writer.Write(6000000000L);
                                writer.Write(7000000000L);
                                writer.Write((byte)(catalog ? 9 : 10));
                                if (catalog)
                                    writer.Write(fault == "catalogRelationAlias" ? 66 : 113);
                                OptionalReference(fault == "catalogClubCupAlias" ? 123 : 132);
                                OptionalReference(263);
                                OptionalReference(fault == "catalogCommunicationAlias" ? 263 : 264);
                                writer.Write((byte)1);
                                writer.Write(33);
                                writer.Write(fault == "clubLayout" ? 11 : 32);
                                writer.Write((byte)10);
                                writer.Write(500L);
                                writer.Write(1000L);
                                writer.Write(new byte[] { 10, 10, 10, 10 });
                                if (catalog)
                                {
                                    StartClass(100, "EMCompetition", "competitionId");
                                    writer.Write(new byte[] { 0, 8 });
                                    writer.Write(2);
                                    writer.Write(231);
                                    writer.Write((byte)1);
                                    writer.Write(101);
                                    writer.Write(100);
                                    writer.Write(fault == "catalogCompetition" ? 231 : 902);
                                    StartClass(103, "EMTeam", "_data");
                                    writer.Write((byte)4);
                                    writer.Write(fault == "catalogTeamType" ? "ClubData" : "TeamData");
                                    writer.Write(2);
                                    writer.Write(2);
                                    writer.Write((byte)9);
                                    writer.Write(107);
                                    bool contracts = fault is "catalogIdentity" or "catalogIdentityOther" or
                                        "catalogContractReference" or "catalogResponseMetadata";
                                    var memberFields = new[] { "_teamId", "_isPlayerMember", "_data", "_emotion",
                                        "abilityBase", "abilityAging", "abilityAgingLast", "_appearanceTimes" };
                                    StartClass(104, "EMTeamMember", contracts
                                        ? memberFields.Concat(new[] { "_mContractStatus", "_contractResponse" }).ToArray()
                                        : memberFields);
                                    writer.Write(new byte[] { 0, 0, 4, 4, 7, 7, 7, 7 });
                                    if (contracts)
                                        writer.Write(new byte[] { 4, 4 });
                                    writer.Write(new byte[] { 8, 1 });
                                    writer.Write(fault == "catalogProfileType" ? "TeamData" : "TeamMemberData");
                                    writer.Write(2);
                                    writer.Write(fault == "catalogEmotion" ? "ContractStatus" : "EmotionState");
                                    writer.Write(2);
                                    writer.Write(new byte[] { 11, (byte)(fault == "catalogAgingType" ? 8 : 11), 11, (byte)(fault == "catalogAppearanceType" ? 11 : 8) });
                                    if (contracts)
                                    {
                                        writer.Write("ContractStatus");
                                        writer.Write(2);
                                        writer.Write("NegotiateContractResponseType");
                                        writer.Write(2);
                                    }
                                    writer.Write(2);
                                    writer.Write(fault == "catalogAffiliation" ? 82 : 103);
                                    writer.Write(true);
                                    writer.Write((byte)9);
                                    writer.Write(fault == "catalogProfileAlias" ? 107 : 108);
                                    if (fault == "catalogEmotionNull")
                                        writer.Write((byte)10);
                                    else
                                        EnumValue(-111, "EmotionState", 0);
                                    OptionalReference(250);
                                    OptionalReference(fault == "catalogAgingAlias" ? 250 : 251);
                                    OptionalReference(252);
                                    OptionalReference(fault == "catalogAppearanceAlias" ? 252 : 255);
                                    if (contracts)
                                    {
                                        if (fault == "catalogContractReference")
                                            OptionalReference(815);
                                        else
                                            EnumValue(-810, "ContractStatus", fault == "catalogIdentityOther" ? 91 : 2);
                                        EnumValue(-811, "NegotiateContractResponseType", 0);
                                    }
                                    writer.Write((byte)1);
                                    writer.Write(105);
                                    writer.Write(104);
                                    writer.Write(-1);
                                    writer.Write(false);
                                    writer.Write((byte)10);
                                    if (fault == "catalogEmotionNull")
                                        EnumValue(-112, "EmotionState", 0);
                                    else
                                        ReusedEnum(-112, -111, 0);
                                    writer.Write(new byte[] { 10, 10, 10, 10 });
                                    if (contracts)
                                    {
                                        if (fault == "catalogContractReference")
                                            EnumValue(-812, "ContractStatus", 0);
                                        else
                                            ReusedEnum(-812, -810, 0);
                                        ReusedEnum(-813, -811, 3);
                                    }
                                    StartClass(106, "EMStaff", contracts
                                        ? new[] { "_retire", "_retireDays", "_data", "responseType" }
                                        : new[] { "_retire", "_retireDays", "_data" });
                                    writer.Write(new byte[] { 0, 0, 4 });
                                    if (contracts)
                                        writer.Write((byte)4);
                                    writer.Write(new byte[] { 1, (byte)(fault == "catalogRetire" ? 15 : 8) });
                                    writer.Write("StaffData");
                                    writer.Write(2);
                                    if (contracts)
                                    {
                                        writer.Write("NegotiateContractResponseType");
                                        writer.Write(2);
                                    }
                                    writer.Write(2);
                                    writer.Write(false);
                                    writer.Write(0);
                                    writer.Write((byte)9);
                                    writer.Write(fault == "catalogStaffAlias" ? 108 : 114);
                                    if (contracts)
                                        ReusedEnum(-814, fault == "catalogResponseMetadata" ? -810 : -811,
                                            fault == "catalogIdentityOther" ? -7 : 1);
                                }
                                StartClass(64, fault == "seasonClass" ? "SeasonFinance" : "EMSeason",
                                    "_competitionId", "_startYear", "_startDayIndex");
                                writer.Write(new byte[] { 0, 0, 0, 8, 8, (byte)(fault == "dayIndex" ? 15 : 8) });
                                writer.Write(2);
                                writer.Write(902);
                                writer.Write(2016);
                                writer.Write(28);
                                StartClass(65, "SeasonFinance", "ThisSeasonId", "SeasonIndex", "OriginalCapital");
                                writer.Write(new byte[] { 0, 0, 0, 8, 8, (byte)(fault == "capitalType" ? 13 : 9) });
                                writer.Write(2);
                                writer.Write(901);
                                writer.Write(3);
                                if (fault != "capitalShort")
                                {
                                    writer.Write(-5100000000L);
                                    if (catalog)
                                    {
                                        IntValues(126, 18, 4, 999);
                                        IntValues(127, fault is "catalogUnlisted" or "catalogAnalystClub" ? 403 : 401, 999);
                                        if (fault is "catalogUnlisted" or "catalogAnalystClub")
                                            IntValues(128, fault == "catalogAnalystClub" ? 401 : 405, 999);
                                        else
                                            IntValues(128);
                                    }
                                    StartClass(66, "ClubData", "id", "level", "levelValue", "teams", "name", "nation", "region");
                                    writer.Write(new byte[] { 0, 0, 0, 3, 1, 4, 1, 8, 8, 11 });
                                    writer.Write(fault == "teamElement" ? teamType.Replace("Int32", "UInt32") : teamType);
                                    writer.Write("EMNation");
                                    writer.Write(2);
                                    writer.Write(2);
                                    writer.Write(fault == "clubKey" ? 313 : 314);
                                    writer.Write(fault == "clubLevel" ? 8 : 7);
                                    writer.Write(fault == "clubProgress" ? float.NaN : 45f);
                                    writer.Write((byte)9);
                                    writer.Write(67);
                                    writer.Write((byte)6);
                                    writer.Write(68);
                                    writer.Write(fault == "clubName" ? "Other" : "Test <Club>");
                                    writer.Write((byte)1);
                                    writer.Write(-69);
                                    writer.Write(-4);
                                    writer.Write(fault == "clubNation" ? 60 : fault == "fps" ? 19 : 11);
                                    writer.Write((byte)6);
                                    writer.Write(70);
                                    writer.Write(fault == "clubRegion" ? "Other" : fault == "fps" ? "Berlin" : "Shanghai");
                                    if (catalog)
                                    {
                                        StartClass(113, "ClubRelation", "<relationValue>k__BackingField", "_relationGroup", "coGroups", "opGroups");
                                        writer.Write(new byte[] { 0, 4, 3, 3, 11 });
                                        writer.Write(fault == "catalogRelationGroup" ? "EmotionState" : "ClubRelation+RelationGroup");
                                        writer.Write(2);
                                        writer.Write(teamType);
                                        writer.Write(teamType);
                                        writer.Write(2);
                                        writer.Write(fault == "catalogRelationValue" ? float.NaN : -7f);
                                        EnumValue(-116, "ClubRelation+RelationGroup", fault == "catalogGroupRange" ? 2 : 1);
                                        OptionalReference(130);
                                        OptionalReference(fault == "catalogGroupsAlias" ? 130 : 131);
                                        IntList(132, 133, 1);
                                        AbilityArray(263, 20f, fault == "catalogCommunicationValue" ? float.NaN : 12.5f);
                                        IntValues(264, 7, 0, 7);
                                        const string benchType = "System.Collections.Generic.List`1[[System.Int32[], mscorlib]]";
                                        StartClass(107, "TeamData", "id", "clubId", "members", fault == "catalogStop" ? "unknownList" : "benchPickList",
                                            "tactics", "mobaLineupData", "fpsLineupData", "fpsMapTacticData", "fpsMapTacticDataPower",
                                            "banList", "topPickList", "jugPickList", "midPickList", "adcPickList", "supPickList",
                                            "count", "fixedMembers", "randomMembers");
                                        writer.Write(new byte[] { 0, 0, 3, 3, 3, 4, 4, 3, 3, 7, 7, 7, 7, 7, 7, 7, 7, 7, 8, 8 });
                                        writer.Write(teamType);
                                        writer.Write(fault == "catalogBenchType" ? teamType : benchType);
                                        writer.Write(fault == "catalogTacticType" ? benchType : teamType.Replace("Int32", "String"));
                                        writer.Write(fault == "catalogLineupType" ? "FpsLineupData" : "MobaLineupData");
                                        writer.Write(2);
                                        writer.Write("FpsLineupData");
                                        writer.Write(2);
                                        writer.Write(fault == "catalogMapType" ? powersType : mapsType);
                                        writer.Write(powersType);
                                        writer.Write(new byte[] { 8, 8, 8, (byte)(fault == "catalogDraftType" ? 11 : 8), 8, 8,
                                            (byte)(fault == "catalogCountType" ? 11 : 8), 8, 8 });
                                        writer.Write(2);
                                        writer.Write(fault == "catalogTeamId" ? 82 : 103);
                                        writer.Write(fault.StartsWith("catalogOpponent", StringComparison.Ordinal) ? 315 : 314);
                                        writer.Write((byte)9);
                                        writer.Write(fault == "catalogListAlias" ? 67 : 109);
                                        OptionalReference(fault == "catalogBenchListAlias" ? 109 : 137);
                                        OptionalReference(fault == "catalogTacticListAlias" ? 137 : 150);
                                        OptionalReference(138);
                                        OptionalReference(139);
                                        OptionalReference(153);
                                        OptionalReference(fault == "catalogMapAlias" ? 153 : 154);
                                        OptionalReference(240);
                                        OptionalReference(241);
                                        OptionalReference(fault == "catalogDraftAlias" ? 241 : 242);
                                        OptionalReference(243);
                                        writer.Write((byte)10);
                                        OptionalReference(245);
                                        OptionalReference(246);
                                        OptionalReference(fault == "catalogFixedAlias" ? 246 : 247);
                                        OptionalReference(fault == "catalogRandomAlias" ? 245 : 248);
                                        bool identity = fault.StartsWith("catalogIdentity", StringComparison.Ordinal);
                                        void ProfileHeader(int id, string type, string[] fields, byte[] kinds, byte[] codes)
                                        {
                                            string[] extra = !identity ? Array.Empty<string>() : type == "StaffData"
                                                ? new[] { "nation", "game", "type" } : new[] { "nation", "game" };
                                            StartClass(id, type, fields.Concat(extra).ToArray());
                                            writer.Write(kinds);
                                            foreach (string field in extra)
                                                writer.Write((byte)4);
                                            writer.Write(codes);
                                            foreach (string field in extra)
                                            {
                                                writer.Write(field == "nation" ? "EMNation" : field == "game" ? "EMGameType" :
                                                    fault == "catalogIdentityDeclaration" ? "EMGameType" : "EMStaffType");
                                                writer.Write(2);
                                            }
                                            writer.Write(2);
                                        }
                                        ProfileHeader(108, "TeamMemberData", new[] { "id", "teamId", "fans", "potential", "position", "style",
                                            "ability", "_ability", "characteristic", "teamClaim", "upgradeClaim", "upgradePotential" },
                                            new byte[] { 0, 0, 0, 0, (byte)(fault == "catalogPositionType" ? 5 : 6), 6, 7, 7, 7, 7, 7, 7 },
                                            new byte[] { 8, 8, (byte)(fault == "catalogProfileFans" ? 15 : 8),
                                            (byte)(fault == "catalogProfilePotential" ? 11 : 8), 11, 11,
                                            (byte)(fault == "catalogTraitType" ? 11 : 8), 8, 8, 8 });
                                        writer.Write(fault == "catalogProfileId" ? 108 : 501);
                                        writer.Write(82);
                                        writer.Write(12500);
                                        writer.Write(89);
                                        OptionalReference(134);
                                        OptionalReference(fault == "catalogStyleAlias" ? 134 : 146);
                                        OptionalReference(253);
                                        OptionalReference(fault == "catalogStatAlias" ? 253 : 254);
                                        OptionalReference(259);
                                        OptionalReference(fault == "catalogMemberClaimAlias" ? 259 : 260);
                                        OptionalReference(261);
                                        OptionalReference(fault == "catalogPotentialAlias" ? 261 : 262);
                                        if (identity)
                                        {
                                            ReusedEnum(-801, fault == "catalogIdentityMetadata" ? -5 : -4, 32);
                                            ReusedEnum(-802, -5, 1);
                                        }
                                        AbilityArray(250, 32.5f, fault == "catalogBaseValue" ? float.NaN : 24);
                                        AbilityArray(251, -1.25f, fault == "catalogAgingValue" ? float.PositiveInfinity : 0.5f);
                                        AbilityArray(252);
                                        IntValues(255, 3, 0, 3, 14);
                                        ProfileHeader(114, "StaffData", new[] { "id", "clubID", "salary", "ability",
                                            "skillPool", "functionPool", "teamClaim" }, new byte[] { 0, 0, 0, 7, 7, 7, 7 },
                                            new byte[] { 8, 8, (byte)(fault == "catalogStaffSalary" ? 13 : 9),
                                                11, (byte)(fault == "catalogSkillType" ? 15 : 8), 8, 8 });
                                        writer.Write(fault == "catalogStaffId" ? 314 : 401);
                                        writer.Write(fault is "catalogAffiliation" or "catalogAnalystClub" ? 315 : 314);
                                        writer.Write(5100000000L);
                                        OptionalReference(115);
                                        OptionalReference(fault == "catalogSkillAlias" ? 255 : 256);
                                        OptionalReference(fault == "catalogFunctionAlias" ? 256 : 257);
                                        OptionalReference(258);
                                        if (identity)
                                        {
                                            ReusedEnum(-803, -4, fault == "catalogIdentityOther" ? 99 : 19);
                                            ReusedEnum(-804, -5, fault == "catalogIdentityOther" ? -1 : 0);
                                            if (fault == "catalogIdentityNull")
                                                writer.Write((byte)10);
                                            else if (fault == "catalogIdentityReference")
                                                OptionalReference(107);
                                            else
                                                EnumValue(-805, "EMStaffType", 2);
                                        }
                                    }
                                    writer.Write((byte)4);
                                    writer.Write(67);
                                    writer.Write(teamType);
                                    writer.Write(2);
                                    writer.Write("_items");
                                    writer.Write("_size");
                                    writer.Write(new byte[] { 7, 0, 8, 8, 9 });
                                    writer.Write(71);
                                    writer.Write(fault == "teamSize" ? 4 : 2);
                                    if (catalog)
                                    {
                                        IntList(130, 135, fault == "catalogGroupSize" ? 4 : 2);
                                        IntList(131, 136, 1);
                                        IntValues(133, 902, 999);
                                        writer.Write((byte)1);
                                        writer.Write(109);
                                        writer.Write(67);
                                        writer.Write((byte)9);
                                        writer.Write(fault == "catalogArrayAlias" ? 71 : 110);
                                        writer.Write(2);
                                    }
                                    if (catalog)
                                    {
                                        // Unknown fields must still stop the queue, even with a familiar layout.
                                        writer.Write((byte)4);
                                        writer.Write(137);
                                        writer.Write(teamType.Replace("Int32", "Int32[]"));
                                        writer.Write(2);
                                        writer.Write("_items");
                                        writer.Write("_size");
                                        writer.Write(new byte[] { 3, 0 });
                                        writer.Write(fault == "catalogBenchItems" ? "System.Int32[]" : "System.Int32[][]");
                                        writer.Write((byte)8);
                                        OptionalReference(fault == "catalogBenchAlias" ? 110 : 147);
                                        writer.Write(fault == "catalogBenchSize" ? -1 : fault == "fps" ? 0 : 3);
                                        writer.Write((byte)4);
                                        writer.Write(150);
                                        writer.Write(teamType.Replace("Int32", "String"));
                                        writer.Write(2);
                                        writer.Write("_items");
                                        writer.Write("_size");
                                        writer.Write(new byte[] { (byte)(fault == "catalogTacticItems" ? 5 : 6), 0, 8 });
                                        OptionalReference(fault == "catalogTacticAlias" ? 147 : 151);
                                        writer.Write(fault == "catalogTacticSize" ? -1 : fault == "fps" ? 0 : 3);
                                    }
                                    const string fpsRoles = "System.Collections.Generic.Dictionary`2[[EMGamePositionFPS, Assembly-CSharp],[FpsPositionSetting, Assembly-CSharp]]";
                                    const string fpsPlans = "System.Collections.Generic.Dictionary`2[[System.Int32, mscorlib],[FpsTacticData, Assembly-CSharp]]";
                                    const string fpsComparer = "System.Collections.Generic.EnumEqualityComparer`1[[EMGamePositionFPS, Assembly-CSharp]]";
                                    string slotList = mapsType.Replace("FpsTacticsData", "FpsTacticSetting");
                                    void MapList(int id, string listType, string element, int storage, int size)
                                    {
                                        writer.Write((byte)4);
                                        writer.Write(id);
                                        writer.Write(listType);
                                        writer.Write(2);
                                        writer.Write("_items");
                                        writer.Write("_size");
                                        writer.Write(new byte[] { 4, 0 });
                                        writer.Write(element + "[]");
                                        writer.Write(2);
                                        writer.Write((byte)8);
                                        OptionalReference(storage);
                                        writer.Write(size);
                                    }
                                    if (catalog)
                                    {
                                        void Lineup(int id, string type, int first)
                                        {
                                            bool moba = type == "MobaLineupData";
                                            StartClass(id, type, moba ? new[] { "lineup", "teamInstruction", "tacticSetting" } :
                                                new[] { "lineup", "teamInstruction", "_positionSetitng", "_fpsTactics" });
                                            writer.Write((byte)7);
                                            writer.Write((byte)7);
                                            if (moba)
                                                writer.Write((byte)4);
                                            else
                                                writer.Write(new byte[] { 3, 3 });
                                            writer.Write((byte)8);
                                            writer.Write((byte)(fault == "catalogLineupCode" ? 11 : 8));
                                            if (moba)
                                            {
                                                writer.Write(fault == "catalogMentalType" ? "FpsTacticsData[]" : "MobaTacticSetting[]");
                                                writer.Write(2);
                                            }
                                            else
                                            {
                                                writer.Write(fault == "catalogRoleType" ? fpsPlans : fpsRoles);
                                                writer.Write(fault == "catalogFpsPlanType" ? rooms : fpsPlans);
                                            }
                                            writer.Write(2);
                                            OptionalReference(first);
                                            OptionalReference(fault == "catalogLineupAlias" ? first : first + 1);
                                            if (moba)
                                                OptionalReference(fault == "catalogMentalAlias" ? first : 155);
                                            else
                                            {
                                                OptionalReference(201);
                                                OptionalReference(fault == "catalogRoleAlias" ? 201 : 202);
                                            }
                                        }
                                        Lineup(138, "MobaLineupData", 140);
                                        Lineup(139, "FpsLineupData", 142);
                                        MapList(153, mapsType, fault == "catalogMapItems" ? "FpsTacticDataPower" : "FpsTacticsData",
                                            156, fault == "catalogMapSize" ? -1 : 2);
                                        MapList(154, powersType, "FpsTacticDataPower", fault == "catalogPowerAlias" ? 156 : 157, 1);
                                        IntValues(240, 7, 0, 7);
                                        IntValues(241, 22);
                                        IntValues(242);
                                        IntValues(243, -1, 16);
                                        IntValues(fault == "catalogDraftOrder" ? 244 : 245, 30, 1);
                                        IntValues(246, 5, 8);
                                        IntValues(247);
                                        IntValues(248, 13, 17, 13);
                                        writer.Write((byte)17);
                                        writer.Write(134);
                                        writer.Write(fault == "catalogPositionCount" ? int.MaxValue : 4);
                                        writer.Write((byte)6);
                                        writer.Write(144);
                                        writer.Write(fault == "catalogPositionControl" ? "Top\n" : fault == "fps" ? "EntryFragger" : "Top");
                                        writer.Write((byte)13);
                                        writer.Write((byte)(fault == "catalogPositionRun" ? 4 : 2));
                                        writer.Write((byte)6);
                                        writer.Write(145);
                                        writer.Write(fault == "fps" ? "IGL" : "Jungle");
                                        writer.Write((byte)(fault == "catalogStyleType" ? 16 : 17));
                                        writer.Write(146);
                                        writer.Write(2);
                                        writer.Write((byte)9);
                                        writer.Write(fault == "catalogPositionRef" ? 134 : 144);
                                        writer.Write((byte)10);
                                        AbilityArray(253, 12.5f, 14);
                                        AbilityArray(254, fault == "catalogStatValue" ? float.NegativeInfinity : 17);
                                        IntValues(259, 8, 1, 8);
                                        IntValues(260, 6);
                                        IntValues(261);
                                        IntValues(262, 0, 12, -2);
                                        writer.Write((byte)15);
                                        writer.Write(115);
                                        writer.Write(fault == "catalogAbilityLength" ? int.MaxValue : 1);
                                        writer.Write((byte)(fault == "catalogAbilityType" ? 8 : 11));
                                        writer.Write(fault == "catalogStaffValue" ? float.NaN : 25f);
                                        IntValues(256, 9, -1, 9);
                                        IntValues(257);
                                        IntValues(258, 2, 4);
                                    }
                                    writer.Write((byte)15);
                                    writer.Write(71);
                                    writer.Write(3);
                                    writer.Write((byte)(fault == "teamArray" ? 15 : 8));
                                    writer.Write(82);
                                    writer.Write(fault.StartsWith("catalogOpponent", StringComparison.Ordinal) ? 104 : 103);
                                    writer.Write(-1);
                                    if (catalog)
                                    {
                                        IntValues(135, 0, 1, 999);
                                        IntValues(136, -1);
                                        writer.Write((byte)15);
                                        writer.Write(110);
                                        writer.Write(3);
                                        writer.Write((byte)(fault == "catalogArrayType" ? 15 : 8));
                                        writer.Write(501);
                                        writer.Write(fault == "catalogUnlisted" ? 502 : -3);
                                        writer.Write(999);
                                        writer.Write((byte)7);
                                        writer.Write(147);
                                        writer.Write((byte)(fault == "catalogBenchShape" ? 0 : 1));
                                        writer.Write(fault == "catalogBenchRank" ? 2 : 1);
                                        writer.Write(fault == "catalogBenchCapacity" ? 1 : 4);
                                        writer.Write((byte)(fault == "catalogBenchElement" ? 4 : 7));
                                        writer.Write((byte)(fault == "catalogBenchCode" ? 15 : 8));
                                        if (fault != "fps")
                                        {
                                            OptionalReference(fault == "catalogBenchReuse" ? 140 : 148);
                                            OptionalReference(fault == "catalogBenchRepeat" ? 148 : 149);
                                            OptionalReference(149);
                                        }
                                        writer.Write((byte)13);
                                        writer.Write((byte)(fault == "catalogBenchPadding" ? 3 : fault == "fps" ? 4 : 1));
                                        writer.Write((byte)(fault == "catalogTacticArray" ? 16 : 17));
                                        writer.Write(151);
                                        writer.Write(fault == "catalogTacticCapacity" ? 2 : 5);
                                        if (fault != "fps")
                                        {
                                            writer.Write((byte)6);
                                            writer.Write(fault == "catalogTacticId" ? 144 : 152);
                                            writer.Write(fault == "catalogTacticControl" ? "A\nB" :
                                                fault == "catalogTacticLength" ? new string('A', 257) : "Plan A");
                                            OptionalReference(fault == "catalogTacticRef" ? 151 : 152);
                                            if (fault == "catalogTacticSpare")
                                            {
                                                writer.Write((byte)10);
                                                OptionalReference(152);
                                            }
                                        }
                                        writer.Write((byte)13);
                                        writer.Write((byte)(fault == "catalogTacticPadding" ? 4 : fault == "fps" ? 5 : 3));
                                        IntValues(140, 501, -3);
                                        IntValues(141, 4, 1, 0);
                                        void SettingsArray(int id, string element, int length)
                                        {
                                            writer.Write((byte)7);
                                            writer.Write(id);
                                            writer.Write((byte)0);
                                            writer.Write(1);
                                            writer.Write(length);
                                            writer.Write((byte)4);
                                            writer.Write(element);
                                            writer.Write(2);
                                        }
                                        SettingsArray(155, "MobaTacticSetting", 4);
                                        OptionalReference(158);
                                        writer.Write((byte)13);
                                        writer.Write((byte)(fault == "catalogMentalRun" ? 4 : 2));
                                        OptionalReference(158);
                                        IntValues(142, 72, 91);
                                        IntValues(143, 8, 7);
                                        ManagerTable(201, fpsRoles, 204, fpsComparer, 203);
                                        ManagerTable(202, fpsPlans, 205);
                                        SettingsArray(156, "FpsTacticsData", fault == "catalogMapCapacity" ? 1 : 3);
                                        OptionalReference(159);
                                        OptionalReference(fault == "catalogMapReuse" ? 158 : 160);
                                        writer.Write((byte)10);
                                        SettingsArray(157, fault == "catalogPowerElement" ? "FpsTacticsData" : "FpsTacticDataPower", 2);
                                        OptionalReference(161);
                                        writer.Write((byte)(fault == "catalogPowerPadding" ? 9 : 10));
                                        if (fault != "fps")
                                        {
                                            IntValues(fault == "catalogBenchOrder" ? 149 : 148, 7, -1, 501);
                                            if (fault == "catalogBenchSharedPayload")
                                                IntValues(149, 502);
                                            else
                                                IntValues(149);
                                        }
                                        StartClass(158, "MobaTacticSetting", "mentality");
                                        writer.Write(new byte[] { 0, (byte)(fault == "catalogMentalCode" ? 15 : 8) });
                                        writer.Write(2);
                                        writer.Write(-2);
                                        writer.Write((byte)4);
                                        writer.Write(203);
                                        writer.Write(fpsComparer);
                                        writer.Write(0);
                                        ManagerPair(204, fpsRoles);
                                        writer.Write(new byte[] { 4, 4 });
                                        writer.Write("EMGamePositionFPS");
                                        writer.Write(2);
                                        writer.Write(fault == "catalogRoleEntry" ? "FpsTacticData" : "FpsPositionSetting");
                                        writer.Write(2);
                                        EnumValue(-220, "EMGamePositionFPS", 3);
                                        OptionalReference(206);
                                        ManagerPair(205, fpsPlans);
                                        writer.Write(new byte[] { 0, 4, 8 });
                                        writer.Write("FpsTacticData");
                                        writer.Write(2);
                                        writer.Write(71);
                                        OptionalReference(fault == "catalogFpsPlanAlias" ? 206 : 207);
                                        StartClass(159, "FpsTacticsData", "mapId", "tactic", "tacticData", "tacticSettings");
                                        writer.Write(new byte[] { 0, 4, 3, 3, 8 });
                                        writer.Write(fault == "catalogPlanType" ? "TeamData" : "CSTeamTactic");
                                        writer.Write(2);
                                        writer.Write(teamType.Replace("Int32", "String"));
                                        writer.Write(fault == "catalogFlagType" ? teamType : teamType.Replace("Int32", "Boolean"));
                                        writer.Write(2);
                                        writer.Write(30);
                                        OptionalReference(162);
                                        OptionalReference(fault == "catalogStatsReuse" ? 150 : 163);
                                        OptionalReference(164);
                                        writer.Write((byte)1);
                                        writer.Write(160);
                                        writer.Write(fault == "catalogMapMetadata" ? 158 : 159);
                                        writer.Write(12);
                                        OptionalReference(fault == "catalogPlanAlias" ? 161 : 162);
                                        writer.Write((byte)10);
                                        writer.Write((byte)10);
                                        StartClass(161, "FpsTacticDataPower", "mapID", "tacticID", "power", "cost", "currentPower");
                                        writer.Write(new byte[] { 0, 0, 0, 0, 0, 8, 8, 11, 11, 11 });
                                        writer.Write(2);
                                        writer.Write(12);
                                        writer.Write(7);
                                        writer.Write(fault == "catalogPowerValue" ? float.NaN : 3.5f);
                                        writer.Write(fault == "catalogPowerCost" ? float.PositiveInfinity : 2.25f);
                                        writer.Write(fault == "catalogPowerCurrent" ? float.NegativeInfinity : 1.75f);
                                        StartClass(206, "FpsPositionSetting", "pos", "posSetting");
                                        writer.Write(new byte[] { 4, 7 });
                                        writer.Write("EMGamePositionFPS");
                                        writer.Write(2);
                                        writer.Write((byte)(fault == "catalogRoleCode" ? 11 : 8));
                                        writer.Write(2);
                                        EnumValue(-221, "EMGamePositionFPS", fault == "catalogRoleKey" ? 4 : 3);
                                        OptionalReference(208);
                                        StartClass(207, "FpsTacticData", "_id", "_name", "_tacticExperience", "_used", "_playerIndexList", "_tacticSetting");
                                        writer.Write(new byte[] { 0, 1, 0, 0, 3, 3, 8, 11, 1 });
                                        writer.Write(fault == "catalogIndexType" ? slotList : teamType);
                                        writer.Write(fault == "catalogSlotList" ? mapsType : slotList);
                                        writer.Write(2);
                                        writer.Write(fault == "catalogFpsPlanKey" ? 72 : 71);
                                        writer.Write((byte)6);
                                        writer.Write(218);
                                        writer.Write("Split");
                                        writer.Write(fault == "catalogFpsExperience" ? float.PositiveInfinity : 7.25f);
                                        writer.Write(true);
                                        OptionalReference(209);
                                        OptionalReference(210);
                                        string groupType = mapsType.Replace("FpsTacticsData", "TacticsActionGroup");
                                        string actionType = mapsType.Replace("FpsTacticsData", "TacticsAction");
                                        const string starKey = "EMGamePositionFPS, Assembly-CSharp";
                                        string starTable = "System.Collections.Generic.Dictionary`2[[" + starKey + "],[System.Int32, mscorlib]]";
                                        const string starComparer = "System.Collections.Generic.EnumEqualityComparer`1[[" + starKey + "]]";
                                        StartClass(162, "CSTeamTactic", "_id", "_playerActionGroupList", "_playerStarRequire");
                                        writer.Write(new byte[] { 0, 3, 3, (byte)(fault == "catalogPlanId" ? 15 : 8) });
                                        writer.Write(fault == "catalogGroupType" ? actionType : groupType);
                                        writer.Write(fault == "catalogStarType" ? rooms : starTable);
                                        writer.Write(2);
                                        writer.Write(27);
                                        OptionalReference(fault == "catalogGroupAlias" ? 163 : 170);
                                        OptionalReference(fault == "catalogStarAlias" ? 170 : 183);
                                        writer.Write((byte)1);
                                        writer.Write(163);
                                        writer.Write(150);
                                        OptionalReference(165);
                                        writer.Write(fault == "catalogStatsSize" ? 2 : 3);
                                        writer.Write((byte)4);
                                        writer.Write(164);
                                        writer.Write(teamType.Replace("Int32", "Boolean"));
                                        writer.Write(2);
                                        writer.Write("_items");
                                        writer.Write("_size");
                                        writer.Write(new byte[] { 7, 0, (byte)(fault == "catalogFlagItems" ? 8 : 1), 8 });
                                        OptionalReference(fault == "catalogFlagAlias" ? 165 : 166);
                                        writer.Write(fault == "catalogFlagSize" ? 6 : 5);
                                        if (fault == "catalogRoleLength")
                                            IntValues(208, 1, 1, 1, 1, 1);
                                        else
                                            IntValues(208, 1, 2, 0, 1, 0, 2);
                                        IntList(209, 211, fault == "catalogIndexSize" ? 4 : 2);
                                        MapList(210, slotList, "FpsTacticSetting", 212, fault == "catalogSlotSize" ? 4 : 5);
                                        MapList(170, groupType, "TacticsActionGroup", 171, fault == "catalogGroupCount" ? 4 : 3);
                                        writer.Write((byte)4);
                                        writer.Write(183);
                                        writer.Write(starTable);
                                        writer.Write(3);
                                        writer.Write("Comparer");
                                        writer.Write("HashSize");
                                        writer.Write("KeyValuePairs");
                                        writer.Write(new byte[] { 3, 0, 3 });
                                        writer.Write(starComparer);
                                        writer.Write((byte)8);
                                        writer.Write(PairOf(starTable) + "[]");
                                        OptionalReference(fault == "catalogStarComparer" ? 24 : 184);
                                        writer.Write(fault == "catalogStarSize" ? 0 : 3);
                                        OptionalReference(185);
                                        writer.Write((byte)17);
                                        writer.Write(165);
                                        writer.Write(4);
                                        int statId = 167;
                                        foreach (string stat in new[] { "2,5", "3", "7" })
                                        {
                                            writer.Write((byte)6);
                                            writer.Write(statId++);
                                            writer.Write(stat);
                                        }
                                        writer.Write((byte)10);
                                        writer.Write((byte)(fault == "catalogFlagRecord" ? 16 : 15));
                                        writer.Write(166);
                                        writer.Write(fault == "catalogFlagCapacity" ? 4 : 8);
                                        writer.Write((byte)(fault == "catalogFlagCode" ? 8 : 1));
                                        writer.Write(new byte[] { 1, 0, 1, 1, (byte)(fault == "catalogFlagValue" ? 2 : 0), 0, 0, 0 });
                                        IntValues(211, 4, 1, 77);
                                        SettingsArray(212, "FpsTacticSetting", 5);
                                        for (int slot = 0; slot < 5; slot++)
                                            OptionalReference(fault == "catalogSlotAlias" && slot == 4 ? 213 : 213 + slot);
                                        SettingsArray(171, "TacticsActionGroup", 3);
                                        OptionalReference(172);
                                        OptionalReference(173);
                                        OptionalReference(174);
                                        writer.Write((byte)4);
                                        writer.Write(184);
                                        writer.Write(starComparer);
                                        writer.Write(0);
                                        ManagerPair(185, starTable);
                                        writer.Write(new byte[] { 4, 0 });
                                        writer.Write(fault == "catalogStarLayout" ? "EMCharacter" : "EMGamePositionFPS");
                                        writer.Write(2);
                                        writer.Write((byte)(fault == "catalogStarValue" ? 15 : 8));
                                        EnumValue(-186, fault == "catalogStarEnum" ? "EMCharacter" : "EMGamePositionFPS", 4);
                                        writer.Write(3);
                                        for (int slot = 0; slot < 5; slot++)
                                        {
                                            if (slot == 0)
                                            {
                                                StartClass(213, "FpsTacticSetting", "playerIndex", "position", "area", "weapon", "duty", "mentality", "fireStyle", "pushStyle");
                                                writer.Write(new byte[8]);
                                                writer.Write(new byte[] { 8, 8, 8, 8, 8, 8, 8, (byte)(fault == "catalogSlotCode" ? 15 : 8) });
                                                writer.Write(2);
                                            }
                                            else
                                            {
                                                writer.Write((byte)1);
                                                writer.Write(213 + slot);
                                                writer.Write(fault == "catalogSlotMetadata" ? 207 : 213);
                                            }
                                            writer.Write(fault == "catalogSlotIndex" ? -1 : fault == "catalogSlotDuplicate" ? 0 : 4 - slot);
                                            foreach (int value in new[] { 0, 1, 2, 1, 2, 0, 2 })
                                                writer.Write(value);
                                        }
                                        StartClass(172, "TacticsActionGroup", "_playerIndex", "_actions");
                                        writer.Write(new byte[] { 0, 3, (byte)(fault == "catalogGroupIndex" ? 15 : 8) });
                                        writer.Write(fault == "catalogActionType" ? groupType : actionType);
                                        writer.Write(2);
                                        writer.Write(4);
                                        OptionalReference(175);
                                        for (int row = 173; row <= 174; row++)
                                        {
                                            writer.Write((byte)1);
                                            writer.Write(row);
                                            writer.Write(fault == "catalogGroupMetadata" ? 162 : 172);
                                            writer.Write(row - 173);
                                            OptionalReference(fault == "catalogActionAlias" ? 175 : row + 3);
                                        }
                                        MapList(175, actionType, "TacticsAction", 178, 2);
                                        MapList(176, actionType, "TacticsAction", 179, 0);
                                        MapList(177, actionType, "TacticsAction", 179, fault == "catalogActionShared" ? 1 : 0);
                                        SettingsArray(178, "TacticsAction", 3);
                                        OptionalReference(219);
                                        OptionalReference(fault == "catalogActionCycle" ? 172 : 180);
                                        writer.Write((byte)(fault == "catalogActionPadding" ? 9 : 10));
                                        SettingsArray(179, "TacticsAction", fault == "catalogEmptyCapacity" ? 1 : 0);
                                        if (fault == "catalogEmptyCapacity")
                                            writer.Write((byte)10);
                                        StartClass(219, "TacticsAction", "_targetPositionX", "_targetPositionY", "_waitTickTime", "_action", "_params");
                                        writer.Write(new byte[] { 0, 0, 0, 4, 3, 8, 8, 8 });
                                        writer.Write("TacticsAction+ActionType");
                                        writer.Write(2);
                                        writer.Write(teamType.Replace("Int32", "Single"));
                                        writer.Write(2);
                                        writer.Write(19);
                                        writer.Write(8);
                                        writer.Write(0);
                                        EnumValue(-219, "TacticsAction+ActionType", 0);
                                        writer.Write((byte)10);
                                        StartClass(180, "TacticsAction", "_targetPositionX", "_targetPositionY", "_waitTickTime", "_action", "_params");
                                        writer.Write(new byte[] { 0, 0, 0, 4, 3, 8, 8, (byte)(fault == "catalogWaitType" ? 11 : 8) });
                                        writer.Write(fault == "catalogActionEnum" ? "EMNation" : "TacticsAction+ActionType");
                                        writer.Write(2);
                                        string floats = teamType.Replace("Int32", "Single");
                                        writer.Write(fault == "catalogParamsType" ? teamType : floats);
                                        writer.Write(2);
                                        writer.Write(13);
                                        writer.Write(26);
                                        writer.Write(7);
                                        EnumValue(-180, "TacticsAction+ActionType", fault == "catalogActionKind" ? 5 : 2);
                                        if (fault == "catalogMissingTarget")
                                            writer.Write((byte)10);
                                        else
                                            OptionalReference(181);
                                        writer.Write((byte)4);
                                        writer.Write(181);
                                        writer.Write(floats);
                                        writer.Write(2);
                                        writer.Write("_items");
                                        writer.Write("_size");
                                        writer.Write(new byte[] { 7, 0, (byte)(fault == "catalogParamItems" ? 8 : 11), 8 });
                                        OptionalReference(fault == "catalogParamAlias" ? 166 : 182);
                                        writer.Write(fault == "catalogParamSize" ? -1 : fault == "catalogShortTarget" ? 1 : 2);
                                        writer.Write((byte)15);
                                        writer.Write(182);
                                        writer.Write(fault == "catalogParamCapacity" ? 1 : 3);
                                        writer.Write((byte)(fault == "catalogParamCode" ? 8 : 11));
                                        writer.Write(fault == "catalogParamValue" ? float.NaN : 12.5f);
                                        writer.Write(-0.75f);
                                        writer.Write(99f);
                                    }
                                }
                            }
                        }
                    }
                    else
                    {
                        string prefix = story ? "Career.SaveLoad." : "";
                        if (story)
                        {
                            StartClass(1, prefix + "SaveFileInfo", "_gameInfo");
                            writer.Write((byte)4);
                        }
                        else
                        {
                            StartClass(1, "SaveFileInfo", "_saveInfo", "_gameInfo");
                            writer.Write(new byte[] { 4, 4 });
                            writer.Write("SaveFileInfo+SaveInfo");
                            writer.Write(2);
                        }
                        writer.Write(prefix + "GameSaveData");
                        writer.Write(2);
                        writer.Write(2);
                        if (!story)
                        {
                            writer.Write((byte)9);
                            writer.Write(6);
                        }
                        writer.Write((byte)9);
                        writer.Write(3);
                        if (!story)
                        {
                            StartClass(6, "SaveFileInfo+SaveInfo", "date", "version", "type", "isCloud");
                            writer.Write(new byte[] { 0, 4, 4, 0, 13 });
                            writer.Write("VersionNumber");
                            writer.Write(2);
                            writer.Write("SaveType");
                            writer.Write(2);
                            writer.Write((byte)1);
                            writer.Write(2);
                            writer.Write(0L);
                            if (fault == "fps")
                                writer.Write((byte)10);
                            else
                            {
                                writer.Write((byte)9);
                                writer.Write(8);
                            }
                            StartClass(-7, "SaveType", "value__");
                            writer.Write(new byte[] { 0, 8 });
                            writer.Write(2);
                            writer.Write(fault == "saveType" ? 3 : fault == "fps" ? 1 : 2);
                            writer.Write(false);
                        }
                        if (story)
                        {
                            StartClass(3, prefix + "GameSaveData", "playerName", "gameTime", "playerLevel", "saveIndex", "gameTimeBlock", "tutorial");
                            writer.Write(new byte[] { 1, 0, 0, 0, 1, 0, 13, 8, 8, 1 });
                        }
                        else
                        {
                            StartClass(3, "GameSaveData", "clubName", "gameTime", "clubLevel", "fund", "competitionName", "followers",
                                "nation", "region", "tutorial");
                            writer.Write(new byte[] { 1, 0, 0, 0, 1, 0, 1, 1, 0, 13, 8, 9, 8, 1 });
                        }
                        writer.Write(2);
                        writer.Write((byte)6);
                        writer.Write(4);
                        writer.Write(story ? "Test Story" : "Test <Club>");
                        writer.Write(new DateTime(2017, 4, 8).Ticks);
                        writer.Write(7);
                        if (story)
                            writer.Write(1);
                        else
                            writer.Write(4000000000L);
                        writer.Write((byte)6);
                        writer.Write(5);
                        writer.Write(story ? "3" : fault == "fps" ? "word.cpname10" :
                            "STRINGS.CONFIG.LEAGUE.LEAGUE_NAME.NAME27");
                        if (story)
                            writer.Write(true);
                        else
                        {
                            writer.Write(25360);
                            writer.Write((byte)6);
                            writer.Write(9);
                            writer.Write(fault == "currentNation" ? "?" : fault == "fps" ? "GER" : "CHN");
                            writer.Write((byte)6);
                            writer.Write(10);
                            writer.Write(fault == "fps" ? "Berlin" : "Shanghai");
                            writer.Write(fault != "tutorial");
                            if (fault != "fps")
                            {
                                StartClass(8, "VersionNumber", "_major", "_minor", "_patch", "_preReleaseVersion",
                                    "_buildMetadata", "_versionStringCache");
                                writer.Write(new byte[] { 0, 0, 0, 1, 1, 1, 8, 8, (byte)(fault == "patch" ? 1 : 8) });
                                writer.Write(2);
                                writer.Write(1);
                                writer.Write(2);
                                if (fault == "patch")
                                    writer.Write(true);
                                else
                                    writer.Write(3);
                                writer.Write((byte)6);
                                writer.Write(11);
                                writer.Write(fault == "suffix" ? "rc.1" : fault == "badSuffix" ? "rc\n1" : "");
                                if (fault is "suffix" or "longBuild")
                                {
                                    writer.Write((byte)6);
                                    writer.Write(12);
                                    writer.Write(fault == "suffix" ? "build.4" : new string('a', 257));
                                }
                                else
                                {
                                    writer.Write((byte)9);
                                    writer.Write(fault == "wrongBuildRef" ? 8 : 11);
                                }
                                writer.Write((byte)6);
                                writer.Write(13);
                                writer.Write("stale");
                            }
                        }
                    }
                    writer.Write((byte)11);
                }
                if (!summary && fault == "catalogFieldLimit" && raw.Length < 65536)
                    raw.SetLength(65536);
                if (!gzip)
                    return raw.ToArray();
                using var packed = new MemoryStream();
                using (var stream = new GZipStream(packed, CompressionMode.Compress, true))
                    stream.Write(raw.ToArray(), 0, (int)raw.Length);
                return packed.ToArray();
            }

            byte[] Container(bool story, bool gzip, int version = 5, int extra = 0, bool swapBody = false,
                bool missingEnd = false, bool unsupportedRecord = false, string fault = "")
            {
                var summary = Block(story, true, gzip, fault);
                var game = Block(swapBody ? !story : story, false, gzip, fault);
                if (missingEnd)
                    Array.Resize(ref summary, summary.Length - 1);
                if (unsupportedRecord)
                    summary[17] = 7; // BinaryArray in place of the first library record after the stream header.
                using var output = new MemoryStream();
                using var writer = new BinaryWriter(output);
                writer.Write(1932684653);
                writer.Write(version);
                writer.Write(summary.Length);
                writer.Write(game.Length + extra);
                writer.Write(summary);
                writer.Write(game);
                writer.Flush();
                return output.ToArray();
            }

            var samples = new (string Path, byte[] Data)[]
            {
                (Path.Combine(folder, "a.sav"), Container(false, true)),
                (Path.Combine(folder, "b.savCareer"), Container(true, false)),
                (Path.Combine(folder, "ba.sav"), Container(false, false, fault: "fps")),
                (Path.Combine(folder, "bb.savCareer"), Container(true, true, fault: "shared")),
                (Path.Combine(folder, "bc.sav"), Container(false, true, fault: "suffix")),
                (Path.Combine(folder, "bd.savCareer"), Container(true, true, fault: "comparer")),
                (Path.Combine(folder, "be.savCareer"), Container(true, false, fault: "emptyActivities")),
                (Path.Combine(folder, "bf.sav"), Container(false, true, fault: "customComparer")),
                (Path.Combine(folder, "bg.savCareer"), Container(true, true, fault: "stock")),
                (Path.Combine(folder, "bh.savCareer"), Container(true, false, fault: "posts")),
                (Path.Combine(folder, "bi.savCareer"), Container(true, true, fault: "samePost")),
                (Path.Combine(folder, "bj.sav"), Container(false, true, fault: "catalog")),
                (Path.Combine(folder, "bk.sav"), Container(false, false, fault: "catalogStop")),
                (Path.Combine(folder, "bl.sav"), Container(false, true, fault: "catalogOpponent")),
                (Path.Combine(folder, "bm.sav"), Container(false, false, fault: "catalogUnlisted")),
                (Path.Combine(folder, "bn.sav"), Container(false, true, fault: "prefixClub")),
                (Path.Combine(folder, "bo.sav"), Container(false, false, fault: "prefixFinance")),
                (Path.Combine(folder, "bp.sav"), Container(false, true, fault: "prefixSponsor")),
                (Path.Combine(folder, "bq.sav"), Container(false, false, fault: "catalogFieldLimit")),
                (Path.Combine(folder, "br.savCareer"), Container(true, false, fault: "prefixAbility")),
                (Path.Combine(folder, "bs.savCareer"), Container(true, true, fault: "prefixRoster")),
                (Path.Combine(folder, "bt.savCareer"), Container(true, false, fault: "prefixInvites")),
                (Path.Combine(folder, "bta.sav"), Container(false, true, fault: "catalogIdentity")),
                (Path.Combine(folder, "btb.sav"), Container(false, false, fault: "catalogIdentityOther")),
                (Path.Combine(folder, "btba.sav"), Container(false, true, fault: "catalogAffiliation")),
                (Path.Combine(folder, "btbb.sav"), Container(false, false, fault: "catalogAnalystClub")),
                (Path.Combine(folder, "btc.sav"), Container(false, false, fault: "catalogIdentityMetadata")),
                (Path.Combine(folder, "btd.sav"), Container(false, true, fault: "catalogIdentityDeclaration")),
                (Path.Combine(folder, "bte.sav"), Container(false, true, fault: "catalogIdentityNull")),
                (Path.Combine(folder, "btf.sav"), Container(false, false, fault: "catalogIdentityReference")),
                (Path.Combine(folder, "btg.sav"), Container(false, false, fault: "catalogEmotionNull")),
                (Path.Combine(folder, "bth.sav"), Container(false, true, fault: "catalogContractReference")),
                (Path.Combine(folder, "bti.sav"), Container(false, true, fault: "catalogResponseMetadata")),
                (Path.Combine(folder, "bu.savCareer"), Container(true, true, fault: "prefixBadCapacity")),
                (Path.Combine(folder, "bv.sav"), Container(false, false, fault: "shortSponsor")),
                (Path.Combine(folder, "c.sav"), Container(true, true)),
                (Path.Combine(folder, "d.sav"), Container(false, false, version: 6)),
                (Path.Combine(folder, "e.sav"), Container(false, true, extra: 1)),
                (Path.Combine(folder, "f.savCareer"), new byte[] { 0, 1, 2 }),
                (Path.Combine(folder, "g.savCareer"), Container(true, true, swapBody: true)),
                (Path.Combine(folder, "h.sav"), Container(false, false, missingEnd: true)),
                (Path.Combine(folder, "i.sav"), Container(false, false, unsupportedRecord: true)),
                (Path.Combine(folder, "j.sav"), Container(false, true, fault: "date")),
                (Path.Combine(folder, "k.savCareer"), Container(true, false, fault: "duplicate")),
                (Path.Combine(folder, "l.sav"), Container(false, false, fault: "type")),
                (Path.Combine(folder, "m.savCareer"), Container(true, false, fault: "short")),
                (Path.Combine(folder, "n.savCareer"), Container(true, true, fault: "period")),
                (Path.Combine(folder, "o.savCareer"), Container(true, false, fault: "reference")),
                (Path.Combine(folder, "p.sav"), Container(false, true, fault: "project")),
                (Path.Combine(folder, "q.sav"), Container(false, false, fault: "enum")),
                (Path.Combine(folder, "r.sav"), Container(false, true, fault: "finance")),
                (Path.Combine(folder, "s.savCareer"), Container(true, false, fault: "salary")),
                (Path.Combine(folder, "t.savCareer"), Container(true, true, fault: "scene")),
                (Path.Combine(folder, "u.savCareer"), Container(true, false, fault: "team")),
                (Path.Combine(folder, "v.savCareer"), Container(true, true, fault: "unknownTeam")),
                (Path.Combine(folder, "w.savCareer"), Container(true, false, fault: "experience")),
                (Path.Combine(folder, "x.savCareer"), Container(true, true, fault: "metadata")),
                (Path.Combine(folder, "y.savCareer"), Container(true, false, fault: "stepType")),
                (Path.Combine(folder, "z1.savCareer"), Container(true, true, fault: "nickname")),
                (Path.Combine(folder, "z2.savCareer"), Container(true, false, fault: "level")),
                (Path.Combine(folder, "z3.savCareer"), Container(true, true, fault: "position")),
                (Path.Combine(folder, "z4.savCareer"), Container(true, false, fault: "roster")),
                (Path.Combine(folder, "z5.savCareer"), Container(true, true, fault: "items")),
                (Path.Combine(folder, "z6.savCareer"), Container(true, false, fault: "size")),
                (Path.Combine(folder, "z7.savCareer"), Container(true, true, fault: "alias")),
                (Path.Combine(folder, "z8.savCareer"), Container(true, false, fault: "listType")),
                (Path.Combine(folder, "z9.savCareer"), Container(true, true, fault: "draft")),
                (Path.Combine(folder, "za.sav"), Container(false, false, fault: "nation")),
                (Path.Combine(folder, "zb.sav"), Container(false, true, fault: "region")),
                (Path.Combine(folder, "zc.sav"), Container(false, false, fault: "currentNation")),
                (Path.Combine(folder, "zd.sav"), Container(false, true, fault: "saveType")),
                (Path.Combine(folder, "ze.sav"), Container(false, false, fault: "tutorial")),
                (Path.Combine(folder, "zf.sav"), Container(false, true, fault: "patch")),
                (Path.Combine(folder, "zg.sav"), Container(false, false, fault: "badSuffix")),
                (Path.Combine(folder, "zh.sav"), Container(false, true, fault: "longBuild")),
                (Path.Combine(folder, "zi.sav"), Container(false, false, fault: "wrongBuildRef")),
                (Path.Combine(folder, "zj.savCareer"), Container(true, true, fault: "arrayId")),
                (Path.Combine(folder, "zk.savCareer"), Container(true, false, fault: "capacity")),
                (Path.Combine(folder, "zl.savCareer"), Container(true, true, fault: "oversize")),
                (Path.Combine(folder, "zm.savCareer"), Container(true, false, fault: "element")),
                (Path.Combine(folder, "zn.savCareer"), Container(true, true, fault: "record")),
                (Path.Combine(folder, "zo.savCareer"), Container(true, false, fault: "badTitle")),
                (Path.Combine(folder, "zp.savCareer"), Container(true, true, fault: "collision")),
                (Path.Combine(folder, "zq.savCareer"), Container(true, false, fault: "classId")),
                (Path.Combine(folder, "zr.savCareer"), Container(true, true, fault: "queueOrder")),
                (Path.Combine(folder, "zs.savCareer"), Container(true, false, fault: "tacticCount")),
                (Path.Combine(folder, "zt.savCareer"), Container(true, true, fault: "arrayAlias")),
                (Path.Combine(folder, "zu.savCareer"), Container(true, false, fault: "abilityType")),
                (Path.Combine(folder, "zv.savCareer"), Container(true, true, fault: "abilityValue")),
                (Path.Combine(folder, "zw1.sav"), Container(false, false, fault: "balance")),
                (Path.Combine(folder, "zw2.sav"), Container(false, true, fault: "budget")),
                (Path.Combine(folder, "zw3.sav"), Container(false, false, fault: "financeId")),
                (Path.Combine(folder, "zw4.sav"), Container(false, true, fault: "financeType")),
                (Path.Combine(folder, "zw5.sav"), Container(false, false, fault: "financeAlias")),
                (Path.Combine(folder, "zw6.sav"), Container(false, true, fault: "status")),
                (Path.Combine(folder, "zw7.sav"), Container(false, false, fault: "room")),
                (Path.Combine(folder, "zw8.sav"), Container(false, true, fault: "days")),
                (Path.Combine(folder, "zx1.savCareer"), Container(true, true, fault: "practiceCount")),
                (Path.Combine(folder, "zx2.savCareer"), Container(true, false, fault: "rewardAlias")),
                (Path.Combine(folder, "zx3.savCareer"), Container(true, true, fault: "plansType")),
                (Path.Combine(folder, "zx4.savCareer"), Container(true, false, fault: "rewardStorage")),
                (Path.Combine(folder, "zx5.savCareer"), Container(true, true, fault: "planStorage")),
                (Path.Combine(folder, "zy0.sav"), Container(false, true, fault: "negativeHash")),
                (Path.Combine(folder, "zy1.savCareer"), Container(true, true, fault: "pairAlias")),
                (Path.Combine(folder, "zy2.sav"), Container(false, true, fault: "comparerFields")),
                (Path.Combine(folder, "zy3.savCareer"), Container(true, true, fault: "pairRank")),
                (Path.Combine(folder, "zy4.sav"), Container(false, true, fault: "pairCount")),
                (Path.Combine(folder, "zy5.savCareer"), Container(true, true, fault: "pairType")),
                (Path.Combine(folder, "zy6.sav"), Container(false, true, fault: "keyType")),
                (Path.Combine(folder, "zy7.savCareer"), Container(true, true, fault: "pairTarget")),
                (Path.Combine(folder, "zy8.sav"), Container(false, true, fault: "pairMetadata")),
                (Path.Combine(folder, "zy9.savCareer"), Container(true, true, fault: "duplicateKey")),
                (Path.Combine(folder, "zz1.savCareer"), Container(true, false, fault: "comparerAlias")),
                (Path.Combine(folder, "zz2.sav"), Container(false, false, fault: "invalidValue")),
                (Path.Combine(folder, "zz3.savCareer"), Container(true, true, fault: "valueType")),
                (Path.Combine(folder, "zz4.sav"), Container(false, true, fault: "valueType")),
                (Path.Combine(folder, "zz5.savCareer"), Container(true, false, fault: "valueLibrary")),
                (Path.Combine(folder, "zz6.savCareer"), Container(true, true, fault: "tableAlias")),
                (Path.Combine(folder, "zz7.savCareer"), Container(true, false, fault: "arrayCollision")),
                (Path.Combine(folder, "zz8.savCareer"), Container(true, true, fault: "wrongComparer")),
                (Path.Combine(folder, "zz9.savCareer"), Container(true, false, fault: "bagValue")),
                (Path.Combine(folder, "zzz1.savCareer"), Container(true, true, fault: "crossTable")),
                (Path.Combine(folder, "zzz2.savCareer"), Container(true, false, fault: "repeatAppointment")),
                (Path.Combine(folder, "zzz3.savCareer"), Container(true, true, fault: "npcAlias")),
                (Path.Combine(folder, "zzz4.savCareer"), Container(true, false, fault: "npcQueue")),
                (Path.Combine(folder, "zzz5.savCareer"), Container(true, true, fault: "npcClass")),
                (Path.Combine(folder, "zzz6.savCareer"), Container(true, false, fault: "roleType")),
                (Path.Combine(folder, "zzz7.savCareer"), Container(true, true, fault: "npcKey")),
                (Path.Combine(folder, "zzz8.savCareer"), Container(true, false, fault: "npcLayout")),
                (Path.Combine(folder, "zzz9.savCareer"), Container(true, true, fault: "npcLast")),
                (Path.Combine(folder, "zzzz1.savCareer"), Container(true, false, fault: "coachType")),
                (Path.Combine(folder, "zzzz2.savCareer"), Container(true, true, fault: "noticeAlias")),
                (Path.Combine(folder, "zzzz3.savCareer"), Container(true, false, fault: "noticeCapacity")),
                (Path.Combine(folder, "zzzz4.savCareer"), Container(true, true, fault: "noticeType")),
                (Path.Combine(folder, "zzzz5.savCareer"), Container(true, false, fault: "noticeTarget")),
                (Path.Combine(folder, "zzzz6.savCareer"), Container(true, true, fault: "noticePadding")),
                (Path.Combine(folder, "zzzz7.savCareer"), Container(true, false, fault: "noticeZero")),
                (Path.Combine(folder, "zzzz8.sav"), Container(false, true, fault: "sponsorType")),
                (Path.Combine(folder, "zzzz9.sav"), Container(false, false, fault: "managerAlias")),
                (Path.Combine(folder, "zzzzz1.sav"), Container(false, true, fault: "managerQueue")),
                (Path.Combine(folder, "zzzzz2.sav"), Container(false, false, fault: "managerClass")),
                (Path.Combine(folder, "zzzzz3.sav"), Container(false, true, fault: "contractDate")),
                (Path.Combine(folder, "zzzzz4.sav"), Container(false, false, fault: "recoveryType")),
                (Path.Combine(folder, "zzzzz5.sav"), Container(false, true, fault: "poolType")),
                (Path.Combine(folder, "zzzzz6.savCareer"), Container(true, false, fault: "gamerExp")),
                (Path.Combine(folder, "zzzzz7.savCareer"), Container(true, true, fault: "fansType")),
                (Path.Combine(folder, "zzzzz8.savCareer"), Container(true, false, fault: "spiritLimit")),
                (Path.Combine(folder, "zzzzz9.savCareer"), Container(true, true, fault: "spiritValue")),
                (Path.Combine(folder, "zzzzzz1.savCareer"), Container(true, false, fault: "stressLimit")),
                (Path.Combine(folder, "zzzzzz2.savCareer"), Container(true, true, fault: "stressValue")),
                (Path.Combine(folder, "zzzzzz3.savCareer"), Container(true, true, fault: "relationType")),
                (Path.Combine(folder, "zzzzzz4.savCareer"), Container(true, false, fault: "relationAlias")),
                (Path.Combine(folder, "zzzzzz5.savCareer"), Container(true, true, fault: "relationCode")),
                (Path.Combine(folder, "zzzzzz6.savCareer"), Container(true, false, fault: "relationValue")),
                (Path.Combine(folder, "zzzzzz7.savCareer"), Container(true, true, fault: "relationKey")),
                (Path.Combine(folder, "zzzzzz8.savCareer"), Container(true, false, fault: "skillAlias")),
                (Path.Combine(folder, "zzzzzz9.savCareer"), Container(true, true, fault: "skillType")),
                (Path.Combine(folder, "zzzzzzz1.savCareer"), Container(true, false, fault: "skillEnum")),
                (Path.Combine(folder, "zzzzzzz2.savCareer"), Container(true, true, fault: "skillLayout")),
                (Path.Combine(folder, "zzzzzzz3.savCareer"), Container(true, false, fault: "traitLayout")),
                (Path.Combine(folder, "zzzzzzz4.savCareer"), Container(true, true, fault: "skillListAlias")),
                (Path.Combine(folder, "zzzzzzz5.savCareer"), Container(true, false, fault: "questionCode")),
                (Path.Combine(folder, "zzzzzzz6.sav"), Container(false, true, fault: "historyType")),
                (Path.Combine(folder, "zzzzzzz7.sav"), Container(false, false, fault: "historySize")),
                (Path.Combine(folder, "zzzzzzz8.sav"), Container(false, true, fault: "historyTarget")),
                (Path.Combine(folder, "zzzzzzz9.sav"), Container(false, false, fault: "cupChoice")),
                (Path.Combine(folder, "zzzzzzzz1.sav"), Container(false, true, fault: "seasonValue")),
                (Path.Combine(folder, "zzzzzzzz2.sav"), Container(false, false, fault: "roomCode")),
                (Path.Combine(folder, "zzzzzzzz3.sav"), Container(false, true, fault: "roomAlias")),
                (Path.Combine(folder, "zzzzzzzz4.savCareer"), Container(true, false, fault: "storeAlias")),
                (Path.Combine(folder, "zzzzzzzz5.savCareer"), Container(true, true, fault: "storeType")),
                (Path.Combine(folder, "zzzzzzzz6.savCareer"), Container(true, false, fault: "knowledgeCode")),
                (Path.Combine(folder, "zzzzzzzz7.savCareer"), Container(true, true, fault: "knowledgeKey")),
                (Path.Combine(folder, "zzzzzzzz8.savCareer"), Container(true, false, fault: "knowledgeControl")),
                (Path.Combine(folder, "zzzzzzzz9.savCareer"), Container(true, true, fault: "talentAlias")),
                (Path.Combine(folder, "zzzzzzzzz1.savCareer"), Container(true, false, fault: "goalAlias")),
                (Path.Combine(folder, "zzzzzzzzz2.savCareer"), Container(true, true, fault: "stockKey")),
                (Path.Combine(folder, "zzzzzzzzz3.savCareer"), Container(true, false, fault: "stockComparer")),
                (Path.Combine(folder, "zzzzzzzzz4.savCareer"), Container(true, true, fault: "stockArray")),
                (Path.Combine(folder, "zzzzzzzzz5.savCareer"), Container(true, false, fault: "postKind")),
                (Path.Combine(folder, "zzzzzzzzz6.savCareer"), Container(true, true, fault: "postLayout")),
                (Path.Combine(folder, "zzzzzzzzz7.savCareer"), Container(true, false, fault: "postMetric")),
                (Path.Combine(folder, "zzzzzzzzz8.savCareer"), Container(true, true, fault: "relationInstance")),
                (Path.Combine(folder, "zzzzzzzzzz1.sav"), Container(false, true, fault: "clubQueue")),
                (Path.Combine(folder, "zzzzzzzzzz2.sav"), Container(false, false, fault: "clubData")),
                (Path.Combine(folder, "zzzzzzzzzz3.sav"), Container(false, true, fault: "clubFunds")),
                (Path.Combine(folder, "zzzzzzzzzz4.sav"), Container(false, false, fault: "clubLayout")),
                (Path.Combine(folder, "zzzzzzzzzz5.sav"), Container(false, true, fault: "seasonClass")),
                (Path.Combine(folder, "zzzzzzzzzz6.sav"), Container(false, false, fault: "dayIndex")),
                (Path.Combine(folder, "zzzzzzzzzz7.sav"), Container(false, true, fault: "capitalType")),
                (Path.Combine(folder, "zzzzzzzzzz8.sav"), Container(false, false, fault: "capitalShort")),
                (Path.Combine(folder, "zzzzzzzzzzz1.sav"), Container(false, false, fault: "teamElement")),
                (Path.Combine(folder, "zzzzzzzzzzz2.sav"), Container(false, true, fault: "clubKey")),
                (Path.Combine(folder, "zzzzzzzzzzz3.sav"), Container(false, false, fault: "clubLevel")),
                (Path.Combine(folder, "zzzzzzzzzzz4.sav"), Container(false, true, fault: "clubProgress")),
                (Path.Combine(folder, "zzzzzzzzzzz5.sav"), Container(false, false, fault: "clubName")),
                (Path.Combine(folder, "zzzzzzzzzzz6.sav"), Container(false, true, fault: "clubNation")),
                (Path.Combine(folder, "zzzzzzzzzzz7.sav"), Container(false, false, fault: "clubRegion")),
                (Path.Combine(folder, "zzzzzzzzzzz8.sav"), Container(false, true, fault: "teamSize")),
                (Path.Combine(folder, "zzzzzzzzzzz9.sav"), Container(false, false, fault: "teamArray")),
                (Path.Combine(folder, "zzzzzzzzzzzz1.sav"), Container(false, true, fault: "catalogAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzz2.sav"), Container(false, false, fault: "catalogScore")),
                (Path.Combine(folder, "zzzzzzzzzzzz3.sav"), Container(false, true, fault: "catalogStaff")),
                (Path.Combine(folder, "zzzzzzzzzzzz4.sav"), Container(false, false, fault: "catalogTarget")),
                (Path.Combine(folder, "zzzzzzzzzzzzz1.sav"), Container(false, false, fault: "catalogCompetition")),
                (Path.Combine(folder, "zzzzzzzzzzzzz2.sav"), Container(false, true, fault: "catalogTeamType")),
                (Path.Combine(folder, "zzzzzzzzzzzzz3.sav"), Container(false, false, fault: "catalogEmotion")),
                (Path.Combine(folder, "zzzzzzzzzzzzz4.sav"), Container(false, true, fault: "catalogRetire")),
                (Path.Combine(folder, "zzzzzzzzzzzzz5.sav"), Container(false, false, fault: "catalogTeamId")),
                (Path.Combine(folder, "zzzzzzzzzzzzz6.sav"), Container(false, true, fault: "catalogListAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzz7.sav"), Container(false, false, fault: "catalogArrayAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzz8.sav"), Container(false, true, fault: "catalogArrayType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz00.sav"), Container(false, true, fault: "catalogRelationType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz01.sav"), Container(false, false, fault: "catalogRelationAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz02.sav"), Container(false, true, fault: "catalogRelationValue")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz03.sav"), Container(false, false, fault: "catalogRelationGroup")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz04.sav"), Container(false, true, fault: "catalogProfileType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz05.sav"), Container(false, false, fault: "catalogProfileAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz06.sav"), Container(false, true, fault: "catalogProfileId")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz07.sav"), Container(false, false, fault: "catalogProfileFans")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz08.sav"), Container(false, true, fault: "catalogProfilePotential")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz09.sav"), Container(false, false, fault: "catalogStaffId")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz10.sav"), Container(false, true, fault: "catalogStaffSalary")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz11.sav"), Container(false, false, fault: "catalogStaffAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz12.sav"), Container(false, true, fault: "catalogGroupRange")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz13.sav"), Container(false, false, fault: "catalogStaffManager")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz14.sav"), Container(false, true, fault: "catalogAnalystType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz15.sav"), Container(false, false, fault: "catalogCoachSlots")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz16.sav"), Container(false, true, fault: "catalogCoachAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz17.sav"), Container(false, false, fault: "catalogGroupsAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz18.sav"), Container(false, true, fault: "catalogAbilityLength")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz19.sav"), Container(false, false, fault: "catalogAbilityType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz20.sav"), Container(false, true, fault: "catalogGroupSize")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz21.sav"), Container(false, false, fault: "catalogClubCupAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz22.sav"), Container(false, true, fault: "catalogPositionType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz23.sav"), Container(false, false, fault: "catalogPositionCount")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz24.sav"), Container(false, true, fault: "catalogPositionRun")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz25.sav"), Container(false, false, fault: "catalogPositionRef")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz26.sav"), Container(false, true, fault: "catalogPositionControl")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz27.sav"), Container(false, false, fault: "catalogStyleAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz28.sav"), Container(false, true, fault: "catalogStyleType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz29.sav"), Container(false, false, fault: "catalogLineupType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz30.sav"), Container(false, true, fault: "catalogLineupAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz31.sav"), Container(false, false, fault: "catalogLineupCode")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz32.sav"), Container(false, true, fault: "catalogLineupCapacity")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz33.sav"), Container(false, false, fault: "catalogBenchType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz34.sav"), Container(false, false, fault: "catalogBenchListAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz35.sav"), Container(false, false, fault: "catalogBenchItems")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz36.sav"), Container(false, false, fault: "catalogBenchAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz37.sav"), Container(false, false, fault: "catalogBenchSize")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz38.sav"), Container(false, false, fault: "catalogBenchShape")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz39.sav"), Container(false, false, fault: "catalogBenchRank")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz40.sav"), Container(false, false, fault: "catalogBenchCapacity")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz41.sav"), Container(false, false, fault: "catalogBenchElement")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz42.sav"), Container(false, false, fault: "catalogBenchCode")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz43.sav"), Container(false, false, fault: "catalogBenchReuse")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz44.sav"), Container(false, false, fault: "catalogBenchRepeat")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz45.sav"), Container(false, false, fault: "catalogBenchPadding")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz46.sav"), Container(false, false, fault: "catalogBenchOrder")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz47.sav"), Container(false, true, fault: "catalogTacticType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz48.sav"), Container(false, false, fault: "catalogTacticListAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz49.sav"), Container(false, true, fault: "catalogTacticItems")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz50.sav"), Container(false, false, fault: "catalogTacticAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz51.sav"), Container(false, true, fault: "catalogTacticSize")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz52.sav"), Container(false, false, fault: "catalogTacticArray")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz53.sav"), Container(false, true, fault: "catalogTacticCapacity")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz54.sav"), Container(false, false, fault: "catalogTacticId")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz55.sav"), Container(false, true, fault: "catalogTacticControl")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz56.sav"), Container(false, false, fault: "catalogTacticLength")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz57.sav"), Container(false, true, fault: "catalogTacticRef")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz58.sav"), Container(false, false, fault: "catalogTacticSpare")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz59.sav"), Container(false, true, fault: "catalogTacticPadding")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz60.sav"), Container(false, false, fault: "catalogBenchRowRecord")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz61.sav"), Container(false, true, fault: "catalogBenchRowCode")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz62.sav"), Container(false, false, fault: "catalogBenchRowLength")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz63.sav"), Container(false, true, fault: "catalogMapType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz64.sav"), Container(false, false, fault: "catalogMapAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz65.sav"), Container(false, true, fault: "catalogMentalType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz66.sav"), Container(false, false, fault: "catalogMentalAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz67.sav"), Container(false, true, fault: "catalogMentalRun")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz68.sav"), Container(false, false, fault: "catalogMentalCode")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz69.sav"), Container(false, true, fault: "catalogMapItems")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz70.sav"), Container(false, false, fault: "catalogMapSize")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz71.sav"), Container(false, true, fault: "catalogPowerAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz72.sav"), Container(false, false, fault: "catalogMapCapacity")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz73.sav"), Container(false, true, fault: "catalogMapReuse")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz74.sav"), Container(false, false, fault: "catalogPowerElement")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz75.sav"), Container(false, true, fault: "catalogPowerPadding")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz76.sav"), Container(false, false, fault: "catalogMapMetadata")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz77.sav"), Container(false, true, fault: "catalogPowerValue")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz78.sav"), Container(false, false, fault: "catalogPowerCost")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz79.sav"), Container(false, true, fault: "catalogPowerCurrent")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz80.sav"), Container(false, false, fault: "catalogPlanType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz81.sav"), Container(false, true, fault: "catalogFlagType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz82.sav"), Container(false, false, fault: "catalogStatsReuse")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz83.sav"), Container(false, true, fault: "catalogPlanAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz84.sav"), Container(false, false, fault: "catalogPlanId")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz85.sav"), Container(false, true, fault: "catalogStatsSize")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz86.sav"), Container(false, false, fault: "catalogFlagItems")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz87.sav"), Container(false, true, fault: "catalogFlagAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz88.sav"), Container(false, false, fault: "catalogFlagSize")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz89.sav"), Container(false, true, fault: "catalogFlagRecord")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz90.sav"), Container(false, false, fault: "catalogFlagCapacity")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz91.sav"), Container(false, true, fault: "catalogFlagCode")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz92.sav"), Container(false, false, fault: "catalogFlagValue")),
                (Path.Combine(folder, "zzzzzzzzzzzzzz93.sav"), Container(false, false, fault: "catalogBenchSharedPayload")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz00.sav"), Container(false, true, fault: "catalogGroupType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz01.sav"), Container(false, false, fault: "catalogGroupAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz02.sav"), Container(false, true, fault: "catalogGroupCount")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz03.sav"), Container(false, false, fault: "catalogGroupIndex")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz04.sav"), Container(false, true, fault: "catalogActionType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz05.sav"), Container(false, false, fault: "catalogGroupMetadata")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz06.sav"), Container(false, true, fault: "catalogActionAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz07.sav"), Container(false, false, fault: "catalogActionShared")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz08.sav"), Container(false, true, fault: "catalogActionCycle")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz09.sav"), Container(false, false, fault: "catalogActionPadding")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz10.sav"), Container(false, true, fault: "catalogEmptyCapacity")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz11.sav"), Container(false, false, fault: "catalogWaitType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz12.sav"), Container(false, true, fault: "catalogActionEnum")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz13.sav"), Container(false, false, fault: "catalogParamsType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz14.sav"), Container(false, true, fault: "catalogParamItems")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz15.sav"), Container(false, false, fault: "catalogParamAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz16.sav"), Container(false, true, fault: "catalogParamSize")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz17.sav"), Container(false, false, fault: "catalogParamCapacity")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz18.sav"), Container(false, true, fault: "catalogParamCode")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz19.sav"), Container(false, false, fault: "catalogParamValue")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz20.sav"), Container(false, true, fault: "catalogStarType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz21.sav"), Container(false, false, fault: "catalogStarAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz22.sav"), Container(false, true, fault: "catalogStarComparer")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz23.sav"), Container(false, false, fault: "catalogStarSize")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz24.sav"), Container(false, true, fault: "catalogStarLayout")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz25.sav"), Container(false, false, fault: "catalogStarValue")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz26.sav"), Container(false, true, fault: "catalogStarEnum")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz27.sav"), Container(false, false, fault: "catalogRoleType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz28.sav"), Container(false, true, fault: "catalogFpsPlanType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz29.sav"), Container(false, false, fault: "catalogRoleAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz30.sav"), Container(false, true, fault: "catalogRoleEntry")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz31.sav"), Container(false, false, fault: "catalogFpsPlanAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz32.sav"), Container(false, true, fault: "catalogRoleCode")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz33.sav"), Container(false, false, fault: "catalogRoleKey")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz34.sav"), Container(false, true, fault: "catalogIndexType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz35.sav"), Container(false, false, fault: "catalogSlotList")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz36.sav"), Container(false, true, fault: "catalogFpsPlanKey")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz37.sav"), Container(false, false, fault: "catalogFpsExperience")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz38.sav"), Container(false, true, fault: "catalogRoleLength")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz39.sav"), Container(false, false, fault: "catalogIndexSize")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz40.sav"), Container(false, true, fault: "catalogSlotSize")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz41.sav"), Container(false, false, fault: "catalogSlotAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz42.sav"), Container(false, true, fault: "catalogSlotCode")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz43.sav"), Container(false, false, fault: "catalogSlotMetadata")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz44.sav"), Container(false, true, fault: "catalogSlotIndex")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz45.sav"), Container(false, false, fault: "catalogSlotDuplicate")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz46.sav"), Container(false, true, fault: "catalogActionKind")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz47.sav"), Container(false, false, fault: "catalogMissingTarget")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz48.sav"), Container(false, true, fault: "catalogShortTarget")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz49.sav"), Container(false, false, fault: "catalogDraftType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz50.sav"), Container(false, true, fault: "catalogDraftAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz51.sav"), Container(false, false, fault: "catalogDraftOrder")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz52.sav"), Container(false, true, fault: "catalogOpponentCapacity")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz53.sav"), Container(false, true, fault: "catalogAgingType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz54.sav"), Container(false, false, fault: "catalogAgingAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz55.sav"), Container(false, true, fault: "catalogStatAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz56.sav"), Container(false, false, fault: "catalogBaseValue")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz57.sav"), Container(false, true, fault: "catalogAgingValue")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz58.sav"), Container(false, false, fault: "catalogStatValue")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz59.sav"), Container(false, true, fault: "catalogStaffValue")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz60.sav"), Container(false, false, fault: "catalogAppearanceType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz61.sav"), Container(false, true, fault: "catalogAppearanceAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz62.sav"), Container(false, false, fault: "catalogAppearanceLength")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz63.sav"), Container(false, true, fault: "catalogSkillType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz64.sav"), Container(false, false, fault: "catalogSkillAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz65.sav"), Container(false, true, fault: "catalogFunctionAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz66.sav"), Container(false, false, fault: "catalogFunctionCode")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz67.sav"), Container(false, true, fault: "catalogClaimLength")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz68.sav"), Container(false, false, fault: "catalogTraitType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz69.sav"), Container(false, true, fault: "catalogMemberClaimAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz70.sav"), Container(false, false, fault: "catalogPotentialAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz71.sav"), Container(false, true, fault: "catalogUpgradeLength")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz72.sav"), Container(false, false, fault: "catalogPotentialCode")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz73.sav"), Container(false, true, fault: "catalogCommunicationType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz74.sav"), Container(false, false, fault: "catalogCommunicationAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz75.sav"), Container(false, true, fault: "catalogCommunicationValue")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz76.sav"), Container(false, false, fault: "catalogCommunicationLength")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz77.sav"), Container(false, true, fault: "catalogCountType")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz78.sav"), Container(false, false, fault: "catalogFixedAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz79.sav"), Container(false, true, fault: "catalogRandomAlias")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz80.sav"), Container(false, false, fault: "catalogRandomLength")),
                (Path.Combine(folder, "zzzzzzzzzzzzzzz81.sav"), Container(false, true, fault: "catalogFixedCode"))
            };
            foreach (var sample in samples)
                File.WriteAllBytes(sample.Path, sample.Data);
            File.WriteAllBytes(Path.Combine(directory, "ignored.sav"), samples[0].Data);
            File.WriteAllBytes(Path.Combine(folder, "ignored.json"), samples[0].Data);
            var type = typeof(LegacyOpeningLeague).Assembly.GetType("ESportsClub.Club.LegacyOriginalSavePreview", true);
            object Read(int index) => type.GetMethod("Read", System.Reflection.BindingFlags.Static |
                System.Reflection.BindingFlags.NonPublic).Invoke(null, new object[] { samples[index].Path });
            Require(!(bool)ReadRegionalCup(Read(4), "HasManagerFinance"), "A missing finance block must not imply zero budgets.");
            Require(((long[])ReadRegionalCup(Read(1), "DirectoryIds")).SequenceEqual(new long[] { 23, uint.MaxValue }),
                "Career NPC keys must retain unsigned values and serialization order.");
            var directories = Read(11);
            Require((int)ReadRegionalCup(directories, "PlayerClubReference") == 32 &&
                (long)ReadRegionalCup(directories, "PlayerCommunicationMoney") == 6000000000L &&
                (long)ReadRegionalCup(directories, "PlayerCommunicationLimit") == 7000000000L &&
                ((float[])ReadRegionalCup(directories, "PlayerCommunicationExperienceLimits")).SequenceEqual(new[] { 20f, 12.5f }) &&
                ((int[])ReadRegionalCup(directories, "PlayerCommunicationSkillLimits")).SequenceEqual(new[] { 7, 0, 7 }) &&
                (int)ReadRegionalCup(directories, "CurrentTeamId") == 103 &&
                ((int[])ReadRegionalCup(directories, "CurrentTeamRoster")).SequenceEqual(new[] { 501, -3 }) &&
                (int)ReadRegionalCup(directories, "MatchedRosterCount") == 1,
                "Use the current team index and active directory only, without spare capacity or retired IDs.");
            Require(((int[])ReadRegionalCup(directories, "HeroBans")).SequenceEqual(new[] { 18, 4 }) &&
                ((int[])ReadRegionalCup(directories, "CoachIds")).SequenceEqual(new[] { 401 }) &&
                ((int[])ReadRegionalCup(directories, "AnalystIds")).Length == 0 &&
                ((int[])ReadRegionalCup(directories, "JoinedCupIds")).SequenceEqual(new[] { 902 }) &&
                ((int[])ReadRegionalCup(directories, "CooperativeGroups")).SequenceEqual(new[] { 0, 1 }) &&
                ((int[])ReadRegionalCup(directories, "OpposingGroups")).SequenceEqual(new[] { -1 }),
                "Match manager list owners by reference and ignore spare capacity in each backing store.");
            Require(!(bool)ReadRegionalCup(directories, "ManagerQueueIncomplete") &&
                ((int[])ReadRegionalCup(directories, "CurrentLineup")).SequenceEqual(new[] { 501, -3 }) &&
                ((int[])ReadRegionalCup(directories, "CurrentInstructions")).SequenceEqual(new[] { 4, 1, 0 }) &&
                ((System.Collections.Generic.Dictionary<int, string[]>)ReadRegionalCup(directories, "MemberPositions"))[501]
                    .SequenceEqual(new string[] { "Top", null, null, "Jungle" }),
                "Read only this project's lineup and retain sparse position arrays exactly.");
            var fpsDirectory = Read(2);
            Require(((int[])ReadRegionalCup(fpsDirectory, "CurrentLineup")).SequenceEqual(new[] { 72, 91 }) &&
                ((int[])ReadRegionalCup(fpsDirectory, "CurrentInstructions")).SequenceEqual(new[] { 8, 7 }),
                "The same team can store both lineups. Select by the opening project, not record order.");
            Require(((string[])ReadRegionalCup(directories, "CurrentTeamTactics"))
                    .SequenceEqual(new string[] { "Plan A", "Plan A", null }) &&
                ((string[])ReadRegionalCup(fpsDirectory, "CurrentTeamTactics")).Length == 0,
                "Retain repeated string references and logical nulls, excluding spare list capacity.");
            Require(((int?[])ReadRegionalCup(directories, "CurrentMobaMentalities"))
                    .SequenceEqual(new int?[] { -2, null, null, -2 }) &&
                ReadRegionalCup(directories, "CurrentFpsMapIds") == null && ReadRegionalCup(directories, "CurrentFpsPowers") == null &&
                ReadRegionalCup(fpsDirectory, "CurrentMobaMentalities") == null &&
                ((int[])ReadRegionalCup(fpsDirectory, "CurrentFpsMapIds")).SequenceEqual(new[] { 30, 12 }) &&
                (((int, int, float, float, float)[])ReadRegionalCup(fpsDirectory, "CurrentFpsPowers")).Single() ==
                    (12, 7, 3.5f, 2.25f, 1.75f),
                "Preserve project settings, shared MOBA slots, FPS map order and power keys independently of list indices.");
            var draft = (int[][])ReadRegionalCup(directories, "CurrentMobaDraft");
            Require(draft.Length == 6 && draft[0].SequenceEqual(new[] { 7, 0, 7 }) && draft[1].Single() == 22 &&
                draft[2].Length == 0 && draft[3].SequenceEqual(new[] { -1, 16 }) && draft[4] == null &&
                draft[5].SequenceEqual(new[] { 30, 1 }) && ReadRegionalCup(fpsDirectory, "CurrentMobaDraft") == null,
                "Preserve team bans and all five lane slots independently of manager bans and the FPS lineup.");
            var positionSettings = (((int, int[])[])ReadRegionalCup(fpsDirectory, "CurrentFpsPositions")).Single();
            var lineupPlan = RegionalCupItems(ReadRegionalCup(fpsDirectory, "CurrentFpsPlans")).Single();
            var slotSettings = RegionalCupItems(ReadRegionalCup(lineupPlan, "Slots"));
            Require(ReadRegionalCup(directories, "CurrentFpsPlans") == null && ReadRegionalCup(directories, "CurrentFpsPositions") == null &&
                positionSettings.Item1 == 3 && positionSettings.Item2.SequenceEqual(new[] { 1, 2, 0, 1, 0, 2 }) &&
                (int)ReadRegionalCup(lineupPlan, "Id") == 71 && (string)ReadRegionalCup(lineupPlan, "Name") == "Split" &&
                (bool)ReadRegionalCup(lineupPlan, "Used") && (float)ReadRegionalCup(lineupPlan, "Experience") == 7.25f &&
                ((int[])ReadRegionalCup(lineupPlan, "PlayerIndices")).SequenceEqual(new[] { 4, 1 }) &&
                slotSettings.Select(slot => (int)ReadRegionalCup(slot, "Index")).SequenceEqual(new[] { 4, 3, 2, 1, 0 }) &&
                new[] { "Position", "Area", "Weapon", "Duty", "Mentality", "FireStyle", "PushStyle" }
                    .Select(field => (int)ReadRegionalCup(slotSettings[0], field)).SequenceEqual(new[] { 0, 1, 2, 1, 2, 0, 2 }),
                "FPS lineup preferences must retain the serialized player order, role settings and only active indices.");
            var mapPlans = RegionalCupItems(ReadRegionalCup(fpsDirectory, "CurrentFpsMaps"));
            Require(mapPlans.Length == 2 && mapPlans.All(map => (int)ReadRegionalCup(map, "TacticId") == 27) &&
                ((string[])ReadRegionalCup(mapPlans[0], "Statistics")).SequenceEqual(new[] { "2,5", "3", "7" }) &&
                ((bool[])ReadRegionalCup(mapPlans[0], "Settings")).SequenceEqual(new[] { true, false, true, true, false }) &&
                ReadRegionalCup(mapPlans[1], "Statistics") == null && ReadRegionalCup(mapPlans[1], "Settings") == null,
                "A shared tactic must not merge per-map counters, activate missing settings or consume spare flags.");
            var groups = RegionalCupItems(ReadRegionalCup(mapPlans[0], "Groups"));
            var route = RegionalCupItems(ReadRegionalCup(groups[0], "Actions"));
            var actionOrder = route[1];
            Require(route.Length == 2 && (int)ReadRegionalCup(route[0], "Kind") == 0 &&
                (((int, int)[])ReadRegionalCup(groups[0], "ExecutionPositions")).SequenceEqual(new[] { (19, 8), (19, 8) }),
                "A utility action must inherit its movement waypoint without overwriting the stored coordinates.");
            Require(groups.Select(group => (int)ReadRegionalCup(group, "PlayerIndex")).SequenceEqual(new[] { 4, 0, 1 }) &&
                groups.Skip(1).All(group => RegionalCupItems(ReadRegionalCup(group, "Actions")).Length == 0) &&
                ReferenceEquals(groups[0], RegionalCupItems(ReadRegionalCup(mapPlans[1], "Groups"))[0]) &&
                (int)ReadRegionalCup(actionOrder, "X") == 13 && (int)ReadRegionalCup(actionOrder, "Y") == 26 &&
                (int)ReadRegionalCup(actionOrder, "Wait") == 7 && (int)ReadRegionalCup(actionOrder, "Kind") == 2 &&
                ((float[])ReadRegionalCup(actionOrder, "Parameters")).SequenceEqual(new[] { 12.5f, -0.75f }),
                "FPS action groups must retain order, shared empty arrays, action parameters and logical sizes.");
            var picks = (int[][])ReadRegionalCup(directories, "CurrentBenchPicks");
            Require(picks is { Length: 3 } && picks[0].SequenceEqual(new[] { 7, -1, 501 }) && picks[1].Length == 0 &&
                picks[2].Length == 0 && ReferenceEquals(picks[1], picks[2]) &&
                ((int[][])ReadRegionalCup(fpsDirectory, "CurrentBenchPicks")).Length == 0,
                "Read queued bench rows in order, retaining empty rows but excluding spare capacity.");
            int[] Personnel(int key, string typeName, string field) =>
                (int[])InvokeRegionalCup(directories, "PersonnelValues", key, typeName, field);
            Require(Personnel(501, "EMTeamMember", "_appearanceTimes").SequenceEqual(new[] { 3, 0, 3, 14 }) &&
                Personnel(501, "TeamMemberData", "characteristic").SequenceEqual(new[] { 8, 1, 8 }) &&
                Personnel(501, "TeamMemberData", "teamClaim").Single() == 6 &&
                Personnel(501, "TeamMemberData", "upgradeClaim").Length == 0 &&
                Personnel(501, "TeamMemberData", "upgradePotential").SequenceEqual(new[] { 0, 12, -2 }) &&
                Personnel(401, "StaffData", "skillPool").SequenceEqual(new[] { 9, -1, 9 }) &&
                Personnel(401, "StaffData", "functionPool").Length == 0 &&
                Personnel(401, "StaffData", "teamClaim").SequenceEqual(new[] { 2, 4 }) &&
                Personnel(-3, "EMTeamMember", "_appearanceTimes") == null &&
                Personnel(501, "StaffData", "skillPool") == null,
                "Preserve original personnel arrays, including repeated values, empty pools and absent fields.");
            float[] Abilities(int key, string typeName, string field) =>
                (float[])InvokeRegionalCup(directories, "PersonnelAbility", key, typeName, field);
            Require(Abilities(501, "EMTeamMember", "abilityBase").SequenceEqual(new[] { 32.5f, 24f }) &&
                Abilities(501, "EMTeamMember", "abilityAging").SequenceEqual(new[] { -1.25f, 0.5f }) &&
                Abilities(501, "EMTeamMember", "abilityAgingLast").Length == 0 &&
                Abilities(501, "TeamMemberData", "ability").SequenceEqual(new[] { 12.5f, 14f }) &&
                Abilities(501, "TeamMemberData", "_ability").Single() == 17 &&
                Abilities(401, "StaffData", "ability").Single() == 25 &&
                Abilities(-3, "EMTeamMember", "abilityBase") == null && Abilities(501, "StaffData", "ability") == null,
                "Keep the source ability columns separate from aging, staff, retired profiles and absent fields.");
            var unlisted = Read(14);
            int[] Links(object sample, string field) => (int[])ReadRegionalCup(sample, field);
            foreach (var sample in new[] { directories, fpsDirectory })
                Require(Links(sample, "CurrentTeamCount").SequenceEqual(new[] { 5, 8 }) &&
                    Links(sample, "CurrentFixedMembers").Length == 0 &&
                    Links(sample, "CurrentRandomMembers").SequenceEqual(new[] { 13, 17, 13 }) &&
                    Links(sample, "CurrentTeamRoster").SequenceEqual(new[] { 501, -3 }),
                    "Never turn team generation parameters into the current roster.");
            Require(Links(directories, "RetiredRosterIds").SequenceEqual(new[] { -3 }) &&
                Links(directories, "UnlistedRosterIds").Length == 0 && Links(directories, "UnlistedCoachIds").Length == 0 &&
                Links(directories, "UnlistedAnalystIds").Length == 0 && Links(unlisted, "RetiredRosterIds").Length == 0 &&
                Links(unlisted, "UnlistedRosterIds").SequenceEqual(new[] { 502 }) &&
                Links(unlisted, "UnlistedCoachIds").SequenceEqual(new[] { 403 }) &&
                Links(unlisted, "UnlistedAnalystIds").SequenceEqual(new[] { 405 }),
                "Separate retired, unlisted and active personnel without counting spare capacity.");
            var opponent = Read(13);
            Require(!(bool)ReadRegionalCup(opponent, "ManagerQueueIncomplete") &&
                ((int[])ReadRegionalCup(opponent, "PlayerClubTeams")).SequenceEqual(new[] { 82, 104 }) &&
                (int)ReadRegionalCup(opponent, "CurrentTeamId") == 104 &&
                new[] { "CurrentTeamRoster", "CurrentTeamCount", "CurrentFixedMembers", "CurrentRandomMembers",
                    "RetiredRosterIds", "UnlistedRosterIds", "CurrentTeamTactics", "CurrentLineup", "CurrentInstructions",
                    "CurrentMobaDraft", "CurrentMobaMentalities", "CurrentBenchPicks" }
                    .All(field => ReadRegionalCup(opponent, field) == null),
                "Consume opponent lineups before club storage without displaying them as the missing home team.");
            string Stop(object copy) => ReadRegionalCup(copy, "QueueStopReason").ToString();
            Require(Stop(directories) == "None", "Complete directories must not report a queue stop.");
            foreach (int index in new[] { 15, 16, 17 })
            {
                var boundary = Read(index);
                Require(Stop(boundary) == "PrefixLimit" &&
                    (bool)ReadRegionalCup(boundary, "HasManagerFinance") == (index == 17) &&
                    ReadRegionalCup(boundary, "SponsorContractId") == null,
                    "At the prefix boundary show only complete finance records and no partial sponsor.");
            }
            var abilityPrefix = Read(19);
            var rosterPrefix = Read(20);
            var invitationPrefix = Read(21);
            Require(Stop(abilityPrefix) == "PrefixLimit" && ReadRegionalCup(abilityPrefix, "GamerAbilities") == null &&
                ((int[])ReadRegionalCup(abilityPrefix, "CharacterAbilities")).Length == 5 &&
                Stop(rosterPrefix) == "PrefixLimit" && ReadRegionalCup(rosterPrefix, "TeamMemberIds") == null &&
                ((float[])ReadRegionalCup(rosterPrefix, "GamerAbilities")).Length == 5 &&
                Stop(invitationPrefix) == "PrefixLimit" && ((uint[])ReadRegionalCup(invitationPrefix, "TeamMemberIds")).Length == 6 &&
                ReadRegionalCup(ReadRegionalCup(invitationPrefix, "PendingInvitations"), "Ids") == null,
                "Only complete career arrays before the boundary may be published.");
            var linked = Read(1);
            Require(Stop(Read(3)) == "UnsupportedRecord" && Stop(linked) == "MissingNotices" &&
                ReadRegionalCup(linked, "SocialFanChange") == null, "Distinguish an unknown container from missing post bodies.");
            var bounded = Read(18);
            Require(Stop(bounded) == "FieldLimit" && ReadRegionalCup(bounded, "TeamIds") == null &&
                (bool)ReadRegionalCup(bounded, "HasManagerFinance"),
                "A large roster must stop before allocating or publishing any team keys.");
            var affiliation = Read(24);
            var analystClub = Read(25);
            Require(Links(directories, "DifferentTeamIds").Length == 0 && Links(directories, "OtherClubCoachIds").Length == 0 &&
                Links(affiliation, "DifferentTeamIds").SequenceEqual(new[] { 501 }) &&
                Links(affiliation, "OtherClubCoachIds").SequenceEqual(new[] { 401 }) &&
                Links(affiliation, "UnlistedCoachIds").Length == 0 &&
                Links(analystClub, "OtherClubAnalystIds").SequenceEqual(new[] { 401 }) &&
                Links(analystClub, "OtherClubCoachIds").Length == 0 &&
                Links(analystClub, "UnlistedCoachIds").SequenceEqual(new[] { 403 }),
                "Distinguish a different current team or club from a historical team, retired player or missing key.");
            var stopped = Read(12);
            Require((bool)ReadRegionalCup(stopped, "ManagerQueueIncomplete") && Stop(stopped) == "UnsupportedRecord" &&
                ReadRegionalCup(stopped, "CurrentLineup") == null && ReadRegionalCup(stopped, "SeasonFinances") != null && ReadRegionalCup(stopped, "RecentSeasons") != null &&
                ReadRegionalCup(stopped, "PlayerClubTeams") == null && ReadRegionalCup(stopped, "CurrentTeamRoster") == null &&
                ReadRegionalCup(stopped, "CooperativeGroups") == null &&
                ((int[])ReadRegionalCup(stopped, "JoinedCupIds")).SequenceEqual(new[] { 902 }),
                "Retain complete season records but stop at the opaque list before either list store.");
            Require(((int?[])ReadRegionalCup(linked, "MemberReferences")).SequenceEqual(
                        new int?[] { 32, null, null, null, null, 33 }) &&
                    ((int?[])ReadRegionalCup(linked, "InvitationReferences")).SequenceEqual(new int?[] { null, null }),
                "Resolve by unsigned NPC key, never by object number, array index or the player sentinel.");
            var roles = RegionalCupItems(ReadRegionalCup(linked, "NpcRoles"));
            Require((uint)ReadRegionalCup(linked, "CoachId") == 23u && (int)ReadRegionalCup(linked, "CoachReference") == 32 &&
                (uint)ReadRegionalCup(linked, "PlayerRoleId") == 820u &&
                roles.Select(role => ((uint)ReadRegionalCup(role, "Id"), (uint)ReadRegionalCup(role, "RoleId"),
                    (int)ReadRegionalCup(role, "Level"))).SequenceEqual(new[] { (23u, 800u, 14), (uint.MaxValue, 801u, 7) }),
                "NPC identities, templates and levels must survive shared layout and enum metadata.");
            var appointmentValues = (System.Collections.Generic.KeyValuePair<long, int>[])ReadRegionalCup(linked, "Appointments");
            var itemCounts = (System.Collections.Generic.KeyValuePair<long, int>[])ReadRegionalCup(linked, "BagItems");
            Require(appointmentValues.Select(p => (p.Key, p.Value)).SequenceEqual(new[] { (23L, 3), ((long)uint.MaxValue, 0) }) &&
                itemCounts.Select(p => (p.Key, p.Value)).SequenceEqual(new[] { (101L, 3), (102L, 0) }),
                "Preserve appointment progress, inventory counts and zero values after the shared NPC comparer.");
            var blocked = ReadRegionalCup(Read(5), "PracticeTeams");
            Require((int)ReadRegionalCup(blocked, "Count") == 3 && ReadRegionalCup(blocked, "Ids") == null,
                "Do not follow a list reference past a queued dictionary comparer.");
            var partialManager = Read(7);
            Require(Stop(partialManager) == "UnsupportedRecord" && ReadRegionalCup(partialManager, "DirectoryIds") == null &&
                (bool)ReadRegionalCup(partialManager, "HasManagerFinance"),
                "An unknown comparer must stop at the directory without discarding earlier manager finance.");
            var emptyLists = Read(6);
            object Shop(object save) => RegionalCupItems(ReadRegionalCup(save, "Stores")).Single();
            var shop = Shop(Read(8));
            Require(ReadRegionalCup(Shop(linked), "Items") == null && (string)ReadRegionalCup(shop, "Key") == "cafe" &&
                ((System.Collections.Generic.KeyValuePair<long, int>[])ReadRegionalCup(shop, "Items"))
                    .Select(item => (item.Key, item.Value)).SequenceEqual(new[] { (301L, 3), (302L, 0) }),
                "Stop at queued posts, otherwise resolve store stock separately from the bag using its shared comparer.");
            Require((int)ReadRegionalCup(linked, "StoreCount") == 1 && ReadRegionalCup(emptyLists, "StoreCount") == null &&
                ((int[])ReadRegionalCup(linked, "AvailableLadderGoals")).SequenceEqual(new[] { 4000, 4500 }) &&
                ((int[])ReadRegionalCup(linked, "RewardedLadderGoals")).SequenceEqual(new[] { 3500 }) &&
                ((int[])ReadRegionalCup(linked, "ConsumedGoods")).SequenceEqual(new[] { 3 }),
                "A missing store is distinct from an empty one. Goal thresholds and consumed goods exclude spare slots.");
            var scores = (System.Collections.Generic.KeyValuePair<uint, float>[])ReadRegionalCup(linked, "Relations");
            var ranks = (System.Collections.Generic.KeyValuePair<long, int>[])ReadRegionalCup(linked, "RelationLevels");
            Require(scores.Select(p => (p.Key, p.Value)).SequenceEqual(new[] { (uint.MaxValue, 3.25f), (23u, 0f) }) &&
                ranks.Select(p => (p.Key, p.Value)).SequenceEqual(new[] { (23L, 3), ((long)uint.MaxValue, 0) }),
                "Relation scores and levels have independent key order and distinct numeric types.");
            object Group(object save, string name) => RegionalCupItems(ReadRegionalCup(save, name)).Single();
            var notices = Read(9);
            Require(ReadRegionalCup(linked, "SocialFanChange") == null &&
                (long)ReadRegionalCup(notices, "SocialFanChange") == 7 && (long)ReadRegionalCup(Read(10), "SocialFanChange") == 22 &&
                ((int[])ReadRegionalCup(Group(notices, "SpecificSkills"), "Levels")).SequenceEqual(new[] { 3, 0 }) &&
                ReadRegionalCup(Shop(notices), "Items") != null,
                "Consume notice objects in order and count repeated slots before reading the skill levels and inventory.");
            Require(ReadRegionalCup(Group(linked, "SpecificSkills"), "Levels") == null &&
                (int)ReadRegionalCup(Group(emptyLists, "CommonSkills"), "Character") == 4 &&
                ((int[])ReadRegionalCup(Group(emptyLists, "SpecificSkills"), "Levels")).SequenceEqual(new[] { 3, 0 }) &&
                ((int[])ReadRegionalCup(Group(emptyLists, "CommonSkills"), "Levels")).SequenceEqual(new[] { 5 }),
                "Do not cross queued posts or expose spare capacity. Reuse only matching skill and character layouts.");
            Require((int)ReadRegionalCup(linked, "SocialNoticeCount") == 2 &&
                (int)ReadRegionalCup(emptyLists, "SocialNoticeCount") == 0 &&
                RegionalCupItems(ReadRegionalCup(emptyLists, "NpcRoles")).Length == 2,
                "Null runs in spare notice capacity must not swallow the next activity array or NPC.");
            foreach (var name in new[] { "PendingInvitations", "RewardedTeams" })
                Require(((uint[])ReadRegionalCup(ReadRegionalCup(emptyLists, name), "Ids")).Length == 0,
                    "Two empty lists can share a zero-length array.");
            foreach (int index in new[] { 0, 2 })
            {
                var manager = Read(index);
                Require((int)ReadRegionalCup(manager, "PlayerClubReference") == 32 &&
                    ((long[])ReadRegionalCup(manager, "DirectoryIds")).SequenceEqual(new long[] { 314, -1 }),
                    "Manager club keys are signed and independent of dictionary capacity.");
                Require((int)ReadRegionalCup(manager, "SponsorContractId") == 910 &&
                    (int)ReadRegionalCup(manager, "SponsorContractLevel") == 3 &&
                    (DateTime)ReadRegionalCup(manager, "SponsorStart") == new DateTime(2017, 1, 1) &&
                    (DateTime)ReadRegionalCup(manager, "SponsorEnd") == new DateTime(2017, 12, 31) &&
                    (int)ReadRegionalCup(manager, "RecoveryLevel") == 4 && (int)ReadRegionalCup(manager, "TransferPoolLimit") == 96,
                    "Read post-finance managers in order, keeping deferred children behind the directory.");
                Require((bool)ReadRegionalCup(manager, "HasManagerFinance") &&
                    (long)ReadRegionalCup(manager, "SpentFunds") == 5100000000L &&
                    (long)ReadRegionalCup(manager, "SalaryBudget") == 250000L && (long)ReadRegionalCup(manager, "SalaryUsed") == 12500L &&
                    (long)ReadRegionalCup(manager, "TransferBudget") == 450000L && (long)ReadRegionalCup(manager, "TransferUsed") == 35000L &&
                    (int)ReadRegionalCup(manager, "Credit") == 81 && (int)ReadRegionalCup(manager, "CupPoints") == 123 &&
                    (int)ReadRegionalCup(manager, "FacilityLevel") == 3 && (int)ReadRegionalCup(manager, "ConstructionRoom") == 2 &&
                    (int)ReadRegionalCup(manager, "ConstructionDays") == 4, "Both projects must preserve budgets and facility progress.");
                Require((long)ReadRegionalCup(manager, "Funds") == 4000000000L &&
                    (int)ReadRegionalCup(manager, "PlayerClubId") == 314 &&
                    ((DateTime)ReadRegionalCup(manager, "BodyDay")).Hour == 12 &&
                    (int)ReadRegionalCup(manager, "TeamIndex") == 1 &&
                    (int)ReadRegionalCup(manager, "NationId") == (index == 0 ? 11 : 19) &&
                    (string)ReadRegionalCup(manager, "NationCode") == (index == 0 ? "CHN" : "GER") &&
                    (string)ReadRegionalCup(manager, "CurrentRegion") == (index == 0 ? "Shanghai" : "Berlin") &&
                    (string)ReadRegionalCup(manager, "GameVersion") == (index == 0 ? "1.2.3" : null) &&
                    (int)ReadRegionalCup(manager, "SaveType") == (index == 0 ? 2 : 1) && (bool)ReadRegionalCup(manager, "Tutorial") &&
                    (string)ReadRegionalCup(manager, "Project") == (index == 0 ? "MOBA" : "FPS") &&
                    (LegacyOpeningConfig.Finance)ReadRegionalCup(manager, "OpeningFinance") ==
                        (index == 0 ? LegacyOpeningConfig.Finance.Rich : LegacyOpeningConfig.Finance.Poor) &&
                    (int)ReadRegionalCup(manager, "LeagueOption") == 2 &&
                    (int)ReadRegionalCup(manager, "Followers") == 25360,
                    "Manager data must preserve long balances and reference the correct opening options.");
            }
            foreach (int index in new[] { 1, 3 })
            {
                var player = Read(index);
                var members = (uint[])ReadRegionalCup(player, "TeamMemberIds");
                uint[] ActivityIds(string name) => (uint[])ReadRegionalCup(ReadRegionalCup(player, name), "Ids");
                Require(index == 1 ? ActivityIds("PendingInvitations").SequenceEqual(new uint[] { 8, 2 }) &&
                    ActivityIds("PracticeTeams").SequenceEqual(new uint[] { 301, 304, 307 }) &&
                    ActivityIds("RewardedTeams").SequenceEqual(new uint[] { 304 }) &&
                    ActivityIds("TrainingPlans").SequenceEqual(new uint[] { 101, 105 }) :
                    ReadRegionalCup(player, "PracticeTeams") == null, "Activity lists preserve order and omit spare capacity.");
                if (index == 1)
                    Require(((int[])ReadRegionalCup(player, "TeamInstructions")).SequenceEqual(new[] { 0, 1, 2, 0, 1, 2, 0, 1, 2 }) &&
                        ((int[])ReadRegionalCup(player, "CharacterAbilities")).SequenceEqual(new[] { 1, 2, 3, 4, 5 }) &&
                        ((float[])ReadRegionalCup(player, "GamerAbilities")).SequenceEqual(new[] { 25.5f, 26.5f, 27.5f, 28.5f, 29.5f }),
                        "The original nine orders, traits and player abilities must retain their order and numeric types.");
                Require(index == 1 ? members != null && members.SequenceEqual(new uint[] { 23, 14, 0, 32, 27, uint.MaxValue })
                    : members == null, "Only read the active roster from the next queued array. Never scan past another object.");
                Require((int)ReadRegionalCup(player, "StoryDayIndex") == 17 &&
                    (string)ReadRegionalCup(player, "StoryTeamTitle") == "STRINGS.UI.CAREERUI.TEAM.TEAMTITLE0" &&
                    (string)ReadRegionalCup(player, "StoryTeam") == "Test Team" &&
                    (string)ReadRegionalCup(player, "StoryPosition") == "Support" &&
                    (int)ReadRegionalCup(player, "TeamMemberCount") == 6 &&
                    (uint)ReadRegionalCup(player, "SceneId") == 1u && (int)ReadRegionalCup(player, "DraftStep") == 0 &&
                    (float)ReadRegionalCup(player, "CharacterExperience") == 3.5f &&
                    (int)ReadRegionalCup(player, "ScheduleIndex") == 3 && (int)ReadRegionalCup(player, "EventIndex") == 8 &&
                    (long)ReadRegionalCup(player, "Funds") == 2500L && (int)ReadRegionalCup(player, "LadderScore") == 3812 &&
                    (float)ReadRegionalCup(player, "GamerExperience") == 42.25f && (int)ReadRegionalCup(player, "Fans") == 2050 &&
                    (float)ReadRegionalCup(player, "SpiritLimit") == 90f && (float)ReadRegionalCup(player, "Spirit") == 61.5f &&
                    (float)ReadRegionalCup(player, "StressLimit") == 100f && (float)ReadRegionalCup(player, "Stress") == 0f &&
                    (int)ReadRegionalCup(player, "Salary") == 1200 && (int)ReadRegionalCup(player, "SkillLimit") == 9 &&
                    (int)ReadRegionalCup(player, "CharacterPoints") == 6 && (int)ReadRegionalCup(player, "GamerPoints") == 4 &&
                    (int)ReadRegionalCup(player, "Stamina") == 57 && (int)ReadRegionalCup(player, "StaminaLimit") == 100 &&
                    (int)ReadRegionalCup(player, "SaveIndex") == 1 && (string)ReadRegionalCup(player, "TimeBlock") == "3" &&
                    (int)ReadRegionalCup(player, "Level") == 7, "Story summaries must match the player and schedule.");
            }
            return samples;
        }

        internal static IEnumerator ValidateCareerMenu()
        {
            var host = Object.FindFirstObjectByType<LegacyOpeningPreview>();
            string directory = Path.Combine(Path.GetTempPath(), "es2027-menu-validation-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            const string languageKey = "ESC2027.Language";
            bool hadLanguage = PlayerPrefs.HasKey(languageKey);
            int originalLanguage = PlayerPrefs.GetInt(languageKey);
            try
            {
                PlayerPrefs.SetInt(languageKey, 0);
                Button Button(string name) => host.GetComponentsInChildren<Button>().Single(button => button.name == name);
                void Click(string name)
                {
                    var button = Button(name);
                    Require(button.IsInteractable(), $"Career menu button {name} must be available.");
                    button.onClick.Invoke();
                }
                LegacyOpeningLeague CurrentLeague() => (LegacyOpeningLeague)ReadRegionalCup(host, "league");
                var original = CreateLeague();
                var checkpoint = InvokeRegionalCup(original, "CaptureCheckpoint", original.OpeningDate);
                string originalPath = Path.Combine(directory, "legacy-opening.json");
                string originalFile = JsonUtility.ToJson(checkpoint);
                File.WriteAllText(originalPath, originalFile);
                File.SetLastWriteTimeUtc(originalPath, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));

                string damaged = Path.Combine(directory, "legacy-opening.0123456789abcdef0123456789abcdef.json");
                File.WriteAllText(damaged, "invalid");
                string thirdPartyFile = Path.Combine(directory, "legacy-opening.notes.json");
                File.WriteAllText(thirdPartyFile, originalFile);
                var copies = CreateOriginalSaveCopies(directory);
                InvokeRegionalCup(host, "EnableCareerMenu", directory);
                Click("Open Career Slots");
                Require(!Button("Career Save Slot 0").IsInteractable() && Button("Career Save Slot 1").IsInteractable(),
                    "Only supported filenames enter the save list, and a damaged slot cannot be loaded.");
                void CheckCopy(int index, string expected)
                {
                    Click($"Career Save Slot {index}");
                    var preview = host.GetComponentsInChildren<Text>().Single(label => label.name == "Career Save Preview");
                    var details = preview.GetComponentInParent<ScrollRect>();
                    LayoutRebuilder.ForceRebuildLayoutImmediate(details.content);
                    Require(details.content == preview.rectTransform && !details.horizontal && details.vertical &&
                        Mathf.Abs(details.content.anchoredPosition.y) < .1f && !preview.resizeTextForBestFit &&
                        details.content.rect.height + 1 >= preview.preferredHeight &&
                        (index != 5 || !preview.text.Contains("Game attributes") && !preview.text.Contains("游戏属性")) &&
                        (index != 13 || !preview.text.Contains("Contract status code") && !preview.text.Contains("合同状态代码") &&
                            !preview.text.Contains("Negotiation response code") && !preview.text.Contains("谈判回复代码")) &&
                        (index != 6 || !preview.text.Contains("Salary budget") && !preview.text.Contains("工资预算")),
                        "Preview must start at the top, fit wrapped details and omit unavailable values.");
                    details.verticalNormalizedPosition = 0f;
                    Require(!preview.supportRichText && preview.text.Contains(expected) && preview.text.Contains("2017-04-08") &&
                        (index != 2 || !preview.text.Contains("STRINGS.CONFIG.") && preview.text.Contains("25360") &&
                            preview.text.Contains("2017-01-01") && preview.text.Contains("314")) &&
                        (index != 3 || preview.text.Contains(" 17") && preview.text.Contains("57/100") && preview.text.Contains("3812")) &&
                        !Button("Confirm Career Load").IsInteractable() && !Button("Delete Manager Save").IsInteractable() &&
                        CurrentLeague() == null, "An original copy must remain a read-only preview.");
                }
                CheckCopy(2, "Test <Club>");
                CheckCopy(2, "中国 · 上海    开档地区 中国 · 浙江");
                CheckCopy(4, "德国 · 柏林");
                CheckCopy(2, "中国区乙级联赛MOBA");
                CheckCopy(4, "欧洲乙级联赛FPS");
                CheckCopy(2, "自动存档");
                CheckCopy(2, "信用 81    杯赛积分 123");
                CheckCopy(2, "近期赛季记录数 1");
                CheckCopy(2, "财务赛季编号 2017");
                CheckCopy(2, "俱乐部交流资金 6000000000");
                CheckCopy(2, "俱乐部等级进度 45");
                CheckCopy(2, "本俱乐部队伍编号 82 / 103");
                CheckCopy(2, "赛事 902    起始年份 2016    起始日索引 28");
                CheckCopy(2, "财务记录 2017    赛季 901 / 3    期初资金 -5100000000");
                CheckCopy(4, "房间等级 1    4 = 2");
                CheckCopy(2, "赞助合同编号 910    等级 3    2017-01-01 – 2017-12-31");
                CheckCopy(4, "恢复等级 4");
                CheckCopy(4, "转会池上限 96");
                CheckCopy(3, "粉丝 2050");
                CheckCopy(3, "压力 0/100");
                CheckCopy(4, "基地等级 3    建设剩余天数 4");
                CheckCopy(3, "Test Story");
                CheckCopy(3, "社交动态条数 2");
                CheckCopy(3, "教练编号 23（已匹配）    玩家模板 820");
                CheckCopy(3, "角色模板    23 → 800 Lv.14 / 4294967295 → 801 Lv.7");
                CheckCopy(3, "邀约进度 2    23 = 3 / 4294967295 = 0");
                CheckCopy(3, "背包物品 2    101 = 3 / 102 = 0");
                CheckCopy(3, "关系值 2    4294967295 = 3.25 / 23 = 0");
                CheckCopy(3, "关系等级 2    23 = 3 / 4294967295 = 0");
                CheckCopy(3, "专属技巧组 1    法师 2（仅编号）");
                CheckCopy(8, "通用技巧组 1    坦克 4 = 5");
                CheckCopy(3, "已激活技巧效果 2    ID 50004 / 10001");
                CheckCopy(3, "比赛天赋 1    ID 30009");
                CheckCopy(3, "英雄理解 1    hero28 = 45");
                CheckCopy(3, "商店数 1");
                CheckCopy(3, "可用天梯目标分数 2    4000 / 4500");
                CheckCopy(3, "队员编号匹配 2/5    邀约编号匹配 0/2");
                CheckCopy(2, "本队编号已匹配");
                CheckCopy(3, "战队 Test Team");
                CheckCopy(3, "角色编号 2    ID 23 / 4294967295");
                CheckCopy(2, "俱乐部列表 2    ID 314 / -1");
                CheckCopy(3, "辅助    名单人数 6");
                CheckCopy(3, "成员编号 23 / 14 / 玩家 / 32 / 27 / 4294967295");
                CheckCopy(3, "游戏属性    25.5 / 26.5 / 27.5 / 28.5 / 29.5");
                CheckCopy(3, "战队指令编号    0 / 1 / 2 / 0 / 1 / 2 / 0 / 1 / 2");
                CheckCopy(3, "待处理邀约 2    ID 8 / 2");
                CheckCopy(3, "可练习队伍 3    ID 301 / 304 / 307");
                CheckCopy(5, "名单人数 6（仅人数）");
                CheckCopy(4, "初始财政 拮据");
                CheckCopy(5, "技巧上限 9");
                CheckCopy(6, "v1.2.3-rc.1+build.4");
                CheckCopy(7, "可练习队伍 3（仅数量）");
                CheckCopy(8, "已领奖队伍 0");
                CheckCopy(9, "工资预算");
                CheckCopy(10, "商店库存 cafe 2    301 = 3 / 302 = 0");
                CheckCopy(11, "动态粉丝净变化 +7");
                CheckCopy(12, "动态粉丝净变化 +22");
                CheckCopy(13, "联赛目录 1    ID 231");
                CheckCopy(13, "杯赛目录 1    ID 902");
                CheckCopy(13, "杯赛赞助积分 1    7 = 75");
                CheckCopy(13, "队伍目录 1    ID 103");
                CheckCopy(13, "选手目录 1    ID 501");
                CheckCopy(13, "退役选手目录 1    ID -3");
                CheckCopy(13, "职员目录 1    ID 401");
                CheckCopy(13, "当前队伍编号 103");
                CheckCopy(13, "当前队伍名单 2    ID 501 / -3    在役编号匹配 1/2");
                CheckCopy(4, "位置 突破手 / 指挥");
                CheckCopy(4, "阵容原始值 72 / 91");
                CheckCopy(4, "建队人数参数 5 / 8");
                CheckCopy(4, "建队固定成员编号 无");
                CheckCopy(4, "建队随机模板编号 13 / 17 / 13");
                CheckCopy(4, "战术原文 0");
                CheckCopy(4, "战术地图编号 30 / 12");
                CheckCopy(4, "分组 3 / 动作 2");
                CheckCopy(4, "阵容战术 1");
                CheckCopy(4, "位置设置 #3    1 / 2 / 0 / 1 / 0 / 2");
                CheckCopy(4, "位置编号 / 所需星级 4 / 3");
                CheckCopy(4, "地图战术强度 1");
                CheckCopy(4, "启用 / 手枪 / 经济 / 强起 / 全起 1 / 0 / 1 / 1 / 0");
                CheckCopy(4, "熟练度 / 胜场 / 使用次数 2,5 / 3 / 7");
                CheckCopy(13, "战术心态原始值 -2 / — / — / -2");
                CheckCopy(4, "替补选择组数 0");
                CheckCopy(13, "战术原文 3    Plan A / Plan A / —");
                CheckCopy(13, "替补选择组数 3");
                CheckCopy(13, "队伍禁用原始值 7 / 0 / 7");
                CheckCopy(13, "打野选择 无");
                CheckCopy(13, "中单选择 -1 / 16");
                CheckCopy(13, "#1 7 / -1 / 501");
                CheckCopy(13, "#2 无");
                CheckCopy(13, "位置 上单 / 打野    风格代码 Top");
                CheckCopy(13, "资料能力 12.5 / 14");
                CheckCopy(13, "上次年龄变化 无");
                CheckCopy(13, "职员能力 25");
                CheckCopy(14, "遇到暂不支持的经理记录");
                CheckCopy(13, "教练席位 2    分析师席位 3");
                CheckCopy(13, "合作组别 2    ID 0 / 1");
                CheckCopy(13, "禁用英雄编号 2    ID 18 / 4");
                CheckCopy(13, "选手资料 501    资料队伍 82    粉丝 12500    潜力 89");
                CheckCopy(13, "本俱乐部职员 401    资料工资 5100000000");
                CheckCopy(13, "特征代码 8 / 1 / 8");
                CheckCopy(13, "出场次数（原始值） 3 / 0 / 3 / 14");
                CheckCopy(13, "技能池 9 / -1 / 9");
                CheckCopy(13, "职能池 无");
                CheckCopy(14, "俱乐部关系值 -7    组别 1");
                CheckCopy(14, "职员目录 1    ID 401");
                CheckCopy(15, "当前队伍编号 104");
                CheckCopy(13, "名单中的退役编号 1    ID -3");
                CheckCopy(13, "当前队伍 103    玩家成员标记 1");
                CheckCopy(13, "退役标记 0    退役天数（原始值） 0");
                CheckCopy(16, "人员目录未匹配的名单编号 1    ID 502");
                CheckCopy(16, "职员目录未匹配的教练 1    ID 403");
                CheckCopy(16, "职员目录未匹配的分析师 1    ID 405");
                CheckCopy(17, "64 KiB 预览边界");
                CheckCopy(18, "部分经理记录未读完");
                CheckCopy(19, "工资预算");
                CheckCopy(20, "预览字段上限");
                CheckCopy(3, "社交动态正文不完整");
                CheckCopy(5, "暂不支持的生涯记录");
                CheckCopy(21, "部分生涯记录未读完");
                CheckCopy(22, "名单人数 6（仅人数）");
                CheckCopy(23, "成员编号 23 / 14 / 玩家");
                CheckCopy(24, "资料国籍 KOR    资料项目 MOBA");
                CheckCopy(13, "情绪代码 0");
                CheckCopy(24, "情绪代码 0    合同状态代码 2    谈判回复代码 0");
                CheckCopy(24, "退役天数（原始值） 0    谈判回复代码 1");
                CheckCopy(24, "资料国籍 GER    资料项目 FPS    职员类型代码 2");
                CheckCopy(25, "资料国籍 #99    资料项目 #-1");
                CheckCopy(24, "财务状态代码 1");
                CheckCopy(26, "当前队伍不符的在役选手 1    ID 501");
                CheckCopy(26, "资料俱乐部不符的教练 1    ID 401");
                CheckCopy(27, "资料俱乐部不符的分析师 1    ID 401");
                for (int index = 28; index < copies.Length + 2; index++)
                    Require(!Button($"Career Save Slot {index}").IsInteractable(),
                        "Malformed, renamed or unsupported original copies must not be selectable.");
                Click("Cancel Career Load");
                PlayerPrefs.SetInt(languageKey, 1);
                Click("Open Career Slots");
                CheckCopy(2, "Starting finances Rich");
                CheckCopy(3, "Salary 1200");
                CheckCopy(4, "Sponsor contract ID 910    Level 3");
                CheckCopy(2, "Recovery level 4");
                CheckCopy(2, "Transfer pool limit 96");
                CheckCopy(4, "Recent seasons 1");
                CheckCopy(4, "Finance season IDs 2017");
                CheckCopy(13, "Teams 1    ID 103");
                CheckCopy(13, "Current team ID 103");
                CheckCopy(15, "Current team ID 104");
                CheckCopy(13, "Retired IDs in roster 1    ID -3");
                CheckCopy(13, "Current team 103    Player member flag 1");
                CheckCopy(13, "Retirement flag 0    Retirement days (original) 0");
                CheckCopy(16, "Roster IDs missing from both directories 1    ID 502");
                CheckCopy(16, "Coaches missing from staff directory 1    ID 403");
                CheckCopy(16, "Analysts missing from staff directory 1    ID 405");
                CheckCopy(13, "Current roster 2    ID 501 / -3    Active IDs matched 1/2");
                CheckCopy(13, "Squad size parameters 5 / 8");
                CheckCopy(13, "Fixed member IDs at setup None");
                CheckCopy(13, "Random member template IDs 13 / 17 / 13");
                CheckCopy(13, "Players 1    ID 501");
                CheckCopy(13, "Retired players 1    ID -3");
                CheckCopy(13, "Staff 1    ID 401");
                CheckCopy(4, "Positions Entry Fragger / IGL");
                CheckCopy(4, "Lineup values 72 / 91");
                CheckCopy(4, "Bench pick groups 0");
                CheckCopy(13, "Bench pick groups 3");
                CheckCopy(13, "Team ban values 7 / 0 / 7");
                CheckCopy(13, "Jungle picks None");
                CheckCopy(13, "Support picks 30 / 1");
                CheckCopy(13, "#1 7 / -1 / 501");
                CheckCopy(13, "Tactics (original) 3    Plan A / Plan A / —");
                CheckCopy(4, "Tactics (original) 0");
                CheckCopy(4, "Tactic map IDs 30 / 12");
                CheckCopy(4, "Groups 3 / Actions 2");
                CheckCopy(4, "Lineup tactics 1");
                CheckCopy(4, "Position settings #3    1 / 2 / 0 / 1 / 0 / 2");
                CheckCopy(4, "Position ID / stars required 4 / 3");
                CheckCopy(4, "Map tactic ratings 1");
                CheckCopy(4, "Active / pistol / eco / force / full 1 / 0 / 1 / 1 / 0");
                CheckCopy(4, "Proficiency / wins / uses 2,5 / 3 / 7");
                CheckCopy(13, "Mentality values -2 / — / — / -2");
                CheckCopy(13, "Instruction values 4 / 1 / 0");
                CheckCopy(13, "Positions Top / Jungler    Style codes Top");
                CheckCopy(13, "Profile abilities (_ability) 17");
                CheckCopy(13, "Base abilities 32.5 / 24");
                CheckCopy(13, "Aging values -1.25 / 0.5");
                CheckCopy(13, "Staff abilities 25");
                CheckCopy(13, "Appearance counts (original) 3 / 0 / 3 / 14");
                CheckCopy(13, "Trait codes 8 / 1 / 8");
                CheckCopy(13, "Team requirements (original) 6");
                CheckCopy(13, "Upgrade requirements (original) None");
                CheckCopy(13, "Upgrade potential (original) 0 / 12 / -2");
                CheckCopy(13, "Skill pool 9 / -1 / 9");
                CheckCopy(13, "Function pool None");
                CheckCopy(13, "Team requirements (original) 2 / 4");
                CheckCopy(14, "Preview stopped at an unsupported manager record");
                CheckCopy(17, "The 64 KiB preview ends");
                CheckCopy(18, "Missing fields may still contain data");
                CheckCopy(19, "Salary budget");
                CheckCopy(20, "reached its field limit");
                CheckCopy(24, "Recorded nation KOR    Recorded game MOBA");
                CheckCopy(24, "Recorded nation GER    Recorded game FPS    Staff type code 2");
                CheckCopy(25, "Recorded nation #99    Recorded game #-1");
                CheckCopy(13, "Emotion code 0");
                CheckCopy(24, "Emotion code 0    Contract status code 2    Negotiation response code 0");
                CheckCopy(25, "Contract status code 91    Negotiation response code 0");
                CheckCopy(25, "Retirement days (original) 0    Negotiation response code -7");
                CheckCopy(24, "Finance status code 1");
                CheckCopy(26, "Active players with a different current team 1    ID 501");
                CheckCopy(26, "Coaches with a different recorded club 1    ID 401");
                CheckCopy(27, "Analysts with a different recorded club 1    ID 401");
                CheckCopy(3, "Some social posts are missing");
                CheckCopy(5, "unsupported story record");
                CheckCopy(21, "before all story records could be read");
                CheckCopy(22, "Roster size 6 (count only)");
                CheckCopy(23, "Member IDs 23 / 14 / Player");
                CheckCopy(13, "Coach slots 2    Analyst slots 3");
                CheckCopy(13, "Coach IDs 1    ID 401");
                CheckCopy(13, "Analyst IDs 0");
                CheckCopy(13, "Banned hero IDs 2    ID 18 / 4");
                CheckCopy(13, "Opposing groups 1    ID -1");
                CheckCopy(14, "Entered cup IDs 1    ID 902");
                CheckCopy(13, "Player profile 501    Recorded team 82    Fans 12500    Potential 89");
                CheckCopy(13, "Club staff 401    Recorded salary 5100000000");
                CheckCopy(14, "Club relationship -7    Group 1");
                CheckCopy(4, "Club communication funds 6000000000");
                CheckCopy(4, "Communication funds limit 7000000000");
                CheckCopy(4, "Communication XP limits 20 / 12.5");
                CheckCopy(4, "Communication skill limits 7 / 0 / 7");
                CheckCopy(4, "Club level progress 45");
                CheckCopy(4, "Club team IDs 82 / 103");
                CheckCopy(4, "Competition 902    Start year 2016    Start day index 28");
                CheckCopy(4, "Finance record 2017    Season 901 / 3    Opening capital -5100000000");
                CheckCopy(2, "Room levels 1    4 = 2");
                CheckCopy(3, "Fans 2050");
                CheckCopy(3, "Stress 0/100");
                CheckCopy(3, "Social posts 2");
                CheckCopy(3, "Coach ID 23 (matched)    Player template 820");
                CheckCopy(3, "NPC templates    23 → 800 Lv.14 / 4294967295 → 801 Lv.7");
                CheckCopy(3, "Appointment progress 2    23 = 3 / 4294967295 = 0");
                CheckCopy(3, "Inventory 2    101 = 3 / 102 = 0");
                CheckCopy(3, "Relationship scores 2    4294967295 = 3.25 / 23 = 0");
                CheckCopy(3, "Relationship levels 2    23 = 3 / 4294967295 = 0");
                CheckCopy(3, "Common skill groups 1    Tank 4 (ID only)");
                CheckCopy(8, "Specific skill groups 1    Mage 2 = 3 / 0");
                CheckCopy(3, "Bans 1    ID 12");
                CheckCopy(3, "Picks 1    ID 28");
                CheckCopy(8, "Hero knowledge 1    hero28 = 45");
                CheckCopy(10, "Store inventory cafe 2    301 = 3 / 302 = 0");
                CheckCopy(11, "Net fan change +7");
                CheckCopy(12, "Net fan change +22");
                CheckCopy(3, "Consumed item IDs 1    3");
                CheckCopy(3, "Claimed ladder targets 1    3500");
                CheckCopy(3, "NPC roster IDs matched 2/5    Invitation IDs matched 0/2");
                CheckCopy(2, "Club ID matched");
                CheckCopy(4, "Starting finances Poor");
                CheckCopy(5, "Character points 6");
                CheckCopy(5, "BP Manual");
                CheckCopy(5, "Support    Roster size 6");
                CheckCopy(5, "Roster size 6 (count only)");
                CheckCopy(3, "Member IDs 23 / 14 / Player / 32 / 27 / 4294967295");
                CheckCopy(3, "Character attributes    1 / 2 / 3 / 4 / 5");
                CheckCopy(3, "Game attributes    25.5 / 26.5 / 27.5 / 28.5 / 29.5");
                CheckCopy(3, "Teams rewarded 1    ID 304");
                CheckCopy(3, "Training plans 2    ID 101 / 105");
                CheckCopy(7, "Practice teams 3 (count only)");
                CheckCopy(8, "Pending invitations 0");
                CheckCopy(2, "Operating funds spent");
                CheckCopy(5, "Team Test Team");
                CheckCopy(4, "GER · Berlin");
                CheckCopy(2, "China Challenger League MOBA");
                CheckCopy(4, "Europe Challenger League FPS");
                CheckCopy(2, "CHN · Shanghai    Started in CHN · Zhejiang");
                CheckCopy(4, "Quick save");
                CheckCopy(4, "Credit 81    Cup points 123");
                CheckCopy(2, "Base level 3    Construction days left 4");
                CheckCopy(2, "Transfer budget");
                CheckCopy(9, "Salary budget");
                CheckCopy(3, "NPCs 2    ID 23 / 4294967295");
                CheckCopy(4, "Clubs 2    ID 314 / -1");
                CheckCopy(2, "v1.2.3");
                CheckCopy(6, "v1.2.3-rc.1+build.4");
                Require(host.GetComponentsInChildren<Button>().Count(item =>
                    item.name.StartsWith("Career Save Slot ", StringComparison.Ordinal)) == 2 + copies.Length &&
                    copies.All(copy => File.ReadAllBytes(copy.Path).SequenceEqual(copy.Data)),
                    "Reopening the original previews must not duplicate rows or rewrite any copy.");
                Click("Cancel Career Load");
                PlayerPrefs.SetInt(languageKey, 0);
                Click("New Career");
                var form = host.GetComponentInChildren<LegacyCreateClubForm>();
                var name = (TMP_InputField)ReadRegionalCup(form, "_name");
                Require(name.text.Length == 0, "Starting a new club must open a clean identity form.");
                name.text = "Second Career";
                var finance = (Toggle[])ReadRegionalCup(form, "_finance");
                finance[(int)LegacyOpeningConfig.Finance.Normal].isOn = true;
                ((Button)ReadRegionalCup(form, "_btnOK")).onClick.Invoke();
                Require(CurrentLeague()?.PlayerClub.Name == "Second Career", "The real creation form must open league selection.");
                InvokeRegionalCup(host, "OpenTeamInit", 231);
                var settings = host.GetComponentInChildren<LegacyOpeningSettingsView>();
                ((Button)ReadRegionalCup(settings, "confirm")).onClick.Invoke();
                var roster = host.GetComponentInChildren<LegacyTeamInitView>();
                ((Button)ReadRegionalCup(roster, "start")).onClick.Invoke();
                Require(File.ReadAllText(originalPath) == originalFile &&
                    Directory.EnumerateFiles(directory, "legacy-opening.*.json").Count() == 3 &&
                    CurrentLeague().Stage == LegacyOpeningLeague.OpeningStage.Confirmed,
                    "Confirming a new career must write its own slot without editing the legacy file.");

                Click("Return to Career Menu");
                yield return null;
                Click("Continue Latest Career");
                Require(CurrentLeague().PlayerClub.Name == "Second Career", "Continue must restore the latest valid career.");
                Click("Return to Career Menu");
                yield return null;
                Click("Open Career Slots");
                var old = host.GetComponentsInChildren<Button>().Single(button =>
                    button.name.StartsWith("Career Save Slot ", StringComparison.Ordinal) &&
                    button.GetComponentInChildren<Text>().text.StartsWith(original.PlayerClub.Name, StringComparison.Ordinal));
                old.onClick.Invoke();
                Require(CurrentLeague() == null, "Selecting a save must let the player confirm before loading.");
                Click("Confirm Career Load");
                Require(CurrentLeague().PlayerClub.Name == original.PlayerClub.Name &&
                    File.ReadAllText(damaged) == "invalid" && File.ReadAllText(thirdPartyFile) == originalFile,
                    "Loading the legacy slot must restore its own club without modifying neighboring files.");
                Click("Return to Career Menu");
                yield return null;
            }
            finally
            {
                if (hadLanguage)
                    PlayerPrefs.SetInt(languageKey, originalLanguage);
                else
                    PlayerPrefs.DeleteKey(languageKey);
                Object.DestroyImmediate(host.gameObject);
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
