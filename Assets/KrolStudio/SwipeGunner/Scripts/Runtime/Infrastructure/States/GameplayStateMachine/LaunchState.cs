using Cysharp.Threading.Tasks;
using Zenject;

namespace KrolStudio
{
    public class LaunchState : IState
    {
        readonly IWindowService windowService;
        readonly ILogService logService;
        readonly GameplayStateMachine gameplayStateMachine;
        readonly CameraSwitcher cameraSwitcher;
        readonly IHudView hudView;
        readonly IRocketHud rocketHud;
        readonly IOverHeatHudView overHeatHud;
        readonly ISaveLoadService saveLoadService;
        readonly IPlayerContext playerContext;
        readonly IShopService shopService;

        [Inject]
        public LaunchState(GameplayStateMachine gameplayStateMachine,
                           ILogService logService,
                           IWindowService windowService,
                           CameraSwitcher cameraSwitcher,
                           IHudView hudView,
                           IRocketHud rocketHud,
                           IOverHeatHudView overHeatHud,
                           ISaveLoadService saveLoadService,
                           IPlayerContext playerContext,
                           IShopService shopService)
        {
            this.gameplayStateMachine = gameplayStateMachine;
            this.logService = logService;
            this.windowService = windowService;
            this.cameraSwitcher = cameraSwitcher;
            this.hudView = hudView;
            this.rocketHud = rocketHud;
            this.overHeatHud = overHeatHud;
            this.saveLoadService = saveLoadService;
            this.playerContext = playerContext;
            this.shopService = shopService;
        }

        public UniTask Enter()
        {
            logService.Log($"Entered {nameof(LaunchState)}");

            // 每关刷新一次商店货架：同一关内反复开关商店不会重刷，避免白嫖重抽。
            // 权重在 BuffCardDef.weight 里配（数值卡为主，效果卡只是偶尔出现）。
            shopService.RefreshStock();

            hudView.DisplayMeterProgress(false);
            rocketHud.DisplayRocketLauncher(false);
            overHeatHud.DisplayOverHeat(false);
            

            cameraSwitcher.SwitchToStart();

            windowService.Open(WindowType.LaunchScreen);

            return default;
        }

        public UniTask Exit()
        {
            // 离开 LaunchScreen 进入战斗前存一次：
            // 商店买到的卡、抽卡领到的卡都已经生效，退出游戏要能保留。
            saveLoadService.SaveProgress(SaveKey.All);

            return default;
        }
    }
}