using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XLua;
using static ESportsClub.Club.LegacyOpeningConfig;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;

namespace ESportsClub.Club
{
    // EMGame sends 408 separately from the secretary's cash and points receipt.
    internal sealed class LegacyOpeningCupChampion
    {
        internal readonly struct Rule
        {
            internal readonly float MinStars, MaxStars, Morale;
            internal readonly int PotentialPerAbility;

            internal Rule(LuaTable row)
            {
                const string table = "CfgTeamMemberExtraPotential";
                MinStars = (float)Number(row, "star", table);
                MaxStars = (float)Number(row, "starMax", table);
                Morale = (float)Number(row, "morale", table);
                // UIEmailContentItemExtraPotential.OnConfirm casts before multiplying, including AREA's 2.5.
                PotentialPerAbility = (int)Number(row, "potentialAdd", table);
                if (MinStars < 0 || MaxStars < MinStars || PotentialPerAbility < 1 || Morale <= 0)
                    throw new InvalidDataException("Invalid champion reward tier.");
            }
        }

        internal static Dictionary<string, Rule> Load(LuaTable scope)
        {
            using var rows = Table(scope, "CfgTeamMemberExtraPotential", "CfgTeamMember.lua");
            var rules = new Dictionary<string, Rule>();
            rows.ForEach<string, LuaTable>((key, row) =>
            {
                using (row) rules.Add(row.Get<string>("cupLevel"), new Rule(row));
            });
            return rules;
        }

        [Serializable]
        internal struct Candidate
        {
            public int id, gain;
            public string name, position;
            public float stars;
        }

        [Serializable]
        internal struct Saved
        {
            public int cupId, choice, ceiling;
            public long day, answered;
            public bool read;
            public Candidate[] lineup;
        }

        internal sealed class Letter
        {
            internal Saved Data;
            internal readonly string CupName;
            internal readonly float Morale;
            internal DateTime Day => new(Data.day);
            internal int Key => checked(Data.cupId * 10000 + Day.Year);
            internal bool Pending => Data.answered == 0;

            internal Letter(Saved data, string cupName, Rule rule) =>
                (Data, CupName, Morale) = (data, cupName, rule.Morale);

            internal Saved Copy()
            {
                var saved = Data;
                saved.lineup = (Candidate[])Data.lineup.Clone();
                return saved;
            }
        }

        private readonly LegacyOpeningLeague league;
        private readonly Dictionary<(int Cup, int Year), Letter> letters = new();
        private DateTime restoredThrough;

        internal LegacyOpeningCupChampion(LegacyOpeningLeague state) => league = state;
        internal bool Pending => letters.Values.Any(item => item.Pending);
        internal int Unread => letters.Values.Count(item => !item.Data.read);
        internal IEnumerable<Letter> Visible(DateTime day) => letters.Values
            .Where(item => item.Day <= day.Date && (item.Pending || item.Day >= day.Date.AddDays(-30)))
            .OrderByDescending(item => item.Day).ThenBy(item => item.Data.cupId);

        internal void Queue(LegacyOpeningCupRewards.Catalog.Cup cup, Rule rule, DateTime day)
        {
            day = day.Date;
            if (day <= restoredThrough || day < league.OpeningDate || letters.ContainsKey((cup.Id, day.Year)) ||
                !league.Settings.IsEmailEnabled(Email.PlayerExtraPotential)) return;
            var choices = league.PlayerTeam.Members.Take(5).Select(player =>
            {
                var draft = player.Draft;
                float stars = draft.GetOverallRating(league.RatingMagnification) / 20f;
                var state = league.Training.PotentialFor(player.Id);
                bool finished = state.stage is LegacyOpeningTraining.PotentialStage.Closed or
                    LegacyOpeningTraining.PotentialStage.Expired || state.level >= draft.Growth.PotentialGoals.Count;
                bool qualified = stars >= rule.MinStars && stars <= rule.MaxStars && finished &&
                    draft.GetOverallAbility() >= draft.Potential;
                return new Candidate
                {
                    id = player.Id, name = draft.PlayerIdentity.Nickname, position = draft.Positions[0], stars = stars,
                    gain = qualified ? checked(rule.PotentialPerAbility * draft.Abilities.Count) : 0
                };
            }).ToArray();
            if (choices.Length == 0) return;
            var data = new Saved { cupId = cup.Id, day = day.Ticks, lineup = choices };
            letters.Add((cup.Id, day.Year), new Letter(data, cup.Name, rule));
        }

