using System.Collections.Generic;
using UnityEngine;

namespace KrolStudio
{
    /// <summary>卡牌种类。</summary>
    public enum BuffCardKind
    {
        /// <summary>效果卡：解锁一个技能（爆裂/燃烧/冰冻/范围）。</summary>
        Effect = 0,

        /// <summary>数值卡：给某项技能数值加算。</summary>
        Numeric = 1,

        /// <summary>debuff 卡：有得有失（收益 + 代价都落在数值上）。</summary>
        Debuff = 2,
    }

    /// <summary>
    /// 数值卡/Debuff 卡作用于哪一项。
    /// 只包含"技能数值"——子弹的伤害/射速/弹量属于永久层（零件等级），卡牌不碰。
    /// </summary>
    public enum BuffStatKey
    {
        None = 0,
        AoeRadius = 1,
        ExplosionExtra = 2,
        ExplosionMultiplier = 3,
        BurnDps = 4,
        BurnDuration = 5,
        FreezeDuration = 6,
    }

    /// <summary>一条数值改动（加算）。debuff 卡就是"一条收益 + 一条代价"。</summary>
    [System.Serializable]
    public class BuffStatModifier
    {
        public BuffStatKey stat = BuffStatKey.None;
        public float amount;
    }

    /// <summary>
    /// 一张卡的定义（数据，不是逻辑）。放在 <see cref="BuffCardDatabase"/> 里。
    ///
    /// 加算还是乘算：全部是加算 —— 通过 RunBuffService 的 AddXxx 实现。
    /// 数值卡和效果卡互相独立：买了数值卡不会顺带解锁技能；
    /// 没解锁时数值照样累加，解锁那一刻直接按累加后的值生效。
    /// </summary>
    [System.Serializable]
    public class BuffCardDef
    {
        [Header("显示")]
        [Tooltip("唯一 id（存档/日志用，改了会当新卡）")]
        public string id;

        public string title;

        [TextArea(2, 4)]
        public string description;

        public Sprite icon;

        [Header("类型")]
        public BuffCardKind kind = BuffCardKind.Numeric;

        [Tooltip("效果卡用：解锁哪个技能")]
        public BulletEffectId effectId = BulletEffectId.Burn;

        [Tooltip("数值 / debuff 卡用：每一条都是加算。数值卡放 1 条，debuff 放 2 条（收益 + 代价）")]
        public List<BuffStatModifier> modifiers = new();

        [Header("价格（芯片）")]
        [Tooltip("基础价格")]
        public int basePrice = 200;

        [Tooltip("每购买一次同类卡，价格增加多少（效果卡与数值卡分开计数）")]
        public int priceStep = 60;

        [Tooltip("商店是否出售。效果卡可以卖，但把 weight 调低，让它只是偶尔出现")]
        public bool soldInShop = true;

        [Header("抽取权重")]
        [Tooltip("商店刷新货架时的权重。数值卡 100、debuff 55、效果卡 6 —— 越大越常出现")]
        public float weight = 100f;

        [Header("重复（仅免费抽卡）")]
        [Tooltip("免费抽卡抽到已拥有的效果卡时，折算成多少芯片。商店不适用——商店里已拥有就不能买")]
        public int duplicateChips = 150;
    }
}