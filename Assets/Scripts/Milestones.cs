using System.Collections.Generic;
using UnityEngine;

// In a 30-day game, exams are on days 10, 13, 16 and 30. Fees are due on day 20.
public static class Milestones
{
    public enum Kind { None, LinearAlgebra, Calculus, Programming, Tuition, Final }

    static readonly Kind[] Midterms = { Kind.LinearAlgebra, Kind.Calculus, Kind.Programming };
    public static int TuitionDay(int total) { return Mathf.Max(1, Mathf.RoundToInt(total * 2f / 3f)); }

    public static Kind Today(int day, int total)
    {
        if (day < 1 || day > total) return Kind.None;
        if (day == total) return Kind.Final;

        int tuition = TuitionDay(total);
        if (day == tuition) return Kind.Tuition;

        // Use the open slots before finals, skipping the tuition date and reserving one slot per remaining exam.
        int slots = total - 1 - (tuition < total ? 1 : 0);
        int examCount = Mathf.Min(Midterms.Length, slots);
        int slot = 0;
        for (int i = 0; i < examCount; i++)
        {
            int preferred = Mathf.RoundToInt(total * ((10f + 3f * i) / 30f));
            if (preferred >= tuition && tuition < total) preferred--;
            slot = Mathf.Clamp(preferred, slot + 1, slots - (examCount - 1 - i));
            int examDay = slot >= tuition && tuition < total ? slot + 1 : slot;
            if (day == examDay) return Midterms[i];
        }
        return Kind.None;
    }

    public static bool IsMidterm(Kind kind) =>
        kind == Kind.LinearAlgebra || kind == Kind.Calculus || kind == Kind.Programming;

    public static string Name(Kind kind)
    {
        switch (kind)
        {
            case Kind.LinearAlgebra: return "線性代數期中考";
            case Kind.Calculus: return "微積分期中考";
            case Kind.Programming: return "程式設計期中考";
            case Kind.Tuition: return "繳費日";
            case Kind.Final: return "期末考";
            default: return "";
        }
    }

    public static string Countdown(int day, int total)
    {
        for (int date = day; date <= total; date++)
        {
            var kind = Today(date, total);
            if (kind != Kind.None)
                return Name(kind) + (date == day ? " · 今天" : " · " + (date - day) + " 天後") +
                       (kind == Kind.Tuition ? "" : "（需 Grade " + StatsModel.MinimumGrade + "）");
        }
        return "";
    }

    // Built at the moment it is shown, so the pass chance uses your current stats.
    public static GameEvent Exam(Kind kind, StatsModel s)
    {
        bool isFinal = kind == Kind.Final;
        var choices = new List<Choice>
        {
            ExamChoice("Study all night", 20, new Effect { energy = -20, mood = -5 }, s, isFinal),
            ExamChoice("Review key points", 10, new Effect { energy = -8 }, s, isFinal),
            ExamChoice("Wing it", 0, new Effect { mood = 3 }, s, isFinal)
        };

        string scope;
        switch (kind)
        {
            case Kind.LinearAlgebra: scope = "這次考矩陣運算、線性方程組和向量空間。"; break;
            case Kind.Calculus: scope = "這次考極限、導數和基本積分。"; break;
            case Kind.Programming: scope = "這次考條件判斷、迴圈和函式。"; break;
            default: scope = "今天是期末考。"; break;
        }

        return new GameEvent
        {
            id = isFinal ? "final_exam" : "midterm_" + kind.ToString().ToLowerInvariant(),
            title = Name(kind),
            text = scope + "\n選擇考前準備方式。考完會結算成績：Grade 未達 " + StatsModel.MinimumGrade +
                   " 分，遊戲就會提前結束。\n目前 Grade：" + s.Grade,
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