        // Choice zero declines the award. Positive choices are one-based and keep the original card order.
        internal bool Answer(Letter letter, int choice, DateTime today)
        {
            if (letter == null || !letter.Pending || today.Date < letter.Day || choice < 0 ||
                choice > letter.Data.lineup.Length || !letters.TryGetValue((letter.Data.cupId, letter.Day.Year),
                    out var known) || letter != known) return false;
            if (choice > 0)
            {
                var candidate = letter.Data.lineup[choice - 1];
                var member = league.AllPlayerMembers.FirstOrDefault(item => item.Id == candidate.id);
                if (member == null) return false;
                if (candidate.gain == 0)
                    league.TeamRelations.GrantCupMorale(member.Id, letter.Morale);
                else
                {
                    int ceiling = checked(member.Draft.Potential + candidate.gain);
                    league.ReplaceOwnedMember(member, member.WithDraft(member.Draft.WithPotential(ceiling)));
                    letter.Data.ceiling = ceiling;
                }
            }
            letter.Data.choice = choice;
            letter.Data.answered = today.Date.Ticks;
            letter.Data.read = true;
            return true;
        }

        internal Saved[] Capture() => letters.Values.Select(item => item.Copy()).ToArray();

        internal void Restore(Saved[] saved, DateTime day, LegacyOpeningConfig config)
        {
            // Replaying a finished cup while loading a pre-408 checkpoint must never issue another award.
            restoredThrough = day.Date;
            if (saved == null) return;
            foreach (var entry in saved)
            {
                if (entry.day < league.OpeningDate.Ticks || entry.day > restoredThrough.Ticks ||
                    entry.day % TimeSpan.TicksPerDay != 0 || !config.CupRewards.TryFind(entry.cupId, 1, out var cup) ||
                    !config.ChampionRules.TryGetValue(cup.Type, out var rule) || entry.lineup is not { Length: > 0 and <= 5 } ||
                    entry.lineup.Select(p => p.id).Distinct().Count() != entry.lineup.Length ||
                    entry.choice < 0 || entry.choice > entry.lineup.Length ||
                    (entry.answered == 0 ? entry.choice != 0 : !entry.read || entry.answered < entry.day ||
                        entry.answered > restoredThrough.Ticks || entry.answered % TimeSpan.TicksPerDay != 0))
                    throw new InvalidDataException("Invalid champion reward letter.");
                int count = league.PlayerTeam.Members[0].Draft.Abilities.Count;
                int unit = rule.PotentialPerAbility * count;
                foreach (var row in entry.lineup)
                    if (string.IsNullOrWhiteSpace(row.name) || string.IsNullOrWhiteSpace(row.position) ||
                        !float.IsFinite(row.stars) || row.stars < 0 || row.gain != 0 &&
                        (row.gain != unit || row.stars < rule.MinStars || row.stars > rule.MaxStars))
                        throw new InvalidDataException("Invalid champion reward candidate.");
                bool raised = entry.choice != 0 && entry.lineup[entry.choice - 1].gain > 0;
                if (raised ? entry.ceiling < unit : entry.ceiling != 0)
                    throw new InvalidDataException("Invalid champion potential receipt.");
                var record = entry;
                record.lineup = (Candidate[])entry.lineup.Clone();
                var letter = new Letter(record, cup.Name, rule);
                if (!letters.TryAdd((entry.cupId, letter.Day.Year), letter))
                    throw new InvalidDataException("Duplicate champion reward letter.");
            }
        }

        // Training restores its own challenge ceiling first. Receipts carry the final ceiling, never a replayed gain.
        internal int RestoreCeiling(int id, int ordinary)
        {
            int limit = ordinary;
            foreach (var letter in letters.Values.Where(item => item.Data.ceiling > 0 &&
                         item.Data.lineup[item.Data.choice - 1].id == id).OrderBy(item => item.Data.ceiling))
            {
                int gain = letter.Data.lineup[letter.Data.choice - 1].gain;
                if ((long)letter.Data.ceiling > (long)limit + gain)
                    throw new InvalidDataException("Champion reward exceeds the earned potential.");
                limit = Math.Max(limit, letter.Data.ceiling);
            }
            return limit;
        }
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningCupChampion championAwards;
        internal LegacyOpeningCupChampion ChampionAwards => championAwards ??= new LegacyOpeningCupChampion(this);
        internal void RestoreChampionAwards(LegacyOpeningCupChampion.Saved[] saved, DateTime day) =>
            ChampionAwards.Restore(saved, day, config);
        internal LegacyOpeningCupChampion.Saved[] CaptureChampionAwards() => championAwards?.Capture();
    }
}
