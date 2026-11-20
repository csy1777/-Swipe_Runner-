using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace KrolStudio
{
    /// <summary>购买结果，给 UI 决定提示什么。</summary>
    public enum PurchaseResult
    {
        Success = 0,
        NotEnoughChips = 1,
        Invalid = 2,

        /// <summary>效果卡已经拥有了：商店里不能再买（换芯片是免费抽卡才有的补偿）。</summary>
        AlreadyOwned = 3,
    }

    /// <summary>
    /// 商店：抽卡 / 报价 / 结算。
    ///
    /// 住 ProjectContext：一局跨多关都要保留"价格已涨了多少"，
    /// 失败时由 LoseGameState 调 ResetPrices() 归零。
    /// </summary>
    public interface IShopService
    {
        /// <summary>这张卡当前的价格（受同类卡已购买次数影响）。</summary>
        int GetPrice(BuffCardDef card);

        /// <summary>
        /// 商店货架：每次进关按权重刷一批（数值卡为主，效果卡只是偶尔出现）。
        /// 同一关内反复开关商店不会重刷，避免白嫖重抽。
        /// </summary>
        IReadOnlyList<BuffCardDef> Stock { get; }

        /// <summary>重新刷新货架。每关开始时调一次（LaunchState.Enter）。</summary>
        void RefreshStock();

        /// <summary>花芯片买一张卡。失败时返回原因。</summary>
        PurchaseResult TryBuy(BuffCardDef card);

        /// <summary>现在重抽一次要多少芯片（每重抽一次涨一次，失败重开一局归零）。</summary>
        int GetRerollCost();

        /// <summary>花芯片重抽货架。成功会换一批新卡。</summary>
        PurchaseResult TryReroll();

        /// <summary>失败 / 新一局时调用：价格计数和重抽次数归零。</summary>
        void ResetPrices();
    }

    public class ShopService : IShopService, IProgressSaver, IProgressReader
    {
        readonly IWalletService walletService;
        readonly IBuffCardService buffCardService;
        readonly BuffCardDatabase database;
        readonly ILogService logService;

        /// <summary>数值卡（含 debuff）已购买次数，用来涨价。</summary>
        int numericPurchases;

        /// <summary>效果卡已购买次数，单独计数——效果卡涨价更凶，难度更高。</summary>
        int effectPurchases;

        /// <summary>本局重抽次数：每次重抽都让下一次更贵。</summary>
        int rerollCount;

        /// <summary>重抽基础价 / 每次递增。100 → 200 → 300 …</summary>
        const int RerollBasePrice = 100;
        const int RerollPriceStep = 150;

        /// <summary>当前这一关的商店货架（按权重刷出来的一批）。货架不进存档，每关重刷。</summary>
        readonly List<BuffCardDef> stock = new List<BuffCardDef>();

        /// <summary>一页 3 张 × 3 页。</summary>
        const int StockSize = 9;

        [Inject]
        public ShopService(IWalletService walletService,
                           IBuffCardService buffCardService,
                           BuffCardDatabase database,
                           ILogService logService,
                           ISaveLoadService saveLoadService)
        {
            this.walletService = walletService;
            this.buffCardService = buffCardService;
            this.database = database;
            this.logService = logService;

            // 涨价计数要跨"退出游戏"保留（失败时才清零）
            saveLoadService.Register(SaveKey.ShopPrices, this);
        }

        public IReadOnlyList<BuffCardDef> Stock => stock;

        // ==================== 存档 ====================

        public void UpdateProgress(PlayerProgress progress)
        {
            progress.ShopNumericPurchases = numericPurchases;
            progress.ShopEffectPurchases = effectPurchases;
            progress.ShopRerolls = rerollCount;
        }

        public void LoadProgress(PlayerProgress progress)
        {
            if (progress == null)
                return;

            numericPurchases = progress.ShopNumericPurchases;
            effectPurchases = progress.ShopEffectPurchases;
            rerollCount = progress.ShopRerolls;
        }

        public int GetRerollCost()
        {
            return RerollBasePrice + RerollPriceStep * rerollCount;
        }

        public PurchaseResult TryReroll()
        {
            int cost = GetRerollCost();

            if (!walletService.TryPurchase(CurrencyType.Chips, cost, this))
                return PurchaseResult.NotEnoughChips;

            rerollCount++;
            RefreshStock();

            logService.Log($"Rerolled shop for {cost} chips (next costs {GetRerollCost()})");
            return PurchaseResult.Success;
        }

        /// <summary>
        /// 按权重刷一批货架。每关开始时调用（LaunchState.Enter）。
        ///
        /// 规则：
        ///   - 只从 soldInShop 的卡里挑；
        ///   - 权重来自 BuffCardDef.weight：数值卡 100、debuff 55、效果卡 6；
        ///   - 一次刷新内不重复（无放回抽样）。
        /// </summary>
        public void RefreshStock()
        {
            stock.Clear();

            // 1) 常规货架：数值卡 + debuff 按权重抽（效果卡不参与，见下）
            List<BuffCardDef> pool = database.GetShopCardsExcludingEffects();

            while (stock.Count < StockSize && pool.Count > 0)
            {
                float totalWeight = 0f;
                for (int i = 0; i < pool.Count; i++)
                    totalWeight += Mathf.Max(0.01f, pool[i].weight);

                float roll = UnityEngine.Random.value * totalWeight;
                int picked = pool.Count - 1;

                for (int i = 0; i < pool.Count; i++)
                {
                    roll -= Mathf.Max(0.01f, pool[i].weight);
                    if (roll <= 0f)
                    {
                        picked = i;
                        break;
                    }
                }

                stock.Add(pool[picked]);
                pool.RemoveAt(picked);
            }

            // 2) 效果卡：低概率单独插一张
            //    为什么不放进上面的权重池：货架有 9 格、常规池才 9 张，
            //    开抽就等于"几乎全上架"，权重再低也压不住（实测 56% 会出现）。
            //    所以改成独立掷骰，概率完全由 database.effectCardChance 控制。
            //    已经拥有的效果卡不再上架：避免出现"买不了的格子"。
            List<BuffCardDef> effectCards = database.GetShopEffectCards();
            effectCards.RemoveAll(card => buffCardService.IsOwned(card));

            if (effectCards.Count > 0 && stock.Count > 0)
            {
                int insertCount = Mathf.Clamp(database.maxEffectCardsPerStock, 0, stock.Count);

                for (int n = 0; n < insertCount; n++)
                {
                    if (UnityEngine.Random.value >= database.effectCardChance)
                        break;

                    int slot = UnityEngine.Random.Range(0, stock.Count);
                    stock[slot] = effectCards[UnityEngine.Random.Range(0, effectCards.Count)];
                }
            }

            logService.Log($"Shop stock refreshed: {stock.Count} cards");
        }

        public int GetPrice(BuffCardDef card)
        {
            if (card == null)
                return 0;

            // 效果卡和数值卡分开计数，所以效果卡的价格曲线可以更陡（basePrice / priceStep 自己配）
            int purchaseCount = card.kind == BuffCardKind.Effect ? effectPurchases : numericPurchases;

            return card.basePrice + card.priceStep * purchaseCount;
        }

        public PurchaseResult TryBuy(BuffCardDef card)
        {
            if (card == null)
                return PurchaseResult.Invalid;

            // 已拥有的效果卡：商店里不能再买。
            // "折算成芯片"只属于免费抽卡（抽到重复不能白给），见 FreeDrawService。
            if (buffCardService.IsOwned(card))
                return PurchaseResult.AlreadyOwned;

            int price = GetPrice(card);

            if (!walletService.TryPurchase(CurrencyType.Chips, price, this))
                return PurchaseResult.NotEnoughChips;

            buffCardService.Apply(card);
            CountPurchase(card);

            logService.Log($"Bought [{card.id}] for {price} chips");
            return PurchaseResult.Success;
        }

        public void ResetPrices()
        {
            numericPurchases = 0;
            effectPurchases = 0;
            rerollCount = 0;      // 新一局：重抽价格回到 100
        }

        void CountPurchase(BuffCardDef card)
        {
            if (card.kind == BuffCardKind.Effect)
                effectPurchases++;
            else
                numericPurchases++;
        }
    }
}