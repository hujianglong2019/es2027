using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ESportsClub.Club;
using UnityEngine;

namespace ESportsClub.Editor
{
    public static class LegacyOpeningCommunicationValidation
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public static void Run()
        {
            var league = NewLeague(17729);
            object communication = Read(league, "Communication");
            var options = ((IEnumerable)communication.GetType().GetProperty("TrainingOptions", Static).GetValue(null))
                .Cast<(int, int)>().ToArray();
            Require(options.SequenceEqual(new[] { (3, 7), (5, 11), (7, 15) }), "Original 3/5/7 training duration and costs.");

            object firstTraining = null, trade = null;
            DateTime day = league.OpeningDate;
            for (int i = 0; i < 35 && (firstTraining == null || trade == null); i++)
            {
                day = day.AddDays(1);
                var arrived = ((IEnumerable)Invoke(communication, "AdvanceThrough", day)).Cast<object>().ToArray();
                firstTraining = arrived.FirstOrDefault(offer => Name(offer, "Kind") == "Training") ?? firstTraining;
                trade ??= arrived.FirstOrDefault(offer => Name(offer, "Kind") == "Trade" &&
                    Entries(offer, "Requested").Any(item => Name(item, "Kind") == "Money") &&
                    Entries(offer, "Offered").Any(item => Name(item, "Kind") == "Experience") &&
                    string.IsNullOrEmpty((string)Invoke(communication, "TradeBlocker", Id(offer), day)));
            }
            Require(firstTraining != null && trade != null, "Scheduled original invitations include actual cash-for-experience.");
            ValidateLanguage(communication, firstTraining);
            Require(league.Teams.Any(team => team.ClubId == (int)Read(trade, "ClubId")) &&
                Date(firstTraining, "ExpiresOn") == Date(firstTraining, "OfferedOn").AddDays(30),
                "Same-league club and original request validity.");
            Require(Flag(communication, "HasPending") && (int)Read(communication, "UnreadCount") > 0,
                "Invitations generate a mandatory mailbox entry.");
            Require((bool)Invoke(communication, "TryDefer", Id(firstTraining)) &&
                Flag(firstTraining, "IsDeferred") && Name(firstTraining, "Status") == "Waiting",
                "Defer clears the reply obligation without discarding the request.");
            var deferredSave = Invoke(communication, "Capture");
            Invoke(communication, "Restore", JsonUtility.FromJson(JsonUtility.ToJson(deferredSave), deferredSave.GetType()), day);
            firstTraining = Entries(communication, "Offers").Single(entry => Id(entry) == Id(firstTraining));
            trade = Entries(communication, "Offers").Single(entry => Id(entry) == Id(trade));
            Require(Flag(firstTraining, "IsDeferred") && Name(firstTraining, "Status") == "Waiting",
                "Deferred training still awaits a response after reload.");
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.Communication_Train, true);
            league.Settings.SetEmailAutoConfirmed(LegacyOpeningSettings.EmailType.Communication_Trade, true);
            Require(!Flag(communication, "HasPending") && Name(firstTraining, "Status") == "Waiting",
                "Automatic mail confirmation leaves transaction authorization with the player.");
            league.Settings.SetEmailEnabled(LegacyOpeningSettings.EmailType.Communication_Trade, false);
            Require(!(bool)Invoke(communication, "IsMailVisible", trade) && Name(trade, "Status") == "Waiting",
                "Mail settings hide notification while retaining the offer.");

