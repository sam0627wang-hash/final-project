using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// One day:
//   1. "Plan Your Day" page: breakfast, lunch, dinner (+ work hours for the working student), one Confirm
//   2. One event card: a follow-up from yesterday, a big day (midterm / fees / final), or a random card
//   3. Choices can have random outcomes (shown on a result card) and can set flags for follow-ups
// At the end: a score and a local leaderboard.
public class GameManager : MonoBehaviour
{
    [Header("Game Settings")]
    public int totalDays = 30;

    [Header("Data & UI")]
    public EventDatabase database;
    public EventCardUI cardUI;
    public CharacterSelectUI characterUI;
    public StatBarUI moneyBar, energyBar, gradeBar, moodBar;
    public TMP_Text dayText;

    [Header("Ending Screen")]
    public GameObject endingPanel;
    public TMP_Text endingTitle;
    public TMP_Text endingBody;
    [Tooltip("OPTIONAL. If empty, the leaderboard is added under the ending text.")]
    public TMP_Text leaderboardText;

    StatsModel stats;
    CharacterProfile profile;
    MealPlannerUI planner;
    SoundFx sfx;                 // optional, found automatically if the component is on this object
    string playerName = "Player";
    int day;

    // chain flags: set by a choice today, used to pick tomorrow's event
    readonly HashSet<string> flags = new HashSet<string>();

    // what the bars showed last time (to float "+/-" numbers)
    bool hasShown;
    int shownMoney, shownEnergy, shownGrade, shownMood;

    void Start()
    {
        sfx = GetComponent<SoundFx>();

        endingPanel.SetActive(false);
        cardUI.gameObject.SetActive(false);
        dayText.text = "";

        // the day planner builds itself; it copies the look of the event card
        var cardImage = cardUI.GetComponent<Image>();
        Color panelColor = cardImage != null ? cardImage.color : new Color(0.96f, 0.94f, 0.9f);
        planner = MealPlannerUI.Create(cardUI.transform.parent, cardUI.choiceButtonPrefab, panelColor, endingPanel.transform);

        characterUI.Show(CharacterProfile.All(), StartGame);
    }

    void StartGame(CharacterProfile picked)
    {
        profile = picked;
        playerName = characterUI.PlayerName;
        stats = new StatsModel(profile);
        flags.Clear();
        database.SetCharacter(profile.id);
        hasShown = false;
        day = 0;
        NextDay();
    }

    // ---------------------------------------------------------------- day flow

    void NextDay()
    {
        day++;
        if (day > totalDays)
        {
            ShowEnding(null);
            return;
        }

        // the only automatic daily change: energy (e.g. the commute). No fixed money cost.
        stats.Apply(new Effect { energy = -profile.dailyEnergyCost });
        RefreshUI();
        StartCoroutine(Pulse(dayText.transform));

        string fail = stats.CheckFail();
        if (fail != null) { ShowEnding(fail); return; }

        ShowPlanner();
    }

    void ShowPlanner()
    {
        cardUI.gameObject.SetActive(false);

        var slots = new List<GameEvent>();
        slots.Add(DayCards.Meal("Breakfast", profile));
        if (profile.hourlyWage > 0) slots.Add(DayCards.Work(profile));
        slots.Add(DayCards.Meal("Lunch", profile));
        slots.Add(DayCards.Meal("Dinner", profile));

        planner.Show(slots, stats, OnPlanConfirmed);
    }

    void OnPlanConfirmed(List<Choice> chosen)
    {
        if (sfx != null) sfx.Click();

        // apply in order; stop at the first failure
        foreach (var c in chosen)
        {
            stats.Apply(c.effect);
            string fail = stats.CheckFail();
            if (fail != null)
            {
                RefreshUI();
                ShowEnding(fail);
                return;
            }
        }
        RefreshUI();
        ShowDayEvent();
    }

