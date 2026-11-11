using Cysharp.Threading.Tasks;
using Zenject;

namespace KrolStudio
{
    public class LoseGameState : IState
    {
        readonly IWindowService windowService;
        readonly IFreeDrawService freeDrawService;
        readonly IRunEconomyService runEconomyService;
        readonly IPersistentProgressService progressService;

        [Inject]
        public LoseGameState(IWindowService windowService,
                             IFreeDrawService freeDrawService,
                             IRunEconomyService runEconomyService,
                             IPersistentProgressService progressService)
        {
            this.windowService = windowService;
            this.freeDrawService = freeDrawService;
            this.runEconomyService = runEconomyService;
            this.progressService = progressService;
        }

        public UniTask Enter()
        {
            // ==== [失败 = 这一关白打] ====
            // 1) 本关赚到的芯片全部作废（回到进关时的余额）：
            //    击杀掉的不算、通关奖励本来就没有。买卡的消费不退，卡也保留。
            // 2) 本关没领的免费抽卡奖励作废（重打不能重领）。
            // 3) 已经拿到的卡（技能 + 数值）、商店涨价计数、关卡进度、零件等级全部保留。
            //
            // 顺序：必须先回滚芯片，再开失败界面 —— FailWindow.OnEnable 会存档。
            // ==== [失败 = 这一关白打] end ====
            runEconomyService.RollbackLevelChips();

            if (progressService.Progress != null)
                freeDrawService.ExpireLevel(progressService.Progress.CurrentLevelIndex);

            windowService.Open(WindowType.FailScreen);
            return default;
        }

        public UniTask Exit()
        {
            return default;
        }
    }
}