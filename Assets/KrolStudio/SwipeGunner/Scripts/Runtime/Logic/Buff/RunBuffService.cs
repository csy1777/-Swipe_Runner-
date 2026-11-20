using UnityEngine;
using Zenject;

namespace KrolStudio
{
    /// <summary>
    /// 本局数值服务。
    ///
    /// 为什么绑在 ProjectContext（GameInstaller）而不是 GameplayInstaller：
    ///   每关结束都会 sceneLoader.Load("Level") 重载整个场景，场景级服务会被重建。
    ///   而"一局 = 多关"，局内 buff 必须跨关保留，所以只能放在全局容器里。
    ///   ProjectContext 是 DontDestroyOnLoad，天然满足。
    ///
    /// 为什么不写 ProjectileConfig：
    ///   那是 ScriptableObject 资产，全局唯一。运行期改它会在所有对局之间互相污染，
    ///   而且编辑器退出 Play 会把改动回滚 —— 编辑器里测不出来，打包后才炸。
    ///   所以这里只读 baseline，把结果放进本地的 BulletStats。
    ///
    /// 两层结构（很重要）：
    ///   - 有没有技能 → UnlockedEffects 位掩码，卡牌调 Unlock(id)；
    ///   - 技能有多强 → BulletStats 的数值字段，数值卡调 AddXxx()。
    /// 失败时 Reset() 会同时清空两者，回到"纯子弹"。
    /// </summary>
    public class RunBuffService : IRunBuffService, IProgressSaver, IProgressReader
    {
        /// <summary>只读基准值来源（SO_ProjectileConfig）。</summary>
        readonly ProjectileConfig baseline;

        /// <summary>本局当前数值。Reset 时从 baseline 重新构造。</summary>
        BulletStats stats;

        [Inject]
        public RunBuffService(ProjectileConfig baseline, ISaveLoadService saveLoadService)
        {
            this.baseline = baseline;

            // 冷启动 / 新一局：从基准值开始
            Reset();

            // 局内状态也要跨"退出游戏"保留（失败时才清零）
            saveLoadService.Register(SaveKey.RunStats, this);
        }

        public BulletStats Stats => stats;

        // ==================== 存档 ====================

        public void UpdateProgress(PlayerProgress progress)
        {
            // 调试模式（强制全解锁 / 强制纯子弹）不把状态写进存档：
            // 这样随便切调试模式，真实进度都不会被污染，切回 UseSaved 立刻恢复。
            if (IsDebugOverrideActive)
                return;

            progress.RunStats = stats;
            progress.HasRunState = true;
        }

        public void LoadProgress(PlayerProgress progress)
        {
            // 老存档没有局内状态：保留构造函数里的初始值
            if (progress != null && progress.HasRunState)
                stats = progress.RunStats;

            ApplyDebugOverride();
        }

        /// <summary>
        /// 冷启动 / 构造时的初始状态：baseline + 调试覆盖。
        /// </summary>
        public void Reset()
        {
            ResetInternal();
            ApplyDebugOverride();
        }

        /// <summary>
        /// 失败重置 run 时调用：清空解锁和数值，回到 baseline。
        /// 调试模式开着时仍然按调试模式来（ForceAllUnlocked 下失败后依旧全解锁），
        /// 方便在调试状态下测别的流程。
        /// </summary>
        public void ResetForNewRun()
        {
            ResetInternal();
            ApplyDebugOverride();
        }

        void ResetInternal()
        {
            stats = new BulletStats
            {
                UnlockedEffects = 0,
                AoeRadius = baseline.aoeRadius,
                ExplosionDirectExtra = baseline.explosionDirectExtra,
                ExplosionDamageMultiplier = baseline.explosionDamageMultiplier,
                ExplosionFalloff = baseline.explosionFalloff,
                BurnDamagePerSecond = baseline.burnDamagePerSecond,
                BurnDuration = baseline.burnDuration,
                BurnTickInterval = baseline.burnTickInterval,
                FreezeDuration = baseline.freezeDuration,
            };
        }

        bool IsDebugOverrideActive => baseline.debugSkillMode != DebugSkillMode.UseSaved;

        /// <summary>把配置里的调试模式套用到解锁位上。UseSaved 时什么都不做。</summary>
        void ApplyDebugOverride()
        {
            switch (baseline.debugSkillMode)
            {
                case DebugSkillMode.ForceAllLocked:
                    stats.UnlockedEffects = 0;
                    break;

                case DebugSkillMode.ForceAllUnlocked:
                    stats.UnlockedEffects = BuildInitialMask();
                    break;
            }
        }

        int BuildInitialMask()
        {
            return Bit(BulletEffectId.Aoe)
                 | Bit(BulletEffectId.Explosion)
                 | Bit(BulletEffectId.Burn)
                 | Bit(BulletEffectId.Freeze);
        }

        static int Bit(BulletEffectId id) => 1 << (int)id;

        // ==================== 解锁（效果卡用） ====================

        /// <summary>解锁一个效果。重复解锁没有副作用。</summary>
        public void Unlock(BulletEffectId id)
        {
            stats.UnlockedEffects |= Bit(id);
        }

        public bool IsUnlocked(BulletEffectId id)
        {
            return stats.IsUnlocked(id);
        }

        // ==================== 数值（数值卡用） ====================

        /// <summary>在现有半径上叠加（增益卡 +0.5m 之类）。</summary>
        public void AddAoeRadius(float value)
        {
            stats.AoeRadius = Mathf.Max(0f, stats.AoeRadius + value);
        }

        /// <summary>爆炸对直击目标的额外倍率 += value（例如 +0.5 → 从 1 变成 1.5，合计 2.5 倍）。</summary>
        public void AddExplosionExtra(float value)
        {
            stats.ExplosionDirectExtra = Mathf.Max(0f, stats.ExplosionDirectExtra + value);
        }

        /// <summary>范围爆炸伤害倍率 += value。</summary>
        public void AddExplosionMultiplier(float value)
        {
            stats.ExplosionDamageMultiplier = Mathf.Max(0f, stats.ExplosionDamageMultiplier + value);
        }

        /// <summary>燃烧 dps += value。</summary>
        public void AddBurnDps(float value)
        {
            stats.BurnDamagePerSecond = Mathf.Max(0f, stats.BurnDamagePerSecond + value);
        }

        /// <summary>燃烧持续时间 += value（秒）。</summary>
        public void AddBurnDuration(float value)
        {
            stats.BurnDuration = Mathf.Max(0f, stats.BurnDuration + value);
        }

        /// <summary>冰冻时长 += value（秒）。</summary>
        public void AddFreezeDuration(float value)
        {
            stats.FreezeDuration = Mathf.Max(0f, stats.FreezeDuration + value);
        }

        /// <summary>
        /// 按"数值键"加算（卡牌用）。
        /// 卡牌数据里只存一个 enum + 一个 float，所以商店不需要认识每一项数值。
        /// </summary>
        public void ApplyStat(BuffStatKey key, float amount)
        {
            switch (key)
            {
                case BuffStatKey.AoeRadius: AddAoeRadius(amount); break;
                case BuffStatKey.ExplosionExtra: AddExplosionExtra(amount); break;
                case BuffStatKey.ExplosionMultiplier: AddExplosionMultiplier(amount); break;
                case BuffStatKey.BurnDps: AddBurnDps(amount); break;
                case BuffStatKey.BurnDuration: AddBurnDuration(amount); break;
                case BuffStatKey.FreezeDuration: AddFreezeDuration(amount); break;
            }
        }
    }
}