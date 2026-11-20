using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace KrolStudio
{
    /// <summary>
    /// 商店面板（LaunchScreen 内部的一个面板，不是 WindowService 的窗口）。
    ///
    /// 只负责「买」：货架来自 ShopService.Stock（每关按权重刷一次），
    /// 价格随购买次数上涨，点击时调 TryBuy。抽卡是另一个面板（DrawPanel）的事。
    ///
    /// 为什么不做成窗口：
    ///   WindowService 是栈式的（Open 压栈 / Close 重开栈顶），商店开/关会污染
    ///   LaunchScreen 的栈，容易误触发 CloseWindow → FireModeSelect 那条链。
    ///   面板用 SetActive 开关，和窗口层级完全解耦。
    /// </summary>
    public class ShopPanel : MonoBehaviour
    {
        const int CardsPerPage = 3;

        [Tooltip("3 个卡槽，按顺序填")]
        [SerializeField] BuffCardView[] cardViews;

        [SerializeField] Button closeButton;

        [Tooltip("底部提示（买不起 / 购买成功）")]
        [SerializeField] TextMeshProUGUI hintText;

        [Header("翻页")]
        [SerializeField] Button prevButton;
        [SerializeField] Button nextButton;
        [SerializeField] TextMeshProUGUI pageLabel;

        [Header("重抽")]
        [SerializeField] Button rerollButton;
        [SerializeField] TextMeshProUGUI rerollLabel;

        IShopService shopService;
        IBuffCardService buffCardService;
        IWalletService walletService;

        IReadOnlyList<BuffCardDef> catalog;
        int page;

        [Inject]
        void Construct(IShopService shopService, IBuffCardService buffCardService, IWalletService walletService)
        {
            this.shopService = shopService;
            this.buffCardService = buffCardService;
            this.walletService = walletService;
        }

        void Awake()
        {
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (prevButton != null) prevButton.onClick.AddListener(PrevPage);
            if (nextButton != null) nextButton.onClick.AddListener(NextPage);
            if (rerollButton != null) rerollButton.onClick.AddListener(OnRerollClicked);
        }

        /// <summary>打开商店（每次回到第一页）。</summary>
        public void Open()
        {
            gameObject.SetActive(true);
            page = 0;
            ShowPage();

            // 打开时重算：距上次打开可能赚过/花过芯片，重抽按钮的可点性要更新
            UpdateRerollButton();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        void PrevPage()
        {
            page--;
            ShowPage();
        }

        void NextPage()
        {
            page++;
            ShowPage();
        }

        void ShowPage()
        {
            if (cardViews == null || cardViews.Length == 0)
                return;

            catalog = shopService.Stock;

            int pageCount = Mathf.Max(1, Mathf.CeilToInt(catalog.Count / (float)CardsPerPage));
            page = Mathf.Clamp(page, 0, pageCount - 1);

            for (int i = 0; i < cardViews.Length; i++)
            {
                if (cardViews[i] == null)
                    continue;

                int index = page * CardsPerPage + i;
                bool hasCard = index < catalog.Count;

                cardViews[i].gameObject.SetActive(hasCard);

                if (hasCard)
                    BindCard(cardViews[i], catalog[index]);
            }

            if (pageLabel != null)
                pageLabel.text = (page + 1) + " / " + pageCount;

            if (prevButton != null) prevButton.interactable = page > 0;
            if (nextButton != null) nextButton.interactable = page < pageCount - 1;

            if (hintText != null)
                hintText.text = string.Empty;
        }

        /// <summary>重抽按钮：显示当前价格，芯片不够就置灰。</summary>
        void UpdateRerollButton()
        {
            if (rerollButton == null)
                return;

            int cost = shopService.GetRerollCost();

            if (rerollLabel != null)
                rerollLabel.text = "重抽 " + cost;

            rerollButton.interactable = walletService.HasEnough(CurrencyType.Chips, cost);
        }

        void OnRerollClicked()
        {
            PurchaseResult result = shopService.TryReroll();

            if (result == PurchaseResult.Success)
            {
                page = 0;
                ShowPage();          // 换一批卡，回到第一页

                // 重抽次数 +1 → 价格涨了，按钮文字和可点性都要重算
                UpdateRerollButton();

                if (hintText != null)
                    hintText.text = "已重抽";
            }
            else if (hintText != null)
            {
                hintText.text = "芯片不足";
            }
        }

        /// <summary>把"这张卡现在该显示成什么样"算出来交给卡槽（价格 / 能不能买都是商店的规则）。</summary>
        void BindCard(BuffCardView view, BuffCardDef card)
        {
            bool owned = buffCardService.IsOwned(card);
            int price = shopService.GetPrice(card);

            // 已经拥有的效果卡：商店里不能再买（换芯片只是免费抽卡的补偿，不是商店功能）
            if (owned)
            {
                view.Bind(card, "已拥有", "已拥有", false, OnCardClicked);
                return;
            }

            view.Bind(card,
                price.ToString(),
                "购买",
                walletService.HasEnough(CurrencyType.Chips, price),
                OnCardClicked);
        }

        void OnCardClicked(BuffCardDef card)
        {
            PurchaseResult result = shopService.TryBuy(card);

            if (hintText != null)
            {
                switch (result)
                {
                    case PurchaseResult.Success: hintText.text = "购买成功"; break;
                    case PurchaseResult.NotEnoughChips: hintText.text = "芯片不足"; break;
                    case PurchaseResult.AlreadyOwned: hintText.text = "已经拥有"; break;
                    default: hintText.text = string.Empty; break;
                }
            }

            // 价格/芯片都变了，重刷当前页
            RefreshCurrentPage();
        }

        void RefreshCurrentPage()
        {
            if (cardViews == null)
                return;

            for (int i = 0; i < cardViews.Length; i++)
            {
                if (cardViews[i] == null || !cardViews[i].gameObject.activeSelf)
                    continue;

                int index = page * CardsPerPage + i;
                if (index < catalog.Count)
                    BindCard(cardViews[i], catalog[index]);
            }

            // 买卡后芯片变少，重抽按钮的可点性也要跟着更新
            UpdateRerollButton();
        }
    }
}