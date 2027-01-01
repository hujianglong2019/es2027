using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;
using Member = ESportsClub.Club.LegacyOpeningLeague.LeagueMember;
using History = ESportsClub.Club.LegacyOpeningTransferHistory;
using Object = UnityEngine.Object;

namespace ESportsClub.Club
{
    internal sealed class LegacyOpeningTransferHistoryView
    {
        private static readonly Vector2 DesignSize = new(1095, 875);

        private readonly RectTransform overlay, panel;
        private readonly Dropdown dropdown;
        private readonly Column incoming, outgoing;
        private readonly Text clubStatus;
        private Action closeClub;
        private readonly List<(Text Label, string Chinese, string English)> captions = new();
        private LegacyOpeningLeague league;
        private DateTime viewDate;
        private LegacyTeamInitView profile;
        private IReadOnlyList<History.Season> seasons = Array.Empty<History.Season>();

        internal LegacyOpeningTransferHistoryView(Transform parent, Font font)
        {
            overlay = CreateRect("Opening Transfer History", parent);
            overlay.anchorMin = Vector2.zero;
            overlay.anchorMax = Vector2.one;
            overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            overlay.gameObject.AddComponent<Image>().color = new Color(0.022f, 0.035f, 0.05f, 0.91f);

            panel = CreateRect("Transfer History Panel", overlay);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.sizeDelta = DesignSize;
            panel.gameObject.AddComponent<Image>().color = new Color(0.10f, 0.15f, 0.23f);
            var body = LegacyOpeningCareerMenu.Instantiate("UI/Club/transfer_history", panel, "History", font).transform;
            dropdown = body.Find("Season").GetComponent<Dropdown>();
            dropdown.name = "Transfer History Season";
            dropdown.captionText.resizeTextForBestFit = true;
            dropdown.captionText.resizeTextMinSize = 12;
            dropdown.itemText.resizeTextForBestFit = true;
            dropdown.itemText.resizeTextMinSize = 12;
            dropdown.onValueChanged.AddListener(ChangeSeason);
            // Keep the dropdown flyout above the two scrollable columns.
            dropdown.transform.SetAsLastSibling();

            var incomingRoot = body.Find("TransferIn");
            var outgoingRoot = body.Find("TransferOut");
            incoming = new Column(incomingRoot, "emptyIn", body.Find("value").GetComponent<Text>());
            outgoing = new Column(outgoingRoot, "emptyOut", body.Find("value (1)").GetComponent<Text>());

            HeaderLabel("Transfer History Heading", panel, font, "转会历史", new Vector2(151, -30), new Vector2(235, 40), 27);
            clubStatus = HeaderLabel("Transfer Club Status", panel, font, "", new Vector2(577, -30), new Vector2(572, 40), 17);
            var close = CreateRect("Close Transfer History", panel);
            Place(close, new Vector2(997, -30), new Vector2(140, 36));
            close.gameObject.AddComponent<Image>().color = new Color(0.20f, 0.31f, 0.44f);
            var button = close.gameObject.AddComponent<Button>();
            button.targetGraphic = close.GetComponent<Image>();
            button.onClick.AddListener(Close);
            var label = HeaderLabel("Label", close, font, "返回转会中心", Vector2.zero, close.sizeDelta, 17);
            label.rectTransform.anchorMin = label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            // Capture prefab captions before adding any player names or other save data.
            foreach (var caption in panel.GetComponentsInChildren<Text>(true))
            {
                string english = caption.text switch
                {
                    "转会历史" => "Transfer history", "返回转会中心" => "Back to market",
                    "转入历史" => "Incoming", "转出历史" => "Outgoing",
                    "日期" => "Date", "选手" => "Player", "来自" => "From", "到" => "To",
                    "转会费" => "Fee", "自由选手" => "Free agent", "无历史记录" => "No transfers",
                    "总开支" => "Total spent", "总收入" => "Total earned",
                    _ => null
                };
                if (english == null)
                    continue;
                captions.Add((caption, caption.text, english));
                caption.resizeTextForBestFit = true;
                caption.resizeTextMinSize = 12;
                caption.resizeTextMaxSize = Math.Max(12, caption.fontSize);
            }
            Close();
        }

