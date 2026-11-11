using Zenject;

namespace KrolStudio
{
    public class GameInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
            BindGameStateMachine();
            BindStatesFactory();
            BindServices();
            BindVibration();
            BindAdsManager();
        }

        private void BindAdsManager()
        {
            Container.BindInterfacesAndSelfTo<AdsManager>().AsSingle();
        }

        void BindVibration()
        {
            Container.Bind<Vibration>().AsSingle();
        }

        void BindGameStateMachine()
        {
            Container.Bind<GameStateMachine>().AsSingle();
            Container.Bind<BootstrapState>().AsSingle();
            Container.Bind<LoadProgressState>().AsSingle();
        }

        void BindStatesFactory()
        {
            Container.BindInterfacesTo<StatesFactory>().AsSingle();
        }

        void BindServices()
        {
            Container.BindInterfacesAndSelfTo<LoadingCurtainProvider>().AsSingle();

            Container.BindInterfacesTo<SceneLoader>().AsSingle();
            Container.BindInterfacesTo<LogService>().AsSingle();

            Container.BindInterfacesTo<PersistentProgressService>().AsSingle();
            Container.BindInterfacesTo<SaveLoadService>().AsSingle();

            Container.BindInterfacesTo<WalletService>().AsSingle();

            // 本局子弹数值（局内 buff）。
            // 必须放 ProjectContext：每关都会重载场景，局内 buff 要跨关保留；
            // 失败时由 LoseGameState 调 Reset 清空。
            Container.BindInterfacesAndSelfTo<RunBuffService>().AsSingle();

            // 卡牌的"应用层"：判断是否已拥有、应用效果、重复卡折算芯片。
            // 商店和免费抽卡共用，所以单独一个服务。
            Container.BindInterfacesAndSelfTo<BuffCardService>().AsSingle();

            // 商店：抽卡 / 报价 / 结算。
            // 也在 ProjectContext：一局跨多关，"价格涨了多少"要保留；
            // 失败时由 LoseGameState 调 ResetPrices 归零。
            Container.BindInterfacesAndSelfTo<ShopService>().AsSingle();

            // 免费抽卡（每 3/5/15 关的奖励）。同样在 ProjectContext：
            // "哪一关已经领过"要在一局内跨关保留，失败时由 LoseGameState 清空。
            Container.BindInterfacesAndSelfTo<FreeDrawService>().AsSingle();

            // 一关的芯片结算：失败时回滚本关赚到的芯片。
            Container.BindInterfacesAndSelfTo<RunEconomyService>().AsSingle();
        }
    }
}