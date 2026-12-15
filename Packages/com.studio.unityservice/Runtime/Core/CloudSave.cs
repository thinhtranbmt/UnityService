using System;
using UnityEngine;

namespace UnityService
{
    /// <summary>
    /// Offline-first save: always written locally, mirrored to the cloud (GPGS / iCloud) when possible.
    /// Never replaces local data with a cloud copy that has lower progress.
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

        /// <summary>Cloud copy arrived after Load returned and is further ahead. Reload the game, then call AcceptNewerCloudSave().</summary>
        public event Action<string> OnNewerCloudSave;

        /// <summary>Only used when askOnCloudConflict is on: (local, cloud, chooseCloud).</summary>
        public Action<CloudSaveData, CloudSaveData, Action<bool>> ConflictResolver;

        public bool HasPendingNewerCloud => _pending != null;

        public CloudSave(ILocalSaveStore local, ICloudProvider cloud, IScheduler scheduler, Func<long> nowMs, float timeoutSeconds, bool askOnConflict)
        {
            _local = local; _cloud = cloud; _scheduler = scheduler; _nowMs = nowMs;
            _timeoutSeconds = timeoutSeconds; _askOnConflict = askOnConflict;
        }

        public void Load(Action<string> onLoaded)
        {
            var local = SafeRead();
            if (_cloud == null) { onLoaded?.Invoke(local?.json); return; }

            bool answered = false;
            void Answer(string json)
            {
                if (answered) return;
                answered = true;
                onLoaded?.Invoke(json);
            }

            _scheduler?.After(_timeoutSeconds, () => Answer(local?.json));

            try
            {
                _cloud.Fetch((ok, cloud) => MainThread.Post(() =>
                {
                    if (!ok) { Answer(local?.json); return; }
                    if (!answered) ResolveNow(local, cloud, Answer);
                    else ResolveLate(local, cloud);
                }));
            }
            catch (Exception e) { Debug.LogException(e); Answer(local?.json); }
        }

        void ResolveNow(CloudSaveData local, CloudSaveData cloud, Action<string> answer)
        {
            bool differ = local != null && cloud != null && (local.json != cloud.json || local.progress != cloud.progress);
            if (_askOnConflict && differ && ConflictResolver != null)
            {
                ConflictResolver(local, cloud, chooseCloud => Apply(chooseCloud ? cloud : local, local, cloud, answer));
                return;
            }
            Apply(SaveResolver.PickWinner(local, cloud), local, cloud, answer);
        }

        void Apply(CloudSaveData winner, CloudSaveData local, CloudSaveData cloud, Action<string> answer)
        {
            if (winner != null && winner == cloud && winner != local) _local.Write(cloud);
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
            try { _local.Write(d); } catch (Exception e) { Debug.LogException(e); }
            if (_pending != null && _pending.progress >= progress) return; // cloud is ahead and unresolved: don't overwrite it
            Upload(d);
        }

        public void AcceptNewerCloudSave()
        {
            if (_pending == null) return;
            _local.Write(_pending);
            _pending = null;
        }

        void Upload(CloudSaveData d)
        {
            if (_cloud == null) return;
            try { _cloud.Upload(d, _ => { }); } // failures are retried on the next Save
            catch (Exception e) { Debug.LogException(e); }
        }

        CloudSaveData SafeRead()
        {
            try { return _local.Read(); } catch (Exception e) { Debug.LogException(e); return null; }
        }
    }
}