        internal void Show(LegacyOpeningLeague state, DateTime day)
        {
            league = state;
            viewDate = day;
            foreach (var caption in captions)
                caption.Label.text = LegacyTitleGameSettings.Localize(caption.Chinese, caption.English);
            seasons = league.GetTransferHistorySeasons(day);
            dropdown.ClearOptions();
            dropdown.AddOptions(seasons.Count == 0
                ? new() { LegacyTitleGameSettings.Localize("无历史记录", "No transfers") }
                : seasons.Select(season =>
                    LegacyTitleGameSettings.FormatDate(season.FirstRound) + " - " +
                    LegacyTitleGameSettings.FormatDate(season.FinalRound)).ToList());
            dropdown.interactable = seasons.Count != 0;
            dropdown.SetValueWithoutNotify(0);
            dropdown.RefreshShownValue();
            overlay.SetAsLastSibling();
            overlay.gameObject.SetActive(true);
            Canvas.ForceUpdateCanvases();
            Vector2 available = overlay.rect.size - new Vector2(32, 32);
            float scale = Mathf.Clamp(Mathf.Min(available.x / DesignSize.x, available.y / DesignSize.y), 0.1f, 1f);
            panel.localScale = new Vector3(scale, scale, 1);
            ChangeSeason(0);
        }

        internal bool IsOpen => overlay.gameObject.activeInHierarchy;

        internal void Close()
        {
            closeClub?.Invoke();
            dropdown.Hide();
            if (profile != null)
                CloseProfile();
            overlay.gameObject.SetActive(false);
        }

        private void ChangeSeason(int selection)
        {
            closeClub?.Invoke();
            clubStatus.text = "";
            var snapshot = selection >= 0 && selection < seasons.Count
                ? league.GetTransferHistory(seasons[selection])
                : new History.Snapshot(Array.Empty<History.Entry>(), Array.Empty<History.Entry>());
            incoming.Show(snapshot.Incoming, snapshot.Expense, league.IdentityEditConfig.Colors, "Incoming", OpenProfile, OpenClub);
            outgoing.Show(snapshot.Outgoing, snapshot.Income, league.IdentityEditConfig.Colors, "Outgoing", OpenProfile, OpenClub);
        }

        private void OpenClub(Button source, int teamId)
        {
            if (closeClub != null || !source.isActiveAndEnabled || !source.IsInteractable()) return;
            LegacyTitleSettingsView.PlayClick();
            // UITransferHistoryItem links the counterparty, never the player's later club or a name match.
            closeClub = LegacyOpeningCupView.OpenClubLink(source, panel, "Transfer History Club", league, viewDate,
                teamId, null, () => closeClub = null);
            clubStatus.text = closeClub == null
                ? LegacyTitleGameSettings.Localize("该战队当前未注册。", "This team is not currently registered.") : "";
        }

        private void OpenProfile(Member historical)
        {
            if (profile == null)
            {
                var prefab = Resources.Load<LegacyTeamInitView>("UI/Club/team_init");
                profile = Object.Instantiate(prefab, overlay, false);
                profile.name = "Transfer History Player Profile";
                profile.Back += CloseProfile;
            }

            var current = league.AllPlayerMembers.FirstOrDefault(member => member.Id == historical.Id) ?? historical;
            string division = league.LeagueOptions.Single(option => option.Id == league.GetEnrolledLeagueId(viewDate)).Abbreviation;
            profile.transform.SetAsLastSibling();
            profile.GetComponentInChildren<LegacyOpeningPlayerDetail>(true).BindListing(null);
            profile.ShowConfirmedRoster(league, division, viewDate);
            profile.ShowMailMemberDetail(current);
            panel.gameObject.SetActive(false);
        }

