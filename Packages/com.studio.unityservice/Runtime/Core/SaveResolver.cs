namespace UnityService
{
    public static class SaveResolver
    {
        /// <summary>Higher progress wins; tie → newer updatedAt; full tie → local. Null-safe.</summary>
        public static CloudSaveData PickWinner(CloudSaveData local, CloudSaveData cloud)
        {
            if (local == null) return cloud;
            if (cloud == null) return local;
            if (cloud.progress != local.progress) return cloud.progress > local.progress ? cloud : local;
            return cloud.updatedAtUnixMs > local.updatedAtUnixMs ? cloud : local;
        }
    }
}
