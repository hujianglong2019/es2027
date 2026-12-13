using System;
using System.Collections.Generic;
using System.Linq;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int CareerSocialHistoryLimit = 10;
        private static readonly string[] CareerSocialTitles =
        {
            "初级用户", "社交新人", "社交新人", "初级达人", "初级达人", "初级达人", "中级达人", "中级达人"
        };

        [Serializable]
        internal struct CareerSocialNotice
        {
            public int day, second, level, change;
            public string post;
        }

        internal int CareerSocialLevel => SocialLevelForFans(CareerFans);
        internal int CareerSocialNextLevel => CareerSocialLevel < FanSalaryThresholds.Length
            ? FanSalaryThresholds[CareerSocialLevel] : 0;
        internal string CareerSocialTitle => CareerSocialTitles[CareerSocialLevel - 1];
        internal IEnumerable<CareerSocialNotice> CareerSocialHistory => SocialNotices(current).Reverse();

        internal string CareerSocialCopy(CareerSocialNotice notice)
        {
            var when = Original.Starts.AddDays(2 + notice.day).AddSeconds(notice.second);
            string message = notice.level == 0
                ? $"{Substitute(notice.post)}　{notice.change:+0;-0;0}粉丝"
                : $"{(notice.change > 0 ? "升级到" : "降级到")} {notice.level}　{CareerSocialTitles[notice.level - 1]}";
            return $"{when:MM/dd HH:mm}　{message}";
        }

        private static int SocialLevelForFans(int fans) =>
            Array.FindLastIndex(FanSalaryThresholds, threshold => Math.Max(0, fans) >= threshold) + 1;
        private static CareerSocialNotice[] SocialNotices(Checkpoint save) =>
            save.calendar.socialNotices ?? Array.Empty<CareerSocialNotice>();

        private static void RecordCareerSocialNotices(Checkpoint previous, ref Checkpoint next)
        {
            int day = next.calendar.dayOffset;
            // Shop checkout spends fans through AddResource in the original, with no rank notice.
            if (day < 1 || ShopPurchases(previous).Length != ShopPurchases(next).Length)
                return;

            int fans = TotalCareerFans(previous), finalFans = TotalCareerFans(next);
            var outings = Receipts(next);
            int existing = Receipts(previous).Length;
            if (finalFans == fans && existing == outings.Length)
                return;

            var notices = new List<CareerSocialNotice>(SocialNotices(previous));
            foreach (var receipt in outings.Skip(existing))
            {
                var effect = OutingNodesById.Value[receipt.node];
                if (effect.operation != OutingEffect.Fans)
                    continue;
                if (!string.IsNullOrEmpty(effect.notice))
                    AppendSocialNotice(notices, receipt.day, effect.Evening ? 2 : 1, 0, (int)receipt.amount, effect.notice);
                AppendRankChange(notices, receipt.day, effect.Evening ? 2 : 1, fans, fans + (int)receipt.amount);
                fans += (int)receipt.amount;
            }
            int slot = previous.node is "evening3:free" or FriendlyCloseNode ? 2 : IsAfternoon(previous.node) ? 1 : 0;
            AppendRankChange(notices, day, slot, fans, finalFans);
            if (notices.Count > CareerSocialHistoryLimit)
                notices.RemoveRange(0, notices.Count - CareerSocialHistoryLimit);
            next.calendar.socialNotices = notices.Count > 0 ? notices.ToArray() : next.calendar.socialNotices;
        }

        private static void AppendRankChange(List<CareerSocialNotice> notices, int day, int slot, int before, int after)
        {
            int source = SocialLevelForFans(before), destination = SocialLevelForFans(after);
            if (source != destination)
                AppendSocialNotice(notices, day, slot, destination, Math.Sign(destination - source), null);
        }

        private static void AppendSocialNotice(List<CareerSocialNotice> notices, int day, int slot, int level, int change, string post)
        {
            // Reuse the original posting windows without consuming the gameplay random sequence.
            int start = (slot == 0 ? 8 : slot == 1 ? 15 : 19) * 3600;
            int seconds = (slot == 0 ? 7 : 4) * 3600;
            var seed = new System.Random(day * 97 + slot * 11 + notices.Count);
            int second = start + seed.Next(seconds);
            if (notices.Count > 0 && notices[^1].day == day && notices[^1].second >= second)
                second = notices[^1].second + seed.Next(60, 241);
            notices.Add(new CareerSocialNotice { day = day, second = second, level = level, change = change, post = post });
        }

        private static bool ValidSocialNotices(Checkpoint save)
        {
            var notices = SocialNotices(save);
            if (notices.Length > CareerSocialHistoryLimit)
                return false;
            int day = 0, second = 0;
            foreach (var notice in notices)
            {
                if (notice.day < 1 || notice.day < day || notice.day > save.calendar.dayOffset ||
                    notice.second < 8 * 3600 || notice.second >= 24 * 3600 ||
                    notice.day == day && notice.second <= second || notice.level < 0 || notice.level > CareerSocialTitles.Length)
                    return false;
                if (notice.level == 0 ? string.IsNullOrEmpty(notice.post) :
                    !string.IsNullOrEmpty(notice.post) || notice.change is not (-1 or 1))
                    return false;
                day = notice.day;
                second = notice.second;
            }
            return true;
        }
    }
}
