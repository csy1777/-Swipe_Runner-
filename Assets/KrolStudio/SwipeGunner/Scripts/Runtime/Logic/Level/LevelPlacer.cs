using UnityEngine;
using UnityEngine.Splines;
using Zenject;

namespace KrolStudio
{
    public interface ILevelPlacer
    {
        Level CurrentLevel { get; }
        void LoadLevel();
        SplineContainer GetPathSpline { get; }
    }

    public class LevelPlacer : ILevelPlacer, IProgressSaver, IProgressReader
    {
        readonly LevelList levelList;
        readonly IHudView hudView;
        readonly DefaultPlayerProgress defaultPlayerProgress;

        int currentLevelIndex;
        public int CurrentLevelIndex 
        { 
            get
            {
                return currentLevelIndex;
            }
            private set
            {
                currentLevelIndex = value;
            }
        }

        public Level CurrentLevel { get; private set; }

        public SplineContainer GetPathSpline => CurrentLevel.playerPathSpline;

        [Inject]
        public LevelPlacer(LevelList levelList, IHudView hudView,
                           DefaultPlayerProgress defaultPlayerProgress,
                           ISaveLoadService saveLoadService)
        {
            this.levelList = levelList;
            this.hudView = hudView;
            this.defaultPlayerProgress = defaultPlayerProgress;

            saveLoadService.Register(SaveKey.LevelPlacer, this);
        }

        public void IncrementLevelIndex() => CurrentLevelIndex++;

        /// <summary>失败重置 run：关卡回到初始关（配置里的起始关，默认第 1 关）。</summary>
        public void ResetToFirstLevel()
        {
            CurrentLevelIndex = defaultPlayerProgress != null ? defaultPlayerProgress.currentLevelIndex : 1;
        }

        public void LoadLevel()
        {
            hudView.UpdateLevelIndicator(CurrentLevelIndex);

            RemovePrevious();
            Spawn();
        }

        private void RemovePrevious()
        {
            if (CurrentLevel != null)
            {
                Object.Destroy(CurrentLevel.gameObject);
            }
        }

        private void Spawn()
        {
            CurrentLevel = Object.Instantiate(levelList.GetLevel((CurrentLevelIndex - 1) % levelList.Count));
        }

        public void UpdateProgress(PlayerProgress progress)
        {
            progress.CurrentLevelIndex = CurrentLevelIndex;
        }

        public void LoadProgress(PlayerProgress progress)
        {
            CurrentLevelIndex = progress.CurrentLevelIndex;
        }
    }
}