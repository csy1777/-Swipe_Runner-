namespace KrolStudio
{
    /// <summary>
    /// 可解锁的子弹效果标识。
    ///
    /// 用途：把"有没有这个技能"和"这个技能多强"分开。
    ///   - 有没有 → <see cref="BulletStats.UnlockedEffects"/> 里的一位（由卡牌 Unlock）；
    ///   - 多强   → BulletStats 里的具体数值（由数值卡叠加）。
    ///
    /// 注意：Aoe 不是"效果"，它是"作用对象"那一层（打一个还是打一片），
    /// 但设计上它同样是一张技能卡，所以也放在这里一起解锁。
    /// </summary>
    public enum BulletEffectId
    {
        /// <summary>范围伤害：一次命中作用于半径内全部敌人。</summary>
        Aoe = 0,

        /// <summary>爆炸：直击额外伤害 + 范围内衰减伤害。</summary>
        Explosion = 1,

        /// <summary>燃烧：持续伤害。</summary>
        Burn = 2,

        /// <summary>冰冻：冻结敌人。</summary>
        Freeze = 3,
    }
}