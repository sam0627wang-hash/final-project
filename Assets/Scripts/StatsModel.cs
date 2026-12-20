using UnityEngine;

// The four stats and how they change. Independent of any UI.
public class StatsModel
{
    public const int MaxMoney = 30000;
    public const int MaxStat = 100;
    public const int MinimumGrade = 60;   // checked only after the scheduled exams
    public const int ExamResetGrade = 40;

    public int Money = 12000;
    public int Energy = 80;
    public int Grade = 60;
    public int Mood = 70;

    public int TotalSpent; // total spending, shown on the ending screen
    public int? LastExamGrade { get; private set; }
    public int FinalGrade => LastExamGrade ?? Grade;

    public StatsModel() { }

    public StatsModel(CharacterProfile p)
    {
        Money = p.money;
        Energy = p.energy;
        Grade = p.grade;
        Mood = p.mood;
    }

    // A copy, used by the day planner to preview a plan without changing the real stats
    public StatsModel Clone()
    {
        return (StatsModel)MemberwiseClone();
    }

    public void Apply(Effect e)
    {
        if (e == null) return;
        if (e.money < 0) TotalSpent += -e.money;
        Money = Mathf.Min(Money + e.money, MaxMoney);
        Energy = Mathf.Clamp(Energy + e.energy, 0, MaxStat);
        Grade = Mathf.Clamp(Grade + e.grade, 0, MaxStat);
        Mood = Mathf.Clamp(Mood + e.mood, 0, MaxStat);
    }

    // Exams are graded on the spot: Grade must be at least 60
    // or the game ends early. Returns null if you passed, otherwise the reason.
    public string GradeCheck(string examName)
    {
        if (Grade >= MinimumGrade) return null;
        return examName + "結算：你的 Grade 只有 " + Grade + "，未達及格門檻 " + MinimumGrade + "，遊戲提前結束。";
    }

    public string CompleteExam(string examName)
    {
        string fail = GradeCheck(examName);
        if (fail != null) return fail;

        LastExamGrade = Grade;
        Grade = ExamResetGrade;
        return null;
    }

    // Returns null if still alive, otherwise the reason you failed (Grade is checked separately, at exams)
    public string CheckFail()
    {
        if (Money <= 0) return "You ran out of money and had to go home early.";
        if (Energy <= 0) return "You collapsed from exhaustion and ended up in the hospital.";
        if (Mood <= 0) return "Your mood hit rock bottom and you decided to take time off.";
        return null;
    }
}
