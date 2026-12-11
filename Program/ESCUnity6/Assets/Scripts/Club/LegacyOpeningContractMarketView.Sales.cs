using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace ESportsClub.Club
{
    internal sealed partial class LegacyOpeningContractMarketView
    {
        private readonly Button sale;
        private GameObject listingDialog;
        private Text listingTitle, listingMessage, listingTip, listingAmount;
        private Button[] priceButtons;
        private GameObject priceControls;
        private int priceTier;
        private bool directListing;

        internal void OpenSelectedListing()
        {
            directListing = true;
            panel.gameObject.SetActive(false);
            OpenListing();
        }

        private void CloseListingDialog()
        {
            listingDialog?.SetActive(false);
            listingWarning?.SetActive(false);
            if (directListing)
            {
                Close();
                returned();
            }
        }

        private void RefreshListing()
        {
            sale.gameObject.SetActive(renewing && member != null);
            if (!sale.gameObject.activeSelf)
                return;
            var posted = league.ActiveListing(member.Id);
            sale.GetComponentInChildren<Text>().text = posted == null ? "挂牌出售" : "撤销挂牌  " + Money(posted.price);
            string blocked = league.OutgoingListingBlock(member, date);
            sale.interactable = blocked.Length == 0;
            if (!sale.interactable)
                sale.GetComponentInChildren<Text>().text = blocked;
        }

        private void OpenListing()
        {
            if (league.ActiveListing(member.Id) == null && ShowListingWarnings())
                return;
            ShowListingDialog();
        }

        private void ShowListingDialog()
        {
            if (listingDialog == null)
                CreateListingDialog();
            var posted = league.ActiveListing(member.Id);
            listingTitle.text = posted == null ? "出售选手" : "取消";
            listingMessage.text = posted == null ? "选手挂牌后,有兴趣的俱乐部会主动和你协商转会." :
                $"确定撤销 {member.Draft.PlayerIdentity.Nickname} 的挂牌？";
            listingTip.gameObject.SetActive(posted == null);
            priceControls.SetActive(posted == null);
            listingAmount.enabled = posted == null;
            if (posted == null)
            {
                for (int i = 0; i < priceButtons.Length; i++)
                    priceButtons[i].GetComponentInChildren<Text>().text = Money(league.OutgoingListingPrice(member, i));
                SelectListingPrice(0);
            }
            listingDialog.transform.SetAsLastSibling();
            listingDialog.SetActive(true);
        }

        private void CreateListingDialog()
        {
            listingDialog = Object.Instantiate(Resources.Load<GameObject>("UI/Club/team_member_listing"), root, false);
            var pane = listingDialog.transform.Find("Panel");
            foreach (var label in pane.GetComponentsInChildren<Text>(true))
                label.font = font;
            listingTitle = pane.Find("title").GetComponent<Text>();
            listingMessage = pane.Find("msg").GetComponent<Text>();
            listingTip = pane.Find("content/tip").GetComponent<Text>();
            listingAmount = pane.Find("content").GetComponent<Text>();
            listingAmount.text = "设置选手挂牌价";
            priceControls = pane.Find("content/Buttons").gameObject;
            priceButtons = Enumerable.Range(0, 4).Select(i => priceControls.transform.Find(i.ToString()).GetComponent<Button>()).ToArray();
            for (int i = 0; i < priceButtons.Length; i++)
            {
                int index = i;
                priceButtons[i].onClick.AddListener(() => SelectListingPrice(index));
            }
            var cancel = pane.Find("btn/BtnCancel").GetComponent<Button>();
            cancel.GetComponentInChildren<Text>().text = "取消";
            cancel.onClick.AddListener(CloseListingDialog);
            var confirmListing = pane.Find("btn/BtnOK").GetComponent<Button>();
            confirmListing.GetComponentInChildren<Text>().text = "确认";
            confirmListing.onClick.AddListener(ConfirmListing);
        }

        private void SelectListingPrice(int index)
        {
            priceTier = index;
            listingTip.text = "挂牌价格  " + Money(league.OutgoingListingPrice(member, index));
            for (int i = 0; i < priceButtons.Length; i++)
                priceButtons[i].interactable = i != index;
        }

        private void ConfirmListing()
        {
            bool posting = league.ActiveListing(member.Id) == null;
            bool applied = posting ? league.TryPostListing(member, date, priceTier) : league.TryWithdrawListing(member, date);
            if (!applied)
                return;
            CloseListingDialog();
            accepted = false;
            feedback.text = posting ? "已挂牌。" : "挂牌已撤销。";
            Refresh();
            changed();
        }
    }
}
