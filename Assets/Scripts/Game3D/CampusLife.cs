using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Content for the "living campus": three friends you can talk to once a day (friendship 0-100),
// and small random encounters that pop up on the paths while you walk around.
// Edit the numbers and text here to rebalance.

// ------------------------------------------------------------------ friends

public class FriendOption
{
    public Choice choice;
    public int friendship;   // how much friendship this option adds
}

public class FriendReward
{
    public int at;           // friendship level that unlocks it
    public string title, text;
    public Effect effect;
}

public class CampusFriend
{
    public string id, name, role;
    public Vector3 position;
    public float yaw;
    public PlayerAppearance look;
    public FriendOption[] options;
    public FriendReward[] rewards;
    public string[] moods;   // greeting by friendship tier: <20, <50, <80, 80+

    // runtime state
    public Place place;
    public TextMeshPro label;
    public int friendship;
    public bool talkedToday;
    public int daysWithoutTalking;
    public readonly HashSet<int> rewardsGiven = new HashSet<int>();

    public string FullName { get { return name + " (" + role + ")"; } }

    public string Greeting()
    {
        int tier = friendship < 20 ? 0 : friendship < 50 ? 1 : friendship < 80 ? 2 : 3;
        return moods[Mathf.Min(tier, moods.Length - 1)];
    }

    public void ResetState()
    {
        friendship = 0;
        talkedToday = false;
        daysWithoutTalking = 0;
        rewardsGiven.Clear();
    }

    static FriendOption O(string label, int friendship, int money = 0, int energy = 0, int grade = 0, int mood = 0)
    {
        return new FriendOption
        {
            friendship = friendship,
            choice = new Choice
            {
                label = label,
                effect = new Effect { money = money, energy = energy, grade = grade, mood = mood },
                hint = "Friendship +" + friendship
            }
        };
    }

    static FriendReward R(int at, string title, string text, int money = 0, int energy = 0, int grade = 0, int mood = 0)
    {
        return new FriendReward { at = at, title = title, text = text, effect = new Effect { money = money, energy = energy, grade = grade, mood = mood } };
    }

    public static List<CampusFriend> All()
    {
        return new List<CampusFriend>
        {
            new CampusFriend
            {
                id = "alex", name = "Alex", role = "Roommate",
                position = CampusWorld.AdministrationCenter + new Vector3(-10f, 0f, 4.5f), yaw = 280f,
                // laid-back roommate: teal tee, jeans, black spiky hair, headphones always on
                look = new PlayerAppearance(skin: 2, hairStyle: 4, hairColor: 0, shirt: 9, pants: 0, body: 1, accessory: 3),
                moods = new[]
                {
                    "Alex looks up from their phone. \"Oh, hey.\"",
                    "Alex grins. \"What's up, roomie?\"",
                    "Alex waves you over. \"Perfect timing, I was bored!\"",
                    "Alex throws an arm around you. \"My favorite roommate!\""
                },
                options = new[]
                {
                    O("Chat for a while", 10, energy: -1, mood: 4),
                    O("Share snacks (NT$60)", 16, money: -60, mood: 5)
                },
                rewards = new[]
                {
                    R(40, "Care Package", "Alex's mom sent a huge box of food, and Alex insists on sharing half with you.", money: 400, energy: 5),
                    R(80, "Best Roommates", "Alex throws you a surprise movie night with all your friends.", energy: 10, mood: 20)
                }
            },
            new CampusFriend
            {
                id = "jamie", name = "Jamie", role = "Senior",
                position = CampusWorld.FountainPosition + new Vector3(-19f, 0f, 7.5f), yaw = 100f, // by the library entrance
                // studious senior: purple shirt, khakis, dark brown bun, glasses
                look = new PlayerAppearance(skin: 1, hairStyle: 3, hairColor: 1, shirt: 4, pants: 2, body: 0, accessory: 1) { model = 1 },
                moods = new[]
                {
                    "Jamie is reading a thick textbook and barely notices you.",
                    "Jamie nods. \"Need help with something?\"",
                    "Jamie smiles. \"Ah, my favorite junior. Studying hard?\"",
                    "Jamie pats the seat next to them. \"Come, I saved you my notes.\""
                },
                options = new[]
                {
                    O("Ask for study tips", 10, energy: -4, grade: 2),
                    O("Buy Jamie a coffee (NT$80)", 18, money: -80, mood: 2)
                },
                rewards = new[]
                {
                    R(40, "Old Exam Papers", "Jamie hands you a folder of last year's exam papers. \"Don't tell anyone.\"", grade: 6),
                    R(80, "Private Tutoring", "Jamie spends a whole evening walking you through the hardest chapters.", grade: 10, mood: 5)
                }
            },
            new CampusFriend
            {
                id = "riley", name = "Riley", role = "Classmate",
                position = CampusWorld.FountainPosition + new Vector3(10.3f, 0f, 3.8f), yaw = 230f,   // by the fountain
                // cheerful classmate: pink top, navy pants, blonde ponytail
                look = new PlayerAppearance(skin: 0, hairStyle: 2, hairColor: 3, shirt: 8, pants: 4, body: 0, accessory: 0) { model = 1 },
                moods = new[]
                {
                    "Riley gives you a polite nod.",
                    "Riley smiles and waves.",
                    "Riley lights up when you walk over.",
                    "Riley seems really, really happy to see you."
                },
                options = new[]
                {
                    O("Small talk", 8, mood: 4),
                    O("Help with homework", 12, energy: -6, grade: 1, mood: 2),
                    O("Invite for bubble tea (NT$130)", 15, money: -130, mood: 8)
                },
                rewards = new[]
                {
                    R(40, "Good Morning", "Riley has started texting you \"good morning\" every day. It's the best part of waking up.", mood: 12),
                    R(80, "Night Market Date", "Riley asks if you want to go to the night market together this weekend... as a date!", mood: 25)
                }
            }
        };
    }
}

