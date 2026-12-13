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
            public int npc, scene, sum;
            public bool blackout, phone;
        }

        [Serializable]
        internal struct NpcRelation
        {
            public int npc, level;
            public int points;
        }

        [Serializable]
        internal sealed class NpcActor
        {
            public int id, maxLevel;
            public string name, nickname;
            public NpcVisit[] visits;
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
        internal NpcLine ActiveNpcLine => InNpcDialogue ? NpcLines.Value[current.calendar.npcDialogue.line] : null;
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
            var line = ActiveNpcLine;
            int options = line.choices is { Length: > 0 } ? line.choices.Length : 1;
            return (uint)choice < options && RunNpcDialogue(current, NpcDestination(line, choice));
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
                        ChangeNpcRelation(ref next, node.attribute, node.amount, true);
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

        private static NpcRelation NpcRelationFor(Checkpoint save, int id)
        {
            if (id == 16)
                return new NpcRelation { npc = id, level = save.calendar.coach.relationLevel, points = (int)save.calendar.coach.relationValue };
            return NpcRelations(save).FirstOrDefault(relation => relation.npc == id);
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
            var progress = save.calendar.npcDialogue;
            if (string.IsNullOrEmpty(progress.line))
                return progress.npc == 0 && progress.scene == 0 && progress.sum == 0 && !progress.blackout && !progress.phone;
            if (save.calendar.dayOffset < 1 || save.node is not ("calendar:noon:free" or "evening3:free" or FriendlyCloseNode))
                return false;
            var date = CareerDateFor(save);
            int slot = save.node == "calendar:noon:free" ? 1 : 2;
            return NpcActors.Value.TryGetValue(progress.npc, out var npc) &&
                npc.visits.Any(visit => visit.slot == slot && visit.weekday == (int)date.DayOfWeek && visit.earliest <= NpcDateKey(date)) &&
                FreeTime.locations.Any(scene => scene.id == progress.scene) &&
                progress.sum is >= 0 and <= 1000 && NpcLines.Value.TryGetValue(progress.line, out var line) && line.kind == "Line";
        }
    }
}