            var cash = Entries(trade, "Requested").First(item => Name(item, "Kind") == "Money");
            var experience = Entries(trade, "Offered").First(item => Name(item, "Kind") == "Experience");
            int recipient = (int)Read(experience, "MemberId");
            int originalRecipient = recipient;
            int index = Array.FindIndex(Entries(trade, "Offered"), entry => Name(entry, "Kind") == "Experience");
            recipient = league.Teams.Single(team => team.Name == "Communication Validation").Members
                .First(m => m.Id != originalRecipient && m.Experience < m.Draft.Growth.ExperienceMax).Id;
            Require(!(bool)Invoke(communication, "TryChooseTradeRecipient", Id(trade), day, index, -1) &&
                !(bool)Invoke(communication, "TryChooseTradeRecipient", Id(trade), day, -1, recipient) &&
                !(bool)Invoke(communication, "TryChooseTradeRecipient", Id(firstTraining), day, index, recipient) &&
                !(bool)Invoke(communication, "TryChooseTradeRecipient", Id(trade), Date(trade, "ExpiresOn"), index, recipient) &&
                (bool)Invoke(communication, "TryChooseTradeRecipient", Id(trade), day, index, recipient),
                "Only an outstanding trade can redirect incoming player resources to an actual squad member.");
            var redirected = Invoke(communication, "Capture");
            Invoke(communication, "Restore", JsonUtility.FromJson(JsonUtility.ToJson(redirected), redirected.GetType()), day);
            firstTraining = Entries(communication, "Offers").Single(entry => Id(entry) == Id(firstTraining));
            trade = Entries(communication, "Offers").Single(entry => Id(entry) == Id(trade));
            var after = Entries(trade, "Offered")[index];
            Require((int)Read(after, "MemberId") == recipient && (float)Read(after, "Amount") == (float)Read(experience, "Amount"),
                "Changing a recipient must survive reload without changing the trade's value.");
            float beforeExp = Member(league, recipient).Experience;
            long beforeCash = league.Balance;
            int id = Id(trade);
            var financeKind = Read(league, "FinanceLedger").GetType().GetNestedType("Kind", BindingFlags.NonPublic);
            Invoke(league, "PostCash", day, Enum.Parse(financeKind, "Payroll"), -beforeCash, "Balance fixture");
            Require(!(bool)Invoke(communication, "TryAcceptTrade", id, day, null) && league.Balance == 0 &&
                Member(league, recipient).Experience == beforeExp && Name(trade, "Status") == "Waiting",
                "Insufficient funds leave both parties and the pending trade untouched.");
            Invoke(league, "PostCash", day, Enum.Parse(financeKind, "Sponsorship"), beforeCash, "Balance fixture");
            Require((bool)Invoke(communication, "TryAcceptTrade", id, day, null) &&
                league.Balance == beforeCash - (long)(float)Read(cash, "Amount") &&
                Member(league, recipient).Experience > beforeExp && Name(trade, "Status") == "Accepted",
                "Accepted trade debits actual money and applies real roster experience.");
            Require(!(bool)Invoke(communication, "TryAcceptTrade", id, day, null),
                "A settled trade cannot debit twice.");
            Require(!(bool)Invoke(communication, "TryChooseTradeRecipient", id, day, index, originalRecipient) &&
                (int)Read(Entries(trade, "Offered")[index], "MemberId") == recipient,
                "A completed trade must retain its actual recipient.");

