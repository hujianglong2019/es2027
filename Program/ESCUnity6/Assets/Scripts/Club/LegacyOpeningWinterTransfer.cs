using System;
using System.IO;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningWinterTransfer
    {
        [Serializable]
        internal sealed class Saved
        {
            public long openedTicks;
            public bool acknowledged;
        }

        internal DateTime OpensOn { get; }
        internal bool Acknowledged { get; private set; }

        internal LegacyOpeningWinterTransfer(DateTime opensOn, bool acknowledged = false) =>
            (OpensOn, Acknowledged) = (opensOn, acknowledged);

        internal bool TryAcknowledge()
        {
            if (Acknowledged)
                return false;
            Acknowledged = true;
            return true;
        }

        internal Saved Capture() => new() { openedTicks = OpensOn.Ticks, acknowledged = Acknowledged };
    }

    public sealed partial class LegacyOpeningLeague
    {
        private LegacyOpeningWinterTransfer winterTransfer;
        internal bool HasPendingWinterTransfer => winterTransfer is { Acknowledged: false };
        internal int WinterTransferUnread => HasPendingWinterTransfer ? 1 : 0;

        internal LegacyOpeningWinterTransfer GetWinterTransferNotice(DateTime day) =>
            winterTransfer is { } notice && day.Date >= notice.OpensOn &&
                (!notice.Acknowledged || day.Date <= ContractMarket.WindowCloses(notice.OpensOn)) ? notice : null;

        internal void ProcessWinterTransferWindow(DateTime day)
        {
            var opened = day.Date;
            if (IsWinterTransferOpening(opened) && winterTransfer?.OpensOn != opened)
                winterTransfer = new LegacyOpeningWinterTransfer(opened);
        }

        internal LegacyOpeningWinterTransfer.Saved CaptureWinterTransfer() => winterTransfer?.Capture();

        internal void RestoreWinterTransfer(LegacyOpeningWinterTransfer.Saved saved, DateTime checkpointDay)
        {
            if (saved == null || (saved.openedTicks == 0 && !saved.acknowledged))
                return;
            var opened = new DateTime(saved.openedTicks);
            if (opened > checkpointDay.Date || !IsWinterTransferOpening(opened))
                throw new InvalidDataException("Invalid winter transfer window notice in checkpoint.");
            winterTransfer = new LegacyOpeningWinterTransfer(opened, saved.acknowledged);
        }

        private bool IsWinterTransferOpening(DateTime day) =>
            (day == Spring2019StartDate || day == Spring2020StartDate || day == Spring2021StartDate ||
                day == Spring2022StartDate || day == Spring2023StartDate ||
                (day >= FirstCareerSeasonStartDate && day.DayOfYear == 1)) &&
            ContractMarket.WindowStart(day) == day;
    }
}
