using System;

[Serializable]
public class Effect
{
    public int money, energy, grade, mood;
}

// An optional random result of a choice. 'chance' is a weight (they don't have to add up to 100).
[Serializable]
public class Outcome
{
    public int chance;
    public string text;     // message shown on the result card
    public Effect effect;   // extra stat change
    public string sets;     // optional: set a chain flag (a follow-up event may appear tomorrow)
}

[Serializable]
public class Choice
{
    public string label;
    public Effect effect;       // always applied
    public Outcome[] outcomes;  // optional: one of these is rolled after the choice
    public string sets;         // optional: chain flag set after this choice
    public int setChance;       // optional: % chance to set the flag (0 = always)
    public string hint;         // optional: extra text shown on the button
}

[Serializable]
public class GameEvent
{
    public string id, title, text;
    // optional: only these characters can draw this card (renter / commuter / worker, comma separated)
    public string only;
    // optional: follow-up card. It only appears the day after a choice set this flag.
    public string requires;
    public Choice[] choices;
}

[Serializable]
public class EventList
{
    public GameEvent[] events;
}
