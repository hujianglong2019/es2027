namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningHomeView
    {
        private LegacyOpeningMobaResearchView research;

        private void OpenMobaResearch() => OpenMobaResearch(null);

        private void OpenMobaResearch(int? projectId)
        {
            if (advancing != null || DraftOpen)
                return;
            if (mailbox != null)
                mailbox.gameObject.SetActive(false);
            email.SetSelected(false);
            research ??= new LegacyOpeningMobaResearchView(transform, funds.font, draftBoardPrefab.Localize,
                OnClubMailSettlement, () => research.Close());
            research.Show(league, currentDate, projectId);
        }
    }
}