    void ShowDayEvent()
    {
        GameEvent ev;
        var milestone = Milestones.Today(day, totalDays);
        switch (milestone)
        {
            case Milestones.Kind.LinearAlgebra:
            case Milestones.Kind.Calculus:
            case Milestones.Kind.Programming: ev = Milestones.Exam(milestone, stats); break;
            case Milestones.Kind.Tuition: ev = Milestones.Tuition(profile); break;
            default:
                ev = database.DrawFollowUp(flags);   // yesterday's choices come back to haunt you
                if (ev == null) ev = database.Draw();
                break;
        }

        // flags only last until today's event; today's choices may set new ones for tomorrow
        flags.Clear();

        if (ev == null)
        {
            Debug.LogError("No event available to draw");
            NextDay();
            return;
        }
        cardUI.Show(ev, OnEventChoice);
    }

    void OnEventChoice(Choice choice)
    {
        if (sfx != null) sfx.Click();

        stats.Apply(choice.effect);

        // random outcome (optional)
        Outcome outcome = RollOutcome(choice.outcomes);
        if (outcome != null)
        {
            stats.Apply(outcome.effect);
            if (!string.IsNullOrEmpty(outcome.sets)) flags.Add(outcome.sets);
        }

        // chain flag (optional)
        if (!string.IsNullOrEmpty(choice.sets) && (choice.setChance <= 0 || Random.Range(0, 100) < choice.setChance))
            flags.Add(choice.sets);

        string fail = stats.CheckFail();
        int? examGrade = null;
        var milestone = Milestones.Today(day, totalDays);
        if (fail == null && Milestones.IsExam(milestone))
        {
            fail = stats.CompleteExam(Milestones.Name(milestone));
            if (fail == null) examGrade = stats.LastExamGrade;
            else if (outcome != null && !string.IsNullOrEmpty(outcome.text))
                fail = outcome.text + "\n" + fail;
        }
        RefreshUI(examGrade);
        if (fail != null) { ShowEnding(fail); return; }

        if (examGrade.HasValue || (outcome != null && !string.IsNullOrEmpty(outcome.text)))
        {
            string body = outcome != null ? outcome.text : "";
            if (outcome != null)
            {
                string effectLine = EffectText.Format(outcome.effect, cardUI.resultGainColor, cardUI.resultLossColor);
                if (effectLine != "") body += "\n\n" + effectLine;
            }
            if (examGrade.HasValue) body += "\n\n" + Milestones.PassedExamText(examGrade.Value);
            string title = examGrade.HasValue ? "考試及格" : ResultTitle(outcome.effect);
            cardUI.ShowResult(title, body.Trim(), NextDay);
        }
        else
        {
            NextDay();
        }
    }

    // picks one outcome by weight; returns null if there are none
    Outcome RollOutcome(Outcome[] outcomes)
    {
        if (outcomes == null || outcomes.Length == 0) return null;

        int total = 0;
        foreach (var o in outcomes) total += Mathf.Max(0, o.chance);
        if (total <= 0) return null;

        int roll = Random.Range(0, total);
        foreach (var o in outcomes)
        {
            roll -= Mathf.Max(0, o.chance);
            if (roll < 0) return o;
        }
        return outcomes[outcomes.Length - 1];
    }

    string ResultTitle(Effect e)
    {
        int net = e.money / 100 + e.energy + e.grade + e.mood;
        if (net > 0) return "Good news!";
        if (net < 0) return "Bad luck...";
        return "Result";
    }

    // ---------------------------------------------------------------- UI

    void RefreshUI(int? examGrade = null)
    {
        string text = profile.displayName + "   Day " + Mathf.Min(day, totalDays) + " / " + totalDays;
        string countdown = Milestones.Countdown(day, totalDays, examGrade.HasValue);
        if (countdown != "") text += "   |   " + countdown;
        dayText.text = text;

        moneyBar.SetValue(stats.Money, StatsModel.MaxMoney);
        energyBar.SetValue(stats.Energy, StatsModel.MaxStat);
        gradeBar.SetValue(stats.Grade, StatsModel.MaxStat);
        moodBar.SetValue(stats.Mood, StatsModel.MaxStat);

        if (hasShown)
        {
            int dMoney = stats.Money - shownMoney;
            int dEnergy = stats.Energy - shownEnergy;
            int dGrade = (examGrade ?? stats.Grade) - shownGrade;
            int dMood = stats.Mood - shownMood;

            moneyBar.PopDelta(dMoney);
            energyBar.PopDelta(dEnergy);
            gradeBar.PopDelta(dGrade);
            moodBar.PopDelta(dMood);

            if (sfx != null)
            {
                int net = dMoney / 100 + dEnergy + dGrade + dMood;
                if (net > 0) sfx.Good();
                else if (net < 0) sfx.Bad();
            }
        }

        shownMoney = stats.Money;
        shownEnergy = stats.Energy;
        shownGrade = stats.Grade;
        shownMood = stats.Mood;
        hasShown = true;
    }

