using System;
using System.Collections.Generic;
using System.Linq;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        internal const int CareerSocialHistoryLimit = 10;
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
        internal string CareerSocialTitle => SocialTitle(CareerSocialLevel);
        internal static string SocialTitle(int level) => Localize(CareerSocialTitles[level - 1], level switch
        {
            1 => "New user",
            <= 3 => "Newcomer",
            <= 6 => "Rising creator",
            _ => "Established creator"
        });

        // Saves contain the original post. Resolve it only when displaying the feed or outing.
        internal static string SocialPost(string post) => !English ? post : post switch
        {
            "还是那家店！今天推出了新产品！超好吃！" => "My usual spot has something new on the menu. So good!",
            "参加了书店的“随机书单”分享活动，各位感觉书单上的书怎么样呢？推荐一下~" => "I tried the bookstore's random reading list. Which books would you recommend?",
            "累死我了……今天就不该换私教……" => "I'm exhausted. Switching trainers today was a mistake...",
            "在经常去的网吧忙了一天，充实！" => "Spent the day helping at my favorite internet cafe. Time well spent!",
            "今天书店人真多……想正常去看本书好难orz" => "The bookstore was packed. I just wanted to read in peace...",
            "今天去电影院看了电影，挺好看的，推荐给大家。" => "Saw a great movie today. Go see it!",
            "今天私教不在，自己练了一会，但好像用姿不是很正确……累坏我了。" => "My trainer was away. I worked out on my own, but my form felt off. I'm beat.",
            "谁读过这本书？感觉还不错。" => "Has anyone read this book? Looks good to me.",
            "工作餐见图！今天又在烧烤摊帮忙了挺长时间，忙到连饭都忘记吃了。" => "Here's my staff meal! I was so busy helping at the barbecue stand that I forgot to eat.",
            "劳动真光荣！" => "Nothing beats a day's work!",
            "今天看了电影，而且还遇到了同样的爱好者~" => "Caught a movie and met another film fan today!",
            "今天参加了读书交流会，感觉受益良多。" => "Learned a lot at today's book club.",
            "出糗了，今天跟着凑热闹摔了一跤……" => "How embarrassing... I joined the crowd and fell flat on my face.",
            "饭点放毒！这家烧烤的味道还是一如既往地赞！" => "Time for some food pics! The barbecue here is as good as ever.",
            "今天天梯带人carry！（点击查看小视频）" => "Carried my team in ranked today! [Watch clip]",
            "没想到原来我也有这么多支持者~谢谢大家的支持，今后我会更努力的！！！" => "I had no idea so many people were cheering me on. Thanks, everyone! I'll keep working hard!",
            "今天偶遇了MOBA游戏同好，互相较量了一下。轻松赢得比赛，真失望，还以为会有高手挑战呢……" => "Met another MOBA fan and played a match. Easy win. I was hoping for more of a challenge...",
            "没想到交流会也能这样办……" => "I never knew a meetup could be like that...",
            "虽然今天没有训练，但健身餐真的好吃……" => "Skipped my workout today, but the gym food was delicious...",
            "很高兴今天能参加观影聚会！感受到了一次完全不同的观影体验！" => "So glad I went to the film club today. Watching together was a whole new experience!",
            "试用了健身房的新器材，大家看看怎么样？" => "Tried the new gym equipment. What do you think?",
            "今天锻炼得成果！" => "Here's what I achieved at the gym today!",
            "今天看了电影，还参加了电影院的影评活动~[点击查看网页链接]" => "Saw a movie and joined the cinema's review event today! [View link]",
            _ => post
        };

        internal IEnumerable<CareerSocialNotice> CareerSocialHistory => SocialNotices(current).Reverse();

        internal static string SocialTime(CareerSocialNotice notice) =>
            Original.Starts.AddDays(2 + notice.day).AddSeconds(notice.second)
                .ToString("MM/dd HH:mm", System.Globalization.CultureInfo.InvariantCulture);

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
