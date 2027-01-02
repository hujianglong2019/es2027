using System;
using System.Globalization;
using System.Linq;
using static ESportsClub.Club.LegacyOriginalRecords;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOriginalManager
    {
        [Serializable]
        internal sealed class Employee
        {
            public int id, type, nation, salary, value, patience, attitude, conversation;
            public string name, region, portrait;
            public long birth;
            public float[] abilities;
            public int[] skills, functions, claims;
            public Contract[] contracts;
        }

        [Serializable]
        internal sealed class Preference
        {
            public int mail;
            public bool value;
        }

        public Employee[] employees;
        public string secretaryName, secretaryPortrait;
        public int secretaryNation, coachPositions, analystPositions;
        public bool tutorial;
        public Preference[] mailEnabled, autoConfirm;

        private static Employee ReadEmployee(Row member, int role, int club, int expected)
        {
            var data = member.Child("_data", "StaffData");
            if (data.Integer("id") != expected || data.Integer("clubID") != club || data.Integer("type") != role ||
                !DateTime.TryParseExact(data.Text("birth", 10), "yyyy.M.d", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var birth))
                throw Invalid("staff identity");
            return new Employee
            {
                id = expected, type = role, nation = data.Integer("nation"), name = data.Text("name"),
                region = Optional(data, "region"), portrait = data.Text("head"), birth = birth.Ticks,
                salary = checked((int)Money(data, "salary")), value = data.Integer("value"),
                patience = data.Integer("patience"), attitude = data.Integer("contractAttitude"),
                conversation = data.Integer("conversationPoolID"), abilities = Ratings(data, "ability"),
                skills = Numbers(data, "skillPool", 64), functions = Numbers(data, "functionPool", 64),
                claims = Numbers(data, "teamClaim", 64),
                contracts = Rows(member, "_contracts", 128).Select(item => ReadContract(item, expected)).ToArray()
            };
        }

        private void ReadAdministration(Row game, int club)
        {
            // The staff database retains former employees. Only the manager's roster identifies current hires.
            var pool = Entries(game, "_staff", 8192).ToDictionary(row => row.Child("_data", "StaffData").Integer("id"));
            var staff = game.Child("_staffManager", "EMStaffManager");
            Employee EmployeeAt(int id, int role) => pool.TryGetValue(id, out var member)
                ? ReadEmployee(member, role, club, id) : throw Invalid("staff number");
            employees = staff.List("coaches", 8).Select(id => EmployeeAt(Number(id), 1))
                .Concat(staff.List("observers", 16).Select(id => EmployeeAt(Number(id), 2))).ToArray();
            coachPositions = staff.Integer("_coachPositionNum");
            analystPositions = staff.Integer("_observerPositionNum");
            // EMGame.Secretary creates the default staff record on first access.
            // A club saved before visiting that screen still serializes a null field.
            if (game.Value("_secretary") == null)
            {
                secretaryName = LegacyOpeningLeague.DefaultSecretaryName;
                secretaryNation = 0; // EMNation.NONE
                secretaryPortrait = "secretary_1.png";
            }
            else
            {
                var secretary = game.Child("_secretary", "EMStaff").Child("_data", "StaffData");
                secretaryName = secretary.Text("name");
                secretaryNation = secretary.Integer("nation");
                secretaryPortrait = secretary.Text("head");
            }
            tutorial = game.Has("_tutorial") && game.Value("_tutorial") is true;
            var settings = game.Has("_gameSetting") ? game.Child("_gameSetting", "EMGameSetting") : null;
            Preference[] Preferences(string field) => settings == null ? Array.Empty<Preference>() :
                settings.Pairs(field, 256).Select(pair => new Preference
                {
                    mail = pair.Integer("key"),
                    value = pair.Value("value") is bool value ? value : throw Invalid("mail preference")
                }).ToArray();
            mailEnabled = Preferences("_emailEnable");
            autoConfirm = Preferences("_emailAuto");
        }
    }
}
