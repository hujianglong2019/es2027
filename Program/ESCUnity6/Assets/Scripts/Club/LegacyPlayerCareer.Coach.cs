using System;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        internal struct CoachProgress
        {
            public int relationLevel, notifiedLevel, response, responseDay;
            public float relationValue;
        }

        [Serializable]
        internal sealed class CoachDialogue
        {
            public string greeting;
            public string[] choices, chat, prepare, ladder, friendly, appointmentChoices;
            public CoachInvitation[] appointment;
        }

        [Serializable]
        internal sealed class CoachInvitation
        {
            public int level;
            public string invitation;
            public string[] messages;
        }

        private static CoachDialogue coachDialogue;
        internal static CoachDialogue OriginalCoach => coachDialogue ??= JsonUtility.FromJson<CoachDialogue>(
            Resources.Load<TextAsset>("PlayerCareer/Training/career_coach").text);
        // Local English for career_coach.json. Resolve the template before actor substitution.
        internal static string CoachCopy(string original)
        {
            // The coach scouts the fixture roster. Before the qualifier the calendar card shows a different team.
            if (original == "下一场比赛的对手是IGG")
                return LegacyTitleGameSettings.Localize("今天咱们研究一下{nextmatch:team}。", "Let's study {nextmatch:team} today.");
            if (original == "只有赢得这场比赛我们才有资格参加地区赛预选赛")
                return LegacyTitleGameSettings.Localize("这队不好对付，咱们得提前做准备。", "They're tough. We need to be ready.");
            if (original == "大伙过来一下，我们准安排训练赛了。")
                return LegacyTitleGameSettings.Localize("大伙过来一下，咱们准备打训练赛了。", "Gather round, everyone. We're getting ready for a scrim.");
            if (original == "喝酒吗，{npc:16:name}？")
                return LegacyTitleGameSettings.Localize("喝酒吗，{player:nickname}？", "Want a drink, {player:nickname}?");
            return LegacyTitleGameSettings.English ? EnglishCoachCopy(original) : NpcChineseText(original);
        }

        private static string EnglishCoachCopy(string original) => original switch
        {
            "哦?有什么事吗？" => "What's on your mind?",
            "交谈" => "Chat",
            "赛前准备" => "Match preparation",
            "今晚进行天梯练习" => "Play ranked tonight",
            "今晚进行战队训练赛" => "Scrim tonight",
            "开发新的英雄技巧" => "Develop hero skills",
            "没什么" => "Nothing",
            "退役前我也是有过很多亮眼表现的，可惜......" => "I had my share of highlights before I retired. If only…",
            "现在全看你们的表现了。" => "Now it's up to you.",
            "我们一起看看他们战队的情况吧" => "Let's take a look at their roster.",
            "了解了吧，他们挺强的，比赛还有一段时间，我们好好准备吧！" =>
                "See what we're up against? They're strong, but we still have time to prepare.",
            "没问题。你先登录MOBA。" => "Sure. Log in to MOBA first.",
            "好的，我马上过来！" => "I'll be right there!",
            "我现在有事，下次来找你！" => "I'm busy now. Maybe next time!",
            "似乎被{npc:16:name}邀请吃饭了，有时间的话，去{base}找他吧。" =>
                "{npc:16:name} invited you for a meal. Meet him at {base} when you're free.",
            "{player:nickname}要吃饭了，一起吗？" => "{player:nickname}, want to grab a bite?",
            "{npc:16:name}好像找你有什么事情要谈，有时间的话去{base}找他吧。" =>
                "{npc:16:name} wants to talk. Stop by {base} when you can.",
            "有时间要不要出来放松一下？" => "Want to go out and unwind?",
            "毕竟训练还是挺累的，不是吗？" => "Training takes it out of you, doesn't it?",
            "{npc:16:name}似乎心事重重，有时间的话去{base}找他吧。" =>
                "Something's weighing on {npc:16:name}. Visit him at {base} when you can.",
            "或许……还能聊一聊，稍微放松一下。" => "Maybe we could talk and relax for a bit.",
            "被{npc:16:name}请吃饭了，有时间的话就去{base}找他吧。" =>
                "{npc:16:name} offered to buy you dinner. Meet him at {base} when you're free.",
            "有时间吗？" => "Got a minute?",
            "请你吃烧烤，有时间就来找我吧。" => "Barbecue's on me. Come by when you're free.",
            "{npc:16:name}心情不是很好，有时间的话就去{base}找他吧。" =>
                "{npc:16:name} is feeling down. Visit him at {base} when you can.",
            "心情不好。" => "It's been a rough day.",
            "来喝酒吧，尽快。" => "Come have a drink with me as soon as you can.",
            _ => original
        };

        internal int CoachRelationLevel => current.calendar.coach.relationLevel;
        internal bool CoachAppointmentAvailable => PendingCoachAppointment != null;
        internal CoachInvitation PendingCoachAppointment
        {
            get
            {
                var coach = current.calendar.coach;
                int notified = Math.Max(coach.notifiedLevel, current.imported?.coachInviteThrough ?? 0);
                if (InNpcDialogue || !CanVisitEveningCoach || coach.relationLevel < 1 || coach.relationLevel <= notified || coach.relationValue < 100)
                    return null;
                // The earlier manual menu uses career_coach.json. Automatic calls follow
                // the release dialogue graph, whose level keys differ from that menu.
                int level = Mathf.Min(6, coach.relationLevel);
                return OriginalCoach.appointment.SingleOrDefault(invitation => invitation.level == level);
            }
        }

        internal bool TryAnswerCoachAppointment(bool accept)
        {
            if (!CoachAppointmentAvailable)
                return false;
            var next = current;
            RecordCoachAnswer(ref next, accept);
            Commit(next, Node.id);
            return true;
        }

        private static void RecordCoachAnswer(ref Checkpoint next, bool accept)
        {
            ref var coach = ref next.calendar.coach;
            coach.notifiedLevel = coach.relationLevel;
            coach.response = accept ? 1 : 2;
            coach.responseDay = next.calendar.dayOffset;
        }

        private static bool ValidCoach(Checkpoint save)
        {
            var coach = save.calendar.coach;
            if (coach.Equals(default(CoachProgress)))
                return true;
            if (!EveningUnlockedAt(save.node) || coach.relationLevel is < 0 or > 7 ||
                !(coach.relationValue >= 0 && coach.relationValue <= 100) ||
                coach.notifiedLevel < 0 || coach.notifiedLevel > coach.relationLevel ||
                coach.response is < 0 or > 2 || coach.responseDay < 0 || coach.responseDay > save.calendar.dayOffset)
                return false;
            return coach.response != 0 ? coach.notifiedLevel > 0 : coach.notifiedLevel == 0 && coach.responseDay == 0;
        }
    }
}
