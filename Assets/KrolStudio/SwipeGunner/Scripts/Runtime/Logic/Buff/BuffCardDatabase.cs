using System.Collections.Generic;
using UnityEngine;

namespace KrolStudio
{
    /// <summary>
    /// 卡池数据：所有卡的定义都放在这个 SO 里。
    ///
    /// 只存"数据"，不存逻辑：抽卡概率、价格计算、购买结算都在 <see cref="ShopService"/>。
    /// 这样改数值/文案/价格不用动代码，直接改这个资产。
    /// </summary>
    [CreateAssetMenu(fileName = "BuffCards", menuName = "Configs/BuffCardDatabase")]
    public class BuffCardDatabase : ScriptableObject
    {
        [SerializeField] List<BuffCardDef> cards = new();

        [Tooltip("商店每次刷新时，多插一张效果卡的概率（0.18 = 大约每 5~6 次进商店出现一次）")]
        [Range(0f, 1f)]
        public float effectCardChance = 0.18f;

        [Tooltip("一次货架里最多插几张效果卡（固定 1，避免一次出现两张）")]
        public int maxEffectCardsPerStock = 1;

        /// <summary>全部卡。</summary>
        public IReadOnlyList<BuffCardDef> Cards => cards;

        /// <summary>商店出售的卡（效果卡默认不在商店卖）。</summary>
        public List<BuffCardDef> GetShopCards()
        {
            List<BuffCardDef> result = new List<BuffCardDef>(cards.Count);
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null && cards[i].soldInShop)
                    result.Add(cards[i]);
            }
            return result;
        }

        /// <summary>
        /// 商店货架的"常规"卡池：排除效果卡。
        /// 效果卡不参与常规抽取，而是由 ShopService 按 effectCardChance 单独插入，
        /// 否则池子太小（13 张抽 9 张）会让权重完全失效。
        /// </summary>
        public List<BuffCardDef> GetShopCardsExcludingEffects()
        {
            List<BuffCardDef> result = new List<BuffCardDef>(cards.Count);
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null && cards[i].soldInShop && cards[i].kind != BuffCardKind.Effect)
                    result.Add(cards[i]);
            }
            return result;
        }

        /// <summary>可以在商店出售的效果卡。</summary>
        public List<BuffCardDef> GetShopEffectCards()
        {
            List<BuffCardDef> result = new List<BuffCardDef>(cards.Count);
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null && cards[i].soldInShop && cards[i].kind == BuffCardKind.Effect)
                    result.Add(cards[i]);
            }
            return result;
        }

        /// <summary>全部效果卡（免费抽"效果卡"时只从这个池子里出）。</summary>
        public List<BuffCardDef> GetEffectCards()
        {
            return GetByKind(BuffCardKind.Effect);
        }

        /// <summary>全部纯数值卡（免费抽"数值卡"的主池）。</summary>
        public List<BuffCardDef> GetNumericCards()
        {
            return GetByKind(BuffCardKind.Numeric);
        }

        /// <summary>全部 debuff 卡（最多混 1 张进数值抽卡，和商店规则一致）。</summary>
        public List<BuffCardDef> GetDebuffCards()
        {
            return GetByKind(BuffCardKind.Debuff);
        }

        List<BuffCardDef> GetByKind(BuffCardKind kind)
        {
            List<BuffCardDef> result = new List<BuffCardDef>();
            for (int i = 0; i < cards.Count; i++)
            {
                if (cards[i] != null && cards[i].kind == kind)
                    result.Add(cards[i]);
            }
            return result;
        }
    }
}