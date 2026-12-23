"""
Monte Carlo balance check for CCU Campus Life Simulator.

Re-implements the game's month rules (from CharacterProfile.cs, DayCards.cs, Campus3DGame.cs,
Milestones.cs, StatsModel.cs, WeatherSystem.cs, Achievements.cs and the event-card JSON files)
and plays many months per character with fixed strategies, then reports how often each
character survives and reaches the Saving Master ending, under the original rules and under
the rebalanced rules now in the game (see RULES below).

Usage:  python Tools/balance_sim.py Assets/Resources/EventCards [runs]

Not modelled (optional side activities the strategies never use): friends, billiards,
random encounters on campus, the e-bike, getting soaked while walking.
"""
import json, random, statistics, sys, os

EVENT_DIR = sys.argv[1] if len(sys.argv) > 1 else "."
RUNS = int(sys.argv[2]) if len(sys.argv) > 2 else 1000

# Two rule sets: the original one and the rebalanced one we adopted.
#   original:   Commuter starts with NT$15,000; Saving Master = money left >= 60% of starting money;
#               money score = 50 x (money left / starting money), at most 100
#   rebalanced: Renter starts with NT$22,000 (pays for every meal), Commuter with NT$17,000 (pays NT$100 a day
#               for the bus); Saving Master and the money score both compare money left with
#               starting money + wages earned
RULES = {"original": dict(start={"renter": 20000, "commuter": 15000, "worker": 5000}, with_wages=False),
         "rebalanced": dict(start={"renter": 22000, "commuter": 17000, "worker": 5000}, with_wages=True)}

PROFILES = {
    "renter":   dict(name="Renter",          money=20000, energy=80, grade=40, mood=65, daily=2, home=False, bus=0,  wage=0),
    "commuter": dict(name="Commuter",        money=15000, energy=70, grade=40, mood=75, daily=4, home=True,  bus=50, wage=0),
    "worker":   dict(name="Working Student", money=5000,  energy=70, grade=40, mood=60, daily=2, home=False, bus=0,  wage=200),
}
MAX_WORK, ENERGY_PER_H, GRADE_PER_H = 6, 3, 0.5
UMBRELLA = 199
WEATHER = [("Sunny", 30), ("Hot", 18), ("Cloudy", 20), ("Showers", 16), ("Rain", 10), ("Storm", 6)]
MORNING = {"Sunny": dict(mood=2), "Hot": dict(energy=-4), "Rain": dict(mood=-2), "Storm": dict(mood=-4)}
RAINY = {"Showers", "Rain", "Storm"}
EXAM_DAYS = {10: False, 20: False, 30: True}   # day -> is final

# meal options as (money, energy, mood). Card options from DayCards.Meal, plus Big Eat Street food.
BREAKFAST_CARD = [(-90, 4, 3)]                                  # breakfast shop (no convenience store in 3D)
LUNCH_CARD = [(-80, 4, 0), (-150, 6, 5)]                        # cafeteria, restaurant
DINNER_CARD = [(-100, 4, 0), (-200, 6, 6)]                      # set meal (cafeteria), restaurant
HOME_BREAKFAST, HOME_DINNER = (0, 3, 3), (0, 6, 4)
STREET = [(-30, 3, 4), (-40, 6, 3), (-65, 7, 4), (-45, 6, 4), (-55, 8, 4), (-35, 0, 4), (-80, 3, 6), (-40, 1, 4),
          (-60, 3, 5), (-65, 6, 3), (-75, 7, 4), (-50, 1, 5), (-65, 2, 6), (-145, 12, 5), (-130, 10, 4),
          (-125, 10, 5), (-70, 7, 3), (-40, 5, 3), (-40, 1, 4), (-65, 7, 3), (-25, 0, 3), (-85, 8, 4),
          (-90, 9, 4), (-95, 9, 4), (-50, 6, 3)]
CHEAP_MEAL = (-40, 6, 3)   # 蛋餅 on Big Eat Street: the cheapest meal that still gives real energy


def load_events():
    events = []
    for f in ("events_en.json", "events_char_en.json", "events_chain.json"):
        with open(os.path.join(EVENT_DIR, f), encoding="utf-8-sig") as fh:
            events += json.load(fh)["events"]
    return events


EVENTS = load_events()


