#if UNITY_ANDROID
using System;
using GooglePlayGames;
using GooglePlayGames.BasicApi;
using GooglePlayGames.BasicApi.SavedGame;
using UnityEngine;

namespace UnityService.Modules
{
    /// <summary>
    /// Google Play Games Saved Games, one slot "unityservice_save". Played time carries the save's progress,
    /// so GPGS's own conflict resolution (UseLongestPlaytime) keeps the furthest save too.
    /// </summary>
    internal sealed class GpgsCloudProvider : ICloudProvider
    {
        const string SlotName = "unityservice_save";

        static void SignIn(Action<bool> onDone) =>
            PlayGamesPlatform.Instance.Authenticate(status => onDone(status == SignInStatus.Success));

        static void Open(Action<ISavedGameClient, ISavedGameMetadata> onOpen, Action onFail)
        {
            SignIn(ok =>
            {
                if (!ok) { onFail(); return; }
                var client = PlayGamesPlatform.Instance.SavedGame;
                client.OpenWithAutomaticConflictResolution(SlotName, DataSource.ReadCacheOrNetwork,
                    ConflictResolutionStrategy.UseLongestPlaytime, (status, meta) =>
                    {
                        if (status == SavedGameRequestStatus.Success) onOpen(client, meta);
                        else onFail();
                    });
            });
        }

        public void Fetch(Action<bool, CloudSaveData> onDone)
        {
            try
            {
                Open((client, meta) => client.ReadBinaryData(meta, (status, bytes) =>
                    onDone(status == SavedGameRequestStatus.Success, status == SavedGameRequestStatus.Success ? CloudPayload.FromBytes(bytes) : null)),
                    () => onDone(false, null));
            }
            catch (Exception e) { Debug.LogWarning("[UnityService] GPGS fetch: " + e.Message); onDone(false, null); }
        }

        public void Upload(CloudSaveData data, Action<bool> onDone)
        {
            try
            {
                Open((client, meta) => client.ReadBinaryData(meta, (readStatus, existingBytes) =>
                {
                    // Never commit over a save that is further ahead (e.g. this device has not synced yet).
                    var existing = readStatus == SavedGameRequestStatus.Success ? CloudPayload.FromBytes(existingBytes) : null;
                    if (readStatus != SavedGameRequestStatus.Success || (existing != null && existing.progress > data.progress))
                    {
                        onDone(false);
                        return;
                    }
                    var update = new SavedGameMetadataUpdate.Builder()
                        .WithUpdatedPlayedTime(TimeSpan.FromMilliseconds(Math.Max(0, data.progress)))
                        .WithUpdatedDescription("Progress " + data.progress)
                        .Build();
                    client.CommitUpdate(meta, update, CloudPayload.ToBytes(data), (status, _) => onDone(status == SavedGameRequestStatus.Success));
                }), () => onDone(false));
            }
            catch (Exception e) { Debug.LogWarning("[UnityService] GPGS upload: " + e.Message); onDone(false); }
        }

        [UnityEngine.Scripting.Preserve]
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Register()
        {
            if (Application.platform == RuntimePlatform.Android) ModuleRegistry.RegisterCloudProvider(() => new GpgsCloudProvider());
        }
    }
}
#endif
