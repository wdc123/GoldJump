using System;
using UnityEngine;

namespace GoldJump
{
    [Serializable]
    public class PlayerSaveData
    {
        public string dataVersion = "V1.0.1";
        public int bestScore;
        /// <summary>背景音乐开关（界面右上角），默认开。旧存档没有该字段时按默认值。</summary>
        public bool musicEnabled = true;
        /// <summary>音效开关（界面右上角），默认开。</summary>
        public bool sfxEnabled = true;
    }

    /// <summary>
    /// 玩家本地数据。存储 Key、字段与策划案一致；写入失败只记日志，不阻塞游戏。
    /// </summary>
    public class PlayerDataStore
    {
        public const string StorageKey = "yueguang_player_data";

        public PlayerSaveData Data { get; private set; }

        public int BestScore
        {
            get { return Data != null ? Data.bestScore : 0; }
        }

        public void Load(string currentVersion)
        {
            Data = new PlayerSaveData { dataVersion = currentVersion, bestScore = 0 };

            string json = PlayerPrefs.GetString(StorageKey, string.Empty);
            if (string.IsNullOrEmpty(json))
            {
                return;
            }

            PlayerSaveData loaded = null;
            try
            {
                loaded = JsonUtility.FromJson<PlayerSaveData>(json);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PlayerData] 存档损坏，已重置为默认存档：" + e.Message);
                Save();
                return;
            }

            if (loaded == null || loaded.bestScore < 0)
            {
                Debug.LogWarning("[PlayerData] 存档无效，已重置为默认存档。");
                Save();
                return;
            }

            // 版本迁移：保留历史最高分，升级 dataVersion。
            // 后续新增字段可在这里按 oldVersion 逐级补齐默认值。
            if (loaded.dataVersion != currentVersion)
            {
                Debug.Log("[PlayerData] 存档版本迁移：" + (loaded.dataVersion ?? "<null>") + " -> " + currentVersion);
                loaded.dataVersion = currentVersion;
            }

            Data = loaded;
            Save();
        }

        /// <summary>结算时调用。只有超过历史最高分才写入。</summary>
        public bool TryUpdateBest(int score, out bool isNewRecord)
        {
            isNewRecord = score > Data.bestScore;
            if (!isNewRecord)
            {
                return false;
            }

            Data.bestScore = score;
            Save();
            return true;
        }

        /// <summary>切换音乐 / 音效开关后立即写入本地。</summary>
        public void SetAudioSettings(bool musicEnabled, bool sfxEnabled)
        {
            if (Data.musicEnabled == musicEnabled && Data.sfxEnabled == sfxEnabled)
            {
                return;
            }

            Data.musicEnabled = musicEnabled;
            Data.sfxEnabled = sfxEnabled;
            Save();
        }

        public void Save()
        {
            try
            {
                string json = JsonUtility.ToJson(Data);
                PlayerPrefs.SetString(StorageKey, json);
                PlayerPrefs.Save();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[PlayerData] 本地存档写入失败（游戏继续）：" + e.Message);
            }
        }
    }
}
