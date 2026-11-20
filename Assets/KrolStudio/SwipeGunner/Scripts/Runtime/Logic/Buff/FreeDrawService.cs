using System.Collections.Generic;
using Zenject;

namespace KrolStudio
{
    /// <summary>本关能抽什么。</summary>
    public enum FreeDrawKind
    {
        None = 0,
        Effect = 1,
        Numeric = 2,
    }

    /// <summary>
    /// 免费抽卡：每 3 / 5 / 15 关的奖励。
    ///
    /// 规则（判断顺序不能错）：
    ///   15 的倍数      → 效果卡 + 数值卡各抽一次（两轮）
    ///   5 的倍数       → 效果卡一次
    ///   3 的倍数       → 数值卡一次
    ///   其他           → 没有
    ///
    /// **每个奖励关的奖励只发一次**：
    ///   - 领了 → 记入 claimed；
    ///   - 没领就离开这一关（通关或失败）→ 记入 expired，重打这一关也不会再出现。
    /// 所以失败重来不会白嫖到第二次，不领就是错过。
    ///
    /// 住 ProjectContext：一局跨多关，领取/过期记录要保留。
    /// 抽到重复的效果卡照样折算芯片（由 IBuffCardService.GrantDuplicateChips 处理）。
    /// </summary>
    public interface IFreeDrawService
    {
        /// <summary>这一关按规则应该给什么（不管领没领过）。</summary>
        List<FreeDrawKind> GetKindsForLevel(int level);

        /// <summary>这一关还没领、也还没过期的奖励（顺序固定：先效果卡后数值卡）。</summary>
        List<FreeDrawKind> GetPendingKinds(int level);

        /// <summary>
        /// 抽 3 张候选，只来自该类的卡池（效果卡池 / 数值卡池）。
        /// 同一关同一种奖励的候选会**缓存**：关掉面板再打开看到的是同一批，避免无限重抽。
        /// </summary>
        List<BuffCardDef> DrawOptions(int level, FreeDrawKind kind);

        /// <summary>领走其中一张：免费生效 + 标记这一关的该类奖励已领。</summary>
        void Claim(int level, FreeDrawKind kind, BuffCardDef card);

        /// <summary>
        /// 离开这一关时调用（通关或失败）：把还没领的奖励标记成"错过"，以后不会再出现。
        /// </summary>
        void ExpireLevel(int level);

        /// <summary>失败重置 run 时调用：清空所有领取/过期记录（新一局从第 1 关重来）。</summary>
        void Reset();

        /// <summary>这一关是不是已经错过了奖励（UI 用来区分"已领取"和"已错过"）。</summary>
        bool HasExpired(int level);
    }

    public class FreeDrawService : IFreeDrawService, IProgressSaver, IProgressReader
    {
        const int OptionsPerDraw = 3;

        /// <summary>数值抽卡时混入 debuff 的概率（最多 1 张）。</summary>
        const float DebuffChance = 0.35f;

        readonly BuffCardDatabase database;
        readonly IBuffCardService buffCardService;
        readonly ILogService logService;

        /// <summary>已领取的记录，key = "{level}:{kind}"。</summary>
        readonly HashSet<string> claimed = new HashSet<string>();

        /// <summary>没领就离开这一关、已经作废的记录，key = "{level}:{kind}"。</summary>
        readonly HashSet<string> expired = new HashSet<string>();

        /// <summary>
        /// 已抽出来但还没领走的候选，key = "{level}:{kind}"。
        /// 缓存的目的：关掉面板再打开必须看到同一批卡，否则可以无限重抽刷想要的。
        /// </summary>
        readonly Dictionary<string, List<BuffCardDef>> optionsCache = new Dictionary<string, List<BuffCardDef>>();

        [Inject]
        public FreeDrawService(BuffCardDatabase database, IBuffCardService buffCardService,
                               ILogService logService, ISaveLoadService saveLoadService)
        {
            this.database = database;
            this.buffCardService = buffCardService;
            this.logService = logService;

            // 领取/过期记录要跨"退出游戏"保留（失败重置时才清空）
            saveLoadService.Register(SaveKey.FreeDrawState, this);
        }

        // ==================== 存档 ====================

        public void UpdateProgress(PlayerProgress progress)
        {
            progress.FreeDrawClaimed = new List<string>(claimed);
            progress.FreeDrawExpired = new List<string>(expired);
        }

        public void LoadProgress(PlayerProgress progress)
        {
            if (progress == null)
                return;

            claimed.Clear();
            expired.Clear();

            if (progress.FreeDrawClaimed != null)
            {
                for (int i = 0; i < progress.FreeDrawClaimed.Count; i++)
                    claimed.Add(progress.FreeDrawClaimed[i]);
            }

            if (progress.FreeDrawExpired != null)
            {
                for (int i = 0; i < progress.FreeDrawExpired.Count; i++)
                    expired.Add(progress.FreeDrawExpired[i]);
            }

            // 退出重进时，之前看过但没领的候选作废（重新抽一批），
            // 但 claimed 记录保证已领的不会重复给。
            optionsCache.Clear();
        }

