namespace KrolStudio
{
    /// <summary>
    /// 子弹命中后的附加效果（燃烧、冰冻、爆裂……）。
    /// 实现者只需要关心“给这个目标施加我自己的效果”，
    /// 目标是否存活、配置是否为空这类通用判断由 <see cref="BulletEffects"/> 统一做掉。
    /// </summary>
    public interface IBulletEffect
    {
        /// <summary>
        /// 对目标施加效果。
        /// </summary>
        /// <param name="target">命中目标（已保证非空且存活）。</param>
        /// <param name="context">本次命中的上下文（配置 / 伤害来源 / 直击或溅射）。</param>
        void Apply(IHealth target, BulletEffectContext context);
    }
}