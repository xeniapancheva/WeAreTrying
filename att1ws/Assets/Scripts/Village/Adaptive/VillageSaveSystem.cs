using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashgrove.Adaptive
{
    [Serializable]
    public class VillageSaveData
    {
        public bool hasSave;
        public Vector3 playerPosition;
        public float playerYaw;
        public int act = 1;
        public List<string> inventory = new List<string>();
        public List<string> tasks = new List<string>();
        public bool thomasSpoken;
        public bool gravePried;
        public bool boardsPried;
        public bool abandonedOpened;
        public bool postOfficeNoteActivated;
        public bool act3Started;
        public List<string> unlockedLocks = new List<string>();
        public List<string> openedDoors = new List<string>();
        public List<string> collectedWorldItems = new List<string>();
    }

    /// <summary>
    /// Persistent checkpoint save/load for the Main Menu "Continue" button.
    /// Stores player position, inventory, tasks, story flags, unlocked locks, and opened doors in PlayerPrefs JSON.
    /// </summary>
    public static class VillageSaveSystem
    {
        private const string SaveKey = "AshgroveSaveData_v1";
        private const string SavedSceneKey = "SavedScene";

        public static bool PendingContinueLoad { get; set; }

        public static bool HasSave()
        {
            string json = PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(json)) return false;
            try
            {
                var d = JsonUtility.FromJson<VillageSaveData>(json);
                return d != null && d.hasSave;
            }
            catch
            {
                return false;
            }
        }

        public static void ClearSave()
        {
            PendingContinueLoad = false;
            PlayerPrefs.DeleteKey(SaveKey);
            PlayerPrefs.SetString(SavedSceneKey, "");
            PlayerPrefs.Save();
        }

        public static void SaveCheckpoint()
        {
            if (MainManager.Instance == null) return;
            var story = UnityEngine.Object.FindFirstObjectByType<VillageStoryController>();
            // Do not overwrite checkpoint during Act IV chase/ending so Continue never loads mid-death
            if (story != null && (story.DollPlacedOnWell || story.WellFreed))
                return;

            var player = MainManager.Instance.Player;
            if (player == null) return;

            var data = new VillageSaveData
            {
                hasSave = true,
                playerPosition = player.transform.position,
                playerYaw = player.GetLookYaw(),
                act = PlayerBehaviorTracker.Instance != null ? PlayerBehaviorTracker.Instance.CurrentAct : 1
            };

            if (MainManager.Instance.CurrentInventory != null)
                data.inventory.AddRange(MainManager.Instance.CurrentInventory);
            if (MainManager.Instance.CurrentTasks != null)
                data.tasks.AddRange(MainManager.Instance.CurrentTasks);

            if (story != null)
            {
                data.thomasSpoken = story.ThomasSpoken;
                data.gravePried = story.GravePried;
                data.boardsPried = story.BoardsPried;
                data.abandonedOpened = story.AbandonedOpened;
                data.postOfficeNoteActivated = story.PostOfficeNoteActivated;
                data.act3Started = story.Act3Started;
            }

            foreach (var il in UnityEngine.Object.FindObjectsByType<ItemLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (il != null && il.IsUnlocked)
                    data.unlockedLocks.Add(GetHierarchyPath(il.transform));
            }

            foreach (var bm in UnityEngine.Object.FindObjectsByType<BinaryMovement>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (bm != null && bm.IsOpened)
                    data.openedDoors.Add(GetHierarchyPath(bm.transform));
            }

            // Track destroyed/collected non-hold PickUpItems (e.g., PostOfficeKey)
            var existingPickups = new HashSet<string>();
            foreach (var pu in UnityEngine.Object.FindObjectsByType<PickUpItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (pu != null && !string.IsNullOrEmpty(pu.ItemName))
                    existingPickups.Add(pu.ItemName);
            }
            if (!existingPickups.Contains("PostOfficeKey") && !data.collectedWorldItems.Contains("PostOfficeKey"))
                data.collectedWorldItems.Add("PostOfficeKey");

            string json = JsonUtility.ToJson(data);
            PlayerPrefs.SetString(SaveKey, json);
            PlayerPrefs.SetString(SavedSceneKey, "Village");
            PlayerPrefs.Save();
        }

        public static bool TryRestoreSave(VillageStoryController story)
        {
            if (!PendingContinueLoad) return false;
            PendingContinueLoad = false;

            string json = PlayerPrefs.GetString(SaveKey, "");
            if (string.IsNullOrEmpty(json)) return false;

            VillageSaveData data;
            try
            {
                data = JsonUtility.FromJson<VillageSaveData>(json);
            }
            catch
            {
                return false;
            }

            if (data == null || !data.hasSave || MainManager.Instance == null)
                return false;

            var player = MainManager.Instance.Player;
            if (player != null)
            {
                player.SetPosition(data.playerPosition);
                player.SetLookYaw(data.playerYaw, 0f);
            }

            MainManager.Instance.RestoreInventorySilent(data.inventory);
            MainManager.Instance.RestoreTasksSilent(data.tasks);
            PlayerBehaviorTracker.Instance?.SetAct(Mathf.Clamp(data.act, 1, 3));

            var unlockedSet = new HashSet<string>(data.unlockedLocks);
            foreach (var il in UnityEngine.Object.FindObjectsByType<ItemLock>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (il != null && unlockedSet.Contains(GetHierarchyPath(il.transform)))
                    il.SetUnlockedSilent(true);
            }

            var openedSet = new HashSet<string>(data.openedDoors);
            foreach (var bm in UnityEngine.Object.FindObjectsByType<BinaryMovement>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (bm != null && openedSet.Contains(GetHierarchyPath(bm.transform)))
                    bm.SetOpenedImmediate(true);
            }

            var invSet = new HashSet<string>(data.inventory);
            var collectedSet = new HashSet<string>(data.collectedWorldItems);
            foreach (var pu in UnityEngine.Object.FindObjectsByType<PickUpItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (pu == null || string.IsNullOrEmpty(pu.ItemName)) continue;
                if (pu.UsesPlayerHold && invSet.Contains(pu.ItemName))
                {
                    pu.AttachToHoldSilent();
                }
                else if (!pu.UsesPlayerHold && (invSet.Contains(pu.ItemName) || collectedSet.Contains(pu.ItemName)))
                {
                    pu.gameObject.SetActive(false);
                }
            }

            if (story != null)
                story.RestoreStoryState(data);

            return true;
        }

        private static string GetHierarchyPath(Transform t)
        {
            if (t == null) return "";
            var parts = new List<string>();
            while (t != null)
            {
                parts.Add(t.name);
                t = t.parent;
            }
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
