using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Role = ESportsClub.Club.LegacyOpeningStaff.Role;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningStaffRecruitment
    {
        [Serializable]
        internal sealed class Unlock
        {
            public long dayTicks;
            public Role role;
            public int[] slots;
            public int methodId;
            public bool delivered, read, confirmed;
            internal DateTime Day => new(dayTicks);
            internal bool Pending => delivered && !confirmed;
            internal Email Type => methodId == 0 ? Email.StaffPositionUnlock : Email.StaffRecruitStyleUnlock;
            internal int MailId => methodId != 0 ? methodId : (int)role * 8 + slots[0];

            internal string Subject
            {
                get
                {
                    string job = role == Role.Coach ? LegacyTitleGameSettings.Localize("教练", "Coach")
                        : LegacyTitleGameSettings.Localize("分析师", "Analyst");
                    return job + (methodId == 0 ? LegacyTitleGameSettings.Localize("席位解锁", " slot unlocked") :
                        LegacyTitleGameSettings.Localize("招募方式解锁", " recruitment method unlocked"));
                }
            }

            internal bool Confirm()
            {
                if (!Pending)
                    return false;
                confirmed = read = true;
                return true;
            }
        }

        private static readonly Role[] UnlockRoles = { Role.Coach, Role.Observer };
        private readonly List<Unlock> unlocks = new();
        private readonly HashSet<(Role, int)> seenSlots = new();
        private readonly HashSet<int> seenMethods = new();
        private DateTime? unlockBaseline;

        internal IEnumerable<Unlock> VisibleUnlocks(DateTime day) => unlocks.Where(item =>
            item.delivered && item.Day <= day.Date && (item.Pending || item.Day >= day.Date.AddDays(-30)));

        internal string UnlockBody(Unlock item)
        {
            if (item.methodId != 0)
            {
                var method = FindMethod(item.methodId);
                return LegacyTitleGameSettings.Localize($"现可通过{method.Tier}招募{method.RoleName}。",
                    $"{method.DisplayTier} recruitment unlocked for {(method.Role == Role.Coach ? "coaches" : "analysts")}.");
            }
            string role = item.role == Role.Coach ? "教练" : "分析师";
            if (LegacyTitleGameSettings.English)
                return $"{(item.role == Role.Coach ? "Coach" : "Analyst")} slots unlocked: {string.Join(", ", item.slots.Select(index => index + 1))}.";
            return $"已解锁{role}席位 {string.Join("、", item.slots.Select(index => index + 1))}。";
        }

        private IEnumerable<int> AvailableSlots(Role role, DateTime day) =>
            Enumerable.Range(1, role == Role.Coach ? 1 : 4).Where(index => league.IsStaffSlotUnlocked(role, index, day));

        private void SetUnlockBaseline(DateTime day)
        {
            unlockBaseline = day.Date;
            foreach (Role role in UnlockRoles)
                foreach (int index in AvailableSlots(role, day))
                    seenSlots.Add((role, index));
            foreach (var method in Methods.Where(method => IsAvailable(method, day)))
                seenMethods.Add(method.Id);
        }

        internal void AdvanceStaffUnlocks(DateTime day)
        {
            if (!unlockBaseline.HasValue)
                SetUnlockBaseline(league.OpeningDate);
            if (day.Date <= unlockBaseline.Value)
                return;

            foreach (Role role in UnlockRoles)
            {
                int[] slots = AvailableSlots(role, day).Where(index => seenSlots.Add((role, index))).ToArray();
                if (slots.Length != 0)
                    Add(new Unlock { role = role, slots = slots, dayTicks = day.Date.Ticks });
            }
            foreach (var method in Methods.Where(method => !seenMethods.Contains(method.Id) && IsAvailable(method, day) && seenMethods.Add(method.Id)))
                Add(new Unlock { role = method.Role, methodId = method.Id, dayTicks = day.Date.Ticks });

            void Add(Unlock item)
            {
                item.delivered = league.Settings.IsEmailEnabled(item.Type);
                unlocks.Add(item);
            }
        }

        internal void RestoreUnlocks(Saved saved, DateTime day)
        {
            if (saved?.unlockBaselineTicks is not > 0)
            {
                if (saved?.unlocks is { Length: > 0 })
                    throw new InvalidDataException("Missing staff unlock baseline.");
                SetUnlockBaseline(day);
                return;
            }
            if (saved.unlockBaselineTicks < league.OpeningDate.Ticks || saved.unlockBaselineTicks > day.Date.Ticks ||
                saved.unlockBaselineTicks % TimeSpan.TicksPerDay != 0)
                throw new InvalidDataException("Invalid staff unlock baseline.");

            SetUnlockBaseline(new DateTime(saved.unlockBaselineTicks));
            long previous = saved.unlockBaselineTicks;
            foreach (var item in saved.unlocks ?? Array.Empty<Unlock>())
            {
                if (item == null || item.dayTicks < previous || item.dayTicks <= saved.unlockBaselineTicks ||
                    item.dayTicks > day.Date.Ticks || item.dayTicks % TimeSpan.TicksPerDay != 0 ||
                    !UnlockRoles.Contains(item.role) || item.read && !item.delivered || item.confirmed && !item.read)
                    throw new InvalidDataException("Invalid staff unlock notification.");
                if (item.methodId == 0)
                {
                    var eligible = AvailableSlots(item.role, item.Day).ToHashSet();
                    if (item.slots is not { Length: > 0 } ||
                        item.slots.Any(index => !eligible.Contains(index) || !seenSlots.Add((item.role, index))))
                        throw new InvalidDataException("Invalid staff position unlock.");
                }
                else
                {
                    var method = FindMethod(item.methodId);
                    if (method == null || method.Role != item.role || item.slots is { Length: > 0 } ||
                        !IsAvailable(method, item.Day) || !seenMethods.Add(item.methodId))
                        throw new InvalidDataException("Invalid staff recruitment method unlock.");
                }
                unlocks.Add(item);
                previous = item.dayTicks;
            }
        }
    }
}