            int trained = Member(league, recipient).Experience < Member(league, recipient).Draft.Growth.ExperienceMax
                ? recipient : league.Teams.First(team => team.Name == "Communication Validation").Members.First(member => member.Id != recipient).Id;
            if ((string)Invoke(communication, "TrainingMemberBlocker", trained, 7) != "")
                trained = league.Teams.First(team => team.Name == "Communication Validation").Members.First(member =>
                    (string)Invoke(communication, "TrainingMemberBlocker", member.Id, 7) == "").Id;
            int focus = -(int)Read(firstTraining, "TargetHeroRole");
            int beforeEndurance = Member(league, trained).Draft.Endurance;
            int beforeUnderstanding = (int)Invoke(communication, "HeroUnderstanding", trained, focus);
            var selectionType = communication.GetType().GetNestedType("TrainingSelection", BindingFlags.NonPublic);
            var selection = Activator.CreateInstance(selectionType, Instance, null,
                new object[] { trained, new[] { focus } }, null);
            var selections = Array.CreateInstance(selectionType, 1);
            selections.SetValue(selection, 0);
            Require((bool)Invoke(communication, "TryAcceptTraining", Id(firstTraining), day, 7, selections, null) &&
                Member(league, trained).Draft.Endurance == beforeEndurance - 15 &&
                (bool)Invoke(communication, "IsTraining", trained),
                "Training acceptance debits original endurance and prevents duplicate joint training.");
            Require((int)Invoke(communication, "HeroUnderstanding", trained, focus) == beforeUnderstanding,
                "No early reward on acceptance.");
            void CheckLastPlan()
            {
                var plan = ((IEnumerable)Invoke(communication, "PreviousTrainingPlan")).Cast<object>().Single();
                var team = league.Teams.Single(entry => entry.Name == "Communication Validation");
                int slot = Array.IndexOf(new[] { "Top", "Jungle", "Mid", "Adc", "Support" },
                    Member(league, trained).Draft.Positions[0]);
                Require(slot >= 0 && (int)Read(plan, "MemberId") == team.Members[slot].Id &&
                    Entries(plan, "HeroIds").Cast<int>().SequenceEqual(new[] { focus }),
                    "Quick training remembers the targets for the current starter at that position.");
            }
            CheckLastPlan();
            Require((string)Invoke(communication, "TrainingMemberBlocker", trained, 3) != "",
                "An active participant must not be enrolled again through a previous plan.");

            var saved = Invoke(communication, "Capture");
            string json = JsonUtility.ToJson(saved);
            var reloaded = JsonUtility.FromJson(json, saved.GetType());
            Invoke(communication, "Restore", reloaded, day);
            Require(JsonUtility.ToJson(Invoke(communication, "Capture")) == json, "Active request, credit and plans round trip.");
            CheckLastPlan();
            var oldPlan = JsonUtility.FromJson(json, saved.GetType());
            oldPlan.GetType().GetField("plans", Instance).SetValue(oldPlan, null);
            Invoke(communication, "Restore", oldPlan, day);
            CheckLastPlan();
            Require(JsonUtility.ToJson(Invoke(communication, "Capture")) == json,
                "Existing saves recover the training plan from the accepted offer.");
            var completion = day.AddDays(7);
            Invoke(communication, "AdvanceThrough", completion.AddDays(-1));
            Require((bool)Invoke(communication, "IsTraining", trained), "Training stays in progress before its due date.");
            Invoke(communication, "AdvanceThrough", completion);
            object finished = Entries(communication, "Offers").Single(entry => Id(entry) == Id(firstTraining));
            int afterUnderstanding = (int)Invoke(communication, "HeroUnderstanding", trained, focus);
            Require(Name(finished, "Status") == "Completed" && !((bool)Invoke(communication, "IsTraining", trained)) &&
                afterUnderstanding > beforeUnderstanding &&
                Entries(finished, "Rewards").Any(entry => Name(entry, "Kind") == "HeroUnderstanding"),
                "Training pays the original focus-role reward at completion.");
            Invoke(communication, "MarkCompletionRead", Id(finished));
            Require(Flag(finished, "IsCompletionRead") && Flag(communication, "HasPending") &&
                (bool)Invoke(communication, "TryAcknowledgeCompletion", Id(finished)) && !Flag(communication, "HasPending"),
                "The optional read mark and mandatory confirmation on training completion are independent.");
            var completedSave = Invoke(communication, "Capture");
            Invoke(communication, "Restore", JsonUtility.FromJson(JsonUtility.ToJson(completedSave), completedSave.GetType()), completion);
            Invoke(communication, "AdvanceThrough", completion);
            Require((int)Invoke(communication, "HeroUnderstanding", trained, focus) == afterUnderstanding,
                "Reload and repeated date tick do not pay training twice.");

