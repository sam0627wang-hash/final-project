using System.Collections.Generic;
using UnityEngine;

// Builds the daily "cards" in code: three meal cards, and (for the working student) a work-hours card.
// They reuse the same event card UI, so the stat preview on each button works automatically.
public static class DayCards
{
    static Choice C(string label, int money = 0, int energy = 0, int grade = 0, int mood = 0)
    {
        return new Choice
        {
            label = label,
            effect = new Effect { money = money, energy = energy, grade = grade, mood = mood }
        };
    }

    public static GameEvent Meal(string kind, CharacterProfile p, bool includeConvenienceStore = true)
    {
        var list = new List<Choice>();

        switch (kind)
        {
            case "Breakfast":
                list.Add(C("Skip it", energy: -5, mood: -2));
                if (includeConvenienceStore) list.Add(C("Convenience store", money: -60, energy: 2));
                list.Add(C("Breakfast shop", money: -90, energy: 4, mood: 3));
                if (p.homeMeals) list.Add(C("Eat at home", energy: 3, mood: 3));
                break;

            case "Lunch":
                list.Add(C("Skip it", energy: -8, mood: -3));
                list.Add(C("Cafeteria", money: -80, energy: 4));
                list.Add(C("Restaurant", money: -150, energy: 6, mood: 5));
                break;

            default: // Dinner
                list.Add(C("Skip it", energy: -8, mood: -4));
                if (includeConvenienceStore) list.Add(C("Instant noodles", money: -40, energy: 1, mood: -3));
                list.Add(C("Set meal", money: -100, energy: 4));
                list.Add(C("Restaurant", money: -200, energy: 6, mood: 6));
                if (p.homeMeals) list.Add(C("Eat at home", energy: 6, mood: 4));
                break;
        }

        return new GameEvent
        {
            id = "meal_" + kind,
            title = kind,
            text = "What are you having for " + kind.ToLower() + "?",
            choices = list.ToArray()
        };
    }

    public static GameEvent Work(CharacterProfile p)
    {
        var list = new List<Choice>();

        // 0 hours = a day off
        list.Add(C("Day off", energy: 4, mood: 2));

        for (int h = 2; h <= p.maxWorkHours; h += 2)
        {
            list.Add(C(
                h + " hours",
                money: h * p.hourlyWage,
                energy: -h * p.energyLossPerHour,
                grade: -Mathf.RoundToInt(h * p.gradeLossPerHour)
            ));
        }

        return new GameEvent
        {
            id = "work_hours",
            title = "Part-Time Work",
            text = "Your wage is NT$" + p.hourlyWage + " an hour. The more you work, the less time you have to study.",
            choices = list.ToArray()
        };
    }
}
