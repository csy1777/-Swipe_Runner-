using Zenject;

namespace KrolStudio
{
    /// <summary>
    /// 一关的芯片结算：进关记一次余额，失败时回滚。
    ///
    /// 规则：**失败这一关不产生任何芯片**——不管是击杀掉的还是通关奖励。
    /// 但失败前已经花掉的芯片不退（买卡是买卡，卡也保留），所以回滚的是"进关时那一刻的余额"。
    ///
    /// 住 ProjectContext：一局跨多关，快照要保留到这一关结束。
    /// </summary>
    public interface IRunEconomyService
    {
        /// <summary>记录"这一关开始时的芯片余额"。应在离开 LaunchScreen、真正开始打之前调用。</summary>
        void SnapshotLevelStart();

        /// <summary>失败时调用：把芯片恢复到进关时的余额（本关赚的全部作废）。</summary>
        void RollbackLevelChips();
    }

    public class RunEconomyService : IRunEconomyService
    {
        readonly IWalletService walletService;
        readonly ILogService logService;

        /// <summary>进关时的芯片余额。-1 表示还没有快照。</summary>
        long chipsAtLevelStart = -1;

        [Inject]
        public RunEconomyService(IWalletService walletService, ILogService logService)
        {
            this.walletService = walletService;
            this.logService = logService;
        }

        public void SnapshotLevelStart()
        {
            chipsAtLevelStart = walletService.GetAmount(CurrencyType.Chips);
        }

        public void RollbackLevelChips()
        {
            if (chipsAtLevelStart < 0)
                return;

            long current = walletService.GetAmount(CurrencyType.Chips);

            if (current <= chipsAtLevelStart)
                return;

            walletService.SetAmount(CurrencyType.Chips, chipsAtLevelStart, this);
            logService.Log($"Level failed: chips rolled back {current} -> {chipsAtLevelStart} (-{current - chipsAtLevelStart})");
        }
    }
}