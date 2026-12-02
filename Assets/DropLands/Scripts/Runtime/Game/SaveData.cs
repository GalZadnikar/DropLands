using System;
using System.Collections.Generic;
using UnityEngine;

namespace DropLands
{
    /// <summary>What persists between sessions (HTML: DEFAULT_SAVE). JSON in PlayerPrefs.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public int version = 1;
        public Bag bank = new Bag();
        public int sling = 1, body = 1, sword = 1;
        public bool ownSword;
        public bool slingFirst, bodyFirst;
        public List<int> destroyedIds = new List<int>();
        public List<double> destroyedAt = new List<double>();
        public float best;
        public int launches, deaths;
        public bool hasDrop; public float dropX, dropZ; public Bag dropBag = new Bag(); public double dropT;

        const string Key = "droplands.save.v1";

        public static SaveData Load()
        {
            var json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return new SaveData();
            try { return JsonUtility.FromJson<SaveData>(json) ?? new SaveData(); }
            catch { return new SaveData(); }
        }

        public void Store() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(this)); PlayerPrefs.Save(); }
        public static void Erase() { PlayerPrefs.DeleteKey(Key); PlayerPrefs.Save(); }

        public void SetDestroyed(int id, double t)
        {
            int i = destroyedIds.IndexOf(id);
            if (i >= 0) destroyedAt[i] = t; else { destroyedIds.Add(id); destroyedAt.Add(t); }
        }

        public void ClearDestroyed(int id)
        {
            int i = destroyedIds.IndexOf(id);
            if (i >= 0) { destroyedIds.RemoveAt(i); destroyedAt.RemoveAt(i); }
        }
    }
}
