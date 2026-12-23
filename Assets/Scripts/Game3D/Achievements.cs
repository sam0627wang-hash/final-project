using System.Collections.Generic;
using UnityEngine;

// Achievements and discovered endings. Both are saved with PlayerPrefs, so they carry over
// between play-throughs (that's what makes them worth collecting).
public static class Achievements
{
    public class Def
    {
        public string id, title, desc;
        public bool hidden;   // shown as "???" until unlocked
        public Def(string id, string title, string desc, bool hidden = false)
        {
            this.id = id; this.title = title; this.desc = desc; this.hidden = hidden;
        }
    }

    public static readonly Def[] All =
    {
        new Def("first_day",   "Freshman",            "Finish your first day."),
        new Def("survivor",    "Made It!",            "Survive all 30 days."),
        new Def("honor",       "Honor Student",       "Finish the month with a final exam Grade of 90 or more."),
        new Def("ace",         "Exam Ace",            "Ace an exam."),
        new Def("no_retakes",  "No Retakes",          "Pass every exam without failing one."),
        new Def("bookworm",    "Library Regular",     "Study at the library 5 times."),
        new Def("pool_win",    "Beat the Shark",      "Win a game of pool against Kai."),
        new Def("pool_master", "Hustler",             "Win 5 games of pool in one month."),
        new Def("best_friend", "Best Friends",        "Reach friendship 80 with someone."),
        new Def("social",      "Social Butterfly",    "Get every friend to friendship 40."),
        new Def("rider",       "Easy Rider",          "Buy an e-bike."),
        new Def("road_trip",   "Road Trip",           "Ride 3 km on an e-bike."),
        new Def("outlaw",      "Plaza Outlaw",        "Get fined for riding on the Fountain Plaza.", true),
        new Def("foodie",      "Big Eat Street Foodie",       "Try every street food stall on Big Eat Street."),
        new Def("drenched",    "Drenched",            "Get soaked in the rain."),
        new Def("prepared",    "Prepared",            "Walk in the rain under your own umbrella."),
        new Def("storm",       "Weathered the Storm", "Make it through a thunderstorm day."),
        new Def("saver",       "Piggy Bank",          "Finish the month with NT$10,000 or more."),
        new Def("game_over",   "Lesson Learned",      "Reach a Game Over.", true),
        new Def("collector",   "Ending Collector",    "Discover 5 different endings."),
    };

    const string Prefix = "ach_";
    const string EndingPrefix = "ending_";

    public static Def Get(string id)
    {
        foreach (var d in All) if (d.id == id) return d;
        return null;
    }

    public static bool Has(string id) { return PlayerPrefs.GetInt(Prefix + id, 0) == 1; }

    // Returns true the first time an achievement is unlocked
    public static bool Unlock(string id)
    {
        if (Get(id) == null || Has(id)) return false;
        PlayerPrefs.SetInt(Prefix + id, 1);
        PlayerPrefs.Save();
        return true;
    }

    public static int UnlockedCount
    {
        get
        {
            int n = 0;
            foreach (var d in All) if (Has(d.id)) n++;
            return n;
        }
    }

    // ------------------------------------------------------------------ endings

    public static bool HasEnding(string id) { return PlayerPrefs.GetInt(EndingPrefix + id, 0) == 1; }

    // Returns true the first time this ending is reached
    public static bool MarkEnding(string id)
    {
        if (HasEnding(id)) return false;
        PlayerPrefs.SetInt(EndingPrefix + id, 1);
        PlayerPrefs.Save();
        return true;
    }

    public static int EndingCount
    {
        get
        {
            int n = 0;
            foreach (var e in Endings.All) if (HasEnding(e.id)) n++;
            return n;
        }
    }

    // For testing: right-click the Campus3DGame component > "Reset Achievements"
    public static void ResetAll()
    {
        foreach (var d in All) PlayerPrefs.DeleteKey(Prefix + d.id);
        foreach (var e in Endings.All) PlayerPrefs.DeleteKey(EndingPrefix + e.id);
        PlayerPrefs.Save();
    }
}

// What happened during one month, used to pick the ending and unlock achievements
public class RunRecord
{
    public int poolWins, poolGames;
    public int examsTaken, examsAced, examsFailed;
    public int studySessions;
    public float metersRidden;
    public int workHours;
    public int soakedDays;
    public readonly HashSet<string> stallsTried = new HashSet<string>();
    public readonly List<string> newAchievements = new List<string>();
}

public class EndingInfo
{
    public string id, title, epilogue;
    public bool good;
    public Color color;
}

// The month can end in 11 different ways: 4 Game Over endings and 7 for surviving.
public static class Endings
{
    static readonly Color Gold = new Color(0.83f, 0.55f, 0.06f);
    static readonly Color Green = new Color(0.11f, 0.56f, 0.35f);
    static readonly Color Blue = new Color(0.2f, 0.42f, 0.78f);
    static readonly Color Grey = new Color(0.4f, 0.42f, 0.48f);
    static readonly Color Red = new Color(0.78f, 0.16f, 0.16f);