        public List<FreeDrawKind> GetKindsForLevel(int level)
        {
            List<FreeDrawKind> kinds = new List<FreeDrawKind>(2);

            if (level <= 0)
                return kinds;

            // 顺序很重要：15 的倍数同时满足 5 和 3
            if (level % 15 == 0)
            {
                kinds.Add(FreeDrawKind.Effect);
                kinds.Add(FreeDrawKind.Numeric);
                return kinds;
            }

            if (level % 5 == 0)
            {
                kinds.Add(FreeDrawKind.Effect);
                return kinds;
            }

            if (level % 3 == 0)
            {
                kinds.Add(FreeDrawKind.Numeric);
                return kinds;
            }

            return kinds;
        }

        public List<FreeDrawKind> GetPendingKinds(int level)
        {
            List<FreeDrawKind> result = new List<FreeDrawKind>(2);
            List<FreeDrawKind> all = GetKindsForLevel(level);

            for (int i = 0; i < all.Count; i++)
            {
                if (!IsConsumed(level, all[i]))
                    result.Add(all[i]);
            }

            return result;
        }

        public List<BuffCardDef> DrawOptions(int level, FreeDrawKind kind)
        {
            if (kind == FreeDrawKind.None)
                return new List<BuffCardDef>();

            string cacheKey = Key(level, kind);

            // 已经抽过但没领：返回同一批，避免关掉面板重开无限重抽
            if (optionsCache.TryGetValue(cacheKey, out List<BuffCardDef> cached))
                return cached;

            List<BuffCardDef> result;

            if (kind == FreeDrawKind.Effect)
            {
                result = TakeRandom(database.GetEffectCards(), OptionsPerDraw);
            }
            else
            {
                result = TakeRandom(database.GetNumericCards(), OptionsPerDraw);

                // 和商店一致：debuff 最多混 1 张，低概率
                List<BuffCardDef> debuffs = database.GetDebuffCards();
                if (debuffs.Count > 0 && result.Count > 0 && UnityEngine.Random.value < DebuffChance)
                    result[UnityEngine.Random.Range(0, result.Count)] = debuffs[UnityEngine.Random.Range(0, debuffs.Count)];
            }

            optionsCache[cacheKey] = result;
            return result;
        }

        public void Claim(int level, FreeDrawKind kind, BuffCardDef card)
        {
            if (card == null || kind == FreeDrawKind.None)
                return;

            // 只有确实还欠着、还没过期的奖励才能领
            if (!GetPendingKinds(level).Contains(kind))
                return;

            // 生效：效果卡解锁技能；已经拥有的折算芯片；数值卡直接加算
            if (buffCardService.IsOwned(card))
                buffCardService.GrantDuplicateChips(card);
            else
                buffCardService.Apply(card);

            claimed.Add(Key(level, kind));
            optionsCache.Remove(Key(level, kind));

            logService.Log($"Free draw claimed: level {level} / {kind} / [{card.id}]");
        }

        public void Reset()
        {
            claimed.Clear();
            expired.Clear();
            optionsCache.Clear();
        }

        public void ExpireLevel(int level)
        {
            List<FreeDrawKind> all = GetKindsForLevel(level);

            for (int i = 0; i < all.Count; i++)
            {
                string key = Key(level, all[i]);

                if (claimed.Contains(key))
                    continue;

                expired.Add(key);
                optionsCache.Remove(key);

                logService.Log($"Free draw expired: level {level} / {all[i]} (not claimed)");
            }
        }

        public bool HasExpired(int level)
        {
            List<FreeDrawKind> all = GetKindsForLevel(level);

            for (int i = 0; i < all.Count; i++)
            {
                if (expired.Contains(Key(level, all[i])))
                    return true;
            }

            return false;
        }

        bool IsConsumed(int level, FreeDrawKind kind)
        {
            string key = Key(level, kind);
            return claimed.Contains(key) || expired.Contains(key);
        }

        static string Key(int level, FreeDrawKind kind)
        {
            return level + ":" + kind;
        }

        static List<BuffCardDef> TakeRandom(List<BuffCardDef> pool, int count)
        {
            List<BuffCardDef> copy = new List<BuffCardDef>(pool);
            List<BuffCardDef> result = new List<BuffCardDef>(count);

            for (int i = 0; i < count && copy.Count > 0; i++)
            {
                int index = UnityEngine.Random.Range(0, copy.Count);
                result.Add(copy[index]);
                copy.RemoveAt(index);
            }

            return result;
        }
    }
}