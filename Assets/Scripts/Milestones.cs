using System.Collections.Generic;
using UnityEngine;

// The fixed big days: Midterm (1/3 of the way), Fees due (2/3), Final exam (last day).
// With 30 days that is day 10, day 20 and day 30.
public static class Milestones
{
    public enum Kind { None, Midterm, Tuition, Final }

    public static int MidtermDay(int total) { return Mathf.Max(1, Mathf.RoundToInt(total / 3f)); }
    public static int TuitionDay(int total) { return Mathf.Max(1, Mathf.RoundToInt(total * 2f / 3f)); }

    public static Kind Today(int day, int total)
    {
        if (day == total) return Kind.Final;
        if (day == TuitionDay(total)) return Kind.Tuition;
        if (day == MidtermDay(total)) return Kind.Midterm;
        return Kind.None;
    }

    // Text for the top bar, e.g. "Midterm in 3 days" or "Final exam TODAY"
    public static string Countdown(int day, int total)
    {
        var items = new List<KeyValuePair<int, string>>
        {
            new KeyValuePair<int, string>(MidtermDay(total), "Midterm"),
            new KeyValuePair<int, string>(TuitionDay(total), "Fees due"),
            new KeyValuePair<int, string>(total, "Final exam")
        };

        string best = "";
        int bestGap = int.MaxValue;
        foreach (var item in items)
        {
            int gap = item.Key - day;
            if (gap >= 0 && gap < bestGap) { bestGap = gap; best = item.Value; }
        }

        if (best == "") return "";
        if (bestGap == 0) return best + " TODAY";
        return best + " in " + bestGap + (bestGap == 1 ? " day" : " days");
    }

    // Built at the moment it is shown, so the pass chance uses your current stats.
    public static GameEvent Exam(bool isFinal, StatsModel s)
    {
        var choices = new List<Choice>
        {
            ExamChoice("Study all night", 20, new Effect { energy = -20, mood = -5 }, s, isFinal),
            ExamChoice("Review key points", 10, new Effect { energy = -8 }, s, isFinal),
            ExamChoice("Wing it", 0, new Effect { mood = 3 }, s, isFinal)
        };

        return new GameEvent
        {
            id = isFinal ? "final_exam" : "midterm_exam",
            title = isFinal ? "Final Exams" : "Midterm Exams",
            text = isFinal
                ? "The final exams are today. This is it."
                : "Midterm exams are today. How will you approach them?",
            choices = choices.ToArray()
        };
    }

    static Choice ExamChoice(string label, int bonus, Effect baseEffect, StatsModel s, bool isFinal)
    {
        int power = s.Grade + bonus;
        if (s.Energy < 30) power -= 10;   // too tired to think
        if (s.Mood < 30) power -= 10;     // too stressed

        int pGreat = Mathf.Clamp(power - 45, 0, 60);
        int pFail = Mathf.Clamp(80 - power, 5, 80);
        int pPass = Mathf.Max(0, 100 - pGreat - pFail);

        var outcomes = new[]
        {
            new Outcome { chance = pGreat, text = "You aced it!",
                effect = new Effect { grade = isFinal ? 15 : 12, mood = isFinal ? 15 : 10 } },
            new Outcome { chance = pPass, text = "You passed.",
                effect = new Effect { grade = isFinal ? 5 : 4, mood = 3 } },
            new Outcome { chance = pFail, text = "You failed. That really hurts.",
                effect = new Effect { grade = isFinal ? -20 : -12, mood = isFinal ? -15 : -10 } }
        };

        return new Choice
        {
            label = label,
            effect = baseEffect,
            outcomes = outcomes,
            hint = "Pass chance " + (100 - pFail) + "%"
        };
    }

    public static GameEvent Tuition(CharacterProfile p)
    {
        int amount = p.tuition;
        return new GameEvent
        {
            id = "tuition",
            title = "Fees Due",
            text = "Tuition and living fees of NT$" + amount.ToString("N0") + " are due today.",
            choices = new[]
            {
                new Choice { label = "Pay in full", effect = new Effect { money = -amount } },
                new Choice { label = "Ask family for help", effect = new Effect { money = -amount / 2, mood = -10 } },
                new Choice { label = "Delay payment", effect = new Effect { mood = -5, grade = -3 },
                             sets = "late_fee", hint = "Could cost you later" }
            }
        };
    }
}
