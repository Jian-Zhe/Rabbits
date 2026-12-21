using System;
using System.IO;
using UnityEngine;

namespace MiniProject.GameFlow
{
    [Serializable]
    public class GameSaveData
    {
        public int version = 1;
        public string sceneName;
        public int levelNumber;
        public string locationLabel;
        public string savedTimestamp;
        public Vector3 playerPosition;
        public float playerYaw;
        public float cameraPitch;
        public bool hasGazedFootprints;
    }

    /// <summary>
    /// 輕量本機 JSON 存檔系統（支援 3 個獨立存檔欄位，儲存於 Application.persistentDataPath）。
    /// </summary>
    public static class GameSaveSystem
    {
        public const int MaxSlots = 3;

        public static string GetSlotFilePath(int slotIndex)
        {
            return Path.Combine(Application.persistentDataPath, $"save_slot_{slotIndex}.json");
        }

        public static bool SlotExists(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= MaxSlots) return false;
            return File.Exists(GetSlotFilePath(slotIndex));
        }

        public static bool HasAnySave()
        {
            for (int i = 0; i < MaxSlots; i++)
            {
                if (SlotExists(i)) return true;
            }
            return false;
        }

        public static bool SaveSlot(int slotIndex, GameSaveData data)
        {
            if (slotIndex < 0 || slotIndex >= MaxSlots || data == null) return false;

            try
            {
                string dir = Application.persistentDataPath;
                if (!Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                data.savedTimestamp = DateTime.Now.ToString("yyyy/MM/dd HH:mm");
                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(GetSlotFilePath(slotIndex), json);
                Debug.Log($"<color=green>[GameSaveSystem] 已儲存進度至欄位 {slotIndex + 1}：{GetSlotFilePath(slotIndex)}</color>");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GameSaveSystem] 存檔失敗（欄位 {slotIndex + 1}）：{ex.Message}");
                return false;
            }
        }

        public static GameSaveData LoadSlot(int slotIndex)
        {
            if (!SlotExists(slotIndex)) return null;

            try
            {
                string json = File.ReadAllText(GetSlotFilePath(slotIndex));
                if (string.IsNullOrWhiteSpace(json)) return null;

                GameSaveData data = JsonUtility.FromJson<GameSaveData>(json);
                if (data == null || string.IsNullOrEmpty(data.sceneName)) return null;
                return data;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GameSaveSystem] 讀取存檔失敗（欄位 {slotIndex + 1}）：{ex.Message}");
                return null;
            }
        }

        public static bool DeleteSlot(int slotIndex)
        {
            if (!SlotExists(slotIndex)) return false;

            try
            {
                File.Delete(GetSlotFilePath(slotIndex));
                Debug.Log($"<color=yellow>[GameSaveSystem] 已刪除欄位 {slotIndex + 1} 的存檔。</color>");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[GameSaveSystem] 刪除存檔失敗（欄位 {slotIndex + 1}）：{ex.Message}");
                return false;
            }
        }
    }
}

