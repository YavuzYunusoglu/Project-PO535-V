using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Save
{
    // Auto save, written on the home screen at the start of every day. Quitting in the middle of a day and continuing
    // starts that day again from its home screen, as if it never happened. Finishing the game deletes the save.
    public static class GameSave
    {
        // The editor and a build on the same computer share persistentDataPath, they must not overwrite each other's save.
        private static string FileName => Application.isEditor ? "savegame_editor.json" : "savegame.json";

        // Set by the main menu's Continue button, read once by the GameManager of the core scene.
        private static bool continueRequested;

        private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => continueRequested = false;

        public static bool HasSave => File.Exists(FilePath);

        public static void RequestContinue() => continueRequested = true;

        // The save to continue from, null for a new game.
        public static SaveData TakeContinue()
        {
            if (!continueRequested) return null;
            continueRequested = false;
            return Load();
        }

        public static SaveData Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return null;
                var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                return data != null && data.dayNumber > 0 ? data : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Could not read the save: {e.Message}");
                return null;
            }
        }

        public static void Write(SaveData data)
        {
            try
            {
                // Written next to the old one first, so a crash while saving never leaves a broken save.
                var temp = FilePath + ".tmp";
                File.WriteAllText(temp, JsonUtility.ToJson(data));
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(temp, FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Could not write the save: {e.Message}");
            }
        }

        public static void Delete()
        {
            try
            {
                if (File.Exists(FilePath)) File.Delete(FilePath);
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Save] Could not delete the save: {e.Message}");
            }
        }
    }

    [Serializable]
    public class SaveData
    {
        public int version = 1;
        public int dayNumber;
        public string savedLocal;
        public List<SavedDecision> decisions = new();
        public string dialogueVariables;   // DialogueVariableStore.SaveToJson (variables + choice pick counts)
        public string playtestReport;      // Playtest run so far, continued after loading
        public float playtestRunTime;
    }

    [Serializable]
    public class SavedDecision
    {
        public string storyKey;
        public int day;
        public bool quarantined;
        public bool arrested; // Absent in older saves.
    }
}
