using System;
using System.Collections.Generic;
using DialogueSystem.Expressions;
using UnityEngine;

namespace DialogueSystem
{
    // Runtime values of dialogue variables. The Session store lives for the whole play session (all days).
    public class DialogueVariableStore : IVariableResolver
    {
        //------------- Session -------------\\
        public static DialogueVariableStore Session { get; private set; } = new();

        // Resets the session store when entering play mode without domain reload.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetSession() => Session = new DialogueVariableStore();

        //------------- Data -------------\\
        private readonly Dictionary<string, DialogueValue> values = new();
        private readonly Dictionary<string, int> pickCounts = new();
        private readonly HashSet<DialogueDatabase> initializedDatabases = new();

        public event Action<string, DialogueValue> OnVariableChanged;

        public IReadOnlyDictionary<string, DialogueValue> Values => values;

        //------------- Defaults -------------\\
        // Adds the database variables that are not set yet.
        public void EnsureDefaults(DialogueDatabase database)
        {
            if (database == null || !initializedDatabases.Add(database)) return;
            foreach (var variable in database.variables)
            {
                if (!string.IsNullOrEmpty(variable.name) && !values.ContainsKey(variable.name))
                    values[variable.name] = variable.DefaultValue;
            }
        }

        // Sets every variable of the database back to its default value.
        public void ResetToDefaults(DialogueDatabase database)
        {
            if (database == null) return;
            initializedDatabases.Add(database);
            foreach (var variable in database.variables)
            {
                if (!string.IsNullOrEmpty(variable.name))
                    Set(variable.name, variable.DefaultValue);
            }
        }

        //------------- Variables -------------\\
        public bool Has(string name) => name != null && values.ContainsKey(name);

        public bool TryGetVariable(string name, out DialogueValue value)
        {
            if (name != null && values.TryGetValue(name, out value))
                return true;
            value = DialogueValue.Null;
            return false;
        }

        public DialogueValue Get(string name) => TryGetVariable(name, out var value) ? value : DialogueValue.Null;

        public void Set(string name, DialogueValue value)
        {
            if (string.IsNullOrEmpty(name)) return;
            if (values.TryGetValue(name, out var old) && old.Equals(value)) return;
            values[name] = value;
            OnVariableChanged?.Invoke(name, value);
        }

        public bool Remove(string name) => name != null && values.Remove(name);

        public void Clear()
        {
            values.Clear();
            pickCounts.Clear();
            initializedDatabases.Clear();
        }

        //------------- Pick Counts -------------\\
        public int GetPickCount(string key) => pickCounts.TryGetValue(key, out var count) ? count : 0;
        public void SetPickCount(string key, int count) => pickCounts[key] = count;
        public void ClearPickCounts() => pickCounts.Clear();

        //------------- Save / Load -------------\\
        [Serializable]
        private class Snapshot
        {
            public List<VariableEntry> variables = new();
            public List<PickEntry> picks = new();
        }

        [Serializable]
        private class VariableEntry
        {
            public string name;
            public DialogueValueType type;
            public string value;
        }

        [Serializable]
        private class PickEntry
        {
            public string key;
            public int count;
        }

        // Use these to plug the dialogue state into a save system.
        public string SaveToJson()
        {
            var snapshot = new Snapshot();
            foreach (var pair in values)
                snapshot.variables.Add(new VariableEntry { name = pair.Key, type = pair.Value.type, value = pair.Value.ToString() });
            foreach (var pair in pickCounts)
                snapshot.picks.Add(new PickEntry { key = pair.Key, count = pair.Value });
            return JsonUtility.ToJson(snapshot);
        }

        public void LoadFromJson(string json)
        {
            values.Clear();
            pickCounts.Clear();
            initializedDatabases.Clear(); // Defaults missing in the save are added again.
            if (string.IsNullOrEmpty(json)) return;
            var snapshot = JsonUtility.FromJson<Snapshot>(json);
            foreach (var entry in snapshot.variables)
                values[entry.name] = DialogueValue.Parse(entry.type, entry.value);
            foreach (var entry in snapshot.picks)
                pickCounts[entry.key] = entry.count;
        }
    }
}
