using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Zenject;

namespace KrolStudio
{
    /// <summary>
    /// 免费抽卡面板（LaunchScreen 内，和商店面板并列）。
    ///
    /// 规则：
    ///   - 每关进入 LaunchScreen 时，按 level % 15 / %5 / %3 决定这一关欠哪些抽卡；
    ///   - 面板只显示 3 个卡槽，一次抽一种（15 关的两轮会自动接上）；
    ///   - 本关没有奖励 → 显示"本关没有免费抽卡"；已经领过 → "本关奖励已领取"。
    ///
    /// 卡池严格隔离：效果卡抽卡只从效果卡池出，数值卡抽卡只从数值卡池出（debuff 有 35% 概率混 1 张）。
    /// </summary>
    public class DrawPanel : MonoBehaviour
    {
        [SerializeField] BuffCardView[] cardViews;

        [SerializeField] Button closeButton;

        [SerializeField] TextMeshProUGUI title;

        [Tooltip("中间那行说明：本关没有免费抽卡 / 本关奖励已领取 / 选择一张")]
        [SerializeField] TextMeshProUGUI message;

        IFreeDrawService freeDrawService;
        IPersistentProgressService progressService;

        readonly List<FreeDrawKind> pending = new List<FreeDrawKind>();
        FreeDrawKind currentKind = FreeDrawKind.None;

        [Inject]
        void Construct(IFreeDrawService freeDrawService, IPersistentProgressService progressService)
        {
            this.freeDrawService = freeDrawService;
            this.progressService = progressService;
        }

        void Awake()
        {
            if (closeButton != null)
                closeButton.onClick.AddListener(Close);
        }

        public void Open()
        {
            gameObject.SetActive(true);
            Refresh();
        }

        public void Close()
        {
            gameObject.SetActive(false);
        }

        void Refresh()
        {
            int level = CurrentLevel();

            pending.Clear();
            pending.AddRange(freeDrawService.GetPendingKinds(level));

            // 没有待领的奖励：只显示说明文字，卡槽全部隐藏
            if (pending.Count == 0)
            {
                ShowEmpty(level);
                return;
            }

            currentKind = pending[0];
            List<BuffCardDef> cards = freeDrawService.DrawOptions(level, currentKind);

            if (title != null)
            {
                string kindName = currentKind == FreeDrawKind.Effect ? "免费效果卡" : "免费数值卡";

                // 一关有多轮奖励时（例如 15 关：效果卡 + 数值卡）标明进度，比如「免费效果卡 1/2」
                int totalRounds = freeDrawService.GetKindsForLevel(level).Count;
                if (totalRounds > 1)
                {
                    int round = totalRounds - pending.Count + 1;
                    title.text = kindName + " " + round + "/" + totalRounds;
                }
                else
                {
                    title.text = kindName;
                }
            }

            // 进度已经在标题里（1/2），这里只说动作
            if (message != null)
                message.text = "选择一张";

            for (int i = 0; i < cardViews.Length; i++)
            {
                if (cardViews[i] == null)
                    continue;

                bool hasCard = i < cards.Count;
                cardViews[i].gameObject.SetActive(hasCard);

                if (hasCard)
                    cardViews[i].Bind(cards[i], "免费", "选择", true, OnCardPicked);
            }
        }

        void ShowEmpty(int level)
        {
            currentKind = FreeDrawKind.None;

            for (int i = 0; i < cardViews.Length; i++)
            {
                if (cardViews[i] != null)
                    cardViews[i].gameObject.SetActive(false);
            }

            bool hasRule = freeDrawService.GetKindsForLevel(level).Count > 0;

            if (title != null)
                title.text = "免费抽卡";

            if (message != null)
            {
                if (!hasRule)
                    message.text = "本关没有免费抽卡";
                else if (freeDrawService.HasExpired(level))
                    message.text = "本关奖励已错过";
                else
                    message.text = "本关奖励已领取";
            }
        }

        void OnCardPicked(BuffCardDef card)
        {
            // Claim 内部会应用这张卡（已拥有则折算芯片）并标记这关已领
            freeDrawService.Claim(CurrentLevel(), currentKind, card);

            // 15 关是两轮：领完效果卡会自动刷新出数值卡的三选一
            Refresh();
        }

        int CurrentLevel()
        {
            return progressService.Progress != null ? progressService.Progress.CurrentLevelIndex : 0;
        }
    }
}