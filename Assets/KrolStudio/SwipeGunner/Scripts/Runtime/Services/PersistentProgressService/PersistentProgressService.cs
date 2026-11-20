namespace KrolStudio
{
    public class PersistentProgressService : IPersistentProgressService
    {
        public PlayerProgress Progress { get; set; }

        public bool IsLoaded { get; private set; }

        public void MarkLoaded()
        {
            IsLoaded = true;
        }

        public void MarkUnloaded()
        {
            IsLoaded = false;
        }
    }
}