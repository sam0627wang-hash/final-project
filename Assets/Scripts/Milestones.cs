using System.Collections.Generic;
using UnityEngine;

// A 30-day game has exams on days 10, 20 and 30, with tuition due on day 21.
public static class Milestones
{
    public enum Kind { None, LinearAlgebra, Calculus, Programming, Tuition }

    static readonly Kind[] Exams = { Kind.LinearAlgebra, Kind.Calculus, Kind.Programming };
    public static int ExamCount(int total) => Mathf.Clamp(total, 0, Exams.Length);

    // Keep one exam at the end of each third of the month. Shorter test games use
    // as many distinct exam dates as fit, ending with the programming exam.
    static Kind ScheduledExam(int day, int total)
    {
        int count = ExamCount(total);
        for (int i = 0; i < count; i++)
            if (day == Mathf.RoundToInt(total * ((i + 1f) / count)))
                return Exams[Exams.Length - count + i];
        return Kind.None;
    }

    public static int TuitionDay(int total)
    {
        int preferred = Mathf.Max(1, Mathf.RoundToInt(total * 2f / 3f));
        // Prefer the first free day after the original due date.
        for (int day = preferred; day <= total; day++)
            if (ScheduledExam(day, total) == Kind.None) return day;
        for (int day = preferred - 1; day >= 1; day--)
            if (ScheduledExam(day, total) == Kind.None) return day;
        return 0;
    }

    public static Kind Today(int day, int total)
    {
        if (day < 1 || day > total) return Kind.None;
        Kind exam = ScheduledExam(day, total);
        if (exam != Kind.None) return exam;
        return day == TuitionDay(total) ? Kind.Tuition : Kind.None;
    }

    public static bool IsExam(Kind kind) =>
        kind == Kind.LinearAlgebra || kind == Kind.Calculus || kind == Kind.Programming;

    public static string Name(Kind kind)
    {
        switch (kind)
        {
            case Kind.LinearAlgebra: return "線性代數期中考";
            case Kind.Calculus: return "微積分期中考";
            case Kind.Programming: return "程式設計期末考";
            case Kind.Tuition: return "繳費日";
            default: return "";
        }
    }

    public static string Countdown(int day, int total, bool todayCompleted = false)
    {
        for (int date = todayCompleted ? day + 1 : day; date <= total; date++)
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
        bool isFinal = kind == Kind.Programming;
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
                   " 分，遊戲就會提前結束。及格後 Grade 重置為 " + StatsModel.ExamResetGrade +
                   "。\n目前 Grade：" + s.Grade,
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
            new Outcome { chance = pGreat, text = "You did great on the test!",
                effect = new Effect { grade = isFinal ? 15 : 12, mood = isFinal ? 15 : 10 } },
            new Outcome { chance = pPass, text = "The test went fairly well.",
                effect = new Effect { grade = isFinal ? 5 : 4, mood = 3 } },
            new Outcome { chance = pFail, text = "The test went badly.",
                effect = new Effect { grade = isFinal ? -20 : -12, mood = isFinal ? -15 : -10 } }
        };

        int passChance = 0;
        foreach (var outcome in outcomes)
            if (s.Grade + baseEffect.grade + outcome.effect.grade >= StatsModel.MinimumGrade)
                passChance += outcome.chance;

        return new Choice
        {
            label = label,
            effect = baseEffect,
            outcomes = outcomes,
            hint = "Pass chance " + passChance + "%"
        };
    }

    public static string PassedExamText(int examGrade) =>
        "本次考試成績 " + examGrade + " 分（及格）。\nGrade 已重置為 " + StatsModel.ExamResetGrade + "。";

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
