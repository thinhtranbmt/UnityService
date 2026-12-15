using System;
using System.Collections.Generic;

namespace UnityService.Tests
{
    public class FakeCloud : ICloudProvider, ICloudChangeSource
    {
        public Action<bool, CloudSaveData> PendingFetch;
        public readonly List<CloudSaveData> Uploads = new List<CloudSaveData>();
        public bool RejectUploads;
        public event Action OnCloudChanged;
        public void RaiseChanged() => OnCloudChanged?.Invoke();
        public void Fetch(Action<bool, CloudSaveData> onDone) => PendingFetch = onDone;
        public void Upload(CloudSaveData data, Action<bool> onDone) { if (RejectUploads) { onDone(false); return; } Uploads.Add(data); onDone(true); }
        public void CompleteFetch(bool ok, CloudSaveData d) { var f = PendingFetch; PendingFetch = null; f(ok, d); }
    }

    public class ManualScheduler : IScheduler
    {
        public readonly List<Action> Pending = new List<Action>();
        public void After(float seconds, Action action) => Pending.Add(action);
        public void FireAll() { var p = Pending.ToArray(); Pending.Clear(); foreach (var a in p) a(); }
    }

    public class MemoryStore : ILocalSaveStore
    {
        public CloudSaveData Data;
        public int Writes;
        public CloudSaveData Read() => Data;
        public void Write(CloudSaveData d) { Data = d; Writes++; }
    }

    public static class Saves
    {
        public static CloudSaveData Make(string json, long progress, long at = 0) =>
            new CloudSaveData { json = json, progress = progress, updatedAtUnixMs = at };
    }
}
