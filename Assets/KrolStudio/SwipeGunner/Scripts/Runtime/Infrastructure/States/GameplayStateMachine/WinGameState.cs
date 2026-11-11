using Cysharp.Threading.Tasks;
using Zenject;

namespace KrolStudio
{
    public class WinGameState : IState
    {
        readonly IWindowService windowService;
        readonly ILevelRewardService levelRewardService;
        readonly IFreeDrawService freeDrawService;
        readonly IPersistentProgressService progressService;

        [Inject]
        public WinGameState(IWindowService windowService,
                            ILevelRewardService levelRewardService,
                            IFreeDrawService freeDrawService,
                            IPersistentProgressService progressService)
        {
            this.windowService = windowService;
            this.levelRewardService = levelRewardService;
            this.freeDrawService = freeDrawService;
            this.progressService = progressService;
        }

        public UniTask Enter()
        {
            // ==== [免费抽卡] 通关 = 离开这一关 ====
            // 没领的奖励直接作废：奖励关只发一次，不领就错过。
            // 必须在 IncrementLevelIndex 之前处理（那时 CurrentLevelIndex 还是刚打完的这一关）。
            // ==== [免费抽卡] end ====
            if (progressService.Progress != null)
                freeDrawService.ExpireLevel(progressService.Progress.CurrentLevelIndex);

            // ==== [关卡结算] ====
            // 先结算奖励（用"刚打完的这一关"的编号），再打开结算界面。
            // 关卡推进由 CompleteWindow.OnEnable → IncrementLevelIndex 负责，两者分开，
            // 避免"先 +1 再算奖励"导致奖励关判定错位。
            // ==== [关卡结算] end ====
            levelRewardService.AwardLevelClear();

            windowService.Open(WindowType.CompleteScreen);
            return default;
        }

        public UniTask Exit()
        {
            return default;
        }
    }
}