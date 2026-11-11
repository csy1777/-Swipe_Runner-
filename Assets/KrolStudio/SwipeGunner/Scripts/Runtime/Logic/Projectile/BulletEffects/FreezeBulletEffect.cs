namespace KrolStudio
{
    /// <summary>
    /// “冰冻”效果：把目标冻住一段时间，并把身体换成冰蓝材质。
    ///
    /// 作用对象由 <see cref="BulletEffects.ApplyShot"/> 决定：
    ///   - 没有范围技能：只冻直击目标；
    ///   - 有范围技能：范围内所有敌人统一冻结时长（不衰减）。
    ///
    /// 具体计时/解冻/换材质逻辑都在 <see cref="FreezeEffect"/> 里，这里只负责接进流水线。
    /// </summary>
    public sealed class FreezeBulletEffect : IBulletEffect
    {
        public void Apply(IHealth target, BulletEffectContext context)
        {
            // 第一层：本局有没有解锁"冰冻"这张卡
            if (!context.Stats.IsUnlocked(BulletEffectId.Freeze))
                return;

            // 第二层：解锁后有多强（数值来自本局快照，0 等于没有）
            if (context.Stats.FreezeDuration <= 0f)
                return;

            FreezeEffect.ApplyTo(target, context);
        }
    }
}