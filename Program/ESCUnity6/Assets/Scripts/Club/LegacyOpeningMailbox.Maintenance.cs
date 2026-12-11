using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using Email = ESportsClub.Club.LegacyOpeningSettings.EmailType;
using Statement = ESportsClub.Club.LegacyOpeningFacilityMaintenance.Statement;

namespace ESportsClub.Club
{
    public sealed partial class LegacyOpeningMailbox
    {
        private readonly Dictionary<Statement, LegacyOpeningMailGroup> maintenanceGroups = new();
        private readonly List<Transform> maintenanceRows = new();
        private Statement showingMaintenance;
        private RectTransform maintenancePaper;
        private ScrollRect maintenanceScroll;
        private Button confirmMaintenance;

        internal event Action FacilityMaintenanceChanged;

        private void RefreshFacilityMaintenanceGroups()
        {
            foreach (var group in maintenanceGroups.Values)
                group.gameObject.SetActive(false);
            if (category.value is not (0 or FinanceCategory))
                return;

            foreach (var statement in league.FacilityMaintenance.Visible(currentDate))
            {
                if (!maintenanceGroups.TryGetValue(statement, out var group))
                {
                    group = Instantiate(groupTemplate, list.content, false);
                    group.name = "Facility Maintenance Mail 101";
                    var row = (RectTransform)group.transform;
                    row.anchorMin = row.anchorMax = row.pivot = Vector2.up;
                    group.Initialize("财政", () => OpenFacilityMaintenance(statement));
                    maintenanceGroups.Add(statement, group);
                }

                string date = statement.Day == currentDate.Date ? todayLabel :
                    string.Format(CultureInfo.InvariantCulture, daysAgoFormat, (currentDate - statement.Day).Days);
                group.gameObject.SetActive(true);
                group.Show(true, date, LegacyOpeningFacilityMaintenance.Subject, SecretaryName, SecretaryPortrait);
                group.SetReadState(statement.IsRead, selected: false);
            }
        }

        private void OpenFacilityMaintenance(Statement statement)
        {
            PrepareRetirementMail(maintenanceGroups[statement]);
            if (maintenancePaper == null)
                CreateFacilityMaintenancePaper();

            showingMaintenance = statement;
            var items = maintenanceScroll.content.Find("Items");
            int count = statement.Lines.Count + 1;
            while (maintenanceRows.Count < count)
                maintenanceRows.Add(Instantiate(maintenanceRows[0], items, false));
            for (int i = 0; i < maintenanceRows.Count; i++)
            {
                var row = maintenanceRows[i];
                row.gameObject.SetActive(i < count);
                if (i < statement.Lines.Count)
                {
                    var line = statement.Lines[i];
                    SetFinanceAmount(SetFinanceLine(row, LegacyOpeningFacilityCatalog.Name(line.RoomId)), -line.Cost);
                }
                else if (i < count)
                    SetFinanceAmount(SetFinanceLine(row, "总计"), -statement.Amount);
            }

            bool changed = !statement.IsRead;
            statement.IsRead = true;
            if (league.Settings.IsEmailAutoConfirmed(Email.FinanceMaintenanceFee))
                changed |= league.FacilityMaintenance.TryPay(statement, currentDate);

            maintenancePaper.gameObject.SetActive(true);
            ResetFinanceMailScroll(maintenanceScroll);
            RefreshMaintenanceConfirmation();
            if (changed)
                FacilityMaintenanceChanged?.Invoke();
        }

        private void CreateFacilityMaintenancePaper()
        {
            maintenancePaper = CreateMailPaper("Original Facility Maintenance Content");
            maintenanceScroll = CreateFinanceMailScroll(maintenancePaper, "Original Content_Finance 101");
            maintenanceScroll.content.Find("information").GetComponent<Text>().text =
                "你可以通过建造和升级设施发展你的俱乐部。每一级的基地包含了不同的设施房间，每个设施都有它自己的功能，当你设施升级后就可以使用。你可以通过提升等级使得它们更加有效。一些特殊的选项将在高等级中可用。";
            maintenanceRows.Add(maintenanceScroll.content.Find("Items/item"));
            confirmMaintenance = CreateFinanceMailConfirmation(maintenancePaper, "Confirm Facility Maintenance", PayFacilityMaintenance);
        }

        private void PayFacilityMaintenance()
        {
            if (!league.FacilityMaintenance.TryPay(showingMaintenance, currentDate))
                return;
            RefreshMaintenanceConfirmation();
            FacilityMaintenanceChanged?.Invoke();
        }

        private void RefreshMaintenanceConfirmation()
        {
            SetFinanceMailConfirmation(confirmMaintenance, !showingMaintenance.IsPaid);
            maintenanceGroups[showingMaintenance].SetReadState(read: true, selected: true);
            RefreshUnreadCount();
        }

        private void HideFacilityMaintenance()
        {
            showingMaintenance = null;
            maintenancePaper?.gameObject.SetActive(false);
        }
    }
}