    public static readonly EndingInfo[] All =
    {
        // surviving the month: every one whose condition you meet is unlocked (listed in this order);
        // "ordinary" only when none of the others fit
        new EndingInfo { id = "life_winner", good = true, color = Gold, title = "Life Winner 人生勝利組",
            epilogue = "Great grades, good mood, money in the bank and a true best friend. People will talk about your first month at CCU for years." },
        new EndingInfo { id = "honor_roll", good = true, color = Gold, title = "Honor Roll 書卷獎",
            epilogue = "Your name goes up on the department's honor roll. The library staff now greet you by name." },
        new EndingInfo { id = "campus_star", good = true, color = Green, title = "Campus Star 社交達人",
            epilogue = "Everyone on campus seems to know you. Your phone never stops buzzing with plans for next semester." },
        new EndingInfo { id = "frugal", good = true, color = Green, title = "Saving Master 省錢達人",
            epilogue = "You lived well and still saved most of your money. Your parents are very impressed." },
        new EndingInfo { id = "workaholic", good = true, color = Blue, title = "Workaholic 打工狂人",
            epilogue = "You worked so many shifts that the cafe offered you a manager position. Maybe sleep a little next month?" },
        new EndingInfo { id = "burnt_out", good = true, color = Grey, title = "Burnt Out 燃燒殆盡",
            epilogue = "You made it to the end of the month... barely. You sleep for two days straight." },
        new EndingInfo { id = "ordinary", good = true, color = Blue, title = "Just Getting By 平凡的一個月",
            epilogue = "Not perfect, not terrible: a normal first month of college life. There's always next month." },

        // game over
        new EndingInfo { id = "broke", good = false, color = Red, title = "Back Home Broke 破產回家",
            epilogue = "Your wallet is empty. You pack your bags and take the train home to ask your family for help." },
        new EndingInfo { id = "hospital", good = false, color = Red, title = "Hospital Stay 過勞住院",
            epilogue = "You pushed yourself too hard and woke up in the hospital. Rest is part of college life too." },
        new EndingInfo { id = "probation", good = false, color = Red, title = "Academic Probation 被二一",
            epilogue = "Your grades fell below the line. The academic office sends a letter home..." },
        new EndingInfo { id = "gap", good = false, color = Red, title = "Taking a Break 休學一學期",
            epilogue = "You felt too low to go on, so you took a semester off. Taking care of yourself comes first." },
    };

    public static EndingInfo Get(string id)
    {
        foreach (var e in All) if (e.id == id) return e;
        return All[All.Length - 1];
    }

    public static int GoodCount
    {
        get { int n = 0; foreach (var e in All) if (e.good) n++; return n; }
    }

    public static EndingInfo Pick(StatsModel s, CharacterProfile p, RunRecord run, IList<CampusFriend> friends, bool survived)
    {
        return PickAll(s, p, run, friends, survived)[0];
    }

    // Every ending this month qualifies for. A Game Over gives exactly one; surviving gives each
    // ending whose condition you met, or just "ordinary" if none of them.
    // Everything you had to spend this month: starting money plus wages earned. Saving Master and the
    // money part of the score compare what is left with this, so the Working Student's wages don't count
    // as "saving" (see Tools/balance_sim.py for the simulation behind this rule).
    public static int SavingsBase(CharacterProfile p, RunRecord run)
    {
        return Mathf.Max(1, p.money + (run != null ? run.workHours * p.hourlyWage : 0));
    }

    public static List<EndingInfo> PickAll(StatsModel s, CharacterProfile p, RunRecord run, IList<CampusFriend> friends, bool survived)
    {
        var list = new List<EndingInfo>();
        if (!survived)
        {
            // same order as StatsModel.CheckFail; if none of those, it was the exam grade check
            if (s.Money <= 0) list.Add(Get("broke"));
            else if (s.Energy <= 0) list.Add(Get("hospital"));
            else if (s.Mood <= 0) list.Add(Get("gap"));
            else list.Add(Get("probation"));
            return list;
        }

        int best = 0, lowest = 100;
        foreach (var f in friends)
        {
            best = Mathf.Max(best, f.friendship);
            lowest = Mathf.Min(lowest, f.friendship);
        }
        bool hasFriends = friends.Count > 0;

        if (s.FinalGrade >= 85 && s.Mood >= 70 && s.Money >= 5000 && best >= 80) list.Add(Get("life_winner"));
        if (s.FinalGrade >= 90) list.Add(Get("honor_roll"));
        if (hasFriends && lowest >= 60) list.Add(Get("campus_star"));
        if (s.Money >= Mathf.RoundToInt(SavingsBase(p, run) * 0.6f)) list.Add(Get("frugal"));   // kept 60% of the money you had
        if (run.workHours >= 100) list.Add(Get("workaholic"));
        if (s.Energy < 25 || s.Mood < 30) list.Add(Get("burnt_out"));
        if (list.Count == 0) list.Add(Get("ordinary"));
        return list;
    }
}
