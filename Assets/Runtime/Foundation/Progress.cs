using System;
using System.Collections.Generic;
using ArrowMaze.Levels;
using UnityEngine;
namespace ArrowMaze.Foundation
{
    public enum BoardStatus { Playing, Lost, ReviveOffer }

    [Serializable]
    public sealed class BoardSave
    {
        public const int CurrentVersion = 2;
        public const int MaxHearts = 3;
        public int version, hash, hearts;
        public string levelId;
        public BoardStatus status;
        public bool tutorialDone;
        public int reviveUsedCount;
        public long reviveDeadlineUtc; // unix milliseconds, set only while status is ReviveOffer
        // Indices into LevelData.arrows, valid only while hash matches the level.
        // A penalized arrow that is not removed is waiting for its path to clear, oldest first.
        public List<int> removed = new(), penalized = new();
        public bool HasMoves => removed.Count + penalized.Count > 0;

        public static BoardSave New(LevelData level) =>
            new() { version = CurrentVersion, levelId = level.id, hash = level.ContentHash(), hearts = MaxHearts };

        // Version 1 has no revive fields, and their defaults mean "not used yet".
        public void Upgrade() { if (version == 1) version = CurrentVersion; }

        public bool Fits(LevelData level)
        {
            int count = level.arrows.Count;
            return version == CurrentVersion && levelId == level.id && hash == level.ContentHash()
                && hearts is >= 0 and <= MaxHearts && (status == BoardStatus.Playing) == (hearts > 0)
                && status is >= BoardStatus.Playing and <= BoardStatus.ReviveOffer && reviveUsedCount >= 0
                && removed.Count < count && removed.TrueForAll(i => i >= 0 && i < count)
                && penalized.TrueForAll(i => i >= 0 && i < count);
        }
    }

    public static class Progress
    {
        private const int Version = 1;
        private const string VersionKey = "ArrowMaze.SaveVersion";
        private const string Key = "ArrowMaze.CurrentLevel";
        private const string IdKey = "ArrowMaze.CurrentLevelId";
        private const string CompleteKey = "ArrowMaze.CampaignComplete";
        private const string BoardKey = "ArrowMaze.Board";
        public static bool IsCampaignComplete => PlayerPrefs.GetInt(CompleteKey, 0) == 1;

        // Saves from v1.0.0 hold only the index, so give them a level id and a version.
        public static void Initialize(LevelConfigSO config)
        {
            if (PlayerPrefs.GetInt(VersionKey, 0) >= Version) return;
            int index = GetIndex(config);
            SetCurrent(index, config.GetLevelByIndex(index)?.levelDefinition);
            PlayerPrefs.SetInt(VersionKey, Version);
            PlayerPrefs.Save();
        }

        // The id wins so that reordering the catalog keeps the player on the same level.
        public static int GetIndex(LevelConfigSO config)
        {
            string id = PlayerPrefs.GetString(IdKey, "");
            int found = id == "" ? -1 : config.levels.FindIndex(l => l.levelDefinition && l.levelDefinition.id == id);
            return found >= 0 ? found : Mathf.Clamp(PlayerPrefs.GetInt(Key, 0), 0, config.LevelCount - 1);
        }

        private static void SetCurrent(int index, LevelData level)
        {
            PlayerPrefs.SetInt(Key, index);
            PlayerPrefs.SetString(IdKey, level ? level.id : "");
        }

        public static void SaveBoard(BoardSave board)
        {
            PlayerPrefs.SetString(BoardKey, JsonUtility.ToJson(board));
            PlayerPrefs.Save();
        }

        // Null when nothing is saved, or the save does not fit this level.
        public static BoardSave LoadBoard(LevelData level)
        {
            try
            {
                var board = JsonUtility.FromJson<BoardSave>(PlayerPrefs.GetString(BoardKey, ""));
                board?.Upgrade();
                return board != null && board.Fits(level) ? board : null;
            }
            catch (ArgumentException) { return null; }
        }

        public static void ClearBoard()
        {
            PlayerPrefs.DeleteKey(BoardKey);
            PlayerPrefs.Save();
        }

        public static void RestartCampaign()
        {
            PlayerPrefs.DeleteKey(BoardKey);
            PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.DeleteKey(IdKey);
            PlayerPrefs.DeleteKey(CompleteKey);
            PlayerPrefs.Save();
        }

        // Writes the absolute next level, so saving the same win twice changes nothing.
        public static bool SaveCompletedLevel(LevelService service)
        {
            if (!service || !service.IsLevelComplete) return false;
            PlayerPrefs.DeleteKey(BoardKey);
            if (service.IsCampaignComplete) PlayerPrefs.SetInt(CompleteKey, 1);
            else SetCurrent(service.CurrentLevelIndex + 1, service.NextLevelData);
            PlayerPrefs.Save();
            return true;
        }
    }
}
