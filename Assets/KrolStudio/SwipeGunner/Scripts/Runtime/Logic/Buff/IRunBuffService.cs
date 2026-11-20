namespace KrolStudio
{
    /// <summary>
    /// 本局（run）的子弹数值服务。
    ///
    /// 住在 ProjectContext（DontDestroyOnLoad）：跨关卡保留、失败时 Reset。
    /// 效果只读 <see cref="Stats"/>，不再直接读 ProjectileConfig 的数值。
    ///
    /// 卡牌只应该通过这里改状态：
    ///   - 效果卡（爆裂/燃烧/冰冻/范围）→ Unlock(id)
    ///   - 数值卡（+dps、+时长、+半径…）→ AddXxx()
    /// </summary>
    public interface IRunBuffService
    {
        /// <summary>当前这一局的数值快照。只读，改数值要走下面的方法。</summary>
        BulletStats Stats { get; }

        /// <summary>回到本局初始状态（清空解锁和所有加成，重新读 baseline）。</summary>
        void Reset();

        /// <summary>失败重置 run 时调用：无条件清空（不受调试开关影响）。</summary>
        void ResetForNewRun();

        // ---------- 解锁 ----------

        /// <summary>解锁一个效果（效果卡用）。重复解锁没有副作用。</summary>
        void Unlock(BulletEffectId id);

        /// <summary>这个效果本局解锁了没。</summary>
        bool IsUnlocked(BulletEffectId id);

        // ---------- 数值 ----------

        /// <summary>叠加范围半径（数值卡用）。</summary>
        void AddAoeRadius(float value);

        /// <summary>叠加"爆炸对直击目标的额外倍率"。</summary>
        void AddExplosionExtra(float value);

        /// <summary>叠加"范围爆炸伤害倍率"。</summary>
        void AddExplosionMultiplier(float value);

        /// <summary>叠加燃烧 dps。</summary>
        void AddBurnDps(float value);

        /// <summary>叠加燃烧持续时间。</summary>
        void AddBurnDuration(float value);

        /// <summary>叠加冰冻时长。</summary>
        void AddFreezeDuration(float value);

        /// <summary>按数值键加算（卡牌用，内部转发到上面的 AddXxx）。</summary>
        void ApplyStat(BuffStatKey key, float amount);
    }
}