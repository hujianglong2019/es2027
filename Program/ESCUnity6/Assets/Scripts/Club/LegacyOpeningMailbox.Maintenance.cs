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
                group.Show(true, date, LegacyTitleGameSettings.Localize(LegacyOpeningFacilityMaintenance.Subject, "Monthly facility upkeep"), SecretaryName, SecretaryPortrait);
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
                    SetFinanceAmount(SetFinanceLine(row, LegacyOpeningFacilityCatalog.DisplayName(line.RoomId)), -line.Cost);
                }
                else if (i < count)
                    SetFinanceAmount(SetFinanceLine(row, LegacyTitleGameSettings.Localize("总计", "Total")), -statement.Amount);
            }

            bool changed = !statement.IsRead;
            statement.IsRead = true;
            if (league.Settings.IsEmailAutoConfirmed(Email.FinanceMaintenanceFee))
                changed |= league.FacilityMaintenance.TryPay(statement, currentDate);

            maintenancePaper.gameObject.SetActive(true);
            RefreshFinanceMailTitle(maintenanceScroll);
            RefreshMaintenanceConfirmation();
            if (changed)
                FacilityMaintenanceChanged?.Invoke();
        }

        private void CreateFacilityMaintenancePaper()
        {
            maintenancePaper = CreateMailPaper("Original Facility Maintenance Content");
            maintenanceScroll = CreateFinanceMailScroll(maintenancePaper, "Original Content_Finance 101", monthly: true);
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
            var bill = showingMaintenance;
            string issued = LegacyTitleGameSettings.FormatDate(bill.Day);
            string status = bill.PaidOn is { } paid
                ? LegacyTitleGameSettings.Localize("已支付 ", "Paid ") + LegacyTitleGameSettings.FormatDate(paid)
                : LegacyTitleGameSettings.Localize("待支付，确认后扣款", "Unpaid · Confirm to pay");
            maintenanceScroll.content.Find("information").GetComponent<Text>().text =
                LegacyTitleGameSettings.Localize($"出票 {issued} · {status}\n按出票日已完工的房间等级计费，基地免收维护费。",
                    $"Issued {issued} · {status}\nBased on room levels completed by the issue date. The base is exempt.");
            confirmMaintenance.transform.GetChild(0).GetComponent<Text>().text = bill.IsPaid
                ? LegacyTitleGameSettings.Localize("已支付", "Paid") : LegacyTitleGameSettings.Localize("确认支付", "Pay now");
            ResetFinanceMailScroll(maintenanceScroll);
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
