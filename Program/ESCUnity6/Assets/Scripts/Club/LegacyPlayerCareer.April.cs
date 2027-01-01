using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        private const int AprilLiveDay = 15, AprilPrelimDay = 19;
        private const string AprilPrefix = "april:";
        private const string AprilPrelimPrefix = "april:prelim:";
        private const string AprilLivePrefix = "april:live:";
        private static readonly int[] EarlyTrainingDays = { 2, 4 };
        private const string EarlyTrainingPrefix = "april:early-training:";
        private static readonly int[] SpecialTrainingDays = { 10, 14, 17 };

        [Serializable]
        internal struct AprilProgress
        {
            public int[] trainingAwards, earlyTrainingAwards;
            public int streamRoute, streamLadderBaseline, streamSettledRounds;
            public bool streamTrainingPaid;
            public AprilStreamChoice[] streamChoices;
            public int dinnerCompanion;
            public QualifierProgress preliminary;
        }

        [Serializable]
        internal struct AprilStreamChoice
        {
            public int choice, roll;
        }

        [Serializable]
        internal sealed class AprilStoryNode : StoryNode
        {
            public int scene, award;
            public bool blackout, stress;
            public string replacedName;
        }

        [Serializable]
        private sealed class AprilScheduleDay
        {
            public int offset;
            public string entry, exercise;
            public bool train;
        }

        [Serializable]
        private sealed class AprilScheduleDefinition
        {
            public AprilScheduleDay[] days, earlyDays;
            public AprilStoryNode[] story;
        }

        private static readonly Lazy<AprilScheduleDefinition> AprilScheduleSource = new(() => JsonUtility.FromJson<AprilScheduleDefinition>(
            Resources.Load<TextAsset>("PlayerCareer/Training/april_schedule").text));

        // April through the June final share lines across training and match branches.
        internal static string ScheduleLine(string original) => original switch
        {
            "诶？今天难得教练不在啊。" => "Huh? It's rare for Coach to be away.",
            "训练了！训练了！" => "Time to train! Let's go!",
            "趁着教练不在，咱们主动点，训练完好赶紧休息。" => "Let's get started without Coach so we can take a break sooner.",
            "哎，{player:nickname}，一会休息的时候去哪吃饭啊？" => "Hey, {player:nickname}, where should we eat on our break?",
            "……啊，算了，到时候再说，训练训练。" => "…Ah, never mind. We'll decide later. Let's practice.",
            "哎，{player:nickname}帮个忙，gank一下。" => "Hey, {player:nickname}, give me a hand with a gank!",
            "Gank成功抓到对面的中单，团战获得了巨大优势。" => "You catch their mid laner in a gank, giving your team a huge edge in the fight.",
            "训练结束了。" => "Training is over.",
            "对面的中单虽然跑掉了，但多打了几轮并线，以经济优势击败了对方。感觉自身的训练效率提高了。" => "Their mid laner escapes, but a few extra waves give you the gold lead to win. Your training feels more efficient.",
            "今天又有训练了……" => "More training today…",
            "对了{player:nickname}，你喜欢看电影吗？" => "By the way, {player:nickname}, do you like movies?",
            "看IceSword的表情好像最近发现了什么好看的电影。" => "From the look on IceSword's face, he's found something good.",
            "最近我打算去看一部恋爱电影，剧情和演员感觉不错，要一起去不？" => "I'm thinking of seeing a romance. The story and cast look good. Want to come?",
            "对了，先给你看看宣传海报再说……" => "Here, let me show you the poster first…",
            "从IceSword的手机上看到了电影的宣传海报……" => "IceSword shows you the poster on his phone…",
            "海报上面是一个很漂亮的女明星……" => "There's a beautiful actress on the poster…",
            "唉……算了，还是我自己去看吧，两个男人去看恋爱电影——" => "Oh… never mind. I'll go alone. Two guys going to see a romance together…",
            "感觉很奇怪啊。" => "It'd feel a little weird.",
            "啊，该训练了。" => "Oh, time to train.",
            "{player:nickname}麻烦支援一下中路吧！" => "{player:nickname}, can you help me out in mid?",
            "或者埋伏一下对面打野也行，我有预感对面打野一会要来抓我了。" => "Or ambush their jungler. I have a feeling I'm about to get ganked.",
            "发育自身，虽然IceSword中路的压力变大了，但上路被带崩，兵线推上了高地。" => "You focus on farming. IceSword is under more pressure in mid, but top collapses and your wave reaches their base.",
            "成功支援中路，赢得了局部团战的胜利。" => "You rotate to mid and win the skirmish.",
            "对面打野遭遇了我方的埋伏，团队buff易主，获得了巨大的战局优势。" => "You ambush their jungler and steal the team buff, gaining a huge advantage.",
            "今天是周末休息日，不安排训练。" => "It's the weekend. There's no training today.",
            "去四处走走放松一下吧。" => "Go out and relax a little.",
            "来来来，都过来，我们讲一下今天的训练内容。" => "Gather round. Let's go over today's training.",
            "教练讲解了今天的训练内容，需要和IceSword一起训练打野位向队友进行gank支援的行为。" => "Coach pairs you with IceSword to practice supporting teammates with jungle ganks.",
            "哦！{player:nickname}，今天要好好表现啊！" => "All right, {player:nickname}, show us what you've got!",
            "对了，晚上训练结束去吃……" => "So, after training tonight, let's go eat…",
            "哎呦！好疼……" => "Ow! That hurt…",
            "禁止交头接耳！没有别的事情的话，赶紧进入训练！" => "No side conversations! If there are no questions, start practicing!",
            "不想好好练……就赶紧给我滚蛋！" => "If you're not here to train, get out!",
            "好啦好啦……知道了。" => "Okay, okay… got it.",
            "{player:nickname}！帮我！搞他！" => "{player:nickname}! Help me! Get him!",
            "和IceSword一起作战，轻松地击败了对面。" => "You and IceSword make short work of your opponents.",
            "奋力对线，稳稳当当赢得了胜利，感觉基础更加夯实了。" => "You hold your lane and win comfortably. Your fundamentals feel stronger.",
            "大家麻烦过来集合一下，我代替教练说一下今天的训练内容吧。" => "Everyone, gather round. I'm covering today's training plan for Coach.",
            "哦！好的！今天又要和哪些对手搏斗了呢，真是期待！" => "Great! Who are we up against today? I can't wait!",
            "好了不要激动，{player:nickname}今天麻烦你在下路和我练习对我方和地方野区的掌控以及骚扰。" => "Easy there. {player:nickname}, join me in bot. We'll practice controlling both jungles and disrupting the enemy.",
            "至于FFFire就麻烦你在线上盯紧对方的动向。" => "FFFire, keep an eye on their movements in lane.",
            "总之，我们今天的训练内容就是打野和线上的情报配合，加油。" => "Today is about sharing information between the jungler and laners. Let's go!",
            "没问题！线上就交给我吧！" => "No problem! Leave the lane to me!",
            "{player:nickname}！对面线上没有人，注意一下！" => "{player:nickname}! They've gone missing from lane. Watch out!",
            "我这里也没有发现，野区安全。" => "No sign of them here either. Our jungle is clear.",
            "我过去FFFrie那里支援！" => "I'll go back up FFFire!",
            "我中埋伏了！" => "It's an ambush!",
            "优势不大，但在FFFire和Watch的协力配合下，赢得了团战。" => "It's close, but FFFire and Watch work together to win the fight.",
            "专注在对线，提升射手操作上，感觉自身基础能力提高了" => "Focusing on laning and ADC mechanics strengthens your fundamentals.",
            "大家都过来一下，我分配下今天你们的训练任务。" => "Come over here. I'll hand out today's assignments.",
            "Watch和Anword，你们两个今天和{player:nickname}一组。" => "Watch, Anword, you're with {player:nickname} today.",
            "{player:nickname}，你负责辅助Anword在线上的发育，Watch继续负责打野。" => "{player:nickname}, help Anword farm in lane. Watch, stay in the jungle.",
            "你们三个一组，磨合一下下路gank的配合。" => "You three will practice coordinating ganks in bot.",
            "剩下的人，继续训练对线和英雄的熟练度！就这样！" => "Everyone else, keep working on laning and hero mastery. That's all!",
            "Watch和{player:nickname}，加油。" => "Watch, {player:nickname}, good luck!",
            "训练的时候不要交头接耳不知道吗！" => "What did I say about chatting during training?",
            "……" => "…",
            "{player:nickname}我这里打野需要支援。" => "{player:nickname}, I need help in the jungle.",
            "啊啊啊……要死了。" => "Ahhh… I'm going to die!",
            "帮助Watch清理了我方野区，甚至还抓到了对方打野。" => "You help Watch clear your jungle and even catch the enemy jungler.",
            "Anword因为治疗突进塔下，干掉了对方的辅助和射手。" => "With your heal, Anword dives the tower and takes out their support and ADC.",
            "Watch进入下路进行gank，成功围杀了对方下路的两人，感觉自己的战术思维上有了提升。" => "Watch ganks bot and you trap both enemies. Your tactical awareness improves.",
            "大家都在吗？" => "Is everyone here?",
            "逗逗鱼平台和我联系，希望和我们合作进行一次线上的直播活动，你们今天有空吗？" => "Doudouyu wants to host a livestream with us. Are you free today?",
            "恩，确实是要以训练为重。你们继续加油训练" => "Right, training comes first. Keep working hard.",
            "拒绝了直播的请求。" => "You turn down the livestream invitation.",
            "整个战队一起进行了训练。效果十分不错。" => "The whole team trains together. It's a very productive session.",
            "恩，适当的调节也是必要的。好好加油，要让观众对我们战队有个好印象！" => "A change of pace can help. Give the audience a good impression of our team!",
            "那大家准备一下，我让化妆师给大家简单化个妆，一会我们就开始了。" => "Get ready. I'll have the makeup artist give everyone a quick touch-up. We'll start soon.",
            "直播开始了。已经有不少观众进入了直播间。" => "The stream begins. Plenty of viewers are already watching.",
            "接下来准备表演什么呢？" => "What should you do next?",
            "直播的效果一般般，增加了一些观众。" => "The stream goes reasonably well and attracts a few more viewers.",
            "进行了直播表演……" => "You perform live…",
            "因为能力出色，直播的效果很好。直播间的观众增加了！" => "Your skills impress the audience. More viewers join!",
            "因为能力不够，直播搞砸了……直播间的观众减少了！" => "You struggle with the performance… Viewers leave the stream.",
            "一段时间后结束了这次直播。" => "The stream ends a little later.",
            "感谢你们的支持。期待我们的下次合作。" => "Thanks for your support. We look forward to working with you again.",
            "今天赛场的人虽然不是很多，但仍然有一些观众在看台上看着。" => "The venue isn't crowded, but there are spectators in the stands.",
            "稍微有些紧张……" => "You feel a little nervous…",
            "别紧张……" => "Relax…",
            "{npc:16:name}稍微安抚了一下大家的情绪，然后走出了玻璃房。" => "{npc:16:name} calms everyone down and leaves the booth.",
            "随着倒计时的终止，比赛开始了。" => "The countdown ends and the match begins.",
            "敌方的水晶承受不住最后的进攻，轰然倒塌……" => "The enemy crystal crumbles under the final assault…",
            "比赛胜利！" => "Victory!",
            "赢了！{playerteam:name}赢了！" => "We won! {playerteam:name} won!",
            "大家都很兴奋，互相拥抱着庆祝胜利……" => "Everyone hugs and celebrates the win…",
            "好了，大家稍微冷静一下。" => "All right, settle down for a moment.",
            "出去和对手握手吧。" => "Go shake hands with the other team.",
            "和对手握手之后，经过短暂的颁奖仪式……" => "You shake hands with your opponents and attend a brief awards ceremony…",
            "比赛便落幕了。" => "The event draws to a close.",
            "嗯，今天的胜利很难得，说明我们的努力没有白费。" => "That was a hard-earned win. Our work paid off.",
            "今天晚上就庆祝一下吧。" => "Let's celebrate tonight.",
            "随着一声“干杯”，庆功聚会算是开始了。" => "A shout of “Cheers!” kicks off the victory party.",
            "作为我们职业生涯的首胜，今天好好吃喝一顿吧。" => "Here's to our first win as pros. Let's enjoy a good meal together.",
            "我还有些其他事情要忙，你们好好聚一聚好了。" => "I've got a few things to take care of. You all have fun.",
            "嗯，你们年轻人聚会，我就不耽误你们的气氛了，好好玩。" => "I'll let you youngsters enjoy yourselves. Have a good time.",
            "但是别喝太多啊，下周训练宿醉可不行。" => "Just don't overdo it. No hangovers at training next week!",
            "{npc:25:name}和{npc:16:name}离开了烧烤摊。" => "{npc:25:name} and {npc:16:name} leave the barbecue stand.",
            "作为队长，要不要起头敬酒呢？" => "As captain, should you propose a toast?",
            "哈哈，敬队长！以后我们要再接再厉啊！" => "Ha! To our captain! Let's keep it up!",
            "{npc:17:nickname}大口干掉了杯中酒，一下子有些上头，众人都笑了起来。" => "{npc:17:nickname} downs his drink. It goes straight to his head and everyone laughs.",
            "我干了，你随意！" => "I'll finish mine. You take your time!",
            "不过我不能喝太多啊……明天还要去网吧刷副本呢。" => "I can't drink too much, though… I've got a dungeon run at the internet cafe tomorrow.",
            "考虑到第二天的生活，也没有喝的太快。" => "With tomorrow in mind, you pace yourself.",
            "{player:nickname}干杯！" => "Cheers, {player:nickname}!",
            "{npc:19:nickname}喝得挺快的，或许和他身材的原因有关吧……" => "{npc:19:nickname} drinks pretty fast. Maybe it's his build…",
            "呃，我有些不胜酒力，就不干杯了。" => "I can't handle much alcohol, so I'll sit this one out.",
            "和{npc:21:nickname}轻轻碰了下杯，他也只是稍微喝了几小口。" => "You clink glasses with {npc:21:nickname}. He takes a few small sips.",
            "又看了看{npc:20:nickname}……" => "You glance over at {npc:20:nickname}…",
            "我就算了，个人原因，酒精过敏来着……" => "I'll pass. I'm allergic to alcohol…",
            "那就喝汽水，饮料代酒，怎么也要喝一杯！" => "Have a soda, then. Any drink will do for a toast!",
            "在{npc:18:nickname}的起哄下，{npc:20:nickname}倒了一杯汽水，互相碰了一杯。" => "At {npc:18:nickname}'s urging, {npc:20:nickname} pours a soda and clinks glasses with you.",
            "大吃大喝了一顿，最后喝得有些飘了。" => "After a big meal and a few drinks, you feel a little light-headed.",
            "希望第二天不会宿醉……" => "You hope you won't have a hangover tomorrow…",
            "没有主动站起来敬酒，但最后被大家灌醉了。" => "You skip the toast, but the others keep filling your glass until you're drunk.",
            "总感觉眼前有好几种颜色在飘……想要抓住它……" => "Colors seem to float in front of you… You reach out to catch one…",
            "抓住哪种颜色呢？" => "Which color do you reach for?",
            "酒喝得太多，最后扶着{npc:21:nickname}回到了{base}……" => "After too much to drink, you help {npc:21:nickname} back to {base}…",
            "酒喝得太多，最后和{npc:18:nickname}互相搀着回到了{base}……" => "After too much to drink, you and {npc:18:nickname} lean on each other on the way back to {base}…",
            "酒喝得太多，被{npc:17:nickname}搀着回到了{base}……" => "You've had too much to drink. {npc:17:nickname} helps you back to {base}…",
            "比赛输了……" => "You've lost the match…",
            "赛场上的大家情绪都不是很好……" => "Everyone looks downcast at the venue…",
            "所有人都默默地回到了基地。" => "The whole team returns to base in silence.",
            "回到基地后，所有人都坐在之前训练的座位上……" => "Back at base, everyone sits down at their usual training stations…",
            "因为{npc:25:name}之前说过，输了一次比赛俱乐部就会解散。" => "{npc:25:name} said the club would disband after a single loss.",
            "所以这样一来就全都结束了……" => "So this is how it all ends…",
            "最终还是输了……" => "We lost after all…",
            "所以，战队肯定要如期解散了，毕竟我们没能够拿到晋级的名额。" => "We didn't qualify. I guess the team really is going to disband.",
            "唉！还是输掉了！" => "Damn! We still lost!",
            "都怪我……要是之前能……" => "It's all my fault… If only I'd…",
            "这会丧气有什么用啊。" => "What's the use of getting down about it now?",
            "对了，你接下来打算怎么办？" => "So, what are you going to do next?",
            "回家吧……" => "Go home, I guess…",
            "那你呢，{npc:21:nickname}？" => "What about you, {npc:21:nickname}?",
            "我？回去上学吧。" => "Me? I'll go back to school.",
            "嗯……我打算再去别的战队试试。" => "Well… I think I'll try out for another team.",
            "{npc:18:nickname}，你总问别人，自己是怎么打算的？" => "{npc:18:nickname}, you keep asking everyone else. What are your plans?",
            "随便啊，我再去找份工作就好了，就像以前一样。" => "Whatever. I'll just find another job, like before.",
            "嗯，大家都有自己的决定就好。" => "Good. I'm glad everyone's made up their mind.",
            "我接下来也要回到老家了，毕竟都这个年纪了……" => "I'm heading back to my hometown too. At my age…",
            "看来大家都有自己的打算了……" => "It sounds like everyone has a plan…",
            "这个时候，教练走了进来。" => "Just then, Coach walks in.",
            "这次比赛可惜了……" => "That was a tough loss…",
            "不过这个战队也因此告一段落了。" => "I'm afraid this is the end of the road for our team.",
            "嗯……{player:nickname}有什么打算吗？" => "So… {player:nickname}, what are your plans?",
            "和{npc:16:name}说了自己的想法……" => "You tell {npc:16:name} what you're thinking…",
            "好吧，自己做的决定就不要放弃，以后加油吧。" => "All right. Stick with your decision. Good luck out there.",
            "俱乐部就这样解散了……" => "And just like that, the club disbands…",
            "再接下来，就是另外一个故事了……" => "What comes next is another story…",
            "游戏结束" => "Game over",
            "使用英雄： {training:hero} 开始了训练。" => "You start training with {training:hero}.",
            "训练进行中......" => "Training in progress…",
            "那个……FFFire，还有，{player:nickname}麻烦过来一下吧。" => "Um… FFFire, and {player:nickname}, could you come over here?",
            "仏仏仏、你磕巴吗？" => "F-f-f… Are you stuttering?",
            "啊？你不是叫……FFFire吗？" => "Huh? Isn't your name… FFFire?",
            "哈哈……我和你开玩笑呢，别紧张。" => "Ha! Just kidding. Relax.",
            "嗯，是这样吗……" => "Oh… right…",
            "啊，对了，教练他说让我们三个一组，训练一下中期的……" => "Anyway, Coach wants the three of us to practice our mid-game…",
            "我知道了！教练让我们三个比一比谁在线上的补兵多是吧！" => "I know! Coach wants us to see who gets the most last hits in lane!",
            "不是这样的……教练说，让{player:nickname}辅助我在前期尽快成长起来。" => "That's not it… Coach wants {player:nickname} to help me farm up early.",
            "中期和你在上路汇合或者你从上路下来和我们汇合给对方的单条线造成压力。" => "Mid-game, we'll join you in top or you'll come down to us so we can pressure one lane together.",
            "净扯，这么一来不是差了一条线的经济吗！" => "That's ridiculous! We'd miss out on a whole lane of farm!",
            "总、总之，我们先开始练习吧。" => "A-anyway, let's start practicing.",
            "哎哎哎，你们什么时候上来啊，我这边都拿了对面四个人头了，再不来我就直接自己推了啊。" => "Hey, when are you coming up here? I've got four kills already. Any longer and I'll just push on my own.",
            "我去！怎么这藏了一万个人！{player:nickname}，救命啊！" => "Whoa! Where did all these people come from? {player:nickname}, help!",
            "我们要不要去帮……啊，对面的打野下来推塔了，小心！" => "Should we go help… Oh, their jungler's pushing our tower. Watch out!",
            "迅速解决了对方打野，但FFFire交了人头，顶着上路失守的压力，险胜赛局。感觉自己的抗压能力提升了。" => "You quickly take out their jungler, but FFFire goes down. You scrape out a win despite losing top. You're learning to handle pressure.",
            "FFFire的危机解除，但下路却被对方的人推掉，只好围魏救赵，成功扳回优势。" => "You save FFFire but lose bot. Pressuring the other side of the map helps you regain the lead.",
            "因为没有注意对方打野交了一次人头，但Anword的超常发挥拿到了下路的三个人头。" => "You miss the enemy jungler and give up a kill, but Anword outdoes himself with three kills in bot.",
            "那是教练自己的想法，就不要强加在别人身上好吗！" => "That's your opinion, Coach. Could you stop forcing it on everyone else?",
            "我只是表示你现在身为职业选手不能被感情左右状态，所以……" => "I'm saying you're a pro now. You can't let your love life affect your performance, so…",
            "我知道，但是感情这种事情说不准的啊。" => "I know, but you can't predict how you'll feel about someone.",
            "所以说不准就暂时不要谈，我不是说了……" => "Then hold off on dating for now. Like I said…",
            "不谈不就错过了吗……" => "But what if I miss my chance?",
            "唉，真不知道教练你有没有谈过恋爱……" => "I wonder if you've ever been in love, Coach…",
            "少废话，你们赶紧训练。" => "Enough talk. Start training.",
            "今天FFFire和{player:nickname}一起练习单线。" => "FFFire and {player:nickname}, work on solo laning together today.",
            "哼……" => "Hmph…",
            "{player:nickname}，这次要不要试试协同进攻，对他们的中路和上路同时施压？" => "{player:nickname}, want to coordinate our attacks and pressure mid and top at the same time?",
            "专注了自身的提升，赢得了战局。" => "You focus on developing your own skills and win the match.",
            "和FFFire一起配合，让对方应接不暇。" => "You and FFFire coordinate your attacks, leaving your opponents scrambling.",
            "IceSword、Anword……对了，还有{player:nickname}你们三个过来一下。" => "IceSword, Anword… and {player:nickname}, come over here.",
            "今天的训练内容是配合IceSword支援中路，在每一次小规模团战时掌握对中路的优势或者防止中路劣势的进一步扩散。" => "Today you'll back up IceSword in mid. Use each skirmish to secure an advantage or keep a deficit from growing.",
            "……喂，IceSword，你今天怎么没什么精神？" => "…Hey, IceSword, why do you look so tired?",
            "啊，教练，我昨天熬了个通宵……" => "Uh, Coach, I was up all night…",
            "都跟你们说过多少回了，该训练的时候训练，该休息的时候……" => "How many times have I told you? Train when it's time to train, and when it's time to rest…",
            "通宵打游戏来着……" => "I was up playing games…",
            "唉……怎么说你好呢。总之，训练你也不能落下。" => "What am I going to do with you? You still have to train.",
            "以后你可给我少熬点夜，你说今天要是有比赛不就全耽误了。" => "Cut back on the all-nighters. What if we'd had a match today?",
            "唉，麻烦……知道了知道了，今天不是没有比赛吗。" => "Oh, come on… I get it. We don't have a match today, do we?",
            "那你也得给我……行了，训练吧！" => "You still need to… Oh, just get to practice!",
            "呼叫Anword！呼叫{player:nickname}！" => "Anword! {player:nickname}! Come in!",
            "中路顶不住了！请求支援！" => "I can't hold mid! I need help!",
            "我们马上过去……" => "On our way…",
            "{player:nickname}要不……我们先帮打野把这个buff收掉吧？" => "{player:nickname}, should we help our jungler secure this buff first?",
            "留在下路不断收掉兵线提供了坚实的经济收入。感觉对经济收入的理解和实行有了提升。" => "Clearing waves in bot gives you a steady income. You're getting better at finding and securing farm.",
            "中路一塔被打掉之前，驱逐了敌人，并主动开团打开局面，让IceSword拿到了五杀。" => "You drive them off before the first mid tower falls and start a fight that gets IceSword a pentakill.",
            "虽然IceSword被卖，但中路的损失赢得了更多的打野机会，收掉了双方所有野区。" => "Leaving IceSword on his own costs you mid but gives you time to clear both jungles.",
            "注意一下，这个月我给大家设立了新的天梯目标。" => "Listen up. I've set new ladder goals for this month.",
            "希望大家能够努力训练早日达成。" => "Work hard and try to reach them soon.",
            "来来来，大家集合一下！" => "Gather round, everyone!",
            "最近罗涵联系我说……" => "Luo Han got in touch recently…",
            "电子竞技协会出台了一些考核项目，需要职业选手参加。" => "The esports association has introduced some assessments for professional players.",
            "我现在给大家发下去考核须知，了解之后我们就开始进行考试吧。" => "I'll hand out the instructions. Once you've read them, we'll start the exam.",
            "稍微看了一下协会发来的考核须知……然后就开始准备考试了。" => "You skim the association's instructions and get ready for the exam.",
            "“电子竞技协会职业道德考核试卷”" => "Esports Association Professional Ethics Exam",
            "第一题……" => "Question 1…",
            "罗宁是一名职业选手，在一次职业比赛中，他赢得了比赛冠军并且直接在台上拿起了奖杯。" => "Luo Ning is a professional player. He won a tournament and immediately lifted the trophy on stage.",
            "赛后，罗宁被战队经理警示了以后要遵守赛场道德。请问罗宁违反了怎样的电子竞技的赛场道德？" => "Afterwards, his manager reminded him to observe tournament etiquette. What did Luo Ning do wrong?",
            "第二题……" => "Question 2…",
            "周元在比赛当中遇到了严重的网络延时干扰，请问他应该怎样做？" => "Zhou Yuan experiences severe network lag during a match. What should he do?",
            "第三题……" => "Question 3…",
            "电子竞技的竞技性为怎样的社会活动提供了机会？" => "What kind of social activity does competitive esports encourage?",
            "第四题……" => "Question 4…",
            "日常训练当中，可以在游戏中使用外挂辅助软件来获得胜利吗？" => "Is it acceptable to use cheats to win during daily practice?",
            "第五题……" => "Question 5…",
            "日常训练当中，遇到水平不好的队友应该怎样对待？" => "How should you treat a struggling teammate in daily practice?",
            "考试结束了……" => "The exam is over…",
            "考试结果出来了。" => "The results are in.",
            "成绩是100分！" => "You scored 100!",
            "及格了，考试通过了！" => "You passed!",
            "成绩是80分！" => "You scored 80!",
            "成绩是60分！" => "You scored 60!",
            "成绩是40分……" => "You scored 40…",
            "没及格……" => "You didn't pass…",
            "成绩是20分……" => "You scored 20…",
            "成绩竟然是0分……" => "You scored 0…",
            "教练还没到……" => "Coach isn't here yet…",
            "要不然，今天我们练习对敌方的输出配合吧……" => "Why don't we work on coordinating our damage today?",
            "既然这样。IceSword，一起组队训练吧。" => "All right, IceSword, let's team up.",
            "嗯嗯，不过我们两个都是单线上的，要不要让{player:nickname}担任打野或者下路位置呢？" => "Sure, but we're both solo laners. Should we have {player:nickname} play jungle or bot?",
            "好！那{player；nickname}就负责下路的辅助位置吧，到时候开团也能控制一下队伍的整体状态。" => "Great! {player；nickname} can support in bot and keep an eye on the whole team when we engage.",
            "今天你们……" => "Today you'll…",
            "原来都已经讨论起来了吗？你们商量好要训练什么了吗？" => "Oh, you've already started discussing it? Have you decided what to practice?",
            "我们打算练习团战输出的集火配合，教练你看这样的方向可行吗？" => "We want to practice focusing fire in team fights. What do you think, Coach?",
            "嗯——" => "Hmm…",
            "看样子教练对这个方向不是很满意呢。" => "Looks like Coach isn't too happy with our plan.",
            "不，你们就先按照这个方向训练吧，我觉得还可以。" => "No, go ahead. I think it's worth a try.",
            "哦！赶紧训练，练完好休息了！" => "Great! Let's get started so we can take a break afterwards!",
            "中路准备开团！集合集合！" => "Fight in mid! Group up!",
            "我来了、我来了、我来了！" => "I'm coming, I'm coming!",
            "诶你别抢我人头啊！" => "Hey, don't steal my kill!",
            "谁稀得跟你抢啊，不是说要练习集火吗？" => "Who wants your kill? Aren't we practicing focus fire?",
            "嘿，你别卡我走位啊。" => "Hey, don't block my path!",
            "……果然。" => "…Just as I thought.",
            "{player:nickname}，这种情况下你应该知道怎么做吧？" => "{player:nickname}, you know what to do here, right?",
            "大家的站位逐渐理想起来，扰乱了敌方AOE技能的释放，同时也增加了输出空间。" => "Your positioning improves. The enemy struggles to land area attacks and your team has more room to deal damage.",
            "合理的帮助下，IceSword拿到了本局的ACE。感觉对集火方面的控制有了很大的提升。" => "With your help, IceSword earns the ACE award. You've made real progress in focusing fire.",
            "比赛结束后，一众人来到了烧烤摊这里庆祝今天比赛的胜利。" => "After the match, everyone heads to the barbecue stand to celebrate the win.",
            "{npc:25:name}今天有些事情没有来，来吧，我敬大家一杯。" => "{npc:25:name} couldn't make it today. Let me raise a glass to you all.",
            "今天的比赛辛苦了——当然以后也要再接再厉才是。" => "You worked hard today. Let's keep it up.",
            "那是当然，毕竟我们还有很长远的目标不是吗？" => "Of course. We've still got a long way to go, right?",
            "作为队长说点什么吗？" => "As captain, should you say something?",
            "{npc:20:nickname}笑了笑没说话，能感觉到他很高兴。" => "{npc:20:nickname} smiles without a word. You can tell he's happy.",
            "气氛打开后，所有人便开始推杯换盏……" => "Once everyone relaxes, the toasts begin…",
            "要我说啊……" => "If you ask me…",
            "你们这些年轻……嗝……人就是沉不住气。" => "You young… hic… people are too impatient.",
            "其实今天你们……" => "Actually, today you…",
            "很少能看到{npc:16:name}喝酒，没想到喝醉后他话还挺多的……" => "You rarely see {npc:16:name} drink. Who knew he got so talkative after a few drinks?",
            "当然了，这也付出了全桌人都喝趴下的代价。" => "Of course, by then everyone at the table is out cold.",
            "还好身为有作为队长的觉悟，打车把所有人都送回了家。" => "Luckily, you take your duties as captain seriously and get everyone home in taxis.",
            "嘿嘿，是吗？我最近还感觉自己胖了呢。" => "Heh, really? I thought I'd put on weight lately.",
            "这之后{npc:19:nickname}喝了不少，能感觉到他很高兴。" => "{npc:19:nickname} drinks quite a bit after that. He seems delighted.",
            "哈哈……那倒不是，我晚上偶尔还是会去的。" => "Ha… Well, I still go some nights.",
            "说完这句话后，{npc:18:nickname}的喝酒速度加快了……看来他今天晚上是不打算去网吧了。" => "After saying that, {npc:18:nickname} starts drinking faster… Looks like he's skipping the internet cafe tonight.",
            "唉……不行啊。" => "Oh dear… This won't do.",
            "什么不行啊，教练？" => "What won't do, Coach?",
            "当然是你啊——FFFire，你知道辅助是什么意思吗？" => "You, FFFire! Do you know what a support does?",
            "呃、嗯……啊。" => "Uh, well… um…",
            "那个，教练我也不是故意的嘛……" => "I didn't mean to, Coach…",
            "最近你和Get的组队训练记录我分析了一下，本来是考虑到Anword的状态不是很稳定所以希望你能够在需要的时候担任射手的位置。" => "I reviewed your recent sessions with Get. Anword's form has been uneven, so I wanted you to fill in as ADC when needed.",
            "但看到你和Get的配合让我很担心……对线上，你过于着急了。" => "But your coordination with Get worries me… You're too impatient in lane.",
            "射手位置不像你的上单位置一样一人雄起全线贯通，你还有Get这个辅助后盾和需要牵扯的对象。" => "Playing ADC isn't like taking over top on your own. Get has your back as support, and you need to look out for him too.",
            "总之……今天的训练你继续回归上单位置，不过还是要和Get一组。" => "Anyway, you're back in top for today's practice, but you'll still group with Get.",
            "啊？那Get给匹配的路人做辅助吗？" => "Huh? Is Get going to support a random teammate?",
            "不，{player:nickname}你来打射手位，让FFFire好好学习一下。" => "No. {player:nickname}, play ADC and show FFFire how it's done.",
            "就这样，开始训练吧。" => "That's it. Start training.",
            "哎呀，糟了，光顾着看你们打配合，我要被人抓了！" => "Oh no! I was watching you two coordinate and now I'm about to get ganked!",
            "挺住！我们马上过去。" => "Hang on! We're coming.",
            "对面一塔还有点血量，要不要推掉塔再过去？" => "Their outer tower is low. Should we take it first?",
            "加入上路战局形成反包围，帮助FFFire拿到了上路的三杀。" => "You turn the tables in top and help FFFire get a triple kill.",
            "训练结束了" => "Training is over.",
            "虽然FFFFire重伤回城，但和Get一鼓作气推掉了下路一塔，推进了战线。" => "FFFFire has to recall at low health, but you and Get take the first bot tower and push forward.",
            "和Get在野区游走，拿到关键的Buff。感觉对野区Buff的获取时机有了更多的理解。" => "You roam the jungle with Get and secure a crucial buff. You're getting a better feel for buff timing.",
            "那，今天我们两个继续磨合一下吧，怎么样？" => "Shall we keep working on our coordination today?",
            "嗯，好的。" => "Sure.",
            "但是……" => "But…",
            "怎么了？" => "What's up?",
            "如果三个人一起训练的话，会不会更好一些？" => "Wouldn't it work better with three of us?",
            "嗯……说得有道理，好，就听你的。" => "Hmm… Good point. Let's do that.",
            "{player:nickname}麻烦你帮忙和我们一起训练一下吧，你来担当打野，负责全程控场吧。" => "{player:nickname}, could you train with us? Play jungle and keep the whole map under control.",
            "我这没有蓝了，保守一点吧。" => "I'm out of mana. Let's play safe.",
            "嗯。" => "Okay.",
            "Get……" => "Get…",
            "能不能勾引一下对面？" => "Can you bait them?",
            "卖个破绽吗？好的。" => "Leave an opening? Sure.",
            "{player:nickname}，过来包夹一下吧。" => "{player:nickname}, come help us flank them.",
            "其实{player:nickname}可以尝试先抓一下对面打野……万一被对方反抓就不好了。" => "Maybe {player:nickname} should catch their jungler first… We don't want to get counterganked.",
            "虽然Get作为诱饵交了人头，但成功围杀了对方下路的三人。" => "Get dies playing bait, but you trap and take out three opponents in bot.",
            "合力赶走了对方打野，逐渐控制了对方野区。" => "Together you drive off their jungler and gradually take control of their jungle.",
            "拿到了Buff，并和Get与Anword一起主动开团，解决了下路危机。" => "You secure the buff and engage alongside Get and Anword to save bot.",
            "今天Anword有些事情，下路射手先让IceSword替上吧。" => "Anword's busy today. IceSword, fill in as ADC in bot.",
            "他又怎么了？看他平常蔫蔫的，是不是家里出什么事情了？" => "What's up with him now? He always looks so down. Is something wrong at home?",
            "没事，不用多想，他就是回家一趟。" => "Don't worry. He's just visiting home.",
            "好——那教练，今天的练习重点是什么？" => "All right, Coach. What are we focusing on today?",
            "今天练习重点本来想要让Anword和Get继续磨合的……你的话就耐住性子在下线配合Get对线吧。" => "I wanted Anword and Get to keep working on their coordination… Just be patient and lane with Get in bot.",
            "记住啊，下线不是你一个人在战斗，多多注意Get的状态，没有补给你的成长也起不来。" => "Remember, you're not alone in bot. Watch how Get is doing. You need his support to farm.",
            "好~知道了！Get你可不要拖后腿啊！" => "Got it! Get, don't slow me down!",
            "……我尽量。" => "…I'll try.",
            "啊，对了{player:nickname}，他们两个人排rank不是很稳定，你也跟着他们一起训练吧。" => "Oh, {player:nickname}, those two are inconsistent in ranked games. Practice with them today.",
            "那你们就开始训练吧。" => "All right, start training.",
            "Get，帮我加血，我要越塔干掉对面！" => "Get, heal me! I'm diving the tower for the kill!",
            "Get！扛一下伤害，我后撤一下再组织反攻！" => "Get! Tank some damage while I pull back and set up a counterattack!",
            "啊……Get你也太慢了！{player:nickname}，过来团战了！我们主动一点！" => "Ugh… Get, you're too slow! {player:nickname}, come join the fight! Let's take the initiative!",
            "IceSword你有点激进，我们还是保守一点以待后期防守反击好了。" => "IceSword, you're pushing too hard. Let's play safe and counterattack late.",
            "支援了IceSword，并且帮助他拿到了下路的双杀。" => "You support IceSword and help him get a double kill in bot.",
            "埋伏在草丛，趁对方交掉技能的时候三人合力杀出，顺势推掉了对方下路一塔。" => "You wait in the brush until the enemy uses their abilities. The three of you strike and take the first bot tower.",
            "糊糊牙平台和我联系，希望和我们合作进行一次线上的直播活动，你们今天有空吗？" => "Huhuya wants to host a livestream with us. Are you free today?",
            "糊糊牙平台工作人员" => "Huhuya staff",
            "比赛结束后，一众人来到了烧烤摊。" => "After the match, everyone heads to the barbecue stand.",
            "烧烤摊老板" => "Barbecue stand owner",
            "他们有事情在忙，今天可能就我们来庆祝了。" => "They're busy. Looks like it's just us celebrating today.",
            "我们可是职业选手，而且以后是要拿世界冠军的！" => "We're pros, and one day we'll be world champions!",
            "对了大叔，既然我们今天庆祝，酌情给我们打个折吧？" => "Hey, since we're celebrating, could you give us a little discount?",
            "那是当然，我每次网吧包夜都要来着点些肉串吃~！" => "Of course! I always come here for skewers when I spend the night at the internet cafe!",
            "和店长短暂交流后，就下了单。" => "After a quick chat with the owner, you place your order.",
            "在等待烧烤上桌前，照常开了啤酒，先喝一圈再说。" => "While waiting for the barbecue, everyone opens a beer for the usual round of toasts.",
            "当然，除了{npc:20:nickname}……" => "Everyone except {npc:20:nickname}, of course…",
            "抱歉，我还是不太能喝……" => "Sorry, I still can't drink…",
            "唉，少了人生一大乐趣，可惜了。" => "What a shame. You're missing one of life's great pleasures.",
            "哈哈……没办法啊。" => "Ha… Can't help it.",
            "对了，在座的人谁最能喝你们有没有较量过？" => "Have you ever settled who can drink the most here?",
            "感觉上应该是身材最壮的{npc:19:nickname}最能喝，不是有那么个说法……" => "I'd guess {npc:19:nickname}, since he's the biggest. Isn't there a saying…",
            "说是脂肪越厚的人身体能储存酒精越多吗？" => "Something about more body fat letting you store more alcohol?",
            "……怎么说呢？" => "…What do you think?",
            "我？我还算可以吧，不过最能喝的其实应该是咱们教练才对……" => "Me? I can hold my own, but I think Coach can drink the most…",
            "没事，今天你们可以拼一下酒量啊，反正我不喝酒的，正好能把你们都送回{base}。" => "Well, you could find out today. I'm not drinking, so I can get everyone back to {base}.",
            "众人互相看了看，最后还是决定稍微拼一拼酒量。" => "Everyone exchanges glances and decides to have a little drinking contest.",
            "诶？你们怎么不喝了？" => "Huh? Why have you all stopped?",
            "真没想到啊……" => "I never would have guessed…",
            "原来这里酒量最多的竟然是你啊……" => "So you're the one who can drink the most…",
            "真没想到{npc:21:nickname}的酒量真不错……不过这样想的话，上一次好像教练把所有人都喝趴下了。" => "I didn't expect {npc:21:nickname} to hold his liquor so well… Come to think of it, Coach drank everyone under the table last time.",
            "看来最强的还是教练啊……" => "I guess Coach still wins…",
            "最后硬撑着和{npc:21:nickname}、{npc:20:nickname}一起把其他人送回了{base}。" => "You manage to stay on your feet and help {npc:21:nickname} and {npc:20:nickname} get the others back to {base}.",
            "哈哈哈，原来{player:nickname}觉得我最能喝吗？" => "Ha! So {player:nickname} thinks I can drink the most?",
            "我应该还可以吧……不过经常上网所以也不能经常喝酒啊。" => "I'm pretty good, I guess… But I spend so much time online that I rarely drink.",
            "{player:nickname}今天来的好早啊。" => "{player:nickname}, you're here early today.",
            "怎么？晚上睡不着觉了吗？" => "What's up? Couldn't sleep?",
            "哈哈，看来最近教练的训练让每个人都失眠了。" => "Ha! Coach's training has been keeping everyone up lately.",
            "那，事不宜迟，我们先开始训练吧。" => "Well, no time to waste. Let's start practicing.",
            "{player:nickname}能过来帮我打下野吗？" => "{player:nickname}, could you help me clear the jungle?",
            "啊……要不你还是先继续对线吧，我这边叫下路射手帮忙。" => "Actually… stay in lane for now. I'll ask our ADC for help.",
            "或者你也可以蹲一下草丛，我刚才看到对方的打野好像从上路往中路走了。" => "Or you could wait in the brush. I just saw their jungler heading from top toward mid.",
            "帮助Watch打野，获得了Buff优势。" => "You help Watch clear the jungle and secure a buff advantage.",
            "继续对线，维持了团队的经济增长，感觉基础更加夯实了。" => "You stay in lane and keep the team's income growing. Your fundamentals feel stronger.",
            "适时的埋伏让敌方措手不及，感觉自己的反侦察能力增强了。" => "A well-timed ambush catches the enemy off guard. You're getting better at staying out of sight.",
            "Anword，还有{player:nickname}，你们过来一下。" => "Anword, {player:nickname}, come here for a moment.",
            "今天有什么安排吗？教练……" => "What's the plan today, Coach?",
            "嗯，今天有些特殊的训练内容交给你们两个。" => "I've got a special exercise for you two.",
            "因为考虑到Anword的发挥不是很稳定，所以让{player:nickname}帮忙辅助吧。" => "Anword's form has been a bit uneven. {player:nickname}, play support for him.",
            "那个……要不我们两个每打一次就互换一下位置吧。" => "Um… how about we swap roles after each game?",
            "说实话……我也想看看{player:nickname}在射手位上的打法，学习一下。" => "Honestly… I'd like to see how {player:nickname} plays ADC and learn a thing or two.",
            "嗯，很好，没想到你还挺有想法的。" => "Good idea. You've put some thought into this.",
            "那就这样，你们两个好好训练。" => "Let's do that. Make the most of practice.",
            "那，这一把就拜托你辅助了。" => "I'll count on you for support this game.",
            "胜利！游戏结束。" => "Victory! Game over.",
            "接下来我们换个位置吧。这次你来打射手位。" => "Let's switch. You're the ADC this time.",
            "啊，刚才其实可以越塔杀掉对面的，而且我也可以负责帮忙扛几下伤害的。" => "We could've dived the tower for that kill. I could've tanked a few hits for you.",
            "采取了Anword的建议后，却被对方在塔下击杀掉了。" => "You take Anword's advice and die under the enemy tower.",
            "哎，是我的不好，本来应该能够保住你的……" => "Sorry, my fault. I should've kept you alive…",
            "专注对线，保证经济的稳定增长，最终依靠其他线上的队友推上了对方的高地。" => "You stay in lane and farm steadily. Your teammates push into the enemy base from the other lanes.",
            "Anword的状态逐渐稳定下来，多次在塔下或越塔干掉了对方的射手和辅助。" => "Anword settles into a rhythm, repeatedly taking out their ADC and support under towers or on dives.",
            "都集合一下，准备今天的训练了。" => "Gather round. Time to get ready for training.",
            "IceSword、FFFire，你们两个单线今天要努努力了，让{player:nickname}和你们一起吧。" => "IceSword, FFFire, I want extra effort from both solo lanes today. {player:nickname} will join you.",
            "诶……教练就算你这样说……" => "Aw, Coach… Even if you say that…",
            "没有动力也努力不起来啊。" => "It's hard to give it everything without some motivation.",
            "嗯——好吧。" => "Hmm… All right.",
            "那你们两个单线今天谁的成绩好……谁的中午饭我就请客，怎么样？" => "Whichever solo laner does better today gets lunch on me. How's that?",
            "好诶！教练你不会反悔吧？" => "Yes! You won't go back on your word, will you?",
            "我说话什么时候不算数过？" => "When have I ever broken a promise?",
            "想要印证的话就赶紧努力训练，听到了没？" => "If you want to find out, start practicing. Got it?",
            "哦——！" => "Yeah!",
            "上路需要支援！" => "Need help in top!",
            "中路中路！过来抓人！" => "Mid! Mid! Come gank!",
            "专注对线，最后三路同时打爆了对面。" => "You focus on laning and all three lanes end up dominating at once.",
            "和FFFire在上路取得了很好的战绩。" => "You and FFFire have a great game in top.",
            "和IceSword在中路取得了很好的战绩。" => "You and IceSword have a great game in mid.",
            "{player:nickname}最近看了这个新闻了吗？" => "{player:nickname}, have you seen this story?",
            "看到Get的手机上显示着一篇新闻报道……" => "Get shows you a news article on his phone…",
            "标题看不太清，但前半部分是——震惊！七旬老太……" => "The headline is hard to read, but it starts with “Shocking! Woman in her seventies…”",
            "看看这老人多可怜啊，被儿女抛弃了一个人在家。" => "Poor woman. Her children left her at home all alone.",
            "不过这个记者写的报道里也有太多主观臆测的东西……" => "But the reporter makes a lot of assumptions…",
            "比如说没有考虑老人的精神状态就一味言语攻击其子女……" => "Like attacking her children without even considering her state of mind…",
            "Get抱怨了一番，最后又摊了摊手。" => "Get vents for a while, then shrugs.",
            "唉，所以人生在世还是少被记者盯上，要不然总会多些意外的插曲。" => "Best to stay out of the press. Otherwise, life's full of unwelcome surprises.",
            "还是先训练吧……对了{player:nickname}。" => "Let's practice… Oh, {player:nickname}.",
            "今天要不要和我一起在下路练一练，Anword和别人一组了。" => "Want to practice bot with me today? Anword's paired up with someone else.",
            "对面打野好像不在，要不要给对面压力？" => "Looks like their jungler's away. Should we pressure them?",
            "和Get在下路稳扎稳打，专注自身发育，最终打败了对方下线。" => "You and Get play steadily in bot, focusing on farm until you beat the opposing duo.",
            "一起给对面压力，通过努力的操作先拿掉了对面的下路一塔。" => "You apply pressure together and outplay them to take the first bot tower.",
            "大家集合一下！" => "Everyone, gather round!",
            "我们今天又要进行职业道德考试了。" => "We've got another professional ethics exam today.",
            "上次考试没有通过的同学要注意了！" => "If you didn't pass last time, pay attention!",
            "考试开始了。" => "The exam begins.",
            "现在，有很多沉迷电子游戏的青少年想要以加入职业选手行业来逃避自己的状态。" => "Many young people struggling with gaming addiction want to go pro to avoid facing the problem.",
            "你对这件事情怎样看？" => "What do you think about that?",
            "电子竞技作为新兴的竞技项目，其与传统的体育竞技项目有怎样的不同？" => "How does esports, a relatively new competitive discipline, differ from traditional sports?",
            "罗宁在一次比赛前被比赛举办方告知要打假赛，请问他应该怎样处理这件事情？" => "Before a match, the organizers ask Luo Ning to throw the game. What should he do?",
            "作为一名职业选手，俱乐部要求职业选手更换比赛项目的要求是否有问题？" => "Is there a problem with a club requiring a professional player to switch games?",
            "作为职业选手，该如何调整可能因为训练或比赛结果导致的心里烦躁？" => "How should a professional player deal with frustration after practice or a match?",
            "为了庆祝这次的比赛胜利，一行人来到了烧烤摊……" => "Everyone heads to the barbecue stand to celebrate the win…",
            "而且今天比较特别，{npc:25:name}经理和教练也都没有因事离开。" => "Today's special. Both our manager {npc:25:name} and Coach are staying for the party.",
            "今天的比赛不错，我们现在的状态越来越好了。" => "Good match today. Our form keeps improving.",
            "来{player:nickname}我敬你一杯，作为队长辛苦了。" => "Here's to you, {player:nickname}. Thanks for your hard work as captain.",
            "和{npc:25:name}碰杯后，干杯了。" => "You clink glasses with {npc:25:name} and finish your drink.",
            "为什么只敬{player:nickname}，我也要！" => "Why does only {player:nickname} get a toast? I want one too!",
            "我也要！" => "Me too!",
            "她不太能喝酒，就让我来代办吧。" => "She can't drink much. Let me take this one for her.",
            "{npc:16:name}和{npc:18:nickname}还有{npc:17:nickname}对饮，干掉了杯中的酒饮……" => "{npc:16:name}, {npc:18:nickname} and {npc:17:nickname} raise their glasses and down their drinks…",
            "嗝……我去，教练你喝得也太猛了。" => "Hic… Wow, Coach, you drink fast.",
            "因为喝的太猛，{npc:18:nickname}提前“撤离”了“战场”。" => "After drinking too fast, {npc:18:nickname} makes an early retreat from the “battlefield.”",
            "哈哈哈……看来{npc:18:nickname}的酒量还是不行啊。" => "Ha! Looks like {npc:18:nickname} still can't hold his liquor.",
            "教练，我敬你一杯！" => "Coach, here's to you!",
            "几杯之后，{npc:16:name}和{npc:19:nickname}都半摊在了椅子上。" => "A few rounds later, {npc:16:name} and {npc:19:nickname} are slumped in their chairs.",
            "你们这也太莽撞了，都还没开始多长时间呢，就把自己“撂倒”了？" => "You lot are reckless. We've barely started and you've already knocked yourselves out?",
            "气氛有些冷清，要不要炒热一下气氛？" => "It's gone a bit quiet. Should you liven things up?",
            "嗯，好啊。" => "Sure, sounds good.",
            "来，我们先不管他们了，今天总归是个值得庆祝的日子。" => "Let's leave them to it. We've still got plenty to celebrate.",
            "嗯，干杯。" => "Yeah, cheers.",
            "祝我们下次也成功吧。" => "Here's to another win next time.",
            "干杯！" => "Cheers!",
            "希望下一次也能有这样的成绩。" => "Let's hope we do this well next time too.",
            "还好后半场的气氛没有被搞砸。" => "Luckily, the mood picks up again for the rest of the evening.",
            "最后散席的时候，所有人都有些微醉……还是互相搀扶着才回到{base}。" => "Everyone's a little tipsy by the end… You all lean on each other to get back to {base}.",
            "空气中的气氛很尴尬……直到{npc:25:name}又重新拿起来杯子才稍有缓和。" => "An awkward silence hangs over the table until {npc:25:name} picks up her glass again.",
            "看来我刚才有些失态，本来挺好的日子。" => "I got a little carried away there. It was such a nice day, too.",
            "不说了，等他们缓缓我们先吃着。" => "Anyway, let's eat while they recover.",
            "嗯嗯，我们先吃吧。" => "Yeah, let's eat.",
            "经理……有些不擅长喝酒？" => "Do you have trouble holding your liquor?",
            "还行吧，不过像我这样的工作，不擅长喝酒也不行啊。" => "I manage. In my line of work, you have to.",
            "总之，这次的聚会气氛没有以前热闹。" => "The party isn't quite as lively as usual.",
            "{npc:18:nickname}等人也都醉得很厉害……最后把喝多的人都抬回了{base}。" => "{npc:18:nickname} and the others are pretty drunk… In the end, you carry them back to {base}.",
            "训练了！大家快动起来！" => "Training time! Get moving, everyone!",
            "感觉今天教练心情不是很好，希望不会有人因此碰了钉子。" => "Coach seems to be in a bad mood today. Hopefully nobody gets on his nerves.",
            "{player:nickname}，今天我们一组，加油吧！" => "{player:nickname}, we're paired up today. Let's do this!",
            "哎呀，上路怎么想的。开团了，怎么还在收线！" => "What's top thinking? The fight's started and you're still clearing waves!",
            "下路下路，趁势推塔吧，中路已经开团了再来也晚了。" => "Bot, push the tower now! They're already fighting in mid. You won't make it in time.",
            "小心对面大招！嘿，主T你怎么还OT了？" => "Watch out for their ult! Hey, main tank, what happened to the aggro?",
            "IceSword你干嘛呢！能不能好好训练？玩网络游戏玩糊涂了！" => "IceSword, what are you doing? Can you focus on practice? Too many hours playing MMOs!",
            "今天加练两组！" => "Two extra sets today!",
            "啊……教练我错了……" => "Ah… Sorry, Coach…",
            "多让你练两组也是让你学会安静，战队指挥也没有你这么搞的。" => "Maybe two more sets will teach you to keep quiet. Even a shot caller doesn't carry on like that.",
            "好吧，那{player:nickname}就多看着点中路团战情况吧……" => "Fine… {player:nickname}, keep an eye on the team fights in mid, then…",
            "很快，中路的情况就紧张了起来。" => "Things quickly heat up in mid.",
            "{player:nickname}快来支援！" => "{player:nickname}, come help!",
            "和下路的队友连拔两塔将兵线带上了高地。" => "You and your teammates take two bot towers in a row and push the wave into the enemy base.",
            "支援了中路，团灭了对面，取得优势。" => "You rotate mid, wipe out the enemy team and take the lead.",
            "{player:nickname}今天又是咱们两个一起训练了。" => "{player:nickname}, we're training together again today.",
            "对了你知道这个明星吗？" => "By the way, do you know this singer?",
            "IceSword的手机上显示着一个女性明星……" => "IceSword shows you a singer on his phone…",
            "今天她出专辑了，我想着哪天去买呢，也不知道这边有没有卖的。" => "Her new album came out today. I'm thinking of buying it soon. I wonder if anyone sells it around here.",
            "啊，时间不早了，赶紧训练。" => "Oh, look at the time. We'd better start training.",
            "要不然被教练说教可受不了。" => "I couldn't take another lecture from Coach.",
            "你看{player:nickname}！" => "Look, {player:nickname}!",
            "这个英雄的皮肤就是她和游戏联动出的特殊皮肤，我前段时间刚买了。" => "This hero has a special skin from her collaboration with the game. I bought it recently.",
            "看起来还挺好看的吧？" => "Looks pretty good, right?",
            "看来IceSword是真的喜欢这个明星。" => "IceSword really is a fan.",
            "不过由于过于专注联动皮肤的事情，IceSword被对方团战抓了。" => "Distracted by the skin, IceSword gets caught in a team fight.",
            "艰难地赢得了团战，IceSword有些不好意思了。" => "You barely win the fight. IceSword looks a little embarrassed.",
            "虽然团战输掉了，但IceSword也在随后的团战帮忙“报了仇”。" => "You lose the fight, but IceSword helps you get your revenge in the next one.",
            "今天的训练就{player:nickname}和Watch一起吧。" => "{player:nickname}, train with Watch today.",
            "嗯，接下来一起加油吧，{player:nickname}。" => "Let's give it our best, {player:nickname}.",
            "{player:nickname},最近有在锻炼吗？" => "{player:nickname}, been working out lately?",
            "训练的时候不要交头接耳！Watch身为老选手没有自觉吗？" => "No chatting during practice! Watch, you're a veteran. You should know better!",
            "对了，如果真的要去健身房的话，别忘了叫我吧。" => "By the way, if you do go to the gym, remember to invite me.",
            "……没想到教练也在健身房办了卡。" => "…I didn't know Coach had a gym membership too.",
            "那有机会找他一起去好了……" => "Let's go with him sometime…",
            "对了，你的中路需要支援吗？" => "By the way, do you need help in mid?",
            "专注中路的对线，稳定了战局，最后对方撑不住压力投降了。" => "You focus on laning in mid and steady the game. The enemy eventually buckles under the pressure and surrenders.",
            "和Watch一起推掉了中路，顺利的赢得了比赛。" => "You and Watch push through mid and win comfortably.",
            "{player:nickname}快加紧训练吧！" => "{player:nickname}, let's get through practice!",
            "训练完我还有些别的事情……" => "I've got something to do afterwards…",
            "那就拜托你和我一组打野了！" => "Join me and play jungle, then!",
            "一级团争取拿掉对面三个人头吧！" => "Let's aim for three kills in the level-one fight!",
            "哎呀，失误了……我先回城补个状态。" => "Oops, messed that up… I'll recall and recover first.",
            "再来再来……" => "Let's try again…",
            "{player:nickname}，上路支援！" => "{player:nickname}, help in top!",
            "等一下，我好像跑太快了，有些脱节。" => "Wait, I went too fast. I've pulled ahead of the team.",
            "唉……" => "Sigh…",
            "虽然FFFire的操作频繁失误，但因为打野buff来的及时，所以还是打赢了。" => "FFFire makes several mistakes, but a timely jungle buff secures the win.",
            "上路gank包夹，勉强拆掉了对面上路的所有防御塔。" => "You flank them with a top gank and just manage to take down all their top towers.",
            "痘痘音平台和我联系，希望和我们合作进行一次线上的直播活动，你们今天有空吗？" => "Doudouyin wants to host a livestream with us. Are you free today?",
            "逗逗鱼平台工作人员" => "Doudouyu staff",
            "痘痘音平台工作人员" => "Doudouyin staff",
            "屏幕上的对方水晶爆炸后，全场的掌声、欢呼声雷动。" => "The enemy crystal explodes on screen. The crowd erupts in applause and cheers.",
            "哦！赢了！我们赢了！" => "Yes! We won! We won!",
            "那是当然，我们可是很有实力！" => "Of course we did. We're good!",
            "嗯，接下来的挑战可能会更难了。" => "The next challenge might be even tougher.",
            "哈哈哈，看来我们之前的努力还是都没有白费。" => "Ha! All that hard work paid off after all.",
            "这种熟悉的感觉，久违了。" => "I haven't felt like this in a long time.",
            "玻璃房响起开门的声音，{npc:16:name}和{npc:25:name}走了进来。" => "The booth door opens. {npc:16:name} and {npc:25:name} walk in.",
            "恭喜你们啊，这段时间辛苦了。" => "Congratulations! You've worked so hard for this.",
            "教练你也辛苦了！" => "You too, Coach!",
            "哈哈，接下来也看我们的吧！教练！" => "Ha! Just watch what we do next, Coach!",
            "好极了，接下来我们就要进军全国比赛了。" => "Fantastic. We're heading to the nationals next.",
            "你们准备好了吗？" => "Are you ready?",
            "嗯，交给我们吧。" => "Yeah. Leave it to us.",
            "要……一直赢下去吗？" => "Are we… going to keep winning?",
            "只要准备时间充分，我们会一直赢下去的！" => "Give us enough time to prepare and we'll keep winning!",
            "到了颁奖的时候。" => "It's time for the awards ceremony.",
            "在裁判的引导下，一行人和对手进行了握手，并集体站在了舞台的中央。" => "At the referee's direction, everyone shakes hands with the other team and gathers at center stage.",
            "所有人把手放在奖杯上，迎接着观众们的欢呼与掌声。" => "Everyone puts a hand on the trophy as the crowd cheers and applauds.",
            "属于{playerteam:name}的故事，还将继续……" => "The story of {playerteam:name} will continue…",
            _ => original
        };

        private static IEnumerable<StoryNode> AprilStoryNodes => AprilScheduleSource.Value.story;
        private static AprilScheduleDay AprilDay(int offset)
        {
            if (offset <= SalaryDayOffset)
                return AprilScheduleSource.Value.earlyDays.FirstOrDefault(day => day.offset == offset);
            int index = offset - SalaryDayOffset - 1;
            return (uint)index < Schedule.Value.Length ? Schedule.Value[index] : null;
        }
        private static bool IsAprilStory(string node) => node.StartsWith(AprilPrefix, StringComparison.Ordinal);
        internal bool IsAprilNarrative => Node is AprilStoryNode;
        internal int AprilCompanionRelation(int memberId) =>
            memberId > 0 && current.april.dinnerCompanion == memberId ? 20 : 0;
        private static bool AprilTrainingDay(int offset) => offset == SalaryDayOffset || AprilDay(offset)?.train == true;
        private static int TrainingHistoryCount(Checkpoint save, int offset) => ImportDay(save) == 0
            ? PriorCalendarTrainingCount(offset)
            : Math.Max(0, PriorCalendarTrainingCount(offset) - PriorCalendarTrainingCount(ImportDay(save) + 1));

        private static int PriorCalendarTrainingCount(int offset) => Math.Min(offset - 1, CareerCalendar.authoredDays.Length) +
            (offset > SalaryDayOffset ? 1 : 0) + Schedule.Value.Count(day => day.train && day.offset < offset);

        internal float AprilTrainingReward(int memberId) => ActiveCareerTrainingPlan.exp * (1f +
            (HasEarlyTrainingAward(current, CareerDayOffset, memberId) || HasAprilTrainingAward(current, CareerDayOffset, memberId) ||
                HasMayTrainingAward(current, CareerDayOffset, memberId) ? .8f : 0f));

        private static bool HasEarlyTrainingAward(Checkpoint save, int day, int member)
        {
            int index = Array.IndexOf(EarlyTrainingDays, day);
            return index >= 0 && save.april.earlyTrainingAwards is { Length: 2 } awards &&
                (awards[index] & (1 << member)) != 0;
        }

        private static bool HasAprilTrainingAward(Checkpoint save, int day, int member)
        {
            int index = Array.IndexOf(SpecialTrainingDays, day);
            return index >= 0 && save.april.trainingAwards is { Length: 3 } &&
                (save.april.trainingAwards[index] & (1 << member)) != 0;
        }

        private static float EarlyTrainingExperience(Checkpoint save, int member) =>
            BoostedTrainingExperience(save, member, EarlyTrainingDays, HasEarlyTrainingAward);

        private static float AprilExperience(Checkpoint save, int member)
        {
            return BoostedTrainingExperience(save, member, SpecialTrainingDays, HasAprilTrainingAward) +
                (member == 0 && save.april.streamTrainingPaid ? 40f : 0f);
        }

        private static float BoostedTrainingExperience(Checkpoint save, int member, int[] days,
            Func<Checkpoint, int, int, bool> hasAward) =>
            days.Where(day => (day < save.calendar.dayOffset || day == save.calendar.dayOffset && save.calendar.training.settled)
                    && hasAward(save, day, member))
                .Sum(day => day == save.calendar.dayOffset ? CalendarTrainingPlan(save.calendar).exp :
                    PriorTrainingPlan(save.calendar, TrainingHistoryCount(save, day)).exp) * .8f;

        private static int StreamFans(Checkpoint save) => (save.april.streamChoices ?? Array.Empty<AprilStreamChoice>())
            .Take(save.april.streamSettledRounds).Sum(choice => choice.choice == 0 ? 40 : choice.roll <= 40 ? 100 : 0);

        private static int StreamStress(Checkpoint save) => (save.april.streamChoices ?? Array.Empty<AprilStreamChoice>())
            .Take(save.april.streamSettledRounds).Count(choice => choice.choice > 0 && choice.roll > 40) * 20;

        private static float ApplyStreamStress(Checkpoint save, float baseStress)
        {
            int added = StreamStress(save);
            if (added == 0)
                return baseStress;
            int ladder = save.april.streamLadderBaseline * LadderStressCost;
            return Mathf.Clamp(baseStress + ladder + added, 0, StressLimitFor(save, AprilLiveDay)) - ladder;
        }

        private bool AdvanceApril(AprilStoryNode node, int choice)
        {
            if (IsStreamNode(node.id))
                return AdvanceMayStream(node, choice);
            if (IsMayExamNode(node.id))
                return AdvanceMayExam(node, choice);
            if (node.action == "AprilPrelimNextDay")
                return AdvanceCalendarDay();
            if ((uint)choice >= node.next.Length)
                return false;
            var next = current;
            string destination = node.next[choice];
            switch (node.action)
            {
                case "AprilTrainingExercise":
                    destination = AprilDay(CareerDayOffset).exercise;
                    break;
                case "AprilLiveDecision":
                    next.april.streamRoute = choice + 1;
                    if (choice == 1)
                        next.april.streamLadderBaseline = LadderHistory.Count;
                    break;
                case "AprilLivePerformance":
                    var played = next.april.streamChoices ?? Array.Empty<AprilStreamChoice>();
                    if (played.Length != next.april.streamSettledRounds || played.Length >= 3)
                        return false;
                    // The authored graph draws a separate stage roll before each question.
                    UnityEngine.Random.Range(1, 6);
                    int roll = choice == 0 ? 0 : UnityEngine.Random.Range(1, 101);
                    next.april.streamChoices = played.Append(new AprilStreamChoice { choice = choice, roll = roll }).ToArray();
                    if (roll > 40)
                        destination = AprilLivePrefix + "119";
                    break;
                case "AprilLiveFinishRound":
                    destination = node.next[next.april.streamSettledRounds >= 3 ? 1 : 0];
                    break;
            }

            if (node.id.StartsWith("may:ladder:", StringComparison.Ordinal) && destination == "evening3:free")
                UnlockMayLadder(ref next);
            if (node.id.StartsWith("may:june:ladder:", StringComparison.Ordinal) && destination == "evening3:free")
                UnlockJuneLadder(ref next);
            if (destination == FinalLineup)
                return BeginFinal();
            if (destination == JuneIBoxLineup)
                return BeginJuneIBox();
            if (destination == MayAcGameLineup)
                return BeginMayAcGame();
            if (destination == MayKnockoutLineup)
                return BeginMayKnockout();
            if (story[destination].action is "MayKnockoutNextDay" or "MayAcGameNextDay" or "JuneIBoxNextDay")
                return AdvanceCalendarDay(next);
            if (destination == "april:prelim:lineup")
                return BeginAprilPreliminary();
            if (story[destination] is AprilStoryNode { action: "AprilPrelimRelations" } dinner)
            {
                next.april.dinnerCompanion = dinner.award;
                return AdvanceCalendarDay(next);
            }
            if (destination == "april:prelim:next")
                return AdvanceCalendarDay(next);
            Commit(next, destination);
            return true;
        }

        private bool ApplyAprilStoryAction(ref Checkpoint next, string destination)
        {
            if (story[destination] is not AprilStoryNode node)
                return false;
            if (IsStreamNode(destination))
                return ApplyMayStreamStoryAction(ref next, node);
            if (IsMayStory(destination))
                return ApplyMayStoryAction(ref next, node);
            if (node.action == "AprilContinue")
                return true;
            if (node.action == "AprilEarlyTrainingBonus")
            {
                int index = Array.IndexOf(EarlyTrainingDays, next.calendar.dayOffset);
                var previous = next.april.earlyTrainingAwards;
                var history = previous?.Length == EarlyTrainingDays.Length ? (int[])previous.Clone() : new int[EarlyTrainingDays.Length];
                history[index] |= node.award;
                next.april.earlyTrainingAwards = history;
                return true;
            }
            if (node.action == "AprilTrainingBonus")
            {
                int index = Array.IndexOf(SpecialTrainingDays, next.calendar.dayOffset);
                var history = next.april.trainingAwards is not { Length: 3 } ? new int[3] : (int[])next.april.trainingAwards.Clone();
                history[index] = node.award;
                next.april.trainingAwards = history;
                return true;
            }
            if (node.action != "AprilLiveAward")
                return false;
            if (node.id == AprilLivePrefix + "24")
                next.april.streamTrainingPaid = true;
            else
                next.april.streamSettledRounds++;
            // Stress has its own original numeric popup. Fans gain silently between authored lines.
            return !node.stress;
        }

        private static bool ValidApril(Checkpoint save)
        {
            var april = save.april;
            int date = save.calendar.dayOffset;
            if (april.earlyTrainingAwards is { Length: > 0 } earlyAwards)
            {
                const int player = 1, teammate = 1 << 18;
                if (ImportDay(save) > 0 || earlyAwards.Length != EarlyTrainingDays.Length ||
                    (earlyAwards[0] & ~(player | teammate)) != 0 || earlyAwards[0] == (player | teammate) ||
                    (earlyAwards[1] & ~(player | teammate)) != 0)
                    return false;
                for (int index = 0; index < earlyAwards.Length; index++)
                    if (earlyAwards[index] != 0 && date < EarlyTrainingDays[index])
                        return false;
            }
            if (date <= SalaryDayOffset)
                return (!IsAprilStory(save.node) || save.node.StartsWith(EarlyTrainingPrefix, StringComparison.Ordinal) ||
                    save.node is "april:training:start02" or "april:training:start03") &&
                    (april.trainingAwards?.Length ?? 0) == 0 &&
                    april.streamRoute == 0 && april.streamLadderBaseline == 0 && april.streamSettledRounds == 0 &&
                    !april.streamTrainingPaid && (april.streamChoices?.Length ?? 0) == 0 && april.dinnerCompanion == 0;
            if (april.trainingAwards is { Length: > 0 } awards)
            {
                if (ImportDay(save) > 0 || awards.Length != SpecialTrainingDays.Length)
                    return false;
                for (int i = 0; i < awards.Length; i++)
                {
                    int allowedDay = SpecialTrainingDays[i];
                    if (awards[i] == 0)
                    {
                        if (date > allowedDay || date == allowedDay && save.calendar.training.charged)
                            return false;
                        continue;
                    }
                    string exercise = AprilDay(allowedDay).exercise;
                    string prefix = exercise[..exercise.LastIndexOf(':')];
                    if (date < allowedDay || !AprilScheduleSource.Value.story.Any(node =>
                        node.id.StartsWith(prefix, StringComparison.Ordinal) && node.action == "AprilTrainingBonus" && node.award == awards[i]))
                        return false;
                }
            }
            else if (ImportDay(save) == 0 && (date > SpecialTrainingDays[0] ||
                date == SpecialTrainingDays[0] && save.calendar.training.charged))
                return false;

            if (april.dinnerCompanion != 0 && (date < AprilPrelimDay || april.dinnerCompanion is not (17 or 18 or 21) ||
                april.preliminary.seed == 0 || !april.preliminary.result.Won))
                return false;
            var choices = april.streamChoices ?? Array.Empty<AprilStreamChoice>();
            if (date < AprilLiveDay || ImportDay(save) >= AprilLiveDay)
                return april.streamRoute == 0 && !april.streamTrainingPaid && april.streamLadderBaseline == 0 &&
                    april.streamSettledRounds == 0 && choices.Length == 0;
            if (april.streamRoute is < 0 or > 2 || april.streamLadderBaseline < 0 ||
                april.streamLadderBaseline > save.calendar.ladderBaseline ||
                april.streamSettledRounds < 0 || april.streamSettledRounds > choices.Length || choices.Length > 3 ||
                choices.Any(choice => choice.choice is < 0 or > 5 || (choice.choice == 0 ? choice.roll != 0 : choice.roll is < 1 or > 100)))
                return false;
            if (april.streamRoute != 2 && (choices.Length != 0 || april.streamLadderBaseline != 0) ||
                april.streamRoute != 1 && april.streamTrainingPaid)
                return false;
            return date == AprilLiveDay && (save.node == "calendar:day:transition" ||
                save.node.StartsWith(AprilLivePrefix, StringComparison.Ordinal)) ||
                (april.streamRoute == 1 && april.streamTrainingPaid || april.streamRoute == 2 && april.streamSettledRounds == 3);
        }
    }
}
