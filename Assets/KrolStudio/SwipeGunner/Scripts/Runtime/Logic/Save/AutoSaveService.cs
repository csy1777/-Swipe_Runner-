using System;
using UnityEngine;
using Zenject;

namespace KrolStudio
{
    /// <summary>
    /// 自动存档：切后台 / 退出游戏时把当前进度写盘。
    ///
    /// 为什么需要它：
    ///   局内状态（技能、数值、商店价格、抽卡记录）现在也要在"退出游戏后保持不变"，
    ///   但这些数据是在战斗过程中变化的，而正常存档点只有 进关 / 通关 / 失败。
    ///   玩家中途直接杀进程会丢掉这一关赚的芯片和刚拿到的卡，所以要监听失焦。
    ///
    /// 用 IInitializable 订阅静态事件，不需要往任何场景里加组件。
    /// </summary>
    public class AutoSaveService : IInitializable, IDisposable
    {
        readonly ISaveLoadService saveLoadService;
        readonly IPersistentProgressService progressService;
        readonly ILogService logService;

        [Inject]
        public AutoSaveService(ISaveLoadService saveLoadService,
                               IPersistentProgressService progressService,
                               ILogService logService)
        {
            this.saveLoadService = saveLoadService;
            this.progressService = progressService;
            this.logService = logService;
        }

        public void Initialize()
        {
            Application.focusChanged += OnFocusChanged;
            Application.quitting += Save;
        }

        public void Dispose()
        {
            Application.focusChanged -= OnFocusChanged;
            Application.quitting -= Save;
        }

        void OnFocusChanged(bool focused)
        {
            // 失焦（切后台、最小化、被系统打断）时存一次
            if (!focused)
                Save();
        }

        void Save()
        {
            if (progressService.Progress == null)
                return;

            // 读档还没完成时不能存：各服务里还是构造时的默认值（钱包 0、关卡 0），
            // 写下去等于把存档清空。踩过这个坑：进游戏时切了一下窗口，金币和芯片被清零。
            if (!progressService.IsLoaded)
                return;

            saveLoadService.SaveProgress(SaveKey.All);
            logService.Log("Auto-saved on focus lost / quit");
        }
    }
}