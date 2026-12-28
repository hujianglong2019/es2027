using System;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal static class LegacyOpeningMobaMatchStatus
    {
        internal static void Show(Text label, int gameSeconds, LegacyOpeningMobaResult.TeamTotals player,
            LegacyOpeningMobaResult.TeamTotals opponent)
        {
            if (gameSeconds < 0)
                throw new ArgumentOutOfRangeException(nameof(gameSeconds));

            label.text = LegacyTitleGameSettings.English ? FormattableString.Invariant(
                $"{gameSeconds / 60:00}:{gameSeconds % 60:00}   Kills {player.Kills}-{opponent.Kills}   Towers {player.Towers}-{opponent.Towers}   Dragons {player.Dragons}-{opponent.Dragons}") :
                FormattableString.Invariant(
                $"{gameSeconds / 60:00}:{gameSeconds % 60:00}   击杀 {player.Kills}-{opponent.Kills}   塔 {player.Towers}-{opponent.Towers}   龙 {player.Dragons}-{opponent.Dragons}");
        }
    }
}
