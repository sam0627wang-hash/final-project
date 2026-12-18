using System;

// Starting conditions and daily rules for the three characters.
// Edit the numbers in All() to rebalance.
[Serializable]
public class CharacterProfile
{
    public string id;            // used by the "only" field in event cards
    public string displayName;
    public string description;
    public int money, energy, grade, mood;

    public int dailyEnergyCost;  // fixed daily energy drain (e.g. the commute). No fixed money cost.
    public bool homeMeals;       // can eat breakfast and dinner at home for free
    public int tuition;          // fees due on the "Fees Due" day
    public int busFare;          // paid for every bus ride (commuter): to campus in the morning, home in the evening

    // Part-time work (set hourlyWage > 0 to enable the "how many hours to work" row)
    public int hourlyWage;
    public int maxWorkHours;
    public float gradeLossPerHour;
    public int energyLossPerHour;

    public string Summary()
    {
        string s = "[" + displayName + "] " + description + "\nStarting money " + money;
        if (hourlyWage > 0) s += "   Wage NT$" + hourlyWage + "/hour";
        if (homeMeals) s += "   Free meals at home";
        if (busFare > 0) s += "   Bus NT$" + busFare + "/ride";
        return s;
    }

    public static CharacterProfile[] All()
    {
        return new[]
        {
            new CharacterProfile
            {
                id = "renter", displayName = "Renter",
                description = "Lives away from home. Pays for every meal, but has total freedom.",
                money = 20000, energy = 80, grade = 40, mood = 65,
                dailyEnergyCost = 2, homeMeals = false, tuition = 3000,
                hourlyWage = 0
            },
            new CharacterProfile
            {
                id = "commuter", displayName = "Commuter",
                description = "Lives with family. Home-cooked meals are free, but the commute is exhausting.",
                money = 15000, energy = 70, grade = 40, mood = 75,
                dailyEnergyCost = 4, homeMeals = true, tuition = 1500, busFare = 50,
                hourlyWage = 0
            },
            new CharacterProfile
            {
                id = "worker", displayName = "Working Student",
                description = "Pays their own way. Choose a job and work to earn money (NT$200 per hour), but studying time suffers.",
                money = 5000, energy = 70, grade = 40, mood = 60,
                dailyEnergyCost = 2, homeMeals = false, tuition = 2000,
                hourlyWage = 200, maxWorkHours = 8, gradeLossPerHour = 0.5f, energyLossPerHour = 3
            }
        };
    }
}