            CheckLastPlan();
            var pending = Entries(communication, "Offers").First(entry => Name(entry, "Status") == "Waiting");
            var expiry = Date(pending, "ExpiresOn");
            Invoke(communication, "AdvanceThrough", expiry);
            Require(Name(pending, "Status") == "Expired" && !(bool)Invoke(communication, "TryDecline", Id(pending), expiry, null),
                "Thirty days elapse and outdated requests cannot be actioned.");
            var finalSave = Invoke(communication, "Capture");
            Invoke(communication, "Restore", JsonUtility.FromJson(JsonUtility.ToJson(finalSave), finalSave.GetType()), expiry);
            Require(Entries(communication, "Offers").Any(entry => Name(entry, "Status") == "Expired") &&
                Entries(communication, "Offers").Any(entry => Name(entry, "Status") == "Completed"),
                "The response history remains after reload.");

            var old = NewLeague(17729);
            object oldCommunication = Read(old, "Communication");
            Invoke(oldCommunication, "Restore", null, old.OpeningDate.AddDays(35));
            Require(Entries(oldCommunication, "Offers").Length == 0 && !Flag(oldCommunication, "HasPending"),
                "Older checkpoints do not backfill expired mail or credit charges.");
            VerifyCupPointRestore();
            Debug.Log($"Original club communication validation passed; trade {id}, training {Id(finished)}, focus reward {afterUnderstanding - beforeUnderstanding}.");
        }

        private static void ValidateLanguage(object communication, object training)
        {
            const string key = "ESC2027.Language";
            bool present = PlayerPrefs.HasKey(key);
            int original = PlayerPrefs.GetInt(key);
            var view = communication.GetType().Assembly.GetType("ESportsClub.Club.LegacyOpeningCommunicationView", true);
            string Focus() => (string)view.GetMethod("TrainingFocus", Static).Invoke(null, new[] { training });
            var status = view.GetMethod("StatusLabel", Static);
            string[] Labels() => Enum.GetValues(Read(training, "Status").GetType()).Cast<object>()
                .Select(value => (string)status.Invoke(null, new[] { value })).ToArray();
            string Blocker() => (string)Invoke(communication, "TrainingMemberBlocker", -1, 3);
            var card = communication.GetType().Assembly.GetType("ESportsClub.Club.LegacyOpeningTeamActivityCard", true);
            var catalog = card.GetField("Copy", Static).GetValue(null);
            var labels = (IDictionary)catalog.GetType().GetProperty("Value").GetValue(catalog);
            string Activity(string name) => (string)card.GetMethod("Localize", Static).Invoke(null, new object[] { name });
            string Relation(int value) => (string)card.GetMethod("RelationName", Static).Invoke(null, new object[] { value });
            var before = JsonUtility.ToJson(Invoke(communication, "Capture"));
            try
            {
                PlayerPrefs.SetInt(key, 0);
                string chinese = Focus();
                Require(chinese.Contains("经验重点") && Labels().First() == "待回复" && Blocker().Contains("本俱乐部"),
                    "Chinese training focus, invitation state and player eligibility.");
                PlayerPrefs.SetInt(key, 1);
                Require(labels.Count == 52 && labels.Keys.Cast<string>().All(name =>
                    Activity(name) != name && Activity(name).Length > 0 &&
                    !Activity(name).Any(character => character >= '\u4e00' && character <= '\u9fff')) &&
                    Enumerable.Range(-2, 5).Select(Relation).SequenceEqual(new[] { "Hostile", "Cold", "Neutral", "Friendly", "Close" }),
                    "Activity cards, coach options and mail must share all translated names and descriptions.");
                Require(Focus().StartsWith("XP focus: ") && Focus().Contains("Knowledge: ") &&
                    !Focus().Any(character => character >= '\u4e00' && character <= '\u9fff') &&
                    Labels().SequenceEqual(new[] { "Pending", "In progress", "Accepted", "Declined", "Expired", "Completed" }) &&
                    Blocker() == "Only club members can join training.", "English training and trade states.");
                PlayerPrefs.SetInt(key, 0);
                Require(labels.Keys.Cast<string>().All(name => Activity(name) == (string)labels[name]) &&
                    Relation(-2) == "恶劣" && Relation(2) == "亲密", "Activity labels must switch back without reloading.");
                Require(Focus() == chinese && JsonUtility.ToJson(Invoke(communication, "Capture")) == before,
                    "Switching language must not read, defer or accept an invitation.");
            }
            finally
            {
                if (present) PlayerPrefs.SetInt(key, original);
                else PlayerPrefs.DeleteKey(key);
            }
        }

        private static void VerifyCupPointRestore()
        {
            var league = NewLeague(17729);
            object communication = Read(league, "Communication");
            Invoke(league, "EarnCupPoints", 120);
            DateTime day = league.OpeningDate;
            object offer = null;
            for (int i = 0; i < 49 && offer == null; i++)
            {
                day = day.AddDays(1);
                var added = ((IEnumerable)Invoke(communication, "AdvanceThrough", day)).Cast<object>();
                offer = added.FirstOrDefault(entry => Entries(entry, "Requested").Any(resource =>
                    Name(resource, "Kind") == "CupPoints") &&
                    string.IsNullOrEmpty((string)Invoke(communication, "TradeBlocker", Id(entry), day)));
            }
            Require(offer != null, "A populated club can receive actual requests for cup points.");
            var points = Entries(offer, "Requested").Single(entry => Name(entry, "Kind") == "CupPoints");
            int amount = (int)(float)Read(points, "Amount");
            Require((bool)Invoke(communication, "TryAcceptTrade", Id(offer), day, null) && league.CupPoints == 120 - amount,
                "The original currency debit actually changes the available cup points.");
            var checkpoint = Invoke(communication, "Capture");
            var loaded = NewLeague(17729);
            Invoke(loaded, "EarnCupPoints", 120);
            object loadedCommunication = Read(loaded, "Communication");
            var serialized = JsonUtility.FromJson(JsonUtility.ToJson(checkpoint), checkpoint.GetType());
            Invoke(loadedCommunication, "Restore", serialized, day);
            Invoke(loadedCommunication, "Restore", serialized, day);
            Require(loaded.CupPoints == league.CupPoints,
                "An existing checkpoint stores earned points separately and replays accepted communication spending once.");
        }

        private static LegacyOpeningLeague NewLeague(int seed)
        {
            var config = LegacyOpeningConfig.Load("CHN", LegacyOpeningConfig.Game.MOBA, 2, LegacyOpeningConfig.Finance.Normal);
            var identity = new LegacyOpeningLeague.ClubIdentity("Communication Validation", "Manager", "1_1_1_1_1_1", "CHN", "Zhejiang");
            var league = new LegacyOpeningLeague(config, identity, seed, 1729);
            league.SelectLeague(config.LeagueId);
            league.ConfirmTeam();
            return league;
        }

        private static LegacyOpeningLeague.LeagueMember Member(LegacyOpeningLeague league, int id) =>
            ((IEnumerable)Read(league, "AllPlayerMembers")).Cast<LegacyOpeningLeague.LeagueMember>().Single(member => member.Id == id);

        private static object[] Entries(object target, string member) => ((IEnumerable)Read(target, member)).Cast<object>().ToArray();
        private static object Read(object target, string member) => target.GetType().GetProperty(member, Instance).GetValue(target);
        private static string Name(object target, string member) => Read(target, member).ToString();
        private static bool Flag(object target, string member) => (bool)Read(target, member);
        private static DateTime Date(object target, string member) => (DateTime)Read(target, member);
        private static int Id(object target) => (int)Read(target, "Id");

        private static object Invoke(object target, string method, params object[] arguments) =>
            target.GetType().GetMethods(Instance).Single(candidate => candidate.Name == method &&
                candidate.GetParameters().Length == arguments.Length &&
                candidate.GetParameters().Select((parameter, index) => arguments[index] == null ||
                    parameter.ParameterType.IsInstanceOfType(arguments[index])).All(matches => matches)).Invoke(target, arguments);

        private static void Require(bool valid, string message)
        {
            if (!valid)
                throw new InvalidOperationException(message);
        }
    }
}
