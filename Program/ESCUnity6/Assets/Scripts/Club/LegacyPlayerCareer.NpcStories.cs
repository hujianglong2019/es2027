using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyPlayerCareer
    {
        [Serializable]
        internal struct NpcDialogueProgress
        {
            public string line;
            public int npc, scene, sum, rewardLevel;
            public bool blackout, phone;
        }

        [Serializable]
        internal struct NpcRelation
        {
            public int npc, level;
            public int points;
        }

        [Serializable]
        internal struct NpcRankReceipt
        {
            public int day, npc, level;
        }

        [Serializable]
        internal sealed class NpcActor
        {
            public int id, maxLevel;
            public string name, nickname;
            public NpcVisit[] visits;
            public NpcReward[] rewards;
        }

        [Serializable]
        internal sealed class NpcReward
        {
            public int level, talent, item;
            public float amount;
        }

        [Serializable]
        internal sealed class NpcVisit
        {
            public int earliest, weekday, slot, scene;
            public string dialogue;
        }

        [Serializable]
        internal sealed class NpcLine
        {
            public string id, kind, text, target;
            public string[] choices, next;
            public NpcCondition[] conditions;
            public int speaker, attribute, amount;
            public bool useSum;
        }

        [Serializable]
        internal sealed class NpcCondition
        {
            public string kind;
            public int attribute;
            public float amount, maximum;
            public bool invert;
        }

        [Serializable]
        private sealed class NpcDialogue
        {
            public string key, entry;
            public NpcLine[] nodes;
        }

        [Serializable]
        private sealed class NpcCatalog
        {
            public NpcActor[] actors;
            public NpcDialogue[] dialogues;
        }

        private static readonly Lazy<NpcCatalog> OriginalNpcCatalog = new(() =>
            JsonUtility.FromJson<NpcCatalog>(Resources.Load<TextAsset>("PlayerCareer/FreeTime/npc-stories").text));
        private static readonly Lazy<Dictionary<int, NpcActor>> NpcActors = new(() =>
            OriginalNpcCatalog.Value.actors.ToDictionary(actor => actor.id));
        private static readonly Lazy<Dictionary<string, NpcDialogue>> NpcDialogues = new(() =>
            OriginalNpcCatalog.Value.dialogues.ToDictionary(dialogue => dialogue.key));
        private static readonly Lazy<Dictionary<string, NpcLine>> NpcLines = new(() =>
            OriginalNpcCatalog.Value.dialogues.SelectMany(dialogue => dialogue.nodes).ToDictionary(node => node.id));

        internal bool InNpcDialogue => !string.IsNullOrEmpty(current.calendar.npcDialogue.line);
        internal NpcLine ActiveNpcLine
        {
            get
            {
                if (!InNpcDialogue)
                    return null;
                var progress = current.calendar.npcDialogue;
                var line = NpcLines.Value[progress.line];
                return progress.rewardLevel > 0
                    ? new NpcLine { speaker = line.attribute, text = NpcRewardCopy(line.attribute, progress.rewardLevel) }
                    : line;
            }
        }
        internal int NpcDialogueScene => current.calendar.npcDialogue.scene;
        internal bool NpcDialogueBlackout => current.calendar.npcDialogue.blackout;
        internal bool NpcDialoguePhone => current.calendar.npcDialogue.phone;
        internal string NpcName(int id) => NpcActors.Value.TryGetValue(id, out var actor) ? actor.name :
            actors.TryGetValue(id, out var known) ? known.name : "";

        internal IEnumerable<NpcActor> NpcsAt(int scene) => InNpcDialogue || !CanVisitFreeTime
            ? Enumerable.Empty<NpcActor>() : OriginalNpcCatalog.Value.actors.Where(actor => VisitFor(actor, scene) != null);

        private NpcVisit VisitFor(NpcActor actor, int scene) =>
            actor.visits.FirstOrDefault(visit => visit.scene == scene && visit.weekday == (int)Date.DayOfWeek &&
                visit.slot == (IsNoonFreeTime ? 1 : 2) && visit.earliest <= NpcDateKey(Date));

        internal bool TryStartNpc(int scene, int id)
        {
            if (!NpcsAt(scene).Any(actor => actor.id == id) || VisitFor(NpcActors.Value[id], scene) is not { } visit)
                return false;
            var next = current;
            next.calendar.npcDialogue = new NpcDialogueProgress { npc = id, scene = scene };
            return RunNpcDialogue(next, NpcDialogues.Value[visit.dialogue].entry);
        }

        private bool AdvanceNpcDialogue(int choice)
        {
            var next = current;
            var line = NpcLines.Value[next.calendar.npcDialogue.line];
            int options = line.choices is { Length: > 0 } ? line.choices.Length : 1;
            next.calendar.npcDialogue.rewardLevel = 0;
            return (uint)choice < options && RunNpcDialogue(next, NpcDestination(line, choice));
        }

        private bool RunNpcDialogue(Checkpoint next, string destination)
        {
            var random = UnityEngine.Random.state;
            try
            {
                ResolveNpcDialogue(ref next, destination);
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                UnityEngine.Random.state = random;
                throw;
            }
        }

        private void ResolveNpcDialogue(ref Checkpoint next, string destination)
        {
            for (int steps = 0; !string.IsNullOrEmpty(destination); steps++)
            {
                if (steps == 256)
                    throw new InvalidOperationException("NPC dialogue has no visible continuation.");
                var node = NpcLines.Value[destination];
                ref var progress = ref next.calendar.npcDialogue;
                switch (node.kind)
                {
                    case "Line":
                        progress.line = node.id;
                        Commit(next, Node.id);
                        return;
                    case "Test":
                        destination = NpcDestination(node, MeetsNpcCondition(next, node.conditions[0]) ? 0 : 1);
                        continue;
                    case "ChooseBranch":
                        var checkpoint = next;
                        int branch = Array.FindIndex(node.conditions, condition => MeetsNpcCondition(checkpoint, condition));
                        destination = NpcDestination(node, branch);
                        continue;
                    case "Jump":
                        progress.sum = 0;
                        destination = NpcDialogues.Value.TryGetValue(node.target, out var jump) ? jump.entry : "";
                        continue;
                    case "AddSum":
                        progress.sum += node.amount;
                        break;
                    case "AddRelation":
                        ChangeNpcRelation(ref next, node.attribute, node.useSum ? progress.sum : node.amount, false);
                        break;
                    case "RaiseLevel":
                        int oldLevel = NpcRelationFor(next, node.attribute).level;
                        ChangeNpcRelation(ref next, node.attribute, node.amount, true);
                        int newLevel = NpcRelationFor(next, node.attribute).level;
                        if (newLevel > oldLevel)
                        {
                            next.calendar.npcRanks = NpcRanks(next).Concat(Enumerable.Range(oldLevel + 1, newLevel - oldLevel)
                                .Select(level => new NpcRankReceipt { day = current.calendar.dayOffset, npc = node.attribute, level = level })).ToArray();
                            progress.line = node.id;
                            progress.rewardLevel = newLevel;
                            Commit(next, Node.id);
                            return;
                        }
                        break;
                    case "Scene":
                        progress.scene = node.attribute;
                        progress.blackout = false;
                        break;
                    case "OpenPhone":
                        progress.phone = true;
                        break;
                    case "ClosePhone":
                        progress.phone = false;
                        break;
                    case "Blackout":
                        progress.blackout = true;
                        break;
                    case "AdvanceTime":
                        progress = default;
                        if (IsNoonFreeTime)
                            Commit(next, "calendar:evening:transition");
                        else
                            AdvanceCalendarDay(next);
                        return;
                    default:
                        throw new InvalidOperationException($"Unsupported NPC dialogue instruction {node.kind}.");
                }
                destination = NpcDestination(node, 0);
            }
            next.calendar.npcDialogue = default;
            Commit(next, Node.id);
        }

        internal string NpcLineCopy(string value)
        {
            string copy = OutingCopy(value);
            foreach (var actor in OriginalNpcCatalog.Value.actors)
                copy = copy.Replace($"{{npc:{actor.id}:name}}", actor.name)
                    .Replace($"{{npc:{actor.id}:nickname}}", actor.nickname);
            return copy;
        }

        private static string NpcDestination(NpcLine node, int choice) =>
            (uint)choice < node.next.Length ? node.next[choice] : "";

        private static int NpcDateKey(DateTime day) => day.Year * 10000 + day.Month * 100 + day.Day;

        private static bool MeetsNpcCondition(Checkpoint save, NpcCondition condition)
        {
            bool meets = condition.kind switch
            {
                "Always" => true,
                "DateRequire" => NpcDateKey(CareerDateFor(save)) >= condition.attribute,
                "RelationLevel" => NpcRelationFor(save, condition.attribute).level >= condition.amount,
                "RelationValue" => NpcRelationFor(save, condition.attribute).points >= condition.amount,
                "CharacterAbilityLevel" => TraitLevels.Count(level => TraitValue(save, condition.attribute) >= level) >= condition.amount,
                "Probability" => UnityEngine.Random.Range(0f, condition.maximum) <= condition.amount,
                _ => throw new InvalidOperationException($"Unsupported NPC condition {condition.kind}.")
            };
            return meets != condition.invert;
        }

        private static NpcRelation[] NpcRelations(Checkpoint save) => save.calendar.npcRelations ?? Array.Empty<NpcRelation>();
        private static NpcRankReceipt[] NpcRanks(Checkpoint save) => save.calendar.npcRanks ?? Array.Empty<NpcRankReceipt>();

        private static NpcRelation NpcRelationFor(Checkpoint save, int id)
        {
            if (id == 16)
                return new NpcRelation { npc = id, level = save.calendar.coach.relationLevel, points = (int)save.calendar.coach.relationValue };
            return NpcRelations(save).FirstOrDefault(relation => relation.npc == id);
        }

        private static IEnumerable<NpcReward> NpcEarnedRewards(Checkpoint save)
        {
            foreach (var relation in NpcRelations(save))
            {
                if (relation.level <= 0)
                    continue;
                foreach (var reward in NpcActors.Value[relation.npc].rewards)
                    if (reward.level <= relation.level)
                        yield return reward;
            }
            if (save.calendar.coach.relationLevel > 0)
                foreach (var reward in NpcActors.Value[16].rewards)
                    if (reward.level <= save.calendar.coach.relationLevel)
                        yield return reward;
        }

        private static float NpcRewardTotal(Checkpoint save, int item, int throughDay = int.MaxValue)
        {
            if (throughDay >= save.calendar.dayOffset)
                return NpcEarnedRewards(save).Where(reward => reward.item == item && reward.talent == 0).Sum(reward => reward.amount);
            return NpcRanks(save).Where(rank => rank.day <= throughDay)
                .SelectMany(rank => NpcActors.Value[rank.npc].rewards.Where(reward => reward.level == rank.level &&
                    reward.item == item && reward.talent == 0)).Sum(reward => reward.amount);
        }

        private static string NpcRewardCopy(int npc, int level)
        {
            var reward = NpcActors.Value[npc].rewards.FirstOrDefault(item => item.level == level);
            string heading = $"关系等级升到 {level}";
            if (reward == null)
                return heading;
            string award = reward.talent > 0
                ? LegacyPlayerCareerDraftRules.AuthoredRelationTalent((uint)reward.talent)?.name ??
                    ResearchRules.effects.FirstOrDefault(item => item.id == reward.talent)?.name
                : reward.item switch
                {
                    22 => $"技巧上限 +{reward.amount:0}",
                    71 => $"压力上限 +{reward.amount:0}",
                    81 => $"精神上限 +{reward.amount:0}",
                    _ => ""
                };
            return string.IsNullOrEmpty(award) ? heading : $"{heading}\n获得 {award}";
        }

        private static void ChangeNpcRelation(ref Checkpoint save, int id, int amount, bool level)
        {
            var actor = NpcActors.Value[id];
            var relation = NpcRelationFor(save, id);
            relation.npc = id;
            if (level)
            {
                relation.level = Math.Min(actor.maxLevel, relation.level + amount);
                relation.points = 0;
            }
            else
                relation.points = Mathf.Clamp(relation.points + amount, 0, 100);
            if (id == 16)
                (save.calendar.coach.relationLevel, save.calendar.coach.relationValue) = (relation.level, relation.points);
            else
                save.calendar.npcRelations = NpcRelations(save).Where(previous => previous.npc != id).Append(relation).ToArray();
        }

        private static bool ValidNpcStories(Checkpoint save)
        {
            var relations = NpcRelations(save);
            if (relations.Select(item => item.npc).Distinct().Count() != relations.Length ||
                relations.Any(item => item.npc == 16 || !NpcActors.Value.TryGetValue(item.npc, out var actor) ||
                    item.level < 0 || item.level > actor.maxLevel || item.points is < 0 or > 100))
                return false;
            var ranks = NpcRanks(save);
            int lastDay = 0;
            var lastLevels = new Dictionary<int, int>();
            foreach (var rank in ranks)
            {
                if (rank.day < 1 || rank.day < lastDay || rank.day > save.calendar.dayOffset ||
                    !NpcActors.Value.ContainsKey(rank.npc) || rank.level <= lastLevels.GetValueOrDefault(rank.npc) ||
                    rank.level > NpcRelationFor(save, rank.npc).level)
                    return false;
                lastDay = rank.day;
                lastLevels[rank.npc] = rank.level;
            }
            var progress = save.calendar.npcDialogue;
            if (string.IsNullOrEmpty(progress.line))
                return progress.npc == 0 && progress.scene == 0 && progress.sum == 0 && progress.rewardLevel == 0 &&
                    !progress.blackout && !progress.phone;
            if (save.calendar.dayOffset < 1 || save.node is not ("calendar:noon:free" or "evening3:free" or FriendlyCloseNode))
                return false;
            var date = CareerDateFor(save);
            int slot = save.node == "calendar:noon:free" ? 1 : 2;
            return NpcActors.Value.TryGetValue(progress.npc, out var npc) &&
                npc.visits.Any(visit => visit.slot == slot && visit.weekday == (int)date.DayOfWeek && visit.earliest <= NpcDateKey(date)) &&
                FreeTime.locations.Any(scene => scene.id == progress.scene) &&
                progress.sum is >= 0 and <= 1000 && NpcLines.Value.TryGetValue(progress.line, out var line) &&
                (progress.rewardLevel == 0 ? line.kind == "Line" :
                    line.kind == "RaiseLevel" && ranks.Length > 0 && ranks[^1].npc == line.attribute &&
                    ranks[^1].level == progress.rewardLevel && ranks[^1].day == save.calendar.dayOffset);
        }
    }
}
