using System.Collections.Generic;

namespace KrolStudio
{
    public class PlayerProgress
    {
        // ==================== 永久层（失败也保留） ====================
        public int CurrentLevelIndex = 1;
        public WalletsData WalletsData;
        public BoardData BoardData;
        public PlayerData PlayerData;
        public int IncomeLevel = 1;
        public int AddPartlevel = 1;

        public FireMode SelectedFireMode = FireMode.Single;
        // Settings
        public bool Vibrate;
        public float MusicVolume;
        public float SfxVolume;

        public bool IsTutorialShown = false;

        public bool IsForcedAdEnabled = true;

        // ==================== 局内层（run，失败时清零） ====================
        // 退出游戏要保留，失败要清空 —— 所以必须进存档。

        /// <summary>是否写过局内状态。老存档没有这些字段时用它区分"默认值"和"真的没卡"。</summary>
        public bool HasRunState;

        /// <summary>技能解锁位 + 技能数值（RunBuffService 的快照）。</summary>
        public BulletStats RunStats;

        /// <summary>商店涨价计数（数值卡 / 效果卡分开算）。</summary>
        public int ShopNumericPurchases;
        public int ShopEffectPurchases;

        /// <summary>本局已经花芯片重抽过几次（重抽价格递增，失败重开一局时归零）。</summary>
        public int ShopRerolls;

        /// <summary>免费抽卡：已领取 / 已错过 的 key（格式 "{level}:{kind}"）。</summary>
        public List<string> FreeDrawClaimed = new List<string>();
        public List<string> FreeDrawExpired = new List<string>();
    }
}