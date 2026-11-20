namespace KrolStudio
{
    public interface IPersistentProgressService
    {
        PlayerProgress Progress { get; set; }

        /// <summary>
        /// 是否已经完成"存档读入 + 所有 IProgressReader 回灌"。
        /// 在这个标记为 true 之前，各服务里的数据还是构造时的默认值（钱包全 0 等），
        /// 这时候不能存档，否则会把默认值写回存档。
        /// </summary>
        bool IsLoaded { get; }

        void MarkLoaded();

        /// <summary>进度即将被替换/重新读取时调用，防止读档期间被存档。</summary>
        void MarkUnloaded();
    }
}