using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using Original = ESportsClub.Club.LegacyOriginalManager;
using Roster = ESportsClub.Club.LegacyStarterRoster;
using Tactics = ESportsClub.Club.LegacyOpeningMobaTactics;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningLeague
    {
        internal Original OriginalManager { get; private set; }

        private int ActivePlayerSlot => OriginalManager == null ? openingConfig.PlayerSlotIndex :
            openingConfig.ClubSlots.Count - 1 - OriginalManager.firstSlot;

        internal static LegacyOpeningLeague FromOriginal(Original original)
        {
            var game = original.project switch
            {
                "MOBA" => LegacyOpeningConfig.Game.MOBA,
                "FPS" => LegacyOpeningConfig.Game.FPS,
                _ => throw new InvalidDataException("Unsupported manager game.")
            };
            if (!Enum.IsDefined(typeof(LegacyOpeningConfig.Finance), original.finance) ||
                original.originalCopyId?.Length != 64)
                throw new InvalidDataException("Invalid manager source.");
            var config = LegacyOpeningConfig.Load(original.nation, game, 2, (LegacyOpeningConfig.Finance)original.finance);
            var club = new ClubIdentity(original.clubName, original.manager, original.badge, original.nation, original.region);
            int Seed(int index) => int.Parse(original.originalCopyId.Substring(index, 7),
                NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            var league = new LegacyOpeningLeague(config, club, Seed(0), Seed(7));
            league.BindOriginal(original, new DateTime(original.day));
            league.SelectLeague(original.competition);
            league.ConfirmTeam();
            league.StartOriginalCalendar();
            return league;
        }

        internal void BindOriginal(Original original, DateTime checkpointDay)
        {
            RequireStage(OpeningStage.LeagueSelection);
            if (original == null)
                return;
            var date = new DateTime(original.day);
            if (original.originalCopyId?.Length != 64 || !original.originalCopyId.All(Uri.IsHexDigit) ||
                original.nation != config.Nation || original.project != GameType.ToString() ||
                original.finance != (int)FinanceLevel || original.start != OpeningDate.Ticks ||
                date < OpeningDate || date != date.Date || date > checkpointDay ||
                (original.HasSeasons ? GameType != LegacyOpeningConfig.Game.MOBA || date >= Summer2018StartDate
                    : date >= NextSeasonStartDate) ||
                original.squad?.Length != Tactics.StarterCount || original.squad.Any(row => row == null) ||
                original.squad.Select(row => row.id).Distinct().Count() != original.squad.Length ||
                original.lineup == null || !original.lineup.OrderBy(i => i).SequenceEqual(Enumerable.Range(0, original.squad.Length)) ||
                !CanStartInLeague(original.competition) || !original.HasSeasons &&
                (original.competition != original.registeredCompetition || original.firstSlot != original.seasonSlot) ||
                (uint)original.firstSlot >= config.ClubSlots.Count ||
                original.cupPoints < 0 || original.hasCredit && original.credit < 0 ||
                original.history == null || original.history.Length > 512 || original.history.Any(game => game == null) ||
                original.mailEnabled == null || original.mailEnabled.Any(item => item == null) ||
                original.autoConfirm == null || original.autoConfirm.Any(item => item == null) ||
                original.HasSeasons && (original.transactions == null || original.sponsorScores == null))
                throw new InvalidDataException("Unsupported manager date, roster or division.");
            if (GameType == LegacyOpeningConfig.Game.FPS &&
                (original.instructions?.Length != 3 || original.instructions.Any(value => value is < 0 or > 4)))
                throw new InvalidDataException("Invalid original FPS team instructions.");
            if (original.sponsorScores is { } scores)
            {
                int previous = OpeningDate.Year * 100 + OpeningDate.Month - 1;
                foreach (var row in scores)
                {
                    if (row == null || row.month <= previous || row.month % 100 is < 1 or > 12 ||
                        row.month > date.Year * 100 + date.Month || row.points < 0)
                        throw new InvalidDataException("Invalid or duplicate monthly sponsor score.");
                    previous = row.month;
                }
                _ = scores.Sum(row => row.points);
            }
            FinanceLedger.BindHistory(original);
            OriginalManager = original;
            replacedTeam = PlayerSlot;
            Balance = original.funds;
            CupPoints = original.cupPoints;
            foreach (var setting in original.mailEnabled)
                if (Enum.IsDefined(typeof(LegacyOpeningSettings.EmailType), setting.mail))
                    Settings.SetEmailEnabled((LegacyOpeningSettings.EmailType)setting.mail, setting.value);
            foreach (var setting in original.autoConfirm)
                if (Enum.IsDefined(typeof(LegacyOpeningSettings.EmailType), setting.mail))
                    Settings.SetEmailAutoConfirmed((LegacyOpeningSettings.EmailType)setting.mail, setting.value);
            ManagerTutorial.SetEnabled(original.tutorial);
            if (original.hasFacilities)
                Construction.BindOriginal(original);
        }

        private Roster.Starter OriginalStarter(Original.Player player)
        {
            if (player.positions == null || player.positions.Length == 0 || player.abilities?.Length is not (5 or 12) ||
                player.abilities.Any(value => !float.IsFinite(value)) || player.endurance < 0 ||
                player.contracts == null || player.contracts.Length == 0 || player.skills == null ||
                player.targets == null || player.potentialClaims == null ||
                player.relationIds?.Length != player.relationValues?.Length || player.relationIds == null)
                throw new InvalidDataException("Unsupported manager player.");
            var identity = new Roster.Identity(player.first, player.last, player.nickname, player.display,
                player.figure, LegacyRosterPortraits.OriginalPlayer(player.customFigure),
                LegacyOriginalSavePreview.OriginalNation(player.nation),
                player.region, new DateTime(player.birth));
            var goals = player.targets.Select((target, index) => new Roster.PotentialGoal(
                index < player.potentialClaims.Length ? player.potentialClaims[index] : null, target)).ToArray();
            var growth = new Roster.Growth(player.experienceLimit, player.maximum, player.personality, player.patience,
                player.attitude, player.conversation, player.claims, player.traits, goals);
            string[] roles = { "", "Fighters", "Master", "Assassin", "Tank", "Shooter", "Support" };
            // An older roster can reference a different champion catalog. Keep inactive records in the
            // original snapshot, never grant another hero the skill or bind an absent icon in the draft.
            var supported = player.skills.Where(item => item.hero == 0 || DevelopmentRules.ContainsChampion(item.hero)).ToArray();
            var skills = supported.Select(item => new Roster.HeroSkill(DevelopmentRules.LaneSkill(item.effect).Type,
                item.stars, item.effect, item.hero, roles[item.character], item.hidden)).ToArray();
            var specialization = new Roster.Specialization(skills, player.capacity,
                supported.Sum(item => DevelopmentRules.Cost(item.stars, item.hero != 0)), player.styles, player.aging);
            // EMTeamMember.abilityNew migrates the first five values of the pre-skill FPS vector.
            var abilities = player.abilities.Take(5).ToArray();
            return new Roster.Starter(identity, player.template, player.positions, abilities, player.potential,
                player.fans, player.body, player.mind, growth, specialization).WithTraining(abilities, player.endurance);
        }

        private void ApplyOriginalTeam()
        {
            var state = OriginalManager;
            if (StartingLeagueId != state.competition || !state.HasSeasons && RegularFixtures[0].SeasonId != state.registeredSeason)
                throw new InvalidDataException("Original registration does not match the league.");
            var ids = state.squad.Select((row, index) => (row.id, local: firstPlayerMemberId + index))
                .ToDictionary(pair => pair.id, pair => pair.local);
            var members = state.squad.Select(source =>
            {
                var draft = OriginalStarter(source);
                var terms = source.contracts.Where(contract => contract.start <= state.day)
                    .OrderByDescending(contract => contract.start).First();
                var contract = new LegacyOpeningContracts.Terms(new DateTime(terms.start), terms.seasons, terms.days,
                    openingConfig.Contracts.PlayerValue(draft), terms.salary, terms.penalty, terms.roster == 0,
                    terms.matchBonus, terms.seasonBonus);
                if (terms.days < 1 || terms.salary < 0 || terms.penalty < 0 || contract.EndDate.Ticks < state.day)
                    throw new InvalidDataException("Invalid current manager contract.");
                var relations = new Dictionary<int, float>();
                for (int i = 0; i < source.relationIds.Length; i++)
                    if (ids.TryGetValue(source.relationIds[i], out var teammate))
                        relations.Add(teammate, source.relationValues[i]);
                return new LeagueMember(ids[source.id], PlayerTeam.Id, draft, contract, source.experience,
                    source.personality, draft.Growth.TeamClaims, new ReadOnlyDictionary<int, float>(relations));
            }).ToArray();
            PlayerSlot = PlayerTeam.WithMembers(state.lineup.Select(index => members[index]).ToArray());
            playerDraft = Array.AsReadOnly(PlayerTeam.Members.Select(member => member.Draft).ToArray());
            entryPlayerNames = playerDraft.Select(member => member.PlayerIdentity.Name).ToArray();
            if (GameType == LegacyOpeningConfig.Game.MOBA)
            {
                SetMobaBanPickMode((Tactics.BanPickMode)state.draftMode);
                var tactics = PlayerTeam.MobaTactics;
                // Leave a gap in the active order for retired heroes. The source snapshot
                // retains their original IDs just as it does for unavailable signature skills.
                if (state.bans?.Length != 6 || state.preferences?.Length != Tactics.StarterCount ||
                    state.preferences.Any(row => row?.values?.Length != 9) ||
                    state.instructions == null || state.instructions.Length < Tactics.OpeningInstructionCount)
                    throw new InvalidDataException("Incomplete original pick and ban settings.");
                int[] ActiveOrder(int[] order) => order.Select(id => id < 0
                    ? throw new InvalidDataException("Invalid original champion.")
                    : id == 0 || DevelopmentRules.ContainsChampion(id) ? id : 0).ToArray();
                tactics.ApplyBanDraft(ActiveOrder(state.bans));
                for (int i = 0; i < Tactics.StarterCount; i++)
                    tactics.RestorePickPreferences(i, ActiveOrder(state.preferences[i].values));
                for (int i = 0; i < Tactics.OpeningInstructionCount; i++)
                {
                    var kind = (Tactics.Instruction)i;
                    tactics.SetInstructionOption(kind, state.instructions[i] - Tactics.InstructionRange(kind).Min);
                }
            }
            ApplyOriginalStaff();
            RestoreOriginalFriendlies();
            RestoreOriginalResults();
        }

        private void ApplyOriginalStaff()
        {
            var source = OriginalManager;
            if (source.employees == null || source.employees.Any(employee => employee.type is not (1 or 2)) ||
                source.employees.Select(employee => employee.id).Distinct().Count() != source.employees.Length)
                throw new InvalidDataException("Invalid original appointments.");
            Secretary = new LegacyOpeningStaff.IdentityEdit(0, LegacyOpeningStaff.Role.Secretary, source.secretaryName,
                LegacyOriginalSavePreview.OriginalNation(source.secretaryNation),
                LegacyRosterPortraits.OriginalStaff(LegacyOpeningStaff.Role.Secretary, source.secretaryPortrait));
            Coach = Appointment(1, ref coaches);
            Observer = Appointment(2, ref observers);

            LegacyOpeningStaff.Appointment? Appointment(int role, ref LegacyOpeningStaff[] pool)
            {
                var employee = source.employees.SingleOrDefault(person => person.type == role);
                if (employee == null)
                    return null;
                var terms = employee.contracts.Where(item => item.start <= source.day).OrderByDescending(item => item.start).First();
                var start = new DateTime(terms.start);
                if (terms.salary < 0 || terms.days < 1 || terms.penalty < 0 || start.AddDays(terms.days).Ticks < source.day)
                    throw new InvalidDataException("Invalid original staff contract.");
                var staff = openingConfig.Staff.RestoreOriginal(employee);
                pool = pool.Where(item => item.Id != staff.Id).Append(staff).ToArray();
                return new LegacyOpeningStaff.Appointment(staff, PlayerTeam.Id, start, terms.seasons, terms.days,
                    terms.salary, terms.penalty);
            }
        }

        private void RestoreOriginalResults()
        {
            var source = OriginalManager;
            if (source.history.Length != 0 && GameType != LegacyOpeningConfig.Game.MOBA)
                throw new InvalidDataException("Unsupported FPS match history.");
            if (source.HasSeasons)
            {
                RestoreOriginalSeasons();
                return;
            }
            foreach (var game in source.history)
            {
                if (game == null || (uint)game.number >= RegularFixtures.Count)
                    throw new InvalidDataException("Invalid original match number.");
                RestoreOriginalRegular(RegularFixtures[game.number], game, source.seasonSlot);
            }
        }

        internal bool OriginalAiMatch(int season, int match) =>
            ArchivedDivision(season) != null ||
            OriginalManager != null && OriginalManager.registeredSeason == season &&
            OriginalManager.history.Any(game => game.number == match && game.first != OriginalManager.seasonSlot);
    }
}
