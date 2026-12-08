using System.Collections.Generic;
using UnityEngine;

// Loads every json under Resources/EventCards/ (one file per teammate),
// and also the old Resources/events.json if present.
// - Filters events by the chosen character ("only").
// - Draws from a shuffled deck (reshuffles only when empty, so cards don't repeat back to back).
// - "requires" cards are follow-ups: they never appear randomly, only via DrawFollowUp().
public class EventDatabase : MonoBehaviour
{
    GameEvent[] all;
    readonly Queue<GameEvent> deck = new Queue<GameEvent>();
    string currentCharacter = "";

    void Awake()
    {
        var list = new List<GameEvent>();
        var ids = new HashSet<string>();

        foreach (var asset in Resources.LoadAll<TextAsset>("EventCards"))
            AddFrom(asset, list, ids);

        var single = Resources.Load<TextAsset>("events");
        if (single != null) AddFrom(single, list, ids);

        all = list.ToArray();
        if (all.Length == 0)
            Debug.LogError("No events loaded. Put your json files in Assets/Resources/EventCards/");
        else
            Debug.Log("Loaded " + all.Length + " event cards");
    }

    void AddFrom(TextAsset asset, List<GameEvent> list, HashSet<string> ids)
    {
        // English only: skip files written in Chinese (events.json / events_char.json are the old Chinese copies)
        if (ContainsChinese(asset.text))
        {
            Debug.Log("Skipping non-English event file: " + asset.name);
            return;
        }

        EventList data;
        try
        {
            data = JsonUtility.FromJson<EventList>(asset.text);
        }
        catch (System.Exception ex)
        {
            Debug.LogError("Invalid JSON in file: " + asset.name + "\n" + ex.Message);
            return;
        }

        if (data == null || data.events == null)
        {
            Debug.LogError("Bad JSON structure (top level must be {\"events\": [...]}) in file: " + asset.name);
            return;
        }

        foreach (var e in data.events)
        {
            if (e == null || e.choices == null || e.choices.Length == 0)
            {
                Debug.LogWarning("Skipping event with no choices. File: " + asset.name + ", id: " + (e == null ? "?" : e.id));
                continue;
            }
            // the same card exists in more than one file (events.json / events_en.json): keep only the first copy
            if (!string.IsNullOrEmpty(e.id) && !ids.Add(e.id)) continue;
            list.Add(e);
        }
    }

    static bool ContainsChinese(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (char ch in text)
            if (ch >= '一' && ch <= '鿿') return true;
        return false;
    }

    // Call after a character is picked: only shared events or events for this character will be drawn
    public void SetCharacter(string characterId)
    {
        currentCharacter = characterId ?? "";
        deck.Clear();
    }

    bool Allowed(GameEvent e)
    {
        if (string.IsNullOrEmpty(e.only)) return true;
        foreach (var s in e.only.Split(','))
            if (s.Trim() == currentCharacter) return true;
        return false;
    }

    // A random normal card (follow-up cards are excluded)
    public GameEvent Draw()
    {
        if (all == null || all.Length == 0) return null;
        if (deck.Count == 0) Refill();
        if (deck.Count == 0) return null;
        return deck.Dequeue();
    }

    // If a follow-up card exists for one of the active flags, returns it (otherwise null)
    public GameEvent DrawFollowUp(HashSet<string> flags)
    {
        if (all == null || flags == null || flags.Count == 0) return null;

        var matches = new List<GameEvent>();
        foreach (var e in all)
        {
            if (!string.IsNullOrEmpty(e.requires) && flags.Contains(e.requires) && Allowed(e))
                matches.Add(e);
        }
        if (matches.Count == 0) return null;
        return matches[Random.Range(0, matches.Count)];
    }

    void Refill()
    {
        var list = new List<GameEvent>();
        foreach (var e in all)
            if (string.IsNullOrEmpty(e.requires) && Allowed(e)) list.Add(e);

        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        foreach (var e in list) deck.Enqueue(e);
    }
}