    IEnumerator Pulse(Transform t)
    {
        float time = 0f;
        const float duration = 0.35f;
        while (time < duration)
        {
            time += Time.deltaTime;
            float k = Mathf.Clamp01(time / duration);
            t.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, k);
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    // ---------------------------------------------------------------- ending, score, leaderboard

    int ComputeScore(bool survived, int daysLived)
    {
        int grade = survived ? stats.FinalGrade : stats.Grade;
        int score = daysLived * 10 + grade * 3 + stats.Mood * 2 + stats.Energy + stats.Money / 200;
        if (survived) score += 200;
        return Mathf.Max(0, score);
    }

    void ShowEnding(string failReason)
    {
        cardUI.gameObject.SetActive(false);
        if (planner != null) planner.Hide();
        endingPanel.SetActive(true);

        bool survived = failReason == null;
        int daysLived = survived ? totalDays : Mathf.Min(day, totalDays);
        int score = ComputeScore(survived, daysLived);

        var entry = new ScoreEntry
        {
            name = playerName,
            character = profile.displayName,
            score = score,
            days = daysLived,
            survived = survived
        };
        int rank;
        var board = Leaderboard.Add(entry, out rank);

        string summary;
        if (!survived)
        {
            endingTitle.text = "Game Over";
            summary = profile.displayName + "\n" + failReason + "\n\nYou lasted until day " + daysLived;
            if (sfx != null) sfx.GameOver();
        }
        else
        {
            string title;
            if (stats.FinalGrade >= 80 && stats.Mood >= 60) title = "Life Winner";
            else if (stats.FinalGrade >= 80) title = "Overachiever (a bit tired)";
            else if (stats.Mood >= 80) title = "Happy-Go-Lucky";
            else if (stats.Money >= 5000) title = "Frugal Master";
            else title = "Made It Through the Month";

            endingTitle.text = "Monthly Summary: " + title;
            summary =
                "Character: " + profile.displayName + "\n" +
                "Money left: " + stats.Money + "   Total spent: " + stats.TotalSpent + "\n" +
                "Energy: " + stats.Energy + "   Grade: " + stats.FinalGrade + "   Mood: " + stats.Mood;
            if (sfx != null) sfx.Win();
        }

        summary += "\n\nScore: " + score + "     Rank: " + rank + " / " + Mathf.Max(board.Count, rank);

        string boardText = BuildBoard(board, entry, rank);
        if (leaderboardText != null)
        {
            endingBody.text = summary;
            leaderboardText.text = boardText;
        }
        else
        {
            endingBody.text = summary + "\n\n" + boardText;
        }
    }

    string BuildBoard(List<ScoreEntry> board, ScoreEntry me, int rank)
    {
        var sb = new StringBuilder("LEADERBOARD\n");
        int shown = Mathf.Min(5, board.Count);
        for (int i = 0; i < shown; i++)
            sb.AppendLine(BoardLine(i + 1, board[i], board[i] == me));

        if (rank > shown)
        {
            sb.AppendLine("...");
            sb.AppendLine(BoardLine(rank, me, true));
        }
        return sb.ToString().TrimEnd();
    }

    string BoardLine(int rank, ScoreEntry e, bool mine)
    {
        string result = e.survived ? "survived" : "day " + e.days;
        string text = rank + ". " + e.name + "   " + e.score + "   (" + e.character + ", " + result + ")";
        return mine ? "<color=#F2B134>" + text + "   <- you</color>" : text;
    }

    // Hook this to the Restart button (goes back to character select)
    public void Restart()
    {
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    // Right-click the component header in the Inspector -> "Clear Leaderboard"
    [ContextMenu("Clear Leaderboard")]
    void ClearLeaderboard()
    {
        Leaderboard.Clear();
        Debug.Log("Leaderboard cleared");
    }
}
