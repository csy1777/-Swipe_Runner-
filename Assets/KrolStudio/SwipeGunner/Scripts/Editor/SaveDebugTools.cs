#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace KrolStudio.EditorTools
{
    /// <summary>
    /// 调试用的存档工具。
    ///
    /// 为什么需要：局内状态（技能/数值/商店价格/抽卡记录）现在也进存档了，
    /// 调试时经常需要"从零开始"——否则 `debugUnlockAllEffects` 解锁的技能
    /// 会随存档一起留下，改 SO 也回不去。
    /// </summary>
    public static class SaveDebugTools
    {
        /// <summary>必须和 SaveLoadService.ProgressKey 保持一致。</summary>
        const string ProgressKey = "Progress";

        [MenuItem("Tools/Save/Clear Save")]
        public static void ClearSave()
        {
            // 运行中清档会被 AutoSaveService 立刻覆盖（失焦/退出都会写盘），没有意义
            if (Application.isPlaying)
            {
                EditorUtility.DisplayDialog(
                    "请先退出 Play 模式",
                    "运行中清档会马上被自动存档覆盖，请先退出 Play 模式再清。",
                    "好");
                return;
            }

            bool confirmed = EditorUtility.DisplayDialog(
                "清除存档",
                "会删除 PlayerPrefs 里的 \"" + ProgressKey + "\"。\n\n" +
                "关卡进度、金币、芯片、零件等级、局内卡牌与技能数值都会重置。",
                "清除",
                "取消");

            if (!confirmed)
                return;

            bool existed = PlayerPrefs.HasKey(ProgressKey);
            PlayerPrefs.DeleteKey(ProgressKey);
            PlayerPrefs.Save();

            Debug.Log(existed
                ? "[SaveDebugTools] 存档已清除，下次进入游戏会创建新存档。"
                : "[SaveDebugTools] 本来就没有存档。");
        }
    }

    /// <summary>
    /// 退出 Play 模式前存一次档。
    ///
    /// 为什么需要：正常存档点只有 进关前 / 通关 / 失败 / 失焦。
    /// 在编辑器里直接点 Stop 不会触发 Application.quitting，也不一定触发 focusChanged，
    /// 于是"这一关赚的芯片和金币"会丢掉，下次进游戏看到的是旧数据（很容易误以为被清零了）。
    /// 这个只在编辑器里生效，不影响打包。
    /// </summary>
    [InitializeOnLoad]
    public static class SaveOnExitPlayMode
    {
        static SaveOnExitPlayMode()
        {
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state != UnityEditor.PlayModeStateChange.ExitingPlayMode)
                return;

            try
            {
                var projectContext = Zenject.ProjectContext.Instance;
                if (projectContext == null || projectContext.Container == null)
                    return;

                var progressService = projectContext.Container.TryResolve<IPersistentProgressService>();
                var saveLoadService = projectContext.Container.TryResolve<ISaveLoadService>();

                if (progressService == null || saveLoadService == null || progressService.Progress == null)
                    return;

                // 读档还没完成时不能存（各服务还是默认值，会把存档写空）
                if (!progressService.IsLoaded)
                    return;

                saveLoadService.SaveProgress(SaveKey.All);
                Debug.Log("[SaveDebugTools] 退出 Play 前已保存存档。");
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("[SaveDebugTools] 退出 Play 前保存失败：" + e.Message);
            }
        }
    }
}
#endif