class Run:
    def __init__(self, pid, strategy, rng, rules="original"):
        p = dict(PROFILES[pid])
        p["money"] = RULES[rules]["start"][pid]
        self.rules = RULES[rules]
        self.pid, self.p, self.strat, self.r = pid, p, strategy, rng
        self.money, self.energy, self.grade, self.mood = p["money"], p["energy"], p["grade"], p["mood"]
        self.last_exam = None
        self.work_hours = 0
        self.deck, self.flags = [], set()
        self.has_umbrella = False
        self.mom_helped = False
        self.tomorrow = self.roll_weather()
        self.fail = None

    # --- StatsModel.Apply / CheckFail ---
    def apply(self, money=0, energy=0, grade=0, mood=0):
        self.money = min(self.money + money, 30000)
        self.energy = max(0, min(100, self.energy + energy))
        self.grade = max(0, min(100, self.grade + grade))
        self.mood = max(0, min(100, self.mood + mood))

    def apply_eff(self, e):
        if e: self.apply(e.get("money", 0), e.get("energy", 0), e.get("grade", 0), e.get("mood", 0))

    def check_fail(self):
        if self.money <= 0: return "Back Home Broke"
        if self.energy <= 0: return "Hospital Stay"
        if self.mood <= 0: return "Taking a Break"
        return None

    def roll_weather(self):
        x = self.r.randrange(100)
        for k, w in WEATHER:
            x -= w
            if x < 0: return k

    # --- EventDatabase ---
    def allowed(self, e):
        return not e.get("only") or self.pid in [s.strip() for s in e["only"].split(",")]

    def draw(self):
        if not self.deck:
            self.deck = [e for e in EVENTS if not e.get("requires") and self.allowed(e)]
            self.r.shuffle(self.deck)
        return self.deck.pop(0) if self.deck else None

    def fits_today(self, e, today):
        if e["id"] == "e014": return False                      # Flat Tire needs an e-bike (never bought here)
        if e["id"] == "y05": return today in RAINY and not self.has_umbrella
        return True

    def pick_event(self, today):
        ev = None
        if self.flags:
            m = [e for e in EVENTS if e.get("requires") in self.flags and self.allowed(e)]
            if m: ev = self.r.choice(m)
        tries = 0
        while ev is None and tries < 8:
            ev = self.draw()
            if ev is not None and not self.fits_today(ev, today): ev = None
            tries += 1
        if ev is None: ev = self.draw()
        self.flags = set()
        return ev

    # --- strategy decisions ---
    def choose(self, options, key_money):
        """options: list of (money, energy, mood) or dicts; returns one."""
        if self.strat == "frugal":
            return key_money(options)
        return self.r.choice(options)

    def meal(self, kind, late=False):
        p = self.p
        if self.strat == "frugal":
            if p["home"] and kind == "breakfast": m = HOME_BREAKFAST
            elif p["home"] and kind == "dinner": m = HOME_DINNER
            else: m = CHEAP_MEAL
        elif self.strat == "moderate":
            # sensible everyday player: the cheaper card option or a mid-priced street meal, never a restaurant
            if p["home"] and kind in ("breakfast", "dinner"): m = HOME_BREAKFAST if kind == "breakfast" else HOME_DINNER
            else:
                card = {"breakfast": BREAKFAST_CARD[0], "lunch": LUNCH_CARD[0], "dinner": DINNER_CARD[0]}[kind]
                mid = [o for o in STREET if 45 <= -o[0] <= 95 and o[1] >= 6]
                m = self.r.choice(mid) if (late and kind == "dinner") or self.r.random() < 0.5 else card
        else:
            opts = list(STREET)   # any Big Eat Street shop counts as the meal
            if kind == "breakfast": opts += BREAKFAST_CARD + ([HOME_BREAKFAST] if p["home"] else [])
            if kind == "lunch": opts += LUNCH_CARD
            if kind == "dinner":
                opts += ([] if late else [DINNER_CARD[0]]) + [DINNER_CARD[1]] + ([HOME_DINNER] if p["home"] else [])
            # a typical player picks a place on the card about half the time, a street shop otherwise
            card = [o for o in opts if o not in STREET]
            m = self.r.choice(card) if card and self.r.random() < 0.5 else self.r.choice(STREET)
        self.apply(m[0], m[1], 0, m[2])

    def work(self):
        if self.p["wage"] == 0: return 0
        best = 0
        for h in (2, 4, 6):
            if self.energy - h * ENERGY_PER_H >= 40: best = h       # keep a safety margin of energy
        if self.strat in ("typical", "moderate"):
            best = self.r.choice([h for h in (0, 2, 4, 6) if h <= best] or [0])
        if best == 0:
            self.apply(energy=4, mood=2)                             # day off
        else:
            self.apply(money=best * self.p["wage"], energy=-best * ENERGY_PER_H, grade=-round(best * GRADE_PER_H))
        self.work_hours += best
        return best

    def study(self, day):
        # library: +8 Grade, -12 Energy, no money. Study in the days before an exam until Grade is safe.
        nxt = min(d for d in EXAM_DAYS if d >= day)
        target = 75
        for _ in range(3):
            if nxt - day <= 5 and self.grade < target and self.energy > 12 + 30:
                self.apply(energy=-12, grade=8)

    def event_choice(self, ev):
        cs = ev["choices"]
        if self.strat in ("typical", "moderate"):
            return self.r.choice(cs)

        def expected(c):
            e = dict(c.get("effect") or {})
            for o in c.get("outcomes") or []:
                for k, v in (o.get("effect") or {}).items():
                    e[k] = e.get(k, 0) + v * o["chance"] / 100
            return e
        # protect a stat that is running low, otherwise keep the most money
        if self.energy < 30: key = lambda c: (expected(c).get("energy", 0), expected(c).get("money", 0))
        elif self.mood < 30: key = lambda c: (expected(c).get("mood", 0), expected(c).get("money", 0))
        else: key = lambda c: (expected(c).get("money", 0), expected(c).get("energy", 0) + expected(c).get("mood", 0))
        return max(cs, key=key)

    def resolve(self, c):
        self.apply_eff(c.get("effect"))
        if c.get("sets"): self.flags.add(c["sets"])
        outs = c.get("outcomes") or []
        if outs:
            x = self.r.randrange(100)
            for o in outs:
                x -= o["chance"]
                if x < 0:
                    self.apply_eff(o.get("effect"))
                    if o.get("sets"): self.flags.add(o["sets"])
                    break

    def exam(self, final):
        if self.energy > 25: bonus, base = 10, dict(energy=-8)       # Review key points
        else: bonus, base = 0, dict(mood=3)                         # Wing it
        power = self.grade + bonus - (10 if self.energy < 30 else 0) - (10 if self.mood < 30 else 0)
        p_great = max(0, min(60, power - 45)); p_fail = max(5, min(80, 80 - power)); p_pass = max(0, 100 - p_great - p_fail)
        self.apply(**base)
        x = self.r.randrange(100)
        if x < p_great: self.apply(grade=15 if final else 12, mood=15 if final else 10)
        elif x < p_great + p_pass: self.apply(grade=5 if final else 4, mood=3)
        else: self.apply(grade=-20 if final else -12, mood=-15 if final else -10)
        if self.grade < 60: return "Academic Probation"
        self.last_exam, self.grade = self.grade, 40
        return None

    # --- one month ---
    def play(self):
        p = self.p
        for day in range(1, 31):
            today, self.tomorrow = self.tomorrow, self.roll_weather()
            if self.has_umbrella is None: self.has_umbrella = True    # yesterday's order arrives
            self.apply(energy=-p["daily"], money=-p["bus"])
            self.apply(**MORNING.get(today, {}))
            if (f := self.check_fail()): return self.finish(f, day)
            # both strategies order an umbrella as soon as rain is forecast (or arrives at once on a rainy day)
            if not self.has_umbrella and (self.tomorrow in RAINY or today in RAINY):
                self.apply(money=-UMBRELLA)
                self.has_umbrella = True if today in RAINY else None
            self.meal("breakfast")
            self.apply(grade=1, energy=-2)                              # morning class
            self.meal("lunch")
            self.apply(grade=1, energy=-2)                              # afternoon class
            self.study(day)                                             # library first when an exam is near
            h = self.work()
            self.meal("dinner", late=15.5 + 1.5 + h >= 21)
            if p["bus"]: self.apply(money=-p["bus"])                    # bus home
            if (f := self.check_fail()): return self.finish(f, day)
            if day in EXAM_DAYS:
                if (f := self.exam(EXAM_DAYS[day])): return self.finish(f, day)
            else:
                ev = self.pick_event(today)
                if ev: self.resolve(self.event_choice(ev))
            if (f := self.check_fail()): return self.finish(f, day)
            if not self.mom_helped and self.money < 1500 and self.pid != "worker":
                self.mom_helped = True; self.apply(money=500)
        return self.finish(None, 30)

    def finish(self, fail, day):
        self.fail, self.day = fail, day
        base = self.p["money"] + (self.work_hours * self.p["wage"] if self.rules["with_wages"] else 0)
        self.ratio = self.money / base
        self.saving_master = fail is None and self.money >= round(base * 0.6)
        self.money_score = round(max(0, min(self.ratio, 2)) * 50)
        return self