// ------------------------------------------------------------------ random encounters

public static class CampusEncounters
{
    static Effect E(int money = 0, int energy = 0, int grade = 0, int mood = 0)
    {
        return new Effect { money = money, energy = energy, grade = grade, mood = mood };
    }

    static Choice C(string label, Effect effect, params Outcome[] outcomes)
    {
        return new Choice { label = label, effect = effect, outcomes = outcomes.Length > 0 ? outcomes : null };
    }

    static Outcome O(int chance, string text, Effect effect)
    {
        return new Outcome { chance = chance, text = text, effect = effect };
    }

    // Not part of the random deck: opened when an e-bike rider actually runs into you.
    public static GameEvent EBikeCrash(bool reckless)
    {
        return new GameEvent
        {
            id = "enc_ebike_crash", title = "Hit by an E-bike!",
            text = (reckless
                       ? "An e-bike comes straight at you - the rider is staring at their phone! "
                       : "An e-bike clips you from behind. ") +
                   "You fall onto the pavement and scrape your knee. The rider gets off and keeps saying sorry.",
            choices = new[]
            {
                C("Ask them to pay for your medicine", E(energy: -4),
                    O(60, "They apologise again, give you NT$300 for the clinic and buy you a drink.", E(money: 300, mood: 2)),
                    O(40, "\"Sorry, I'm late for class!\" They ride off before you can stop them.", E(mood: -6))),
                C("Go to the Health Center (NT$150)", E(money: -150, energy: -2),
                    O(100, "The nurse cleans and bandages your knee. It barely hurts now.", E(energy: 4, mood: 1))),
                C("Report it to Campus Security", E(energy: -3),
                    O(50, "The cameras caught the rider. They have to pay you NT$500 in compensation.", E(money: 500, mood: 5)),
                    O(50, "Security takes a report, but the rider is never found.", E(mood: -3))),
                C("Say it's fine and limp away", E(energy: -8, mood: -3))
            }
        };
    }