        private void CloseProfile()
        {
            profile.gameObject.SetActive(false);
            panel.gameObject.SetActive(true);
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Place(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static Text HeaderLabel(string name, Transform parent, Font font, string text, Vector2 position, Vector2 size, int fontSize)
        {
            var rect = CreateRect(name, parent);
            Place(rect, position, size);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = font;
            label.text = text;
            label.fontSize = fontSize;
            label.alignment = TextAnchor.MiddleCenter;
            label.raycastTarget = false;
            return label;
        }

        private sealed class Column
        {
            private readonly ScrollRect scroll;
            private readonly RectTransform template;
            private readonly Text empty, total;
            private readonly float rowHeight;

            internal Column(Transform root, string emptyPath, Text total)
            {
                this.total = total;
                empty = root.Find(emptyPath).GetComponent<Text>();
                scroll = root.Find("Scroll View").GetComponent<ScrollRect>();
                scroll.scrollSensitivity = 40;
                template = (RectTransform)root.Find("Item");
                rowHeight = template.rect.height;
            }

            internal void Show(IReadOnlyList<History.Entry> entries, long amount, Color[] palette, string direction,
                Action<Member> openProfile, Action<Button, int> openClub)
            {
                for (int index = scroll.content.childCount - 1; index >= 0; index--)
                {
                    var child = scroll.content.GetChild(index).gameObject;
                    child.SetActive(false);
                    if (Application.isPlaying)
                        Object.Destroy(child);
                    else
                        Object.DestroyImmediate(child);
                }
                empty.gameObject.SetActive(entries.Count == 0);
                total.text = entries.Count == 0 ? "0" : LegacyTitleGameSettings.FormatMoney(amount);
                scroll.content.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, entries.Count * rowHeight);
                scroll.StopMovement();
                scroll.content.anchoredPosition = Vector2.zero;

                for (int index = 0; index < entries.Count; index++)
                {
                    var item = entries[index];
                    var row = Object.Instantiate(template, scroll.content, false);
                    row.name = direction + " Transfer History Row";
                    row.anchorMin = row.anchorMax = new Vector2(0, 1);
                    row.pivot = new Vector2(0, 1);
                    row.anchoredPosition = new Vector2(6, -index * rowHeight);
                    FormatRow(row, item, palette, openProfile, openClub);
                    row.gameObject.SetActive(true);
                }
            }

            private static void FormatRow(Transform row, History.Entry item, Color[] palette, Action<Member> openProfile,
                Action<Button, int> openClub)
            {
                row.Find("date").GetComponent<Text>().text = LegacyTitleGameSettings.FormatDate(item.Date);
                var player = row.Find("player").GetComponent<Text>();
                player.text = item.Player;
                player.supportRichText = false;
                player.resizeTextForBestFit = true;
                player.resizeTextMinSize = 12;
                player.raycastTarget = true;
                var profileLink = player.gameObject.AddComponent<Button>();
                profileLink.targetGraphic = player;
                profileLink.onClick.AddListener(() => openProfile(item.Member));
                row.Find("cost").GetComponent<Text>().text = LegacyTitleGameSettings.FormatMoney(item.Cash);
                var agent = row.Find("freeAgent").GetComponent<Text>();
                var badge = row.Find("clubicon").GetComponent<LegacyClubBadgeView>();
                agent.gameObject.SetActive(item.OtherClub == null);
                badge.gameObject.SetActive(item.OtherClub != null);
                if (item.OtherClub == null) return;
                badge.ShowNamedBadge(item.OtherClub.Name, item.OtherClub.BadgeFigure, palette);
                var name = badge.transform.Find("club").GetComponent<Text>();
                name.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 42);
                LegacyOpeningExpenseDialog.FitLine(name, 11, 18);
                name.color = new Color32(110, 235, 255, 255);
                name.raycastTarget = true;
                var link = name.gameObject.AddComponent<Button>();
                link.targetGraphic = name;
                link.onClick.AddListener(() => openClub(link, item.OtherClub.Id));
            }
        }
    }
}
