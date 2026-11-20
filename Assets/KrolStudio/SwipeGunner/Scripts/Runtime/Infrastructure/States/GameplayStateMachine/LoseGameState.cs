using Cysharp.Threading.Tasks;
using Zenject;

namespace KrolStudio
{
    public class LoseGameState : IState
    {
        readonly IWindowService windowService;
        readonly LevelPlacer levelPlacer;
        readonly IWalletService walletService;
        readonly IRunBuffService runBuffService;
        readonly IShopService shopService;
        readonly IFreeDrawService freeDrawService;
        readonly ISaveLoadService saveLoadService;

        [Inject]
        public LoseGameState(IWindowService windowService,
                             LevelPlacer levelPlacer,
                             IWalletService walletService,
                             IRunBuffService runBuffService,
                             IShopService shopService,
                             IFreeDrawService freeDrawService,
                             ISaveLoadService saveLoadService)
        {
            this.windowService = windowService;
            this.levelPlacer = levelPlacer;
            this.walletService = walletService;
            this.runBuffService = runBuffService;
            this.shopService = shopService;
            this.freeDrawService = freeDrawService;
            this.saveLoadService = saveLoadService;
        }

        public UniTask Enter()
        {
            // ==== [失败 = 这一局 run 结束] ====
            // 方案 B：
            //   清掉 run 层 —— 关卡回第 1 关、芯片归零、技能与数值清空、商店价格、抽卡记录；
            //   保留永久层 —— 金币、零件等级、合并板、射击模式、设置、教程标记。
            // 这些数据都会进存档，所以重置后必须立刻落盘（失败界面还会再存一次）。
            // ==== [失败 = 这一局 run 结束] end ====
            levelPlacer.ResetToFirstLevel();
            walletService.SetAmount(CurrencyType.Chips, 0, this);

            // 失败重置不受调试开关影响：真正的纯子弹开局
            runBuffService.ResetForNewRun();
            shopService.ResetPrices();
            freeDrawService.Reset();

            saveLoadService.SaveProgress(SaveKey.All);

            windowService.Open(WindowType.FailScreen);
            return default;
        }

        public UniTask Exit()
        {
            return default;
        }
    }
}