    public static List<GameEvent> All()
    {
        return new List<GameEvent>
        {
            new GameEvent
            {
                id = "enc_club", title = "Club Recruiter",
                text = "A club member jumps in front of you with a flyer. \"Board game night! Free pizza! Only NT$100 to join!\"",
                choices = new[]
                {
                    C("Sign up (NT$100)", E(money: -100, mood: 8)),
                    C("Take a flyer and go", E()),
                    C("Pretend you're on a call", E(mood: -1))
                }
            },
            new GameEvent
            {
                id = "enc_wallet", title = "Lost Wallet",
                text = "There's a wallet on the ground with NT$500 inside and a student ID.",
                choices = new[]
                {
                    C("Hand it in", E(energy: -2, mood: 6),
                        O(40, "The owner finds you later and treats you to lunch!", E(energy: 4, mood: 6)),
                        O(60, "", E())),
                    C("Keep the cash", E(money: 500, mood: -5),
                        O(30, "Someone saw you take it. Word gets around...", E(mood: -10)),
                        O(70, "", E()))
                }
            },
            new GameEvent
            {
                id = "enc_busker", title = "Street Musician",
                text = "Someone is playing guitar by the path. It's actually really good.",
                choices = new[]
                {
                    C("Tip NT$50", E(money: -50, mood: 6)),
                    C("Stop and listen", E(energy: -1, mood: 3)),
                    C("Keep walking", E())
                }
            },
            new GameEvent
            {
                id = "enc_samples", title = "Free Samples",
                text = "A new snack brand is handing out free samples. The line is short.",
                choices = new[]
                {
                    C("Grab one", E(energy: 3, mood: 2)),
                    C("Grab three", E(energy: 4, mood: 3),
                        O(30, "The staff give you a look. Awkward.", E(mood: -4)),
                        O(70, "", E())),
                    C("No thanks", E())
                }
            },
            new GameEvent
            {
                id = "enc_notes", title = "Classmate in Trouble",
                text = "A classmate missed the last lecture and asks if you can help them catch up.",
                choices = new[]
                {
                    C("Study together", E(energy: -4, grade: 3, mood: 2)),
                    C("Send them your notes", E(mood: 2)),
                    C("Say you're busy", E(mood: -2))
                }
            },
            new GameEvent
            {
                id = "enc_survey", title = "Paid Survey",
                text = "A grad student offers NT$100 for a 15-minute survey.",
                choices = new[]
                {
                    C("Do the survey", E(money: 100, energy: -3)),
                    C("No time", E())
                }
            },
            new GameEvent
            {
                id = "enc_cat", title = "Campus Cat",
                text = "The famous campus cat is sitting in the middle of the path, staring at you.",
                choices = new[]
                {
                    C("Pet the cat", E(mood: 4),
                        O(80, "It purrs. Your day just got better.", E(mood: 4)),
                        O(20, "It scratches you and runs off.", E(mood: -5))),
                    C("Buy it a treat (NT$40)", E(money: -40, mood: 9)),
                    C("Walk around it", E())
                }
            },
            new GameEvent
            {
                id = "enc_bike", title = "Watch Out!",
                text = "A bike comes flying around the corner straight at you!",
                choices = new[]
                {
                    C("Dodge left", E(),
                        O(70, "Close call! Your heart is pounding.", E(mood: -1)),
                        O(30, "You trip and scrape your knee.", E(energy: -8, mood: -3))),
                    C("Freeze", E(),
                        O(50, "The rider swerves just in time and apologizes.", E(mood: 1)),
                        O(50, "Crash. Nobody is badly hurt, but ouch.", E(energy: -10, mood: -4)))
                }
            },
            new GameEvent
            {
                id = "enc_rain", title = "Sudden Rain",
                text = "Dark clouds roll in and it starts pouring. A shop nearby sells umbrellas for NT$150.",
                choices = new[]
                {
                    C("Buy an umbrella (NT$150)", E(money: -150)),
                    C("Run for it", E(),
                        O(60, "You get soaked and start sneezing.", E(energy: -8, mood: -3)),
                        O(40, "You make it with only slightly wet shoes.", E()))
                }
            }
        };
    }
}
