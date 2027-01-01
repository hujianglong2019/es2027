using System;
using System.Collections.Generic;
using UnityEngine;

namespace ESportsClub.Simulation
{
    public sealed partial class LegacyCareerChessBoard
    {
        internal const int CommandVersion = 1;
        internal const int CommandLimit = 250000;
        internal enum CommandKind { Advance, Move, Undo, Wait, Attack, Talent, Retreat, Automatic }

        [Serializable]
        internal struct Command
        {
            public CommandKind kind;
            public float seconds;
            public int x, y;

            internal Command(CommandKind kind, Vector2Int cell, float seconds) =>
                (this.kind, x, y, this.seconds) = (kind, cell.x, cell.y, seconds);

            internal bool Valid => float.IsFinite(seconds) && (kind switch
            {
                CommandKind.Advance => seconds >= 0f && x == 0 && y == 0,
                CommandKind.Move or CommandKind.Attack or CommandKind.Talent => seconds == 0f && x >= 0 && y >= 0,
                CommandKind.Undo or CommandKind.Wait or CommandKind.Automatic => seconds == 0f && x == 0 && y == 0,
                CommandKind.Retreat => seconds == 0f && x is 0 or 1 && y == 0,
                _ => false
            });
        }

        private bool simulatingCommand;
        private List<Command> recorded;

        private void TrackCommand(CommandKind kind, Vector2Int cell = default, float seconds = 0f)
        {
            if (!simulatingCommand)
                recorded?.Add(new Command(kind, cell, seconds));
        }

        internal Command[] CaptureCommands() => recorded?.ToArray() ?? Array.Empty<Command>();

        internal bool BeginRecording(Command[] previous)
        {
            if (recorded != null)
                throw new InvalidOperationException("A chess command log can only be restored into a fresh board.");
            previous ??= Array.Empty<Command>();
            foreach (var command in previous)
            {
                if (!command.Valid || IsComplete)
                    return false;
                var cell = new Vector2Int(command.x, command.y);
                bool applied = command.kind switch
                {
                    CommandKind.Advance => AdvanceCommand(command.seconds),
                    CommandKind.Move => TryMove(cell),
                    CommandKind.Undo => TryUndoMove(),
                    CommandKind.Wait => EndTurn(),
                    CommandKind.Attack => TryAttack(cell),
                    CommandKind.Talent => TryCastTalent(cell, replay: true),
                    CommandKind.Retreat => TryRetreat(command.x),
                    CommandKind.Automatic => TryAutoTurn() || IsComplete,
                    _ => false
                };
                if (!applied)
                    return false;
            }
            recorded = new List<Command>(previous);
            return true;

            bool AdvanceCommand(float seconds)
            {
                if (activeIndex >= 0)
                    return false;
                Advance(seconds);
                return true;
            }
        }
    }
}
