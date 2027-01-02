using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using static ESportsClub.Club.LegacyTitleGameSettings;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const string OutingPrefix = "calendar:outing:";
        private const string OutingReturn = "calendar:noon:free";
        private static readonly string[] TraitNames = { "德行", "智力", "体质", "审美", "劳动" };
        private static readonly string[] BattleAbilityNames = { "个人能力", "团战", "补刀", "意识", "判断" };
        private static readonly int[] TraitLevels = { 30, 90, 180 };
        private const int TraitLimit = 300;

        internal enum OutingEffect { None, Cash, Trait, BattleAbility, Fans, OpenPhone, ClosePhone, Blackout, Light, AdvanceTime, TeamStress, PersonalStress }
        internal enum OutingRequirement { None, Money, FanCount, TraitProgress, GameAbility, RollAtMost }

        [Serializable]
        internal sealed class OutingNode : StoryNode
        {
            public OutingEffect operation;
            public OutingRequirement requirement;
            public int amount, attribute, rollMin, rollMax;
            public bool showReceipt, randomAmount;
            public string notice;
            internal int Site { get; set; }
            internal bool IsRandom { get; set; }
            internal bool Evening { get; set; }
        }

        [Serializable]
        private sealed class OutingGraph
        {
            public string entry;
            public OutingNode[] nodes;
        }

        [Serializable]
        private sealed class OutingSite
        {
            public int site;
            public int[] weekdays, weekdayRolls, eveningWeekdays;
            public OutingGraph[] graphs;
            public OutingGraph evening;
        }

        [Serializable]
        private sealed class OutingConfig
        {
            public OutingSite[] outings;
        }

        [Serializable]
        internal struct OutingReceipt
        {
            public int day, ladderBefore;
            public string node;
            public float amount;
        }

        private static readonly Lazy<Dictionary<int, OutingSite>> OutingSites = new(() =>
            JsonUtility.FromJson<OutingConfig>(Resources.Load<TextAsset>("PlayerCareer/FreeTime/outings").text)
                .outings.ToDictionary(site => site.site));
        private static readonly Lazy<Dictionary<string, OutingNode>> OutingNodesById = new(() =>
        {
            var nodes = new Dictionary<string, OutingNode>();
            foreach (var site in OutingSites.Value.Values)
            {
                for (int index = 0; index < site.graphs.Length; index++)
                    AddGraph(site.graphs[index], site.site, index != 0, false);
                if (site.evening?.nodes is { Length: > 0 })
                    AddGraph(site.evening, site.site, false, true);
            }
            return nodes;

            void AddGraph(OutingGraph graph, int site, bool random, bool evening)
            {
                foreach (var node in graph.nodes)
                {
                    node.action = "FreeTimeOuting";
                    node.Site = site;
                    node.IsRandom = random;
                    node.Evening = evening;
                    // The original options keep the question visible. Resolve it here so reloads do too.
                    if (node.choices is { Length: > 0 } && string.IsNullOrEmpty(node.text))
                        node.text = Array.Find(graph.nodes, step => step.next is { Length: 1 } &&
                            step.next[0] == node.id && !string.IsNullOrEmpty(step.text))?.text;
                    nodes.Add(node.id, node);
                }
            }
        });

        private static IEnumerable<StoryNode> OutingStory => OutingNodesById.Value.Values;
        internal bool InOuting => IsOuting(current.node);
        internal bool InEveningOuting => InOuting && OutingNodesById.Value[current.node].Evening;
        internal bool OutingBlackout => current.calendar.outingBlackout;
        internal bool OutingPhone => current.calendar.outingPhone;
        internal string OutingPost => Receipts(current).Reverse().Select(receipt => OutingNodesById.Value[receipt.node].notice)
            .FirstOrDefault(notice => !string.IsNullOrEmpty(notice));

        internal bool CanStartOuting(int site, bool random)
        {
            if (!OutingSites.Value.TryGetValue(site, out var options))
                return false;
            return IsNoonFreeTime ? options.graphs is { Length: > 0 } && AvailableOn(options, random, false, Date) :
                CanVisitEveningOutings && !random && options.evening?.nodes is { Length: > 0 } && AvailableOn(options, false, true, Date);
        }

        internal bool TryStartOuting(int site, bool random)
        {
            if (!CanStartOuting(site, random))
                return false;
            var options = OutingSites.Value[site];
            var beforeRoll = UnityEngine.Random.state;
            var graph = IsNoonFreeTime
                ? options.graphs[random ? options.weekdayRolls[UnityEngine.Random.Range(0, options.weekdayRolls.Length)] : 0]
                : options.evening;
            return ContinueOuting(graph.entry, beforeRoll);
        }

        private bool AdvanceOuting(OutingNode node, int choice)
        {
            if (node.requirement == OutingRequirement.Money)
                return choice == 0 && ContinueOuting(OutingBranch(current, node));
            int count = node.choices is { Length: > 0 } ? node.choices.Length : 1;
            return (uint)choice < count && ContinueOuting(choice < node.next.Length ? node.next[choice] : "");
        }

        private bool ContinueOuting(string destination, UnityEngine.Random.State? beforeRoll = null)
        {
            var random = beforeRoll ?? UnityEngine.Random.state;
            try { ResolveOuting(destination); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                UnityEngine.Random.state = random;
                throw;
            }
            return true;
        }

        private void ResolveOuting(string destination)
        {
            var next = current;
            bool evening = InOuting ? InEveningOuting : !IsNoonFreeTime;
            if (!InOuting)
                next.calendar.outingFromFriendly = current.node == FriendlyCloseNode;
            for (int steps = 0; !string.IsNullOrEmpty(destination); steps++)
            {
                if (steps >= OutingNodesById.Value.Count)
                    throw new InvalidOperationException("An original free-time dialogue contains a sequence with no visible stop.");
                var node = OutingNodesById.Value[destination];
                if (node.requirement != OutingRequirement.None)
                {
                    string branch = OutingBranch(next, node);
                    if (node.requirement == OutingRequirement.Money && !MeetsOutingRequirement(next, node))
                        break;
                    destination = branch;
                    continue;
                }
                switch (node.operation)
                {
                    case OutingEffect.None:
                        Commit(next, destination);
                        return;
                    case OutingEffect.AdvanceTime:
                        EndOuting(ref next);
                        if (evening)
                            AdvanceCalendarDay(next);
                        else
                            Commit(next, "calendar:evening:transition");
                        return;
                    case OutingEffect.Blackout: next.calendar.outingBlackout = true; break;
                    case OutingEffect.Light: next.calendar.outingBlackout = false; break;
                    case OutingEffect.OpenPhone: next.calendar.outingPhone = true; break;
                    case OutingEffect.ClosePhone: next.calendar.outingPhone = false; break;
                    default:
                        ApplyOutingEffect(ref next, node);
                        if (node.showReceipt)
                        {
                            Commit(next, destination);
                            return;
                        }
                        break;
                }
                destination = node.next.FirstOrDefault();
            }
            if (string.IsNullOrEmpty(destination))
            {
                string returnTo = evening ? EveningOutingReturn(next) : OutingReturn;
                EndOuting(ref next);
                Commit(next, returnTo);
            }
            else
                Commit(next, destination);
        }

        private static string EveningOutingReturn(Checkpoint save) =>
            save.calendar.outingFromFriendly ? FriendlyCloseNode : "evening3:free";

        private static void EndOuting(ref Checkpoint next) =>
            (next.calendar.outingBlackout, next.calendar.outingPhone, next.calendar.outingFromFriendly) = (false, false, false);

        private static string OutingBranch(Checkpoint save, OutingNode node)
        {
            int branch = MeetsOutingRequirement(save, node) ? 0 : 1;
            return branch < node.next.Length ? node.next[branch] : "";
        }

        private static bool MeetsOutingRequirement(Checkpoint save, OutingNode node) => node.requirement switch
        {
            OutingRequirement.Money => MoneyFor(save) >= node.amount,
            OutingRequirement.FanCount => TotalCareerFans(save) >= node.amount,
            OutingRequirement.TraitProgress => TraitProgress(save, node.attribute) >= node.amount,
            OutingRequirement.GameAbility => CareerBattleAbilityFor(save, node.attribute) >= node.amount,
            OutingRequirement.RollAtMost => UnityEngine.Random.Range(node.rollMin, node.rollMax + 1) <= node.amount,
            _ => true
        };

        private static void ApplyOutingEffect(ref Checkpoint save, OutingNode node)
        {
            float amount = node.amount;
            switch (node.operation)
            {
                case OutingEffect.Trait:
                    int value = TraitValue(save, node.attribute);
                    amount = Mathf.Clamp(value + node.amount, 0, TraitLimit) - value;
                    break;
                case OutingEffect.BattleAbility:
                    amount = Mathf.Max(-CareerBattleAbilityFor(save, node.attribute), amount);
                    break;
                case OutingEffect.Fans:
                    if (node.randomAmount)
                        amount = (int)(amount * UnityEngine.Random.Range(.91f, 1.09f));
                    amount = Mathf.Max(-TotalCareerFans(save), amount);
                    break;
            }
            save.calendar.outingReceipts = Receipts(save).Append(new OutingReceipt
            {
                day = save.calendar.dayOffset, node = node.id, amount = amount,
                ladderBefore = IsStressEffect(node.operation) ? save.ladder.history?.Length ?? 0 : 0
            }).ToArray();
        }

        private static bool AvailableOn(OutingSite site, bool random, bool evening, DateTime date) => evening
            ? site.eveningWeekdays is not { Length: > 0 } || site.eveningWeekdays.Contains((int)date.DayOfWeek)
            : !random || site.weekdays.Contains((int)date.DayOfWeek);

        private static bool IsOuting(string node) => node?.StartsWith(OutingPrefix, StringComparison.Ordinal) == true;
        private static OutingReceipt[] Receipts(Checkpoint save) => save.calendar.outingReceipts ?? Array.Empty<OutingReceipt>();

        private static float OutingTotal(Checkpoint save, OutingEffect kind, int attribute = 0, int lastDay = int.MaxValue) =>
            (kind == OutingEffect.Trait ? BarTrait(save, attribute, lastDay) + ComputerTrait(save, attribute, lastDay) : 0) +
            (kind == OutingEffect.Trait && HasImportedBaseline(save) &&
                save.imported.traits is { Length: 5 } initial && (uint)attribute < 5 ? initial[attribute] : 0) +
            Receipts(save).Where(receipt => receipt.day <= lastDay && OutingNodesById.Value[receipt.node].operation == kind &&
                OutingNodesById.Value[receipt.node].attribute == attribute).Sum(receipt => receipt.amount);

        internal int OutingTrait(int attribute) => TraitValue(current, attribute);

        internal (string Name, int Level, int Available, int Span) StatusTrait(int attribute)
        {
            var bar = TraitBar(OutingTrait(attribute));
            return ((English ? EnglishTraits : TraitNames)[attribute], bar.Level, bar.Available, bar.Span);
        }

        internal static (int Level, int Available, int Span) TraitBar(int total)
        {
            int level = 0;
            while (level < TraitLevels.Length && total >= TraitLevels[level])
                level++;
            int floor = level == 0 ? 0 : TraitLevels[level - 1];
            int ceiling = level == TraitLevels.Length ? TraitLimit : TraitLevels[level];
            return (level, total - floor, ceiling - floor);
        }
        private static int OutingFans(Checkpoint save, int lastDay = int.MaxValue) =>
            (int)OutingTotal(save, OutingEffect.Fans, lastDay: lastDay);
        private static IEnumerable<OutingReceipt> TeamStressChanges(Checkpoint save) =>
            Receipts(save).Where(receipt => OutingNodesById.Value[receipt.node].operation == OutingEffect.TeamStress);
        private static IEnumerable<OutingReceipt> PlayerOutingStressChanges(Checkpoint save) =>
            Receipts(save).Where(receipt => IsStressEffect(OutingNodesById.Value[receipt.node].operation));
        private static bool IsStressEffect(OutingEffect effect) => effect is OutingEffect.TeamStress or OutingEffect.PersonalStress;
        private static int TraitValue(Checkpoint save, int attribute) =>
            (int)OutingTotal(save, OutingEffect.Trait, attribute) - TrainingShopTraits(save, attribute);
        private static int TraitProgress(Checkpoint save, int attribute)
        {
            return TraitBar(TraitValue(save, attribute)).Available;
        }

        private static readonly string[] EnglishBattleAbilities = { "Individual skill", "Teamfighting", "Last hitting", "Awareness", "Judgment" };

        internal static string OutingLine(string original) => !English ? original : original switch
        {
            "四处闲逛了一下。" => "You wander around for a while.",
            "发现有几个年轻人在一起玩MOBA游戏。" => "A group of young players are playing a MOBA together.",
            "但是水平不高，老是输，非常丧气。" => "They're still learning. One loss after another has left them discouraged.",
            "要不要去帮他们一下？" => "Give them a hand?",
            "帮忙" => "Help out",
            "下次再说" => "Maybe next time",
            "经过你的指点。" => "You give them a few pointers.",
            "他们最终赢得了胜利，一扫之前的低沉气氛。" => "They finally pull off a win. Everyone cheers up.",
            "他们很好奇你的MOBA操作为什么这么好。" => "They want to know how you got so good at the game.",
            "来自于平常的练习，他们如果努力也能做到" => "Practice. You can do it too.",
            "主要是天赋" => "Mostly talent",
            "听了你的话，他们都有点兴奋，接下来的游戏氛围更热烈了。" => "Your words fire them up. The next game is livelier already.",
            "天色很晚了……" => "It's getting late...",
            "你决定回到{base}。" => "You decide to head back to {base}.",
            "你的话引起了他们的崇拜，并合照上传到了社交网络上。" => "They're impressed. You take a group photo and they post it online.",
            "上传了在网吧帮新手打MOBA的照片" => "Posted a photo of helping new players at the internet cafe.",
            "接下来干点什么呢……" => "What should you do next?",
            "不好意思啊……" => "Sorry about this...",
            "现在店里人太多了，可能没有位置了。" => "We're so busy I doubt there's a seat left.",
            "你要不晚上再来吧？" => "Could you come back tonight?",
            "感觉烧烤店挺忙的，要不要帮帮店老板？" => "The barbecue place is packed. Help the owner out?",
            "晚上再说" => "Come back tonight",
            "哦，好啊。" => "Sure!",
            "离开了烧烤店。" => "You leave the barbecue place.",
            "能帮忙的话真是太好了！" => "I'd love a hand!",
            "帮烧烤店老板忙了很长时间……" => "You spend a long time helping the owner...",
            "哈哈，真是不好意思，还让你忙这么长时间。" => "Wow, sorry I kept you working so long!",
            "老板又烤了些吃的东西，想要送给你。" => "The owner grills a little extra for you.",
            "麻烦你帮忙了，这些烧烤拿回去吃吧。" => "Thanks for the help. Take this home with you.",
            "要不要接受老板的馈赠呢？" => "Accept the owner's gift?",
            "劳有所得，应该的。" => "I've earned it!",
            "还是花钱买下来吧。" => "I'd like to pay for it.",
            "把烧烤带回了{base}和大家一起吃的很开心。" => "You bring the barbecue back to {base} and share it with everyone.",
            "上传了买到的烧烤和烧烤店的照片。" => "Posted photos of the barbecue and the restaurant.",
            "唉，手里钱不是很够……" => "Oh... I don't have enough money.",
            "该怎么办呢？" => "What should you do?",
            "还是接受老板的馈赠吧……" => "Accept the gift after all",
            "里面还有空位。" => "There are still seats inside.",
            "烤鱼，烤茄子，烤玉米。要来点什么吗？" => "Grilled fish, eggplant, corn... What can I get you?",
            "我精心调制的酱料，保证你吃的停不下来！" => "Try my special sauce. You'll be back for more!",
            "打包一份烧烤大餐，请队友一起吃个宵夜" => "Get a late-night feast for the team",
            "好的，打包带走的话大概300G，怎么样？" => "That'll be about 300G to go. Sound good?",
            "好的" => "Sounds good",
            "稍等，我给你装起来。" => "One moment, I'll pack it up.",
            "请队友和教练一起吃了烧烤。" => "You treat your teammates and coach to barbecue.",
            "调节了队伍里的气氛，所有队员的压力都降低了。" => "Everyone relaxes. All players lose stress.",
            "吃完之后大家都休息了。" => "After the meal, everyone turns in.",
            "闲适书馆。" => "Leisure Books",
            "读一本好书，分享一点思考。" => "Read a good book. Share a thought.",
            "书店门口摆着标识了以上字样的海报……" => "That's what the poster outside the bookstore says...",
            "看起来里面正在举行读书分享交流会，而且报名费也只需要50{moneyunit}。" => "There's a book club meeting inside. Entry is only 50{moneyunit}.",
            "要参加读书交流会吗？" => "Join the book club meeting?",
            "偶尔参加一次应该也不错？" => "Why not give it a try?",
            "算了" => "Pass",
            "报名并参加了交流会。" => "You sign up and join the meeting.",
            "交流会上，遇到了同样喜欢读书的朋友，要和他们一起讨论吗？" => "You meet some fellow book lovers. Join the discussion?",
            "一起讨论最近读的书。" => "Talk about recent reads",
            "还是在一旁认真听着好了。" => "Just listen",
            "和几名同好读者分享了自己最近的读书感悟，讨论一番后，又领教了很多新奇的想法。" => "You share your thoughts on a recent read. The discussion gives you plenty of new ideas.",
            "听几名同好读者分享自己最近读的书……" => "You listen to a few readers talk about their latest books...",
            "上传了读书交流会的海报、现场照片。" => "Posted the book club poster and photos from the meeting.",
            "手里钱不是很够……" => "I don't have enough money...",
            "还是算了……" => "Maybe another time...",
            "离开了书店……" => "You leave the bookstore...",
            "花花健身馆。" => "Bloom Gym",
            "每天几小时，给您一个完美身材~" => "A few hours a day for the body of your dreams!",
            "正在开设健身课程，一节课收费50{moneyunit}。" => "Fitness classes are available for 50{moneyunit} each.",
            "要购买并花费一段时间来锻炼身体吗？" => "Pay for a class and spend some time working out?",
            "购买并锻炼身体" => "Pay and work out",
            "购买并参加了课程。" => "You pay for the class and join in.",
            "呼~" => "Huff...",
            "呼~呼~" => "Huff... puff...",
            "呼~呼~……呼~呼~" => "Huff... puff... huff... puff...",
            "在教练的指导下做了大量的运动……" => "The trainer puts you through a tough workout...",
            "还要坚持再练一会吗？" => "Keep going a little longer?",
            "再练一会。" => "Keep going",
            "有点累，先这样好了。" => "I'm tired. That's enough.",
            "又练了一会，肌肉开始有些酸痛，但也更有活力了。" => "You push on. Your muscles ache a little, but you feel more energetic.",
            "时间不早了……" => "It's getting late...",
            "回到{base}吧。" => "Time to head back to {base}.",
            "休息之余，拍了几张自拍。" => "You take a few selfies during a break.",
            "上传了健身的自拍照。" => "Posted your gym selfies.",
            "离开了健身房……" => "You leave the gym...",
            "星光电影院。" => "Starlight Cinema",
            "最近上映了不少电影……" => "There are plenty of new releases...",
            "挑一部来看吧……" => "Time to pick a movie...",
            "票价是50{moneyunit}。" => "A ticket costs 50{moneyunit}.",
            "要购票并花费一段时间来观看吗？" => "Buy a ticket and watch a movie?",
            "购买并观看" => "Buy a ticket",
            "购买了电影票，等待电影开场……" => "You buy a ticket and wait for the movie to start...",
            "看到购物区的爆米花套餐……售价是50{moneyunit}。" => "The snack bar has a popcorn combo for 50{moneyunit}.",
            "要买个爆米花套餐吗？" => "Buy a popcorn combo?",
            "不买，来就是看电影的。" => "Just the movie",
            "买吧，休闲一下。" => "Treat yourself",
            "……" => "...",
            "安静地看完了电影……可能是因为平时训练太枯燥，意外的发现电影挺好看的。" => "You watch in silence. Maybe training has been dull lately, but the movie is surprisingly good.",
            "天色不早了……" => "It's late...",
            "购买了爆米花套餐。" => "You buy the popcorn combo.",
            "看完了电影，爆米花套餐也很好吃，放松了心情。" => "The movie and delicious popcorn leave you feeling relaxed.",
            "上传了电影票根和爆米花套餐的照片。" => "Posted a photo of your ticket stub and popcorn combo.",
            "手里的钱不够了……只看电影好了。" => "I can't afford it... Just the movie, then.",
            "手里钱不够啊……" => "I don't have enough money...",
            "没能买成电影票……" => "You leave without a ticket...",
            "哦，你看起来好像是个电竞选手啊……" => "Hey, you look like a pro gamer...",
            "怎么样，你有粉丝吗？如果我们合作好像能够双赢啊。" => "Got any fans? We could both make a little money here.",
            "他想让你利用粉丝来购买一些产品。" => "He wants you to promote some products to your fans.",
            "但是这些产品好像质量不怎么样，不过可能会赚到一些钱。" => "The quality looks questionable, but you could make some money.",
            "要试试吗？" => "Give it a try?",
            "试试" => "Try it",
            "不要" => "No thanks",
            "嘿嘿，交给我吧……" => "Heh, leave it to me...",
            "配合着做了一些推广，确实卖出去了一些产品。" => "You help promote the products and make a few sales.",
            "嘿嘿，效果还不错吧……" => "Heh, pretty good results, right?",
            "时间很晚了，你回到俱乐部休息了。" => "It's late. You head back to the club to rest.",
            "配合着做了一些推广……" => "You help promote the products...",
            "但是有个人发现产品质量有问题，怀疑你们是骗子……" => "Someone spots a quality issue and suspects a scam...",
            "解释了半天，最后狼狈的离开了……" => "After a long explanation, you beat an awkward retreat...",
            "恩，不行，你的粉丝太少了，等你至少有2000粉丝后再来找我吧。" => "Sorry, you don't have enough fans. Come back when you have at least 2000.",
            "网吧中总是不乏游戏的爱好者。" => "The internet cafe is always full of gamers.",
            "而且……" => "And...",
            "有关游戏爱好者的小规模冲突，也总会在这里发生。" => "With so many players here, there's always a little rivalry.",
            "因为在网吧表现得过于活跃，成为了一些人“讨伐”的目标。" => "You've been making quite a splash. A few players want to take you down a peg.",
            "不过最终的决定权还是在自己这里的……" => "It's your call, though...",
            "要不要应战和对方在游戏中较量一下呢？" => "Accept their challenge and settle it in a game?",
            "轻松应战吧。" => "Sure, it'll be easy.",
            "可能影响不好，避嫌吧。" => "Better avoid the attention.",
            "很轻松地赢得了了比赛，熄灭了对手嚣张的气焰。" => "An easy win takes the swagger out of your opponents.",
            "发出微博后，粉丝数减少了……" => "You lose followers after posting...",
            "不过感觉正义感涌上心头，{ability:0}提升了。" => "Standing up for yourself feels good. {ability:0} rises.",
            "时间过得很快。" => "Time flies.",
            "该回{base}了。" => "Time to go back to {base}.",
            "在对方轻蔑的挑衅下，隐忍退让了。" => "You swallow your pride and walk away from their taunts.",
            "今天就不在网吧玩了……" => "No more games here today...",
            "时间也不早了……" => "It's getting pretty late...",
            "今天网吧格外热闹……" => "The internet cafe is buzzing today...",
            "看来是在举办什么活动。" => "Looks like there's an event on.",
            "而且人手似乎有些不够用了……" => "They seem a little short-handed...",
            "要不要给网吧这边帮帮忙？" => "Give the cafe staff a hand?",
            "帮忙好了。" => "Pitch in",
            "今天已经很累了，还是算了吧。" => "I'm too tired today.",
            "在吧台帮忙收账和送饮料、零食，忙了一身汗。" => "You work up a sweat taking payments and delivering drinks and snacks.",
            "发出微博后，粉丝数上涨了！" => "Your post brings in more fans!",
            "但有评论指责不务正业，{ability:0}略微下降了……" => "Some comments say you're neglecting practice. {ability:0} drops a little...",
            "活动结束了。" => "The event ends.",
            "为了不给网吧的人添乱，到外面自己溜达了一会。" => "You take a walk outside to stay out of the staff's way.",
            "时间过得真快。" => "Where did the time go?",
            "看到网吧的大厅屏幕上直播着最近的国际比赛……" => "The big screen in the lobby is showing an international match live...",
            "战局相当激烈，不由得驻足看了一会。" => "It's so close you stop to watch.",
            "身边有几个陌生的同龄人同样在看。" => "A few people your age are watching too.",
            "他们好像在聊比赛局势，可惜分析的一塌糊涂……" => "They're discussing the match, but their analysis is way off...",
            "要不要指正对方的错误呢？" => "Correct them?",
            "说出来吧，别再误导了其他人。" => "Speak up before others get the wrong idea.",
            "容易惹人嫌，算了。" => "I'd just annoy them.",
            "试着委婉地说出了比较理性的分析，对方也接受了这种说法。" => "You politely offer a more measured take. They see your point.",
            "似乎因为指正错误的行为，{ability:0}提升了。" => "Setting the record straight seems to have raised your {ability:0}.",
            "但因为比赛结果爆冷……感觉最近的训练好像也白练了。" => "Then comes a huge upset... All that practice feels wasted.",
            "没想到最后比赛竟然爆冷了。" => "Nobody saw that upset coming.",
            "幸好没有走出来辩论。" => "Good thing you stayed out of the debate.",
            "来网吧玩了一会游戏……" => "You play a few games at the cafe...",
            "新开的一局，要轻松地玩还是严谨一些？" => "A new game starts. Take it easy or play seriously?",
            "既然来放松就轻松一些吧。" => "I'm here to unwind.",
            "保证状态，严谨一些吧。" => "Play seriously to stay sharp.",
            "放松地打了一局，很容易就带着全队carry了。" => "You play casually and still carry the team to an easy win.",
            "又继续玩了一会……" => "You keep playing for a while...",
            "因为过于放松状态下滑……感觉最近的训练好像也白练了。" => "You get too comfortable and lose your edge. All that practice feels wasted...",
            "回{base}吧。" => "Back to {base}.",
            "像训练一样打完一局，队友惊讶自己的实力，但听到赞许后不是很有实感。" => "You play as hard as you do in practice. Your teammates are amazed, but the praise barely registers.",
            "时间很快就到了。" => "Your time is up already.",
            "今天烧烤摊的顾客仍然很多……" => "The barbecue stand is busy again...",
            "不过还是有空位的，就是稍微有些挤……" => "There's still room, but it's a tight squeeze...",
            "要不打包拿回{base}吃好了。" => "Maybe get takeout and eat back at {base}.",
            "或者……帮老板忙活忙活？" => "Or... help the owner?",
            "帮忙烧烤店老板。" => "Help the owner",
            "打包烧烤，回去吃。" => "Get takeout",
            "帮烧烤店老板忙了很长时间……一直到店里的客人少下来为止。" => "You work alongside the owner until the crowd finally thins out.",
            "离店之前，老板为了感谢帮忙送了一些烧烤作为工作餐。" => "As thanks, the owner gives you some barbecue for dinner before you leave.",
            "上传了工作餐烧烤的照片。" => "Posted a photo of your meal after work.",
            "发出微博后……很长时间才有人浏览。" => "It takes ages for anyone to see your post...",
            "好像此条微博的浏览量被限流了……甚至粉丝数也因此下降了。" => "Your post seems to have limited reach... You even lose fans.",
            "在烧烤摊帮忙后，{ability:4}上升了！" => "Helping out at the stand raises your {ability:4}!",
            "少点了一些烧烤打包打算回去吃……" => "You order a small portion to take back...",
            "但因为客人太多，光是排队就等到了很晚……" => "With so many customers, it's late by the time you reach the counter...",
            "还是不吃了吧。" => "Never mind, I'll skip it.",
            "烧烤摊上推出了酬宾优惠的活动……" => "The barbecue stand has a special offer...",
            "需要拍照发布微博，然后给店家看就能打折……" => "Post a photo and show it to the staff for a discount...",
            "要参加活动吗？" => "Take part?",
            "挺有趣的，参加好了。" => "Sounds fun. Count me in.",
            "比较反感这种营销手段，不参加。" => "I don't like that kind of promotion.",
            "因为活动的原因，队伍排的比以往的更长，等了很长时间才吃到……" => "The offer makes the line even longer. It takes ages to get your food...",
            "上传了参加优惠活动的烧烤照片。" => "Posted a barbecue photo for the discount.",
            "没想到照片被点赞了！粉丝上涨了！" => "Your photo gets likes! You gain fans!",
            "被粉丝问及了为什么今天没有去烧烤摊打工帮忙……{ability:4}略微下降了。" => "Fans ask why you didn't help at the stand today. {ability:4} drops a little.",
            "享用完烧烤之后，时间也不早了……" => "By the time you finish eating, it's getting late...",
            "先回{base}吧。" => "Let's head back to {base}.",
            "时间已经很晚了。" => "It's very late.",
            "还是回{base}吧。" => "Better head back to {base}.",
            "没有参加活动……" => "You skip the promotion...",
            "而且排队的人太多了，所以等了很长时间也没能轮到自己……" => "The line is so long that even after a long wait you never reach the front...",
            "一如既往的……烧烤摊的顾客爆满了。" => "As usual, the barbecue stand is packed.",
            "不过今天用不着帮忙，店家似乎临时雇佣了帮手。" => "The owner seems to have hired temporary help. They don't need you today.",
            "也因此，很快就轮到点单了。" => "Your turn to order comes up quickly.",
            "临时的店员推荐了新出的烧烤品类……" => "The new server recommends a recent addition to the menu...",
            "不知道是在执行什么营销手段还是怎么了，要尝尝鲜吗？" => "It might be a sales pitch. Try something new?",
            "尝尝吧，相信店长的技术。" => "I trust the owner's cooking.",
            "这次就算了吧。" => "Maybe another time.",
            "品尝了烧烤摊的新品，感觉还挺不错的……这一顿吃得很开心。" => "The new dish is delicious. You enjoy every bite.",
            "上传了新产品的照片。" => "Posted a photo of the new dish.",
            "发布微博后，很快照片就被点赞了！粉丝上涨了！" => "The likes roll in right away! You gain fans!",
            "吃完后感觉稍微有些不舒服……" => "You feel a little off after eating...",
            "不过没有什么大碍，又坐了一会，感觉好多了。" => "It's nothing serious. You feel better after sitting for a while.",
            "不过……手里钱不是很够。" => "But... I don't have quite enough money.",
            "今天还是不吃了……" => "I'll skip it today...",
            "还是点了以前经常吃的东西……" => "You stick with your usual order...",
            "享用了烧烤……" => "You enjoy your barbecue...",
            "不用说，今天的烧烤摊生意依旧很好。" => "Business is booming as usual.",
            "所以今天又来帮忙了……" => "You're back to help out...",
            "不知道今天是什么日子，几个人成伙的顾客很多，所以格外地忙。" => "For some reason, everyone is coming in groups today. It's hectic.",
            "偶尔出现了一两个人的顾客，店长建议让他们拼一下桌……" => "The owner suggests asking solo diners and couples to share tables...",
            "嗯……要和顾客建议吗？" => "Ask the customers?",
            "建议一下吧。" => "Suggest sharing",
            "还是算了，避免节外生枝。" => "Better avoid trouble.",
            "建议了顾客拼桌，有些人比较在意所以没能成功，不过大部分还都接受了这样的建议……" => "A few people object, but most are happy to share a table...",
            "店长表示很满意，所以用餐高峰期错过去后请你喝了一杯……" => "The owner is pleased and treats you to a drink after the rush...",
            "感觉这段时间过得挺充实的，{ability:4}上升了！" => "It's been a productive shift. {ability:4} rises!",
            "但喝酒的时候有些着急……" => "You drink a little too quickly, though...",
            "没有建议拼桌，店长稍微有些抱怨地方不够。" => "You leave the tables as they are. The owner grumbles about the lack of space.",
            "最后还是从隔壁店里借了些折叠椅、桌子在外面摆开才解决了问题。" => "You finally solve the problem by borrowing folding tables and chairs from next door and setting them up outside.",
            "时间过得很快，忙完之后已经很晚了。" => "The shift flies by. It's late when you finish.",
            "新书上架！" => "New arrivals!",
            "书店门口的海报更换了，虽然文字内容依旧趋同，但明显能看出来……" => "The bookstore has a new poster. The wording barely changes, but one thing is clear...",
            "又有新的畅销书躺在了书店中最显眼的架子上。" => "There's a new bestseller on the most prominent shelf.",
            "要去看看新的畅销书吗？" => "Check out the bestseller?",
            "看看吧。" => "Take a look",
            "不想从众，还是找别的看吧。" => "Skip the crowd. Find something else.",
            "这次的畅销书内容还挺丰富的，从中感悟到了不少心得。" => "This bestseller covers a lot of ground. You take away some valuable insights.",
            "上传了书的图片。" => "Posted a photo of the book.",
            "但因为从书中感悟到了心得，{ability:1}提升了。" => "The insights you gain raise your {ability:1}.",
            "在别的书架上找到了以前看的书的续集，看了一会……" => "On another shelf you find a sequel to a book you read and settle in for a while...",
            "书店内正在举办“随机书单”的分享活动。" => "The bookstore is holding a reading list swap.",
            "所有参与者可以将自己的书单写在统一的表格当中，并且提交到书店的微博号上……" => "Everyone fills in a reading list and sends it to the store's social account...",
            "再通过微博随机抽奖的形式将随机的书单分享到不同人的手中……" => "A random draw then sends each list to a reader...",
            "如果抽到的书单仍旧是自己的书单，还能获得一份购书券……" => "Draw your own list and you win a book voucher...",
            "看起来挺有趣的，要参加吗？" => "Sounds fun. Join in?",
            "试着参加吧。" => "Give it a try",
            "参加的人挺多的，算了。" => "Too crowded for me.",
            "提交了自己的书单后，便在一旁边看书边等待着活动的最终结果。" => "You submit your list and read while you wait for the draw.",
            "返还书单的结果公布了！" => "The results are in!",
            "拿到了一个陌生的书单……" => "You get a stranger's list...",
            "上传了书单的图片。" => "Posted a photo of the reading list.",
            "发出微博后，经过几次转发，粉丝数增加了！" => "A few people share your post. You gain fans!",
            "看了几本书单上的书籍……很多鸡汤书籍……" => "You try a few of the books... Lots of feel-good advice...",
            "感觉{ability:1}下降了……" => "Your {ability:1} seems to have dropped...",
            "在书店找了个安静的角落，找了本之前感兴趣的书看了一会……" => "You find a quiet corner and read a book you've had your eye on...",
            "今天的书店人很多……" => "The bookstore is crowded today...",
            "稍微打听了一下，原来里面正在举办某书籍的签售活动。" => "You ask around and learn there's a book signing.",
            "本身对签售活动不是很感冒，但在走进书店的时候被人拜托帮忙排队……" => "Signings aren't really your thing, but someone asks you to hold their place in line...",
            "要帮忙排队吗？" => "Wait in line for them?",
            "也没什么事，帮他好了。" => "I've got time. Sure.",
            "谢绝他……" => "Politely decline",
            "帮忙排队签售活动……" => "You join the line for the signing...",
            "能看出粉丝的热情很高，很长时间才到自己。" => "The fans are enthusiastic. It takes ages to reach the front.",
            "微妙地替人参加了签售活动……" => "Somehow you've ended up at a signing on someone else's behalf...",
            "时间就这样过去了。" => "And there goes the day.",
            "因为书店里排队签售活动的人太多，想要进去看书也只能跟着排队了……" => "The crowd is so big you have to queue just to get inside and read...",
            "上传了书店签售活动排队的照片。" => "Posted a photo of the line for the signing.",
            "感觉还不如帮人排队参加签售活动了……" => "Might as well have held that person's place...",
            "但最终还是挤进去看了会书。" => "You finally squeeze inside and read for a while.",
            "在夹缝中“艰难地”获取知识，感觉{ability:1}上升了！" => "Learning in such tight quarters pays off. {ability:1} rises!",
            "签售活动结束后，书也看的差不多了。" => "By the time the signing ends, you've read enough.",
            "书店今天也在举办读书交流会……" => "The book club is meeting again today...",
            "这次的交流会主题很有趣——" => "This time there's a twist...",
            "以辩论会的形式，对某本小说中的提出的思想进行讨论……" => "They're debating an idea from a novel...",
            "然后每一位参与者都要选择一方并作出相应的支持……" => "Everyone has to pick a side and defend it...",
            "要选择哪方呢……" => "Which side will you take?",
            "支持正方，人多势众。" => "For. We've got the numbers.",
            "支持反方，有理有据。" => "Against. We've got the evidence.",
            "支持了正方观点，很快就以压倒式力量击败了反方，取得了辩论的胜利！" => "You speak in favor. Your side quickly overwhelms the opposition and wins!",
            "因为正方人多势众，即便反方立场有理有据，但最终还是失败了。" => "The opposition makes a solid case, but loses to sheer numbers.",
            "上传了书友会辩论的照片和本期书友会海报。" => "Posted photos of the debate and the book club poster.",
            "上传了书友会辩论的小视频。" => "Posted a short video of the debate.",
            "发布微博后，粉丝数上涨了！" => "Your post earns you more fans!",
            "但因为选择的反方立场人数太少……" => "So few people took your side, though...",
            "感觉有些丧气……。" => "It's a little discouraging...",
            "支持了反方立场，但因为支持的人数并不多，所以辩论的过程有些艰难……" => "You argue against the idea. With so few allies, it's an uphill battle...",
            "今天健身馆的私教休息，所以课程取消了。" => "Your trainer has the day off. Class is canceled.",
            "很多健身馆学员等着前台处理退款……" => "A crowd is waiting for refunds at the front desk...",
            "要不要自己在这里锻炼一会？还是……" => "Work out on your own, or...",
            "在这里自己锻炼一会。" => "Train on my own",
            "去前台排队吧。" => "Join the refund line",
            "自己在器材上练了一会，但因为没有私教的帮助和管理，今天的训练有些吃力……" => "You try the machines on your own. Without your trainer's guidance, today's workout is tough...",
            "发出微博后，因为没有图片被质疑偷懒，粉丝数减少了……" => "Without a photo, people think you skipped your workout. You lose fans...",
            "自己摸索着锻炼，起到了学习的效果，{ability:2}上升了。" => "Figuring out the exercises on your own helps you learn. {ability:2} rises.",
            "在前台排了很长时间队……" => "You wait in line at the front desk for ages...",
            "等到自己退款的时候时间已经过去了……" => "By the time you get your refund, there's no time left...",
            "今天健身馆的私教休息了，被安排了其他的私教……" => "Your trainer is off today. Someone else is filling in...",
            "这位代班私教建议加强今天的锻炼强度……" => "The substitute suggests a harder workout...",
            "本来就已经很累了，要听代班私教的建议吗？" => "You're already tired. Take the advice?",
            "再坚持一下吧。" => "Push a little longer",
            "坚持不下去，还是算了。" => "I've reached my limit.",
            "又坚持了一会，感觉更累了，但好像暂时没有什么效果……" => "You keep going. You're even more tired and can't see any results yet...",
            "上传了健身后的自拍。" => "Posted a selfie after your workout.",
            "发出微博后，自拍照片被点赞了！粉丝数上涨了！" => "Your selfie gets likes! You gain fans!",
            "但因为过度锻炼……{ability:2}下降了。" => "You overdo it, though... {ability:2} drops.",
            "没有听代班私教的建议……" => "You turn down the harder workout...",
            "到休息区休息了半天……" => "You spend a long time in the lounge...",
            "今天的健身房新进了一批器材。" => "The gym has new equipment today.",
            "虽然训练计划上没有，但私教说想要在今后的健身计划中添加上……" => "It's outside your current routine, but your trainer wants to use it in future sessions...",
            "要趁着今天先试用一下吗？" => "Try it out today?",
            "趁早适应一下吧。" => "Get used to it early",
            "今天够累了，还是算了。" => "I'm tired enough already.",
            "适应了一下新器材，感觉很新奇，但同样也有些别扭，似乎是因为突然接触了新器材的原因。" => "You try the new equipment. It's exciting, though it feels a little awkward at first.",
            "上传了和私教的合照。" => "Posted a photo with your trainer.",
            "用了新器材，体质上升了！" => "The new equipment improves your fitness!",
            "但因为不适应新器材的原因……" => "You're still getting used to it, though...",
            "锻炼结束后，冲个澡……" => "Time for a shower after your workout...",
            "和私教说了下次再熟悉，去休息区稍微休息了一会……" => "You tell the trainer you'll try it next time and rest in the lounge...",
            "时间过得很快，匆匆冲个澡。" => "Time flies. You grab a quick shower.",
            "享受健康！健身餐今日半价！" => "Eat well! Fitness meals half price today!",
            "健身房推出了新活动……" => "The gym has a new promotion...",
            "原价50{moneyunit}的健身餐只需要25{moneyunit}。" => "A meal that usually costs 50{moneyunit} is only 25{moneyunit}.",
            "正好感觉有些饿了，尝尝看好了。" => "I'm hungry. Let's try it.",
            "不是很饿，还是去训练吧。" => "I'm not hungry. Let's train.",
            "健身餐的味道很不错，吃得很饱……" => "The meal is delicious and very filling...",
            "健身前不能吃太多东西……因为提前吃了健身餐，所以今天的健身计划被私教搁置了……" => "That's too much food before a workout. Your trainer puts today's plan on hold...",
            "上传了健身餐的照片。" => "Posted a photo of your fitness meal.",
            "发出微博后，健身餐的照片被转发了！粉丝数上涨了！" => "People share your meal photo! You gain fans!",
            "不过因为今天没有锻炼，精神状态和身体状态都不是很好……" => "Missing your workout leaves you feeling sluggish in body and mind...",
            "在休息区等到休息后，跟着私教稍微练了一会。" => "After a break in the lounge, you do a short session with your trainer.",
            "冲个澡……" => "Time for a shower...",
            "钱不够吃健身餐的……" => "I can't afford the meal...",
            "还是去别的地方看看吧。" => "Let's look somewhere else.",
            "今天还是正常锻炼，在私教的指导下出了一身汗。" => "You follow your usual routine and work up a sweat with your trainer.",
            "训练结束了，匆匆冲个澡。" => "Workout over. You grab a quick shower.",
            "钱不够健身了……" => "I can't afford a workout...",
            "今天的电影院在举行活动……" => "There's an event at the cinema today...",
            "稍微了解了一下，原来是在举行“评影有奖”的活动。" => "You find out they're offering rewards for movie reviews.",
            "只要在微博提交观影影评截图就能获得免费的爆米花套餐兑换券。" => "Post a screenshot of your review to get a voucher for a free popcorn combo.",
            "还挺有趣的，参加活动吧。" => "Sounds fun. I'm in.",
            "感觉有些麻烦，还是算了。" => "Too much trouble.",
            "买了电影票参加活动，在观影结束后写了影评……" => "You buy a ticket and write a review after the movie...",
            "不久就有粉丝私信觉得影评内容太过主观……粉丝数量减少了。" => "Fans message you to say your review is too subjective... You lose fans.",
            "但看了电影，有自己的理解，{ability:3}上升了。" => "You form your own opinion about the movie. {ability:3} rises.",
            "……时间不早了。" => "...It's getting late.",
            "先回到{base}吧。" => "Let's go back to {base}.",
            "算计了一下……感觉手里钱好像不够买票的。" => "You count your money... It looks like you can't afford a ticket.",
            "还是去别的地方看看能干什么吧……" => "Let's see what else there is to do...",
            "在外面闲逛了一会……" => "You wander around outside for a while...",
            "避开参加活动的放映厅，买了张其他电影的票……" => "You avoid the screenings in the promotion and pick another movie...",
            "购买了电影票。" => "You buy a movie ticket.",
            "看了电影，放松了心情。" => "The movie helps you unwind.",
            "走出电影院时，已经挺晚了……" => "It's quite late when you leave the cinema...",
            "电影院今天人很多……" => "The cinema is packed today...",
            "大厅里很多人都在排队。" => "A long line snakes through the lobby.",
            "询问了旁人——原来今天这里在举办首映式，而且一会还有主演明星的签名活动。" => "Someone tells you it's a premiere. The star will be signing autographs soon.",
            "看起来挺热闹的，要参加吗？" => "Looks lively. Join in?",
            "跟着凑凑热闹好了。" => "Join the crowd",
            "还是买张票看电影吧……" => "Just buy a movie ticket",
            "和粉丝一起等着明星出现，等到明星出现的时候却被挤出了隔离带，被人抓拍了下来……" => "You wait with the fans. When the star arrives, the crowd pushes you past the barrier. Someone gets a photo...",
            "上传了自己摔倒时不小心拍下来的照片。" => "Posted a photo you accidentally took as you fell.",
            "发布微博后，粉丝竟然上涨了？！" => "Somehow you gain fans after posting?!",
            "重新查看图片……原来自己摔倒的图片里有明星的身影。" => "You look again... The star is in the photo of your fall.",
            "上了热门话题，感觉出了糗，{ability:3}下降了……" => "You're trending. How embarrassing... {ability:3} drops.",
            "因为这件事情耽误了挺多时间……" => "That took up a lot of time...",
            "买了一张票，看了一场电影。" => "You buy a ticket and watch a movie.",
            "改天再看电影吧……" => "I'll see a movie another day...",
            "今天电影院的人不是很多……" => "The cinema is quiet today...",
            "前场的观影结束后，受到了爱好者热情的推荐……" => "A movie buff leaving the last screening gives you an enthusiastic recommendation...",
            "要看电影吗？" => "Watch the movie?",
            "也没什么事情，进去看看吧。" => "I've got time. Why not?",
            "感觉有些乏了，还是先算了。" => "I'm tired. Maybe later.",
            "出来后和电影爱好者进行了讨论，感觉思想受到了冲击……" => "Afterward, a conversation with the movie buff challenges your ideas...",
            "和电影爱好者的交流受益很多……{ability:3}提升了。" => "You learn a lot from the conversation... {ability:3} rises.",
            "因为玩了很长时间微博……" => "You spend ages on social media...",
            "手里的钱不是很多……" => "I'm a little short on cash...",
            "还是换个地方休闲吧……" => "I'll unwind somewhere else...",
            "那今天就先这样吧。" => "That's enough for today.",
            "电影院门口似乎有很多人聚在一起，不知道在干什么？" => "There's a crowd outside the cinema. What's going on?",
            "询问了一下，原来是电影爱好者们在组织观影聚会。" => "You ask around. A group of movie fans is organizing a screening.",
            "看起来他们还有名额，要参加吗？" => "They still have room. Join them?",
            "总的来说也是看电影，参加吧。" => "I'm here for a movie anyway.",
            "觉得有些吵，还是自己看吧。" => "Too noisy. I'll watch alone.",
            "向组织者交了电影票钱，加入了观影聚会，一起进行了精彩的观影体验。" => "You pay the organizer for a ticket and have a great time watching with the group.",
            "上传了观影聚会的现场照片。" => "Posted a photo of the group screening.",
            "发布微博后，粉丝数量上涨了！" => "You gain fans after posting!",
            "不过手里的钱并不够看电影的……" => "You don't have enough for a movie, though...",
            "糗了，今天就算了吧……" => "How embarrassing. Maybe another day...",
            "找了一部新电影，安静地享受了一会……" => "You find a new movie and enjoy some peace and quiet...",
            "看完电影的时候，时间已经不早了。" => "It's getting late by the time the movie ends.",
            _ => SocialPost(original)
        };

        internal (string Title, string Value, float Change) OutingResult(OutingNode node)
        {
            float amount = Receipts(current).Last(receipt => receipt.day == CareerDayOffset && receipt.node == node.id).amount;
            string title = node.operation switch
            {
                OutingEffect.Cash => Localize("资金", "Funds"),
                OutingEffect.Trait => (English ? EnglishTraits : TraitNames)[node.attribute],
                OutingEffect.TeamStress => Localize("全队压力最多", "Team stress up to"),
                OutingEffect.PersonalStress => Localize("压力", "Stress"),
                OutingEffect.BattleAbility => (English ? EnglishBattleAbilities : BattleAbilityNames)[node.attribute],
                _ => Localize("粉丝", "Fans")
            };
            return (title, node.operation == OutingEffect.Cash ? $"{amount:+0;-0;0}G" : $"{amount:+0.#;-0.#;0}", amount);
        }

        internal string OutingCopy(OutingNode node)
        {
            if (node.requirement == OutingRequirement.Money)
                return Localize("现金不足", "Not enough money");
            if (node.showReceipt)
            {
                var result = OutingResult(node);
                return result.Title + " " + result.Value;
            }
            return OutingCopy(OutingLine(node.text));
        }

        internal string OutingCopy(string copy) => Substitute(copy).Replace("{moneyunit}", "G");

        private static bool ValidateOutingProgress(ref Checkpoint save)
        {
            int day = save.calendar.dayOffset;
            int first = FirstPlayableEvening(save);
            if ((IsOuting(save.node) || Receipts(save).Length != 0) && (day < first || day > FinalDay))
                return false;
            int lastDay = first, lastDinner = first - 1;
            foreach (var receipt in Receipts(save))
            {
                if (receipt.day < lastDay || receipt.day > save.calendar.dayOffset || IsOfficialDay(receipt.day) ||
                    string.IsNullOrEmpty(receipt.node) || !OutingNodesById.Value.TryGetValue(receipt.node, out var effect) ||
                    receipt.day == 0 && !effect.Evening ||
                    !AvailableOn(OutingSites.Value[effect.Site], effect.IsRandom, effect.Evening, Original.Starts.AddDays(2 + receipt.day)) ||
                    !ValidOutingReceipt(save, receipt, effect))
                    return false;
                if (IsStressEffect(effect.operation))
                {
                    if (lastDinner == receipt.day)
                        return false;
                    lastDinner = receipt.day;
                }
                lastDay = receipt.day;
            }
            if (!IsOuting(save.node))
                return !save.calendar.outingBlackout && !save.calendar.outingPhone && !save.calendar.outingFromFriendly;
            if (!OutingNodesById.Value.TryGetValue(save.node, out var node) || day == 0 && !node.Evening ||
                !AvailableOn(OutingSites.Value[node.Site], node.IsRandom, node.Evening, CareerDateFor(save)) ||
                node.operation != OutingEffect.None && !node.showReceipt ||
                !node.Evening && save.calendar.outingFromFriendly ||
                node.requirement != OutingRequirement.None &&
                (node.requirement != OutingRequirement.Money || MeetsOutingRequirement(save, node)))
                return false;
            if (node.showReceipt && !Receipts(save).Any(receipt => receipt.day == day && receipt.node == node.id))
                return false;
            save.node = node.Evening ? EveningOutingReturn(save) : OutingReturn;
            return true;
        }

        private static (int Min, int Max) OutingAmountRange(OutingNode node)
        {
            if (!node.randomAmount)
                return (node.amount, node.amount);
            int low = (int)(node.amount * .91f), high = (int)(node.amount * 1.09f);
            return (Math.Min(low, high), Math.Max(low, high));
        }

        private static bool ValidOutingReceipt(Checkpoint save, OutingReceipt receipt, OutingNode node)
        {
            if (IsStressEffect(node.operation))
                return receipt.amount == node.amount && receipt.ladderBefore >= 0 &&
                    receipt.ladderBefore <= (save.ladder.history?.Length ?? 0);
            if (receipt.ladderBefore != 0)
                return false;
            if (node.operation == OutingEffect.Cash)
                return receipt.amount == node.amount;
            if (node.operation is not (OutingEffect.Trait or OutingEffect.BattleAbility or OutingEffect.Fans))
                return false;
            var range = OutingAmountRange(node);
            return receipt.amount >= Math.Min(0, range.Min) && receipt.amount <= Math.Max(0, range.Max);
        }
    }
}
