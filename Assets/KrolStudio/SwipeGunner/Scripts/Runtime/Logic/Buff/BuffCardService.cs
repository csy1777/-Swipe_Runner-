using Zenject;

namespace KrolStudio
{
    /// <summary>
    /// 卡牌的"应用层"：判断这张卡有没有、把它的效果落到本局数值上、重复卡折算芯片。
    ///
    /// 商店（买）和免费抽卡（送）都只是"怎么拿到这张卡"，
    /// 拿到之后要做什么是完全一样的，所以抽出来共用，避免两边各写一份 Apply。
    /// </summary>
    public interface IBuffCardService
    {
        /// <summary>这张效果卡是不是已经拥有了。数值卡永远返回 false（数值可叠加）。</summary>
        bool IsOwned(BuffCardDef card);

        /// <summary>把卡的效果应用到本局：效果卡解锁技能，数值/debuff 卡加算数值。</summary>
        void Apply(BuffCardDef card);

        /// <summary>重复的效果卡折算成芯片（只有免费抽卡会走到这里）。</summary>
        void GrantDuplicateChips(BuffCardDef card);
    }

    public class BuffCardService : IBuffCardService
    {
        readonly IRunBuffService runBuffService;
        readonly IWalletService walletService;
        readonly ILogService logService;

        [Inject]
        public BuffCardService(IRunBuffService runBuffService,
                               IWalletService walletService,
                               ILogService logService)
        {
            this.runBuffService = runBuffService;
            this.walletService = walletService;
            this.logService = logService;
        }

        public bool IsOwned(BuffCardDef card)
        {
            return card != null
                && card.kind == BuffCardKind.Effect
                && runBuffService.IsUnlocked(card.effectId);
        }

        public void Apply(BuffCardDef card)
        {
            if (card == null)
                return;

            if (card.kind == BuffCardKind.Effect)
            {
                runBuffService.Unlock(card.effectId);
                return;
            }

            // 数值卡和 debuff 卡走同一条路：每一条 modifier 都是加算，数值为负就是代价
            for (int i = 0; i < card.modifiers.Count; i++)
            {
                BuffStatModifier modifier = card.modifiers[i];

                if (modifier == null || modifier.stat == BuffStatKey.None)
                    continue;

                runBuffService.ApplyStat(modifier.stat, modifier.amount);
            }
        }

        public void GrantDuplicateChips(BuffCardDef card)
        {
            if (card == null || card.duplicateChips <= 0)
                return;

            walletService.AddAmount(CurrencyType.Chips, card.duplicateChips);
            logService.Log($"Duplicate [{card.id}] -> +{card.duplicateChips} chips");
        }
    }
}