using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

[Serializable]
public class ScoreEntry
{
    public string name;
    public string character;
    public int score;
    public int days;
    public bool survived;
}

[Serializable]
public class ScoreList
{
    public List<ScoreEntry> entries = new List<ScoreEntry>();
}

// Local leaderboard, stored with PlayerPrefs on the computer that runs the game.
// (Everyone who plays on the same computer shows up on the same board.)
public static class Leaderboard
{
    const string Key = "leaderboard_v1";
    const int MaxEntries = 50;

    public static List<ScoreEntry> Load()
    {
        try
        {
            string json = PlayerPrefs.GetString(Key, "");
            if (string.IsNullOrEmpty(json)) return new List<ScoreEntry>();
            var data = JsonUtility.FromJson<ScoreList>(json);
            return (data != null && data.entries != null) ? data.entries : new List<ScoreEntry>();
        }
        catch (Exception)
        {
            return new List<ScoreEntry>();
        }
    }

    // Adds an entry, saves, and returns the sorted list. 'rank' is the 1-based rank of the new entry.
    public static List<ScoreEntry> Add(ScoreEntry entry, out int rank)
    {
        var all = Load();
        all.Add(entry);

        // OrderByDescending is stable, so an earlier entry wins a tie
        var sorted = all.OrderByDescending(e => e.score).ToList();
        rank = sorted.IndexOf(entry) + 1;

        if (sorted.Count > MaxEntries) sorted = sorted.Take(MaxEntries).ToList();

        var data = new ScoreList { entries = sorted };
        PlayerPrefs.SetString(Key, JsonUtility.ToJson(data));
        PlayerPrefs.Save();
        return sorted;
    }

    public static void Clear()
    {
        PlayerPrefs.DeleteKey(Key);
        PlayerPrefs.Save();
    }
}