def summarize(runs):
    survived = [r for r in runs if r.fail is None]
    fails = {}
    for r in runs:
        if r.fail: fails[r.fail] = fails.get(r.fail, 0) + 1
    return dict(n=len(runs), survive=len(survived) / len(runs),
                saving=sum(r.saving_master for r in runs) / len(runs),
                median_ratio=statistics.median([r.ratio for r in survived]) if survived else 0,
                median_money_score=statistics.median([r.money_score for r in survived]) if survived else 0,
                fails=fails)


if __name__ == "__main__":
    print(f"{len(EVENTS)} event cards loaded, {RUNS} runs per cell")
    out = {}
    for rules in RULES:
        for strat in ("frugal", "moderate", "typical"):
            for pid in PROFILES:
                rng = random.Random(f"{strat}-{pid}")       # same random months under both rule sets
                runs = [Run(pid, strat, rng, rules).play() for _ in range(RUNS)]
                s = summarize(runs); out[f"{rules}|{strat}|{pid}"] = s
                print(f"{rules:10s} {strat:8s} {PROFILES[pid]['name']:16s} survive {s['survive']:6.1%}  "
                      f"SavingMaster {s['saving']:6.1%}  median ratio {s['median_ratio']:4.2f}  "
                      f"median money score {s['median_money_score']:5.1f}  fails {s['fails']}")
    json.dump(out, open("results.json", "w"), indent=1)
