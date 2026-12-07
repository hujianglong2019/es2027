using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using ESportsClub.Club;
using ESportsClub.Configuration;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using XLua;
using Finance = ESportsClub.Club.LegacyOpeningConfig.Finance;
using Game = ESportsClub.Club.LegacyOpeningConfig.Game;
using MobaInstruction = ESportsClub.Club.LegacyOpeningMobaTactics.Instruction;
using MobaBanPickMode = ESportsClub.Club.LegacyOpeningMobaTactics.BanPickMode;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningValidation
    {
        [MenuItem("Tools/ESports Club/Validate Original Opening Data")]
        public static void Run()
        {
            var config = LegacyOpeningConfig.Load("CHN", Game.MOBA, 2, Finance.Normal);
            Require(config.Division == "CN" && config.LeagueId == 231 && config.ClubSlots.Count == 12,
                "China MOBA level 2 should resolve to the original 12-club league 231.");
            Require(config.InitialFunds == 300000 && config.InitialCredit == 5,
                "Normal finance should use the original funds and credit.");
            Require(config.PlayerSlotIndex == 3 && config.PlayerSlot.ClubId == 1043 &&
                config.PlayerSlot.Name == "APPA" && config.PlayerSlot.TeamTemplateId == 22302,
                "The player must replace the fourth configuration slot.");
            Require(config.PlayerSlot.FixedMemberIds.Count == 0 &&
                config.PlayerSlot.RandomMembers.Take(5).Select(template => template.Id)
                    .SequenceEqual(new[] { 2231004, 2232004, 2233004, 2234004, 2235004 }),
                "The original random member template order must be retained.");
            var top = config.PlayerSlot.RandomMembers[0];
            Require(top.AbilityLevel == 1211 && top.MinAge == 17 && top.MaxAge == 23 &&
                top.Positions.SequenceEqual(new[] { "team_top" }),
                "The top lane starter should reference the original ability, age range and position pool.");
            Require(config.Nicknames.Contains("3Points") && config.FirstNames.Contains("\u4E16") &&
                config.LastNames.Contains("\u674E"), "The name pools must retain the original Chinese characters.");

            var matches = LegacyRegularSchedule.BuildFirstSeason(config, LegacyOpeningConfig.StartDate);
            var first = matches.First(match => match.ScheduledClub1Id == config.PlayerSlot.ClubId ||
                match.ScheduledClub2Id == config.PlayerSlot.ClubId);
            Require(first.MatchId == 3 && first.RoundIndex == 0 && first.ScheduledClub1Id == 1048 &&
                first.ScheduledClub2Id == 1043 && config.ClubSlots.Single(slot => slot.ClubId == 1048).Name == "Mad Dog" &&
                first.Date == new DateTime(2017, 2, 3, 11, 0, 0),
                "The first fixture should be against Mad Dog at 11:00 on February 3.");
            Require(first.GetClubModeSides(config.PlayerSlot.ClubId) == (1043, 1048),
                "Club mode should place the player on side one without changing the schedule order.");
            Require(matches.Count == 132 && matches.Select(match => match.RoundIndex).Distinct().Count() == 22,
                "The original double round robin should contain 22 rounds and 132 fixtures.");

            // Fingerprint of all fixtures from the Unity 5 rules and league 231 data, in original match ID order.
            string rows = string.Join("\n", matches.Select(m => FormattableString.Invariant(
                $"{m.SeasonId},{m.MatchId},{m.RoundIndex},{m.Date:yyyyMMddHH},{m.Team1Index},{m.Team2Index},{m.ScheduledClub1Id},{m.ScheduledClub2Id},{m.MatchType}")));
            using var sha256 = SHA256.Create();
            string digest = BitConverter.ToString(sha256.ComputeHash(Encoding.ASCII.GetBytes(rows)))
                .Replace("-", "").ToLower(CultureInfo.InvariantCulture);
            Require(digest == "2f9b9afc758fa33ce0e1c7d0a2d4bb0cc130a7ead1af2adb2c99055cca9a81e3",
                $"The regular schedule differs from the original source fixture set: {digest}.");

            RequireRejected(() => LegacyOpeningConfig.Load("INVALID", Game.MOBA, 2, Finance.Normal), "nation");
            RequireRejected(() => LegacyOpeningConfig.Load("CHN", Game.MOBA, 5, Finance.Normal), "level");
            RequireRejected(() => LegacyOpeningConfig.Load("CHN", (Game)99, 2, Finance.Normal), "game");
            ValidateStarterRoster(config);
            ValidateOpeningLeague(config);
            ValidatePlayerEdits(config);
            ValidateOpeningStaff(config);
            ValidateStaffEdits(config);
            ValidateRosterPortraits();
            Debug.Log("Legacy opening validation passed: league 231, 132 fixtures, player fixture queries, MOBA media predictions and active draft, AI rosters, staff options, player and staff edits, contracts, portraits and league selection data.");
        }

        private static void ValidateRosterPortraits()
        {
            ValidatePortraitAtlas("head", "2148df294408a00438cf0c54d0503335", 147,
                "1bc38ba359004ee077d58a9a03399c1208a6cf0198171d3fa0d1d89ee93c21d3",
                "e59972d20d7e75cee918b18ce48aba5cf703fb4aec1a5be8dbc60f8a259584e1");
            ValidatePortraitAtlas("nation", "88a0ec9a31cbc02478ea705ab42d4f35", 61,
                "d04dfab9fc32a26ed2c66235bc873d9fabc09e4db5cbb92ec2322f141f9687ca",
                "c5c1b456066c0fd888593f89970454e0c3793d764f8baed54cf30c6a5cf8ea62");
            Require(LegacyRosterPortraits.TryFindNationFlag("CHN", out var flag) && flag.name == "chn" &&
                !LegacyRosterPortraits.TryFindNationFlag("NONE", out _), "Flags must use original lowercase keys and allow an absent flag.");

            const string complete = "head2_hair6_glass3_bread4_eyebrow4_eyes6";
            var face = LegacyRosterPortraits.ResolveFace(complete);
            Require(new[] { face.Head.name, face.Hair.name, face.Glasses.name, face.Beard.name, face.Brows.name, face.Eyes.name }
                .SequenceEqual(new[] { "head2", "head2_hair6", "head2_glass3", "head2_bread4", "head2_eyebrow4", "head2_eyes6" }),
                "A full face must resolve the six original sprites for its base head.");
            for (int i = 4; i <= 6; i++)
                Require(LegacyRosterPortraits.ResolveFace($"head{i}_hair1_glass3_bread1_eyebrow1_eyes1").Glasses == null,
                    $"Head {i} has no glasses variant 3 in the original atlas.");
            RequireRejected(() => LegacyRosterPortraits.ResolveFace("head2_hair6_glass4_bread0_eyebrow4_eyes6"), "figure");
            RequireRejected(() => LegacyRosterPortraits.ResolveStaff("../coach_3.png"), "filename");

            var root = new GameObject("Original roster head layers", typeof(RectTransform));
            try
            {
                var view = root.AddComponent<LegacyRosterFaceView>();
                using var bindings = new SerializedObject(view);
                Image Bind(string field)
                {
                    var layer = new GameObject(field, typeof(Image)).GetComponent<Image>();
                    layer.transform.SetParent(root.transform, false);
                    bindings.FindProperty(field).objectReferenceValue = layer;
                    return layer;
                }

                Bind("head");
                Bind("hair");
                var glasses = Bind("glasses");
                var beard = Bind("beard");
                glasses.rectTransform.sizeDelta = new Vector2(59, 39);
                glasses.rectTransform.anchoredPosition = new Vector2(5, 6);
                bindings.ApplyModifiedPropertiesWithoutUndo();
                view.Show(complete);
                var brows = root.transform.GetChild(2).GetComponent<Image>();
                var eyes = root.transform.GetChild(3).GetComponent<Image>();
                Require(brows.sprite == face.Brows && eyes.sprite == face.Eyes && glasses.sprite == face.Glasses &&
                    beard.sprite == face.Beard && glasses.transform.GetSiblingIndex() == 4 && beard.transform.GetSiblingIndex() == 5 &&
                    brows.rectTransform.sizeDelta == glasses.rectTransform.sizeDelta &&
                    eyes.rectTransform.anchoredPosition == glasses.rectTransform.anchoredPosition,
                    "Unbound brows and eyes must clone the original glasses rect and sit below glasses and beard.");
                view.Show("head2_hair6_glass0_bread0_eyebrow4_eyes6");
                Require(!glasses.gameObject.activeSelf && !beard.gameObject.activeSelf &&
                    glasses.sprite == null && beard.sprite == null && root.transform.childCount == 6,
                    "Switching to zero optional layers must clear and hide the prior beard and glasses without cloning again.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void ValidatePortraitAtlas(string name, string expectedGuid, int count, string expectedBytes, string expectedIds)
        {
            string path = $"Assets/Resources/UI/{name}.png";
            using var sha256 = SHA256.Create();
            string Digest(byte[] bytes) => BitConverter.ToString(sha256.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
            Require(Digest(File.ReadAllBytes(path)) == expectedBytes && AssetDatabase.AssetPathToGUID(path) == expectedGuid,
                $"Original {name} PNG bytes and GUID must be unchanged.");

            var sprites = Resources.LoadAll<Sprite>($"UI/{name}");
            var rows = sprites.OrderBy(sprite => sprite.name, StringComparer.Ordinal).Select(sprite =>
            {
                Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out var guid, out long id) && guid == expectedGuid,
                    $"Sprite {sprite.name} must belong to the original {name} atlas.");
                return FormattableString.Invariant($"{sprite.name}:{id}");
            });
            Require(sprites.Length == count && Digest(Encoding.ASCII.GetBytes(string.Join("\n", rows))) == expectedIds,
                $"The {name} atlas must retain all original sprite names and local IDs.");
        }

        private static void ValidateOpeningStaff(LegacyOpeningConfig config)
        {
            var club = new LegacyOpeningLeague.ClubIdentity("Test Club", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, gameSeed: 17729, unitySeed: 38467);
            Require(!league.Coach.HasValue && !league.Observer.HasValue, "Staff must not be assigned before entering team setup.");
            league.SelectLeague(231);
            int teamId = league.ResolveFixtureClub(1043).Id;
            var originalCoach = league.Coach ?? throw new InvalidOperationException("Team setup did not auto-select a coach.");
            var originalObserver = league.Observer ?? throw new InvalidOperationException("Team setup did not auto-select an observer.");
            var coaches = new System.Collections.Generic.Dictionary<int, LegacyOpeningStaff>();
            var observers = new System.Collections.Generic.Dictionary<int, LegacyOpeningStaff>();
            for (int i = 0; i < 160; i++)
            {
                var coach = league.Coach.Value;
                var observer = league.Observer.Value;
                foreach (var appointment in new[] { coach, observer })
                    Require(appointment.TeamId == teamId && appointment.Seasons == 2 && appointment.DayCount == 342 &&
                        appointment.EndDate == new DateTime(2017, 12, 27) &&
                        appointment.MonthlySalary == appointment.Staff.Salary && appointment.Penalty == appointment.Staff.Value &&
                        !string.IsNullOrEmpty(appointment.Staff.Region), "Staff must sign the original two-season contract at the template salary and value.");
                if (coaches.TryGetValue(coach.Staff.Id, out var previousCoach))
                    Require(ReferenceEquals(coach.Staff, previousCoach), "A repeated coach roll must rehire the same fixed staff member.");
                if (observers.TryGetValue(observer.Staff.Id, out var previousObserver))
                    Require(ReferenceEquals(observer.Staff, previousObserver), "A repeated observer roll must rehire the same fixed staff member.");
                coaches[coach.Staff.Id] = coach.Staff;
                observers[observer.Staff.Id] = observer.Staff;
                league.RerollCoach();
                Require(league.Observer.Value.Equals(observer), "Rerolling the coach must not replace the observer.");
                coach = league.Coach.Value;
                league.RerollObserver();
                Require(league.Coach.Value.Equals(coach), "Rerolling the observer must not replace the coach.");
            }
            Require(coaches.Keys.OrderBy(id => id).SequenceEqual(Enumerable.Range(10001, 10)) &&
                observers.Keys.OrderBy(id => id).SequenceEqual(Enumerable.Range(112001, 15)),
                "The seeded sequence must cover exactly the original level-2 China MOBA coach and observer pools.");
            var portraits = coaches.Values.Concat(observers.Values).Select(staff => staff.Portrait)
                .Distinct().Select(LegacyRosterPortraits.ResolveStaff).ToArray();
            Require(portraits.Length == 17 && portraits.Distinct().Count() == 17 && portraits.All(sprite =>
                sprite.texture.width == 100 && sprite.texture.height == 123 &&
                sprite.rect == new Rect(0, 0, 99, 122) && sprite.pivot == Vector2.zero),
                "All 17 original candidate portraits must load with the original bottom-left pivot and one-pixel crop.");
            var firstCoach = coaches[10001];
            var firstObserver = observers[112001];
            Require(firstCoach.Name == "Melvin Griffith" && firstCoach.Portrait == "Coach_3.png" &&
                firstCoach.BirthDate == new DateTime(1985, 7, 3) && firstCoach.Abilities.SequenceEqual(new[] { 38f, 36f, 53f, 52f, 36f }) &&
                firstCoach.Salary == 1200 && firstCoach.Value == 36000 && firstCoach.Skills.SequenceEqual(new[] { 11201, 11301, 11401 }) &&
                firstCoach.Functions.SequenceEqual(new[] { 4 }) && firstCoach.TeamClaims.SequenceEqual(new[] { 20001 }),
                "Coach 10001 must retain its fixed identity, training plans, team activity and financial terms.");
            Require(firstObserver.Name == "Tony Cambell" && firstObserver.Portrait == "observers_3.png" &&
                firstObserver.BirthDate == new DateTime(1981, 9, 25) && firstObserver.Abilities.SequenceEqual(new[] { 33f, 56f }) &&
                firstObserver.Salary == 1200 && firstObserver.Value == 38600 && firstObserver.Skills.SequenceEqual(new[] { 2, 2 }) &&
                firstObserver.Functions.SequenceEqual(new[] { 32, 42 }), "Observer 112001 must retain its fixed identity and scouting regions.");
            var scoutingLeagues = new Dictionary<int, (int Id, string Icon)>
            {
                [12] = (231, "moba6"), [32] = (232, "moba9"), [42] = (233, "moba12"),
                [62] = (235, "moba1"), [82] = (234, "moba15")
            };
            foreach (var observer in observers.Values)
            {
                Require(observer.ScoutingAreas.Select(area => (area.CompetitionId, area.Icon))
                    .SequenceEqual(observer.Functions.Select(function => scoutingLeagues[function])) &&
                    observer.ScoutingAreas.Select(area => area.Expertise).SequenceEqual(observer.Skills),
                    $"Observer {observer.Id} must retain the original pairing order, competition and expertise.");
            }
            Require(coaches.Values.All(coach => coach.ScoutingAreas.Count == 0) &&
                observers.Values.SelectMany(observer => observer.ScoutingAreas).Select(area => area.CompetitionId)
                    .Distinct().OrderBy(id => id).SequenceEqual(Enumerable.Range(231, 5)),
                "Only analysts have scouting rows, and their opening pool spans five original competitions.");
            ValidateCoachOptions(coaches, observers.Values);

            var replay = new LegacyOpeningLeague(config, club, gameSeed: 17729, unitySeed: 38467);
            replay.SelectLeague(231);
            Require(replay.Coach.Value.Staff.Id == originalCoach.Staff.Id &&
                replay.Observer.Value.Staff.Id == originalObserver.Staff.Id, "Same migration seeds must reproduce initial staff.");
            league.BackToLeagueSelection();
            Require(!league.Coach.HasValue && !league.Observer.HasValue, "Returning to league selection must not expose staff on the restored AI team.");
            league.SelectLeague(231);
            var (currentCoach, currentObserver) = (league.Coach.Value, league.Observer.Value);
            league.ConfirmTeam();
            Require(league.Coach.Value.Equals(currentCoach) && league.Observer.Value.Equals(currentObserver),
                "Confirmation must retain the selected staff and their contracts.");
        }

        private static void ValidateCoachOptions(IReadOnlyDictionary<int, LegacyOpeningStaff> coaches,
            IEnumerable<LegacyOpeningStaff> observers)
        {
            int[][] plans =
            {
                new[] { 11201, 11301, 11401 }, new[] { 11101, 11501 }, new[] { 12201, 12301, 12401 },
                new[] { 12101, 12501 }, new[] { 13201, 13301, 13401 }, new[] { 13101, 13501 },
                new[] { 11101, 11201, 11301 }, new[] { 11401, 11501 }, new[] { 12101, 12201, 12301 },
                new[] { 12401, 12501 }
            };
            int[][] activities =
            {
                new[] { 4 }, new[] { 102, 204 }, new[] { 5 }, new[] { 4, 9 }, new[] { 9 },
                new[] { 202, 204 }, new[] { 102 }, new[] { 5, 9 }, new[] { 202 }, new[] { 4, 5 }
            };
            for (int i = 0; i < plans.Length; i++)
            {
                var coach = coaches[10001 + i];
                Require(coach.TrainingPlans.Select(plan => plan.Id).SequenceEqual(plans[i]) &&
                    coach.TeamActivities.Select(activity => activity.Id).SequenceEqual(activities[i]),
                    $"Coach {coach.Id} must retain the original available training and activities in sorted draw order.");
            }
            var first = coaches[10001].TrainingPlans[0];
            Require(first.NamePosition == "Jungle" && first.NameType == "Kill" && first.NameLevel == 1 &&
                first.NameBuffer == "" && first.Icon == "icon_trainruning11" &&
                first.Positions.SequenceEqual(new[] { "Jungle" }) && first.Days == 7 &&
                first.MinAge == 14 && first.MaxAge == 16 && first.EnduranceCost == 4 && first.ExperienceCost == 2 &&
                first.MainFocus.SequenceEqual(new[] { 1, 2, 3, 4, 5 }) &&
                first.Effects.SequenceEqual(new[] { 2f, 1.1f, 1.1f, 1.7f, 1.6f, 1f }),
                "Plan 11201 must retain its localized-name inputs, restrictions, costs and full original effect array.");
            var normal = coaches[10001].TeamActivities.Single();
            var morale = coaches[10002].TeamActivities[1];
            Require(normal.Type == LegacyOpeningCoachOptions.ActivityType.Normal && normal.Icon == "icon_relation" &&
                normal.MinMembers == 2 && normal.MaxMembers == 4 && normal.Cost == 3000 && normal.Days == 7 &&
                normal.Scope.SequenceEqual(new[] { 2, 1, 0, -1 }) &&
                morale.Type == LegacyOpeningCoachOptions.ActivityType.Morale && morale.Icon == "icon_morale" &&
                morale.MinMembers == 2 && morale.MaxMembers == 2 && morale.Cost == 0 && morale.Days == 3 &&
                morale.Scope.SequenceEqual(new[] { 2, 1 }) && morale.Effect == 2 && morale.Risk == 1,
                "Activities must retain their original category, ordered relations, timing, cost and display ratings.");
            Require(observers.All(staff => staff.TrainingPlans.Count == 0 && staff.TeamActivities.Count == 0),
                "Analyst skill and function IDs must not be interpreted as coach options.");
        }

        private static void ValidateStaffEdits(LegacyOpeningConfig config)
        {
            var club = new LegacyOpeningLeague.ClubIdentity("Test Club", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, gameSeed: 17729, unitySeed: 38467);
            league.SelectLeague(231);
            var initial = league.CaptureStaffEdits();
            Require(initial.Select(edit => edit.StaffRole).SequenceEqual(new[]
                { LegacyOpeningStaff.Role.Secretary, LegacyOpeningStaff.Role.Coach, LegacyOpeningStaff.Role.Observer }) &&
                initial[0].Name == "STRINGS.UI.STAFF.CLUBSECRETARY" && initial[0].Portrait == "secretary_1.png",
                "The original staff editing order must include the secretary before the two appointments.");
            var all = new[] { (Prefix: "coach", Count: 15), (Prefix: "observers", Count: 15), (Prefix: "secretary", Count: 5) }
                .SelectMany(role => Enumerable.Range(1, role.Count)
                    .Select(number => LegacyRosterPortraits.ResolveStaff(FormattableString.Invariant($"{role.Prefix}_{number}.png"))))
                .ToArray();
            Require(all.Distinct().Count() == 35 && all.All(sprite =>
                sprite.rect == new Rect(0, 0, sprite.texture.width - 1, sprite.texture.height - 1) && sprite.pivot == Vector2.zero),
                "Each of the 35 bundled editor portraits must preserve the original crop and pivot.");

            var coach = league.Coach.Value;
            var observer = league.Observer.Value;
            var edited = league.CaptureStaffEdits();
            edited[0] = new LegacyOpeningStaff.IdentityEdit(0, LegacyOpeningStaff.Role.Secretary, "Morgan", "NONE", "secretary_5.png");
            edited[1] = new LegacyOpeningStaff.IdentityEdit(coach.Staff.Id, LegacyOpeningStaff.Role.Coach, "tnnd", "CAN", "coach_15.png");
            edited[2] = new LegacyOpeningStaff.IdentityEdit(observer.Staff.Id, LegacyOpeningStaff.Role.Observer, "Robin", "UK", "observers_15.png");
            Require(league.CaptureStaffEdits().SequenceEqual(initial), "Staging staff edits must not mutate any live appointment.");
            Require(!league.ApplyStaffEdits(edited) && league.Secretary.Equals(edited[0]) &&
                league.CaptureStaffEdits().Skip(1).SequenceEqual(initial.Skip(1)),
                "Invalid staff names must stop on the first invalid row without rolling back earlier rows.");
            edited[1] = new LegacyOpeningStaff.IdentityEdit(coach.Staff.Id, LegacyOpeningStaff.Role.Coach, "Avery", "CAN", "coach_15.png");
            Require(league.ApplyStaffEdits(edited) && league.CaptureStaffEdits().SequenceEqual(edited) &&
                league.Coach.Value.Equals(coach) && league.Observer.Value.Equals(observer),
                "Staff editor must update identities without replacing signed staff or contracts.");
            for (int i = 0; i < 160 && league.Coach.Value.Staff.Id == coach.Staff.Id; i++)
                league.RerollCoach();
            Require(league.Coach.Value.Staff.Id != coach.Staff.Id && league.Observer.Value.Equals(observer),
                "A coach reroll must not affect the secretary or observer.");
            RequireRejected(() => league.ApplyStaffEdits(edited), "edits");
            for (int i = 0; i < 160 && league.Coach.Value.Staff.Id != coach.Staff.Id; i++)
                league.RerollCoach();
            Require(league.CaptureStaffEdits().SequenceEqual(edited),
                "Reappointing the edited staff member must retain the customization.");
            league.BackToLeagueSelection();
            league.SelectLeague(231);
            Require(league.Secretary.Equals(edited[0]), "The secretary must remain customized after reopening team setup.");
        }

        private static void ValidateOpeningLeague(LegacyOpeningConfig config)
        {
            UnityEngine.Random.State ambient = UnityEngine.Random.state;
            var club = new LegacyOpeningLeague.ClubIdentity("Test Club", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, gameSeed: 17729, unitySeed: 38467);
            var aiTeams = league.Teams.ToArray();
            ValidateLeagueSelection(league);
            Require(aiTeams.Select(team => team.ClubId).SequenceEqual(Enumerable.Range(1040, 12)) &&
                aiTeams.Select(team => team.Id).Distinct().Count() == 12,
                "The league must retain all 12 original clubs and distinct team references.");
            int[] terms = { 162, 342, 527, 707 };
            foreach (var (team, slot) in aiTeams.Zip(config.ClubSlots, (team, slot) => (team, slot)))
            {
                var ids = slot.RandomMembers.Select(template => template.Id).ToArray();
                Require(team.Members.Count == 10 && team.Members.Select(member => member.Draft.TemplateId)
                    .SequenceEqual(ids.Concat(Enumerable.Repeat(ids[^1], 10 - ids.Length))),
                    $"AI club {team.ClubId} lost the template order or the last-template fallback.");
                Require(team.Members.All(member => member.TeamId == team.Id && member.Draft.PlayerIdentity.Nation == slot.Nation &&
                    !string.IsNullOrWhiteSpace(member.Draft.PlayerIdentity.Region) &&
                    member.Contract.Seasons is >= 1 and <= 4 && member.Contract.StartDate == league.OpeningDate &&
                    member.Contract.DayCount == terms[member.Contract.Seasons - 1]),
                    $"AI club {team.ClubId} must bind players of the original club nation and their proper contracts.");
            }
            var ai = aiTeams.SelectMany(team => team.Members).ToArray();
            Require(ai.Select(member => member.Id).Distinct().Count() == 120 &&
                ai.Select(member => member.Contract.Seasons).Distinct().Count() == 4,
                "AI roster IDs must be unique and the sample must exercise all four AI contract lengths.");
            var bench = ai.Select(member => member.Draft).Where(draft => draft.TemplateId == 2236001).ToArray();
            var adc = bench.Where(draft => draft.Positions.Single() == "Adc").ToArray();
            var support = bench.Where(draft => draft.Positions.Single() == "Support").ToArray();
            Require(adc.Length > 0 && adc.All(draft => draft.Development.Skills[0].Character == "Shooter") &&
                support.Length > 0 && support.All(draft => draft.Development.Skills[0].Character == "Support"),
                "Template 2236001 must select the ADC and Support skill pools by the actual position index.");

            var appa = league.ResolveFixtureClub(1043);
            RequireUnsupported(() => league.SelectLeague(221));
            league.SelectLeague(231);
            var player = league.ResolveFixtureClub(1043);
            Require(league.FriendlyFixtures.Count == 0 && league.WelcomeMail == null,
                "The welcome event must not schedule friendlies or deliver mail before lineup confirmation.");
            Require(player.ClubId == int.MaxValue && player.Id == appa.Id && player.Name == club.Name &&
                player.BadgeFigure == club.BadgeFigure && player.Nation == "CHN" && player.Region == "Zhejiang" &&
                player.Members.Count == 5 && !player.Members.Select(m => m.Id).Intersect(ai.Select(m => m.Id)).Any() &&
                player.Members.All(m => m.Draft.TemplateId / 10000 == 269 && m.Experience == 5),
                "Selecting the league must replace APPA with five new players and apply the automatic first reroll.");
            league.Reroll();
            var rerolled = league.ResolveFixtureClub(1043);
            Require(rerolled.Members.Zip(player.Members, (a, b) => a.Id == b.Id && a.TeamId == b.TeamId &&
                    a.Draft.PlayerIdentity.Equals(b.Draft.PlayerIdentity) && !ReferenceEquals(a.Draft, b.Draft)).All(same => same) &&
                rerolled.Members.All(m => m.Contract.Equals(config.Contracts.CreatePlayer(m.Draft, league.OpeningDate))),
                "Reroll must retain player references and identities but replace each member's draft and contract.");
            var welcome = LegacyOpeningSettings.EmailType.Welcome;
            league.Settings.SetEmailEnabled(welcome, false);
            league.BackToLeagueSelection();
            Require(league.Stage == LegacyOpeningLeague.OpeningStage.LeagueSelection &&
                league.Teams.Where(team => team.OriginalSlotClubId != 1043)
                    .SequenceEqual(aiTeams.Where(team => team.OriginalSlotClubId != 1043)),
                "Back must not change any other AI team.");
            var restored = league.ResolveFixtureClub(1043);
            Require(restored.ClubId == appa.ClubId && restored.BadgeFigure == appa.BadgeFigure &&
                restored.Members.Select(m => (m.Id, m.Contract)).SequenceEqual(appa.Members.Select(m => (m.Id, m.Contract))) &&
                restored.Members.Take(5).Select(m => m.Draft.PlayerIdentity.Name)
                    .SequenceEqual(player.Members.Select(m => m.Draft.PlayerIdentity.Name)) &&
                restored.Members.Skip(5).SequenceEqual(appa.Members.Skip(5)),
                "Back must restore the AI IDs and contracts, then restore only the recorded names on the first five AI slots.");
            league.SelectLeague(231);
            Require(!league.Settings.IsEmailEnabled(welcome) &&
                new LegacyOpeningLeague(config, club, gameSeed: 17729, unitySeed: 38467).Settings.IsEmailEnabled(welcome),
                "Mail settings must survive revisiting team setup but not leak into a new club.");
            var before = league.ResolveFixtureClub(1043);
            Require(before.Members.Zip(rerolled.Members, (a, b) => a.Id == b.Id &&
                a.Draft.PlayerIdentity.Equals(b.Draft.PlayerIdentity) && !ReferenceEquals(a.Draft, b.Draft)).All(same => same),
                "Re-entering team setup must reroll the cached players instead of creating new identities.");
            league.ConfirmTeam();
            var after = league.ResolveFixtureClub(1043);
            Require(league.FriendlyFixtures.Select(match => match.Date).SequenceEqual(
                    new[] { new DateTime(2017, 1, 22, 8, 0, 0), new DateTime(2017, 1, 26, 8, 0, 0) }) &&
                league.FriendlyFixtures.All(match => match.Team1Id == after.Id) &&
                league.FriendlyFixtures.Select(match => match.Team2Id).Distinct().Count() == 2 &&
                league.FriendlyFixtures.Select(match => league.Teams.Single(team => team.Id == match.Team2Id).ClubId)
                    .All(id => id is 1048 or 1049 or 1050),
                "The original welcome event schedules two distinct league opponents before the first league fixture and excludes the final pool entry.");
            Require(league.WelcomeMail == null, "Blocking the welcome mail must not suppress the scheduled friendlies.");
            ValidatePlayerFixtureQueries(league);
            ValidateManualDraftSuggestions(league);
            ValidateMobaDraft(league);
            var replay = new LegacyOpeningLeague(config, club, gameSeed: 17729, unitySeed: 38467);
            replay.SelectLeague(231);
            replay.Reroll();
            replay.BackToLeagueSelection();
            replay.SelectLeague(231);
            replay.ConfirmTeam();
            Require(replay.FriendlyFixtures.SequenceEqual(league.FriendlyFixtures) &&
                replay.WelcomeMail != null && replay.WelcomeMail.Date == league.OpeningDate && !replay.WelcomeMail.IsRead,
                "Replaying the opening draw must keep the same friendlies and deliver the enabled welcome letter unread.");
            ValidateMediaPredictions(league, replay);
            Require(league.Stage == LegacyOpeningLeague.OpeningStage.Confirmed &&
                after.Members[0].Personality == before.Members[0].Personality &&
                after.Members.Skip(1).All(m => m.Relations[after.Members[0].Id] <= 18.0001f) &&
                after.Members.All(m => m.Relations.Count == 4 && !m.Relations.ContainsKey(m.Id) &&
                    m.Relations.All(pair => after.Members.Single(other => other.Id == pair.Key).Relations[m.Id] == pair.Value)),
                "Confirmation must align player personalities and record both directions of every teammate relation.");
            using var lua = new LuaEnv();
            using var claims = LuaConfigLoader.LoadTable(lua,
                Resources.Load<TextAsset>("Configuration/LegacyOpening/CfgTeamMemberClaim.lua"), "CfgTeamMemberClaim");
            string ClaimType(int id)
            {
                using var row = claims.Get<LuaTable>(id);
                return row.Get<string>("type");
            }
            Require(before.Members.Any(m => m.TeamClaims.Any(id => ClaimType(id) == "TeamMember")) &&
                after.Members.Zip(before.Members, (a, b) => a.TeamClaims.SequenceEqual(
                    b.TeamClaims.Where(id => ClaimType(id) != "TeamMember"))).All(same => same),
                "Confirmation must remove the source-defined teammate requirements only.");
            Require(league.RegularFixtures.SequenceEqual(LegacyRegularSchedule.BuildFirstSeason(config, league.OpeningDate)) &&
                league.ResolveFixtureClub(1048).Name == "Mad Dog" && league.Teams.Where(t => t.OriginalSlotClubId != 1043)
                    .SequenceEqual(aiTeams.Where(t => t.OriginalSlotClubId != 1043)) && UnityEngine.Random.state.Equals(ambient),
                "Team selection must not alter any opponent, fixture, or ambient Unity random state.");
            ValidateMobaTactics(league, replay, before);
        }

        private static void ValidateMobaTactics(LegacyOpeningLeague league, LegacyOpeningLeague replay,
            LegacyOpeningLeague.LeagueTeam beforeConfirmation)
        {
            var team = league.ResolveFixtureClub(1043);
            var tactics = team.MobaTactics;
            var topPicks = new[] { 5, 13, 14, 2, 3, 7, 8, 10, 9 };
            var junglePicks = new[] { 4, 10, 13, 14, 2, 3, 5, 8, 9 };
            var bans = new[] { 1, 6, 12, 16, 21, 26 };
            Require(tactics == beforeConfirmation.MobaTactics &&
                ((MobaInstruction[])Enum.GetValues(typeof(MobaInstruction))).Select(tactics.GetInstruction)
                    .SequenceEqual(new[] { 3, 3, 1, 1, 1 }) &&
                Enumerable.Range(0, 5).Select(tactics.GetMentality).SequenceEqual(new[] { 2, 1, 0, 1, 0 }) &&
                tactics.BanPreferences.SequenceEqual(bans) && tactics.GetPickPreferences(0).SequenceEqual(topPicks) &&
                tactics.GetPickPreferences(1).SequenceEqual(junglePicks),
                "The confirmed player team must retain the APPA template's instructions, mentalities and ordered BP preferences.");
            Require(league.ResolveFixtureClub(1048).MobaTactics.GetPickPreferences(2)
                    .SequenceEqual(new[] { 18, 14, 16, 30, 12, 11, 26, 7, 11 }),
                "Opponent presets must retain their original ordering, including repeated hero preferences.");

            Require(league.MobaBanPickMode == MobaBanPickMode.Hand && !league.CanEditMobaPreferences,
                "Club mode starts with manual BP and masks the settings editor.");
            league.SetMobaBanPickMode(MobaBanPickMode.FullAuto);
            Require(!league.CanEditMobaPreferences, "Full Auto must also mask the settings editor.");
            league.SetMobaBanPickMode(MobaBanPickMode.CustomAuto);
            Require(league.CanEditMobaPreferences, "Only Custom Auto must unlock the preferences.");

            tactics.SetInstructionOption(MobaInstruction.MidGank, 0);
            tactics.SetInstructionOption(MobaInstruction.JungleGank, 0);
            Require(tactics.GetInstruction(MobaInstruction.MidGank) == 1 &&
                tactics.GetInstructionOption(MobaInstruction.MidGank) == 0 &&
                tactics.GetInstruction(MobaInstruction.JungleGank) == 0,
                "Mid's first option must skip ganking mid; jungle's first option must still allow it.");
            RequireRejected(() => tactics.SetInstructionOption(MobaInstruction.MidGank, 4), "option");

            var banDraft = tactics.CreateBanDraft();
            banDraft[1] = 0;
            banDraft[5] = 3;
            Require(tactics.BanPreferences.SequenceEqual(bans), "Ban edits must be staged until Confirm.");
            tactics.ApplyBanDraft(banDraft);
            RequireRejected(() => tactics.ApplyBanDraft(new[] { 1, 999 }), "draft");
            Require(tactics.BanPreferences.SequenceEqual(new[] { 1, 0, 12, 16, 21, 3 }),
                "Confirm must preserve ban order and empty slots; an invalid draft must not partially apply.");

            tactics.RemovePick(0, 2);
            tactics.AddPick(0, 2); // Already in the list.
            tactics.AddPick(0, 30);
            tactics.ReplacePick(0, 1, 5); // Unlike adding, replacing accepts an already-preferred hero.
            var editedPicks = new[] { 5, 5, 2, 3, 7, 8, 10, 9, 30 };
            Require(tactics.GetPickPreferences(0).SequenceEqual(editedPicks),
                "Live pick edits must compact removals, append via the first vacancy, and preserve explicit replacements.");

            league.ExchangeMobaStarters(0, 1);
            var reordered = league.ResolveFixtureClub(1043);
            Require(reordered.Members[0] == team.Members[1] && reordered.Members[1] == team.Members[0] &&
                reordered.Members.Skip(2).SequenceEqual(team.Members.Skip(2)) &&
                tactics.GetMentality(0) == 1 && tactics.GetMentality(1) == 2 &&
                tactics.GetPickPreferences(0).SequenceEqual(junglePicks) &&
                tactics.GetPickPreferences(1).SequenceEqual(editedPicks),
                "A lineup swap must carry each player's pick preference and mentality without regenerating either player.");
            RequireRejected(() => league.ExchangeMobaStarters(0, 5), "second");
            Require(league.ResolveFixtureClub(1042).MobaTactics.GetPickPreferences(0).SequenceEqual(topPicks) &&
                replay.ResolveFixtureClub(1043).MobaTactics.BanPreferences.SequenceEqual(bans) &&
                replay.MobaBanPickMode == MobaBanPickMode.Hand,
                "Edits must not leak into another team with the same template or a new opening.");
        }

        private static void ValidatePlayerFixtureQueries(LegacyOpeningLeague league)
        {
            var finished = new HashSet<LegacyOpeningLeague.PlayerFixture>();
            Require(league.GetDuePlayerFixture(league.OpeningDate, finished.Contains) == null,
                "The opening-day preview must not gate Continue before the first match day.");
            foreach (var scheduled in league.FriendlyFixtures)
            {
                DateTime day = scheduled.Date.Date;
                var preview = league.GetNextPlayerFixture(day.AddDays(-1), finished.Contains);
                var due = league.GetDuePlayerFixture(day, finished.Contains);
                Require(due != null && due == preview && due.IsFriendly && due.BestOf == 1 &&
                    due.Date == scheduled.Date && due.Team1Id == scheduled.Team1Id && due.Team2Id == scheduled.Team2Id,
                    "Preview and the day gate must return the same scheduled BO1 and both original friendly sides, even before kickoff.");
                finished.Add(due);
                Require(league.GetDuePlayerFixture(day.AddHours(23), finished.Contains) == null,
                    "A completed friendly must not gate Continue again on the same day.");
            }

            var firstFriendly = league.FriendlyFixtures[0];
            Require(league.GetNextPlayerFixture(firstFriendly.Date.Date.AddDays(-30), _ => false)?.Date == firstFriendly.Date &&
                league.GetNextPlayerFixture(firstFriendly.Date.Date.AddDays(-31), _ => false) == null,
                "The original 31-day overview window includes today and day 30, but excludes day 31.");

            var next = league.GetNextPlayerFixture(league.FriendlyFixtures[1].Date, finished.Contains);
            var regularDate = new DateTime(2017, 2, 3, 11, 0, 0);
            var regular = league.RegularFixtures.Single(match => match.MatchId == 3);
            Require(next != null && next.RegularFixture is { } source && source.Equals(regular) &&
                next.Date == regularDate && next.BestOf == regular.MatchType &&
                next.Team1Id == league.ResolveFixtureClub(1043).Id && next.Team2Id == league.ResolveFixtureClub(1048).Id &&
                league.GetDuePlayerFixture(regularDate.AddDays(-1), finished.Contains) == null &&
                league.GetDuePlayerFixture(regularDate.Date, finished.Contains) == next &&
                league.GetDuePlayerFixture(regularDate.AddYears(1), finished.Contains) == null,
                "Once both friendlies finish, the next match must be the cross-month Mad Dog fixture with the player on side one and no cross-year date alias.");
        }

        private sealed class DraftRandom : System.Random
        {
            public readonly Queue<double> Samples = new();
            public int Rolls { get; private set; }

            public override double NextDouble()
            {
                Rolls++;
                return Samples.Dequeue();
            }
        }

        private static void ValidateManualDraftSuggestions(LegacyOpeningLeague league)
        {
            var draft = league.CreateDueMobaDraft(league.FriendlyFixtures[0].Date, _ => false);
            var opponent = league.Teams.Single(team => team.Id == draft.Fixture.Team2Id);
            var random = new System.Random(4455);
            using var lua = new LuaEnv();
            using var rules = LuaConfigLoader.LoadTable(lua,
                Resources.Load<TextAsset>("Configuration/LegacyOpening/CfgMOBASimChampions.lua"), "CfgChampions");
            var heroRoles = new Dictionary<int, HashSet<string>>();
            rules.ForEach<int, LuaTable>((id, row) =>
            {
                using (row)
                using (var roles = row.Get<LuaTable>("role"))
                {
                    var names = new HashSet<string>();
                    roles.ForEach<int, string>((_, role) => names.Add(role));
                    heroRoles.Add(id, names);
                }
            });
            (int Level, int Count, float SkillCost) Threat(int position)
            {
                var development = opponent.Members[position].Draft.Development;
                var values = heroRoles.Where(hero => !draft.PlayerBans.Contains(hero.Key) && !draft.OpponentBans.Contains(hero.Key))
                    .Select(hero => development.Skills.Where(skill => skill.HeroId == hero.Key ||
                        (skill.HeroId == 0 && hero.Value.Contains(skill.Character))).Select(skill => skill.Stars).DefaultIfEmpty().Max())
                    .ToArray();
                return (values.Max(), values.Count(level => level == values.Max()), development.SkillCost);
            }

            var initial = draft.GetHeroSuggestions(0);
            var initialWarnings = draft.GetBanWarningPositions();
            Require(initialWarnings.Count == 3 && initialWarnings.All(position =>
                    Enumerable.Range(0, 5).Except(initialWarnings).All(other => Threat(position).CompareTo(Threat(other)) >= 0)),
                "The first three warning positions must use maximum mastery, its count, and total skill cost in that order.");
            Require(initial.Count == 6 && initial.All(hero => hero.CanChoose) && initial[0].Level >= initial[5].Level,
                "The first manual ban must show six available opponent heroes ranked by mastery.");
            draft.ChooseHero(initial[0].HeroId);
            Require(draft.GetHeroSuggestions(0).All(hero => !hero.CanChoose),
                "Opponent turns may show the advice but cannot accept manual bans.");
            draft.AdvanceAutomatic(random);
            var next = draft.GetHeroSuggestions(0);
            Require(next.Select(hero => hero.HeroId).SequenceEqual(initial.Select(hero => hero.HeroId)) && !next[0].CanChoose &&
                next.Any(hero => hero.CanChoose), "A taken ban recommendation must stay in the six-card list and be disabled.");
            var warnings = draft.GetBanWarningPositions();
            var unmarked = Enumerable.Range(0, 5).Except(warnings);
            Require(initialWarnings.All(warnings.Contains) && warnings.Count(position =>
                    unmarked.All(other => Threat(position).CompareTo(Threat(other)) >= 0)) >= 3,
                "Each player ban must add the new leading threats without clearing warnings raised in earlier rounds.");
            draft.ChooseHero(next.First(hero => hero.CanChoose).HeroId);
            draft.AdvanceAutomatic(random);
            draft.ChooseHero(draft.GetHeroSuggestions(1).First(hero => hero.CanChoose).HeroId);
            draft.AdvanceAutomatic(random);

            var picks = draft.GetHeroSuggestions(0);
            Require(picks.Count == 6 && picks.All(hero => hero.CanChoose &&
                !draft.PlayerBans.Contains(hero.HeroId) && !draft.OpponentBans.Contains(hero.HeroId)),
                "Pick recommendations must omit unavailable heroes and refill the list to six.");
            draft.ChooseHero(picks[0].HeroId);
            draft.PassRemainingTurns();
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            var top = draft.PlayerPicks[0].Value;
            var options = draft.GetPlayerSkillSuggestions(0);
            Require(top.HeroId == picks[0].HeroId && options.Count > 0 && top.SkillIndex == options[0].Index &&
                options.All(option => option.Skill.HeroId == top.HeroId ||
                    (option.Skill.HeroId == 0 && heroRoles[top.HeroId].Contains(option.Skill.Character))),
                "Once finished, skill suggestions must belong to the actually picked hero and start with its default skill.");
            var choice = options[options.Count - 1];
            draft.SetPlayerSkill(0, choice.Index);
            Require(draft.PlayerPicks[0].Value.SkillEffectId == choice.Skill.EffectId,
                "Choosing a suggested skill must apply its original effect for the picked hero.");
        }

        private static void ValidateMobaDraft(LegacyOpeningLeague league)
        {
            var fixtureDates = league.FriendlyFixtures.Select(fixture => fixture.Date)
                .Append(new DateTime(2017, 2, 3)).ToArray();
            var firstDay = fixtureDates[0];
            var team = league.ResolveFixtureClub(1043);
            var preferences = team.MobaTactics.CreateBanDraft();
            var finished = new HashSet<LegacyOpeningLeague.PlayerFixture>();
            LegacyOpeningMobaDraft Open(DateTime day) => league.CreateDueMobaDraft(day, finished.Contains);
            void ExpectUnavailable(Action action)
            {
                try
                {
                    action();
                }
                catch (InvalidOperationException)
                {
                    return;
                }
                throw new InvalidOperationException("The draft accepted an action that must remain unavailable.");
            }
            ExpectUnavailable(() => Open(firstDay.AddDays(-1)));

            var draft = Open(firstDay);
            var opponent = league.Teams.Single(entry => entry.Id == draft.Fixture.Team2Id);
            Require(draft.Fixture.Team1Id == team.Id && draft.RequiresPlayerChoice &&
                draft.CurrentTurn is { IsPlayer: true, StarterPosition: null }, "A scheduled friendly must start with the owner's manual ban.");
            ExpectUnavailable(() => draft.AdvanceAutomatic(new System.Random(5)));
            RequireRejected(() => draft.ChooseHero(0), "heroId");
            draft.ChooseHero(7);
            ExpectUnavailable(() => draft.ChooseHero(8));

            var scripted = new DraftRandom();
            foreach (double roll in new[] { 0.76, 0.76, 0.76, 0.6 })
                scripted.Samples.Enqueue(roll);
            draft.AdvanceAutomatic(scripted);
            int opposingBan = draft.OpponentBans[0];
            Require(scripted.Rolls == 4 && opposingBan != 7,
                "The opposing auto-ban must use three 75% rolls before the 60% group, accept equality, and skip an existing ban.");
            RequireRejected(() => draft.ChooseHero(opposingBan), "heroId");

            draft.SetMode(MobaBanPickMode.CustomAuto);
            Require(!draft.RequiresPlayerChoice, "Switching from Manual to Custom Auto must release the current player turn.");
            int preferred = Enumerable.Range(1, 30).Last(id => id != 7 && id != opposingBan);
            team.MobaTactics.ApplyBanDraft(new[] { 0, opposingBan, 7, preferred });
            draft.AdvanceAutomatic(scripted);
            Require(draft.PlayerBans.SequenceEqual(new[] { 7, preferred }) && scripted.Rolls == 4,
                "Custom Auto must skip an empty slot and used heroes, then accept the next preference without a random draw.");

            var random = new System.Random(7789);
            draft.AdvanceAutomatic(random);
            scripted.Samples.Enqueue(0);
            draft.AdvanceAutomatic(scripted);
            Require(draft.PlayerBans.Count == 3 && scripted.Rolls == 5,
                "When every ban preference is empty or taken, Custom Auto must fall back to opponent mastery.");
            team.MobaTactics.ApplyBanDraft(preferences);
            draft.AdvanceAutomatic(random);
            int topPreference = team.MobaTactics.GetPickPreferences(0).First(id => id != 0 &&
                !draft.PlayerBans.Contains(id) && !draft.OpponentBans.Contains(id));
            draft.AdvanceAutomatic(random);
            Require(draft.PlayerPicks[0]?.HeroId == topPreference,
                "The first Custom Auto pick must use the top starter's first available preference.");
            int[] remainingPickOrder = { 10, 11, 1, 2, 12, 13, 3, 4, 14 };
            foreach (int originalSlot in remainingPickOrder)
            {
                Require(draft.CurrentTurn is { } turn && turn.IsPlayer == (originalSlot < 10) &&
                    turn.StarterPosition == originalSlot % 10, "The remaining pick turns must follow the original player/opponent order.");
                draft.AdvanceAutomatic(random);
            }
            VerifyDraft(draft, opponent);
            finished.Add(draft.Fixture);
            ExpectUnavailable(() => Open(firstDay));
            ExpectUnavailable(() => draft.AdvanceAutomatic(random));

            draft = Open(fixtureDates[1]);
            draft.SetMode(MobaBanPickMode.Hand);
            draft.PassRemainingTurns();
            ExpectUnavailable(() => draft.SetMode(MobaBanPickMode.CustomAuto));
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            VerifyDraft(draft, league.Teams.Single(entry => entry.Id == draft.Fixture.Team2Id));
            Require(league.MobaBanPickMode == MobaBanPickMode.Hand, "Passing the current draft must not change the default mode of later fixtures.");

            draft = Open(fixtureDates[2]);
            draft.SetMode(MobaBanPickMode.FullAuto);
            var fullAuto = new DraftRandom();
            fullAuto.Samples.Enqueue(0.75);
            draft.AdvanceAutomatic(fullAuto);
            Require(fullAuto.Rolls == 1 && draft.PlayerBans.Count == 1,
                "Full Auto must use the opponent mastery route, starting at rank zero on the inclusive 75% boundary.");
            while (!draft.IsComplete)
                draft.AdvanceAutomatic(random);
            VerifyDraft(draft, league.ResolveFixtureClub(1048));
            league.SetMobaBanPickMode(MobaBanPickMode.Hand);

            void VerifyDraft(LegacyOpeningMobaDraft completed, LegacyOpeningLeague.LeagueTeam other)
            {
                var picks = completed.PlayerPicks.Concat(completed.OpponentPicks).ToArray();
                Require(completed.IsComplete && completed.CurrentTurn == null &&
                    completed.PlayerBans.Count == 3 && completed.OpponentBans.Count == 3 &&
                    picks.All(pick => pick.HasValue) &&
                    completed.PlayerBans.Concat(completed.OpponentBans).Concat(picks.Select(pick => pick.Value.HeroId))
                        .Distinct().Count() == 16 &&
                    team.Members.Take(5).Concat(other.Members.Take(5)).Select(member => member.Id)
                        .SequenceEqual(picks.Select(pick => pick.Value.MemberId)),
                    "A completed draft must have six bans and ten unique, starter-bound picks and no remaining turn.");

                int position = Array.FindIndex(completed.PlayerPicks.ToArray(), pick => pick.Value.SkillIndex > 0);
                Require(position >= 0, "The seeded starters must have at least one picked hero with a default skill.");
                var assigned = completed.PlayerPicks[position].Value;
                var memberSkills = team.Members[position].Draft.Development.Skills;
                Require(assigned.SkillEffectId == memberSkills[assigned.SkillIndex - 1].EffectId,
                    "The stored skill index is the starter's one-based index, not the effect ID.");
                RequireRejected(() => completed.SetPlayerSkill(position, memberSkills.Count + 1), "skillIndex");
                completed.SetPlayerSkill(position, assigned.SkillIndex);
                Require(completed.PlayerPicks[position].Value.HeroId == assigned.HeroId &&
                    completed.PlayerPicks[position].Value.SkillEffectId == assigned.SkillEffectId,
                    "The finished draft must accept an applicable player skill without changing the hero.");
            }
        }

        private static void ValidateMediaPredictions(LegacyOpeningLeague league, LegacyOpeningLeague replay)
        {
            // The seeded opening's first fives are about 824.6 vs 615.4 / 605.7; both opponents fall in tier 1.
            var fixtures = league.FriendlyFixtures.Select(friendly => friendly.Date)
                .Append(new DateTime(2017, 2, 3)).Select(date => league.GetDuePlayerFixture(date, _ => false)).ToArray();
            const string media = "STRINGS.CONFIG.MEDIAPUBLICITY.MEDIA";
            const string copy = "STRINGS.UI.PREGAME.MEDIAPREDICTION.MEDIAPREDICTION";
            Require(fixtures.Select(league.GetMobaMediaPrediction).SequenceEqual(new[]
            {
                (media + "1", copy + "1", true),
                (media + "5", copy + "2", true),
                (media + "3", copy + "1", true),
            }), "Original media selection must use both local team IDs and the actual match date, and only the five starters' raw abilities.");
            var replayFixture = replay.GetNextPlayerFixture(replay.OpeningDate, _ => false);
            Require(replay.GetMobaMediaPrediction(replayFixture) == league.GetMobaMediaPrediction(fixtures[0]),
                "The seeded prediction must be reproducible and independent of the welcome mail setting.");
            RequireRejected(() => league.GetMobaMediaPrediction(replayFixture), "fixture");
        }

        private static void ValidatePlayerEdits(LegacyOpeningConfig config)
        {
            var club = new LegacyOpeningLeague.ClubIdentity("Test Club", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, club, gameSeed: 17729, unitySeed: 38467);
            league.SelectLeague(231);
            var original = league.ResolveFixtureClub(1043).Members;
            var edits = league.CapturePlayerEdits();
            edits[0] = new LegacyOpeningLeague.PlayerEdit("RiverScout", "Avery", "Shore", "CAN", "23.png");
            edits[1] = new LegacyOpeningLeague.PlayerEdit("tnnd", "Morgan", "tnnd", "CHN", "");
            edits[2] = new LegacyOpeningLeague.PlayerEdit("SecondRidge", "Robin", "Field", "CHN", "");
            Require(league.ResolveFixtureClub(1043).Members.SequenceEqual(original),
                "Editing a captured roster must not alter live players before Apply.");

            var rejected = league.ApplyPlayerEdits(edits);
            var applied = league.ResolveFixtureClub(1043).Members;
            var first = applied[0].Draft.PlayerIdentity;
            Require(rejected == (LegacyOpeningLeague.PlayerEditRejection.Nickname |
                LegacyOpeningLeague.PlayerEditRejection.LastName) &&
                applied.Skip(1).SequenceEqual(original.Skip(1)) && first.Nickname == "RiverScout" &&
                first.Name == "Shore Avery" && first.Nation == "CAN" && first.CustomFigure == "23.png" &&
                first.Region == original[0].Draft.PlayerIdentity.Region &&
                first.BirthDate == original[0].Draft.PlayerIdentity.BirthDate &&
                first.Figure == original[0].Draft.PlayerIdentity.Figure &&
                applied[0].Contract.Equals(original[0].Contract) && applied[0].Draft.Abilities == original[0].Draft.Abilities,
                "The sensitive-word filter must report every rejected field on the first invalid row, leave that row and " +
                "later rows unchanged, and preserve the already-applied identity without touching gameplay data.");

            var retry = league.CapturePlayerEdits();
            retry[2] = edits[2];
            Require(league.ApplyPlayerEdits(retry) == LegacyOpeningLeague.PlayerEditRejection.None &&
                league.ResolveFixtureClub(1043).Members[2].Draft.PlayerIdentity.Name == "Field Robin",
                "Retrying with valid names must apply the remaining identities.");
            league.Reroll();
            Require(league.ResolveFixtureClub(1043).Members[0].Draft.PlayerIdentity.Equals(first),
                "Player reroll must retain names, nationality and the custom portrait.");
            league.BackToLeagueSelection();
            Require(league.ResolveFixtureClub(1043).Members[0].Draft.PlayerIdentity.Name == original[0].Draft.PlayerIdentity.Name,
                "Back writes the entry-time name onto the restored AI member, not the player edit.");
            league.SelectLeague(231);
            league.ConfirmTeam();
            Require(league.ResolveFixtureClub(1043).Members[0].Draft.PlayerIdentity.Equals(first),
                "Re-entering the same league and confirming must keep the player's applied identity.");
        }

        private static void ValidateLeagueSelection(LegacyOpeningLeague league)
        {
            var options = league.LeagueOptions;
            Require(options.Select(o => (o.Level, o.Id, o.Abbreviation, o.TotalPrize, o.ChampionPrize)).SequenceEqual(new[]
            {
                (2, 231, "LTPL", 100000L, 50000L), (3, 221, "LSPL", 300000L, 150000L), (4, 211, "LPL", 900000L, 450000L)
            }) && options.All(o => o.ClubCount == 12 && o.SeasonStart == new DateTime(2017, 1, 1) &&
                o.SeasonEnd == new DateTime(2017, 6, 30) && o.RuleKey == "STRINGS.CONFIG.LEAGUE.RULE_LEAGUE1"),
                "The options must retain the original China MOBA league order, date range and championship prize.");
            var sprites = Resources.LoadAll<Sprite>("UI/league_logos");
            long[] expectedIds = { 21300034, 21300032, 21300030 };
            foreach (var (option, id) in options.Zip(expectedIds, (option, id) => (option, id)))
            {
                var sprite = sprites.Single(s => s.name == option.Icon);
                Require(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(sprite, out string guid, out long fileId) &&
                    guid == "3f72396c2837f644d8de88bd7c39ed7b" && fileId == id,
                    $"The original prefab sprite reference for {option.Abbreviation} was not preserved.");
            }
            var chart = league.GetLeagueSkillChart(231, 128f);
            float[] expected = Enumerable.Range(0, 5).Select(i =>
                league.Teams.Average(t => t.Members[i].Draft.Development.SkillCost) * 1.28f).ToArray();
            Require(chart.RoleWidths.Zip(expected, (a, b) => Math.Abs(a - b) < 0.0001f).All(same => same) &&
                Math.Abs(chart.TotalWidth - expected.Average()) < 0.0001f, "The AI skill chart must use all 12 clubs and five lineup slots.");
            Require(league.Teams.Select(t => t.BadgeFigure).Distinct().Count() > 1, "The AI clubs should not all use the same badge.");
            foreach (var team in league.Teams)
            {
                int[] parts = team.BadgeFigure.Split('_').Select(part => int.Parse(part, CultureInfo.InvariantCulture)).ToArray();
                Require(parts.Length == 6 && parts[0] is >= 1 and <= 2 && parts[1] is >= 1 and <= 6 &&
                    parts[2] is >= 0 and < 68 && parts[4] is >= 1 and <= 14 &&
                    team.Nation == "CHN" && !string.IsNullOrWhiteSpace(team.Region),
                    $"Club {team.ClubId} should generate an original-shaped badge and pick a region.");
                var (secondary, mark) = (parts[3], parts[5]);
                bool paletteMatch = (parts[2] % 17) switch
                {
                    0 => secondary is >= 0 and < 17 && mark is >= 34 and < 51,
                    1 => secondary is >= 0 and < 34 && mark is >= 34 and < 51,
                    3 => secondary is >= 34 and < 51 && mark is >= 0 and < 34,
                    4 => secondary is >= 34 and < 51 && mark is >= 0 and < 17,
                    _ => secondary == 0 && mark == 0
                };
                Require(paletteMatch, $"Club {team.ClubId} did not use the original badge contrast branches.");
            }
        }

        private static void ValidateStarterRoster(LegacyOpeningConfig config)
        {
            UnityEngine.Random.State ambient = UnityEngine.Random.state;
            var generator = new LegacyStarterRoster(config, gameSeed: 17729, unitySeed: 38467);
            var starters = generator.CreateInitial();
            var rerolled = generator.Reroll(starters);
            foreach (var starter in starters.Concat(rerolled))
                Require(LegacyRosterPortraits.ResolveFace(starter.PlayerIdentity.Figure).Head != null,
                    $"Cannot resolve generated roster figure {starter.PlayerIdentity.Figure}.");
            Require(UnityEngine.Random.state.Equals(ambient), "Generating a draft must not advance the scene RNG.");
            Require(starters.Select(s => s.TemplateId).SequenceEqual(
                new[] { 2231004, 2232004, 2233004, 2234004, 2235004 }), "Initial player draft did not inherit the original seat templates.");

            var top = starters[0];
            float[] weights = { 0.5f, 1f, 0.6f, 0.8f, 0.85f };
            Require(top.Abilities.Count == weights.Length &&
                top.Abilities.Select((a, i) => a >= 43f * weights[i] * 0.9f && a <= 45f * weights[i]).All(valid => valid),
                "The original top template requires the 43-45 ability band scaled by five role weights and jitter.");
            Require(top.Fans >= 40000 && top.Fans < 50000 && top.BodyEndurance == 0 && top.MentalEndurance == 0,
                "The initial top template must retain its fans and endurance ranges.");
            Require(starters.All(s => s.PlayerIdentity.Nation == "CHN" && !string.IsNullOrEmpty(s.PlayerIdentity.Region) &&
                config.FirstNames.Contains(s.PlayerIdentity.FirstName) && config.LastNames.Contains(s.PlayerIdentity.LastName) &&
                config.Nicknames.Contains(s.PlayerIdentity.Nickname) && s.PlayerIdentity.Figure.StartsWith("head", StringComparison.Ordinal)),
                "Starter identity must use the original name and portrait rules and the player's nation.");
            Require(LegacyOpeningConfig.StartDate.Year - top.PlayerIdentity.BirthDate.Year is >= 17 and <= 23,
                "The initial top player's recorded age must be 17-23.");
            Require(top.Growth.ExperienceMax == 25 && top.Growth.Endurance is >= 10 and <= 20 &&
                top.Growth.Patience is >= 1 and <= 3 && top.Growth.ConversationPoolId == 1 &&
                top.Growth.Personality is >= 1f and < 151f &&
                new[] { 2, 3, 5, 6, 8, 9, 11, 12 }.Contains(top.Growth.ContractAttitudeId),
                "The original top template must retain its inclusive growth and contract attitude choices.");
            var topGoal = top.Growth.PotentialGoals.Single();
            Require(topGoal.Target == 205 && topGoal.ClaimId is >= 200001 and <= 200006,
                "Template 2231004 must convert the original 41.25 to 41 before scaling and choose a Low claim.");
            var topClaims = top.Growth.TeamClaims;
            Require(topClaims.Count == 2 && topClaims[0] == 101001 &&
                new[] { 101002, 101004, 101005, 101006, 101007, 101008, 101009 }.Contains(topClaims[1]),
                "Template 2231004 must expand one team requirement preset to its referenced claims.");
            Require(starters[4].Growth.PotentialGoals.Single().ClaimId != 200004,
                "Low claim 200004 explicitly excludes Support.");
            ValidateTraits(top);
            ValidateTopSpecialization(top);
            ValidateOpeningContracts(config.Contracts, top);

            string[] roles = { "Top", "Jungle", "Mid", "Adc", "Support" };
            Require(rerolled.Select(s => s.Positions.Single()).SequenceEqual(roles) &&
                rerolled.Select(s => s.PlayerIdentity).SequenceEqual(starters.Select(s => s.PlayerIdentity)),
                "The original reroll allocates one starter per role without rerolling identity.");
            var replay = new LegacyStarterRoster(config, gameSeed: 17729, unitySeed: 38467);
            var replayInitial = replay.CreateInitial();
            Require(starters.Zip(replayInitial, SameStarter).All(same => same), "Identical migration seeds must reproduce the initial draft.");
            var replayTeamInit = new LegacyStarterRoster(config, gameSeed: 17729, unitySeed: 38467).CreateTeamInitDraft();
            Require(rerolled.Zip(replayTeamInit, SameStarter).All(same => same),
                "Entering team setup must apply the original automatic first reroll.");
            RequireRejected(() => replay.Reroll(Array.Empty<LegacyStarterRoster.Starter>()), "current");

            var schemeSignatures = new System.Collections.Generic.HashSet<string>();
            bool sawFractionalPreset = false;
            bool sawEmptyPreset = false;
            for (int seed = 0; seed < 24; seed++)
            {
                var sampleGenerator = new LegacyStarterRoster(config, seed, unitySeed: 38467);
                var sample = sampleGenerator.Reroll(starters);
                string signature = string.Concat(sample.Select(s => (s.TemplateId % 10).ToString(CultureInfo.InvariantCulture))
                    .OrderBy(t => t, StringComparer.Ordinal));
                Require(signature == "12233" || signature == "33455" || signature == "36677",
                    $"The five choices must come from one original reroll scheme, not mixed schemes: {signature}.");
                schemeSignatures.Add(signature);
                foreach (var member in sample)
                    ValidateTraits(member);
                var sampleTop = sample[0];
                ValidateTopSpecialization(sampleTop);
                if (sampleTop.TemplateId == 2691011)
                {
                    var goals = sampleTop.Growth.PotentialGoals;
                    Require(goals.Select(g => g.Target).SequenceEqual(new[] { Math.Max(245, sampleTop.Potential),
                        Math.Max(320, sampleTop.Potential) }) && goals[0].ClaimId is >= 210001 and <= 210006 &&
                        goals[1].ClaimId is >= 230001 and <= 230006,
                        "Template 2691011 must preserve both rounded growth targets and their original claim difficulties.");
                    sawFractionalPreset = true;
                }
                else if (sampleTop.TemplateId is 2691012 or 2691013)
                {
                    Require(sampleTop.Growth.PotentialGoals.Count == 0,
                        "The original all-Undefined preset must not retain an old breakthrough after a reroll.");
                    sawEmptyPreset = true;
                }
            }
            Require(schemeSignatures.Count == 3, "Different seeds should exercise all three original reroll schemes.");
            Require(sawFractionalPreset && sawEmptyPreset, "The reroll samples must cover both growth presets.");
        }

        private static void ValidateTraits(LegacyStarterRoster.Starter starter)
        {
            int budget = 0;
            int lastGroup = 0;
            foreach (int trait in starter.Growth.Traits)
            {
                int groupOrder = trait is >= 11 and <= 18 ? 1 : trait is >= 1 and <= 4 ? 2 : trait == 21 ? 3 : 0;
                int weight = trait is 1 or 12 ? -1 : trait is 3 or 4 or 13 or 15 or 21 ? 1 : 0;
                budget += weight;
                Require(groupOrder > lastGroup && budget <= 1,
                    "The common trait pool must respect the original group order and signed budget.");
                lastGroup = groupOrder;
            }
            Require(lastGroup > 0, "The common trait pool must assign at least the original fallback trait.");
        }

        private static void ValidateTopSpecialization(LegacyStarterRoster.Starter starter)
        {
            var development = starter.Development;
            var actual = development.Skills.Select(skill => (skill.Stars, Specified: skill.HeroId > 0)).ToArray();
            var last = (1, false);
            bool matches = starter.TemplateId switch
            {
                2691012 or 2691013 => actual.SequenceEqual(new[] { (2, true), last }),
                2691016 => actual.Length is 3 or 4 && actual.SkipLast(2).All(s => s == (3, true)) &&
                    actual[^2] == (2, false) && actual[^1] == last,
                _ => actual.SequenceEqual(Enumerable.Repeat((2, true), 5).Append(last))
            };
            Require(matches, $"Template {starter.TemplateId} did not use its original TOP specialization pool.");
            Require(development.Skills.All(skill => skill.Type == "MeleeAttack" &&
                skill.EffectId is >= 301 and <= 304 && skill.Character is "Fighters" or "Tank"),
                "The original TOP pool must resolve fighter and tank effects against the champion skill catalog.");
            float expectedCost = starter.TemplateId switch
            {
                2691012 or 2691013 => 6,
                2691016 => 8 + (actual.Length - 2) * 5,
                _ => 18
            };
            Require(development.SkillCost == expectedCost && development.Capacity is >= 60 and <= 100,
                "The skill cost must use the original separate costs for specified-hero and character skills.");
            Require(development.Styles.Count <= 1 && development.Styles.All(style =>
                style.StartsWith("moba.style", StringComparison.Ordinal)) && development.AbilityAging.Count == 0,
                "This draft draws at most one original style and does not roll aging before age 24.");
        }

        private static void ValidateOpeningContracts(LegacyOpeningContracts contracts, LegacyStarterRoster.Starter top)
        {
            var start = LegacyOpeningConfig.StartDate;
            var contract = contracts.CreatePlayer(top, start);
            Require(contract.Seasons == 2 && contract.StartDate == start && contract.DayCount == 342 &&
                contract.EndDate == new DateTime(2017, 12, 27), "The player starts with the original two-season contract.");
            float stars = top.Abilities.Aggregate(0f, (sum, a) => sum + a) / 5 * 1.35f / 20;
            Require(stars is >= 1.8f and < 2.8f, "The original sample top must exercise the 1.8-star valuation band.");
            long expectedValue = (long)((4f + (stars - 1.8f) * 0.6f * 10f + top.Fans * 0.01f / 10000) * 10000);
            Require(contract.PlayerValue == expectedValue && contract.MonthlySalary == expectedValue / 84 + 400 &&
                contract.Penalty == contract.MonthlySalary * 6,
                "The original valuation drives monthly salary and the original penalty multiplier.");
            Require(Enumerable.Range(1, 4).Select(n => contracts.GetDayCount(start, n))
                .SequenceEqual(new[] { 162, 342, 527, 707 }), "All four original AI contract terms must keep the original duration.");
            Require(contracts.GetDayCount(new DateTime(2017, 1, 1), 1) == 180 &&
                contracts.GetDayCount(new DateTime(2017, 4, 1), 1) == 90 &&
                contracts.GetDayCount(new DateTime(2017, 4, 2), 1) == 269 &&
                contracts.GetDayCount(new DateTime(2017, 7, 3), 1) == 177 &&
                contracts.GetDayCount(new DateTime(2017, 11, 1), 1) == 241 &&
                contracts.GetDayCount(new DateTime(2020, 1, 1), 3) == 546,
                "Season start, the half-season threshold, and the leap-year crossing must behave as in Unity 5.");
            RequireRejected(() => contracts.GetDayCount(start, 0), "seasons");
        }

        private static bool SameStarter(LegacyStarterRoster.Starter a, LegacyStarterRoster.Starter b) =>
            a.PlayerIdentity.Equals(b.PlayerIdentity) && a.TemplateId == b.TemplateId &&
            a.Fans == b.Fans && a.Potential == b.Potential && a.Abilities.SequenceEqual(b.Abilities) &&
            a.Growth.Personality == b.Growth.Personality && a.Growth.Traits.SequenceEqual(b.Growth.Traits) &&
            a.Growth.TeamClaims.SequenceEqual(b.Growth.TeamClaims) && a.Growth.PotentialGoals.SequenceEqual(b.Growth.PotentialGoals) &&
            a.Development.Capacity == b.Development.Capacity && a.Development.Skills.SequenceEqual(b.Development.Skills) &&
            a.Development.Styles.SequenceEqual(b.Development.Styles) && a.Development.AbilityAging.SequenceEqual(b.Development.AbilityAging);

        private static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        private static void RequireRejected(Action action, string parameter)
        {
            try
            {
                action();
            }
            catch (ArgumentException error) when (error.ParamName == parameter)
            {
                return;
            }
            throw new InvalidOperationException($"Opening configuration accepted invalid '{parameter}'.");
        }

        private static void RequireUnsupported(Action action)
        {
            try
            {
                action();
            }
            catch (NotSupportedException)
            {
                return;
            }
            throw new InvalidOperationException("The opening accepted team setup for an unmigrated league.");
        }
    }
}
