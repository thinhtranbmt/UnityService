using System;
using UnityEngine;

namespace UnityService
{
    /// <summary>
    /// Offline-first save: always written locally, mirrored to the cloud (GPGS / iCloud) when possible.
    /// Rules that protect progress:
    /// - Local data is never replaced by a cloud copy with lower progress.
    /// - Nothing is uploaded until a fetch has succeeded in this session (the cloud may hold a further save,
    ///   e.g. on a fresh install), and again after an upload was rejected.
    /// - Every comparison uses the latest local data, not a snapshot taken when Load started.
    /// </summary>
    public sealed class CloudSave
    {
        readonly ILocalSaveStore _local;
        readonly ICloudProvider _cloud;
        readonly IScheduler _scheduler;
        readonly Func<long> _nowMs;
        readonly float _timeoutSeconds;
        readonly bool _askOnConflict;
        CloudSaveData _pending;
        bool _cloudKnown;   // a fetch succeeded and no upload has been rejected since
        bool _fetching;

        /// <summary>Cloud copy arrived after Load returned and is further ahead. Reload the game, then call AcceptNewerCloudSave().</summary>
        public event Action<string> OnNewerCloudSave;

        /// <summary>Only used when askOnCloudConflict is on: (local, cloud, chooseCloud).</summary>
        public Action<CloudSaveData, CloudSaveData, Action<bool>> ConflictResolver;

        public bool HasPendingNewerCloud => _pending != null;

        public CloudSave(ILocalSaveStore local, ICloudProvider cloud, IScheduler scheduler, Func<long> nowMs, float timeoutSeconds, bool askOnConflict)
        {
            _local = local; _cloud = cloud; _scheduler = scheduler; _nowMs = nowMs;
            _timeoutSeconds = timeoutSeconds; _askOnConflict = askOnConflict;
            if (cloud is ICloudChangeSource changes)
                changes.OnCloudChanged += () => MainThread.Post(StartSync);
        }

        public void Load(Action<string> onLoaded)
        {
            if (_cloud == null) { onLoaded?.Invoke(SafeRead()?.json); return; }

            bool answered = false, resolverOpen = false;
            void Answer(string json)
            {
                if (answered) return;
                answered = true;
                onLoaded?.Invoke(json);
            }

            _scheduler?.After(_timeoutSeconds, () => { if (!resolverOpen) Answer(SafeRead()?.json); });

            Fetch((ok, cloud) =>
            {
                var local = SafeRead();
                if (!ok) { Answer(local?.json); return; }
                if (answered) { ResolveLate(local, cloud); return; }

                bool differ = local != null && cloud != null && (local.json != cloud.json || local.progress != cloud.progress);
                if (_askOnConflict && differ && ConflictResolver != null)
                {
                    resolverOpen = true;
                    ConflictResolver(local, cloud, chooseCloud =>
                    {
                        resolverOpen = false;
                        if (answered) { ResolveLate(SafeRead(), cloud); return; }
                        Apply(chooseCloud ? cloud : local, local, cloud, Answer);
                    });
                    return;
                }
                Apply(SaveResolver.PickWinner(local, cloud), local, cloud, Answer);
            }, onLoaded == null ? (Action)null : () => Answer(SafeRead()?.json));
        }

        void Apply(CloudSaveData winner, CloudSaveData local, CloudSaveData cloud, Action<string> answer)
        {
            if (winner != null && winner == cloud && winner != local) SafeWrite(cloud);
            else if (winner == local && local != null && (cloud == null || local.progress > cloud.progress)) Upload(local);
            answer(winner?.json);
        }

        void ResolveLate(CloudSaveData local, CloudSaveData cloud)
        {
            var winner = SaveResolver.PickWinner(local, cloud);
            if (winner != null && winner == cloud && cloud != local)
            {
                _pending = cloud;
                OnNewerCloudSave?.Invoke(cloud.json);
            }
            else if (local != null && (cloud == null || local.progress > cloud.progress)) Upload(local);
        }

        public void Save(string json, long progress)
        {
            var d = new CloudSaveData { json = json, progress = progress, updatedAtUnixMs = _nowMs() };
            SafeWrite(d);
            if (_cloud == null) return;
            if (_pending != null && _pending.progress >= progress) return; // cloud is ahead and unresolved: don't overwrite it
            if (!_cloudKnown) { StartSync(); return; }                      // learn the cloud state first; sync uploads if local wins
            Upload(d);
        }

        public void AcceptNewerCloudSave()
        {
            if (_pending == null) return;
            SafeWrite(_pending);
            _pending = null;
        }

        /// <summary>Fetch in the background and reconcile with the latest local data.</summary>
        void StartSync()
        {
            if (_cloud == null) return;
            Fetch((ok, cloud) => { if (ok) ResolveLate(SafeRead(), cloud); }, null);
        }

        void Fetch(Action<bool, CloudSaveData> handle, Action onBusy)
        {
            // A fetch is already in flight: its result reconciles with the latest local data; Load answers with local now.
            if (_fetching) { onBusy?.Invoke(); return; }
            _fetching = true;
            try
            {
                _cloud.Fetch((ok, cloud) => MainThread.Post(() =>
                {
                    _fetching = false;
                    if (ok) _cloudKnown = true;
                    handle(ok, cloud);
                }));
            }
            catch (Exception e) { Debug.LogException(e); _fetching = false; handle(false, null); }
        }

        void Upload(CloudSaveData d)
        {
            if (_cloud == null) return;
            try { _cloud.Upload(d, ok => MainThread.Post(() => { if (!ok) _cloudKnown = false; })); }
            catch (Exception e) { Debug.LogException(e); _cloudKnown = false; }
        }

        CloudSaveData SafeRead()
        {
            try { return _local.Read(); } catch (Exception e) { Debug.LogException(e); return null; }
        }

        void SafeWrite(CloudSaveData d)
        {
            try { _local.Write(d); } catch (Exception e) { Debug.LogException(e); }
        }
    }
}
