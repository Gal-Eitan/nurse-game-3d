1.
The main objects in the game and the numeric characteristics that control the balance are:

| Object | Numeric characteristics | Starter value (Easy / Medium / Hard) |
|---|---|---|
| Nurse (player) | Walking speed; sprint speed | 2.6 m/s; 4.4 m/s |
| Hunger bar (energy) | Maximum; drain while moving; sprint drain multiplier | 100; 1 per second; x1.5 (we recommend x2, see below) |
| Wakefulness bar | Maximum; drain over shift time | 100; 1 per second |
| Food / coffee vending machine | Amount restored per use | 20 |
| Patient | Number of patients; time between requests (min–max); time before a request expires (deadline) | 3 / 5 / 6; 10–20 s / 8–16 s / 8–16 s; 120 / 90 / 75 s |
| Request urgency | Moderate / Urgent / Critical, as a share of the time left | 60% / 35% / 15% |
| Shift Penalty bar | Maximum; penalty per expired request; penalty for a wrong item | 100; 10 / 12 / 15; 0 |
| Patient tracker | Maximum simultaneous requests | no cap |
| Shift | Shift length | 5 / 6 / 7 minutes |
| Medical cart | Capacity | 6 items |
| Supply closets | Which items each closet has (not numeric) | 1 / 2 / 3 closets |

**The basic quantity: how long one request takes.** Almost every value follows from how long it takes the nurse to serve one request. We call this S.
- On our maps, a request plus its share of the break-room trips is about 40 m of walking. At 2.6 m/s that's about 15 s, and opening the closet, taking the item and delivering it adds about 2–3 s. So a player who walks everywhere has **S ≈ 18 s**.
- A player who sprints and plans the order of tasks gets this down to **S ≈ 13–15 s**.
- The bot playtests confirm these numbers. Shift time not spent idle, divided by requests treated, gives about 18 s for the walking (Simple) bot on Easy and about 13–15 s for the sprinting, planning (Advanced) bot on Medium and Hard.

**How long a request stays open.** Each patient alternates between waiting (the time between requests, mean Z) and requesting. The nurse serves one request at a time, so with N patients the nurse is busy all the time once N·S > Z + S, and then each request waits about **R ≈ N·S − Z** seconds before it's treated. The deadline has to be longer than R, and the ratio D/R (the "slack") decides how hard the level is:

| Level | N | Z (mean gap) | S (target player) | R = N·S − Z | Deadline D | Slack D / R | Intended feel |
|---|---|---|---|---|---|---|---|
| Easy | 3 | 15 s | 18 s (walking, new player) | 39 s | 120 s | 3.1 | Lots of spare time, room to read the item descriptions |
| Medium | 5 | 12 s | 15 s (competent player) | 63 s | 90 s | 1.4 | Some pressure, a few close calls |
| Hard | 6 | 12 s | 12.6 s (efficient player) | 64 s | 75 s | 1.17 | Only an efficient player keeps up |

- Hard for a slower player (S ≈ 20 s): R ≈ 6·20 − 12 = 108 s, which is longer than the 75 s deadline. Requests expire, so a slower player is expected to lose Hard. That is the intended difference between Medium and Hard.
- Check against the bots: the formula predicts 39 / 63 / 64 s, and the bots measured average open times of 36–38 / 56 / 56 s. The formula assumes the nurse is never idle, so it overestimates slightly (by about 10–15%). That errs on the safe side.
- The bots also found a cliff where the slack drops to about 1.1–1.2: Hard at a 60 s deadline won only 60% of shifts even for the efficient bot.

**Number of patients.** The same formula, solved for N, gives the most patients a level can have at its target slack: **N ≤ (D / slack + Z) / S**.
- Easy: (120 / 3 + 15) / 18 = 3.06, so **3 patients**.
- Medium: (90 / 1.4 + 12) / 15 = 5.1, so **5 patients**.
- Hard: (75 / 1.15 + 12) / 12.6 = 6.1, so **6 patients**.

The bot experiments agree:
- Medium with 6 patients pushed the slower bot's penalty from 34 to 67.
- Hard with 7 patients dropped the efficient bot's wins from 100% to 20%.

**Time between requests.** The gap decides whether the nurse always has a task. The nurse is kept busy (no idle time) while N ≥ (Z + S) / S.
- Easy with a 15 s mean gap: (15 + 18) / 18 = 1.8 patients are enough. With 3 patients the nurse is always busy, and the bots measured only 4% idle time.
- With a mean gap of about 50 s (a 45 s minimum): (50 + 18) / 18 = 3.8 patients would be needed, more than Easy has. The nurse runs out of work, and the bots measured 24–33% idle time.

So we keep the gaps short (10–20 s on Easy, 8–16 s on Medium and Hard) and control difficulty with the deadline and the number of patients instead.

**Hunger, wakefulness and the vending machines.** A full bar (100) drained at 1 per second lasts 100 s, roughly a quarter to a third of a shift. So the player has to leave the patients for the break room several times per shift. Over a shift of L seconds, the coffee machine has to be used at least (L − 100) / 20 times:

| Level | Shift L | Coffee uses needed: (L − 100) / 20 | Measured by the bots |
|---|---|---|---|
| Easy | 300 s | 10 | 11–12 |
| Medium | 360 s | 13 | 14–15 |
| Hard | 420 s | 16 | 18 |

- Hunger only drains while moving. The nurse moves about 85–95% of the time, so it needs slightly fewer uses: Easy about 9–10.
- We chose 20 per use rather than a full refill so the player decides how long to stay. A quick top-up is 1–2 uses; a full refill from 20 is 4 uses. Staying longer is safer but leaves patients waiting.
- With these values the bots spent about 23–28% of each shift on refuelling errands. We aim for about a quarter: big enough to matter, small enough that patients stay the main task.
- Raising the amount mostly reduces the number of uses, not the time spent. In the playtest, food restore 50 cut food uses from about 11 to 5, but the time spent refuelling only fell from 28% to 25%.

**Sprinting.**
- Sprint speed is 4.4 / 2.6 = 1.7 times walking speed.
- Hunger drains 1 per second while walking and 1.5 per second while sprinting, so per metre:

  | | Hunger per metre |
  |---|---|
  | Walking | 1 / 2.6 = 0.38 |
  | Sprinting at x1.5 | 1.5 / 4.4 = 0.34 |

- At x1.5, sprinting is both faster and slightly cheaper per metre, so it's always the best choice. For sprinting to be a real trade-off, the multiplier must be larger than the speed ratio (1.7). We recommend **x2**: 2 / 4.4 = 0.45 per metre, about 18% more hunger per metre than walking in exchange for 70% more speed.

**Shift Penalty.** The bar is 100, so the number of expired requests that ends the shift is 100 / penalty, rounded up:

| Level | Penalty per expiry | Expiry that ends the shift | Requests per shift (efficient player) | Share of requests that can be missed |
|---|---|---|---|---|
| Easy | 10 | 10th | about 18 | about 50% |
| Medium | 12 | 9th | about 28 | about 30% |
| Hard | 15 | 7th | about 39 | about 15% |

So the margin for mistakes shrinks with difficulty, both in how many requests can be missed and in what share. Wrong items cost nothing (0) beyond the time lost walking back, because the puzzle should be learned by trying, not punished.

**Urgency colours.** A request turns Moderate at 60% of its time left, Urgent at 35% and Critical at 15%. On Hard (75 s), Critical starts with 11 s left. At sprint speed that's about 48 m, roughly one closet trip. The colour therefore tells the player that a request can only still be saved if they already have the item or are on their way. Easy (120 s) gives 18 s at Critical, more time to react.

**Maximum simultaneous requests.** A cap C limits how many requests wait in line, so a request waits at most about C·S. To guarantee that every request can be served in time, C ≤ D / S.
- Hard for a slower player: 75 / 20 = 3.75.
- So a cap of 3–4 makes Hard survivable for a slower player. The bots confirmed this: with a cap of 3 the slower bot won every shift; with a cap of 4 it won 80%, with a 65 penalty.

We start with **no cap** on every level, because the cap removes most of the pressure. We keep a cap of 4 on Hard as an optional assist setting.

**Medical cart.** Capacity 6 equals the largest number of patients (Hard). A player can stock one item per patient in advance, but can't hoard a whole closet. With more than 6 slots, players could carry a closet's stock around and skip most of the walking, which is the core of the game.

2.

3.
The NPCs that matter to the gameplay are the patients. These are their states of behaviour:
- Idle: When the patient is waiting before requesting an item. In this state, they do not add another problem to the player.
- Request and wait: When the patient gets a symptom and waits for an item to cure their condition. If the player fails to deliver the correct item in time, a penalty is given to the player.

4.
There is no economic system in our game, as an economy isn't the main focus of our design. Instead the game focuses on resource management and figuring out which items treat which patients.

5.
In any given moment, the player has access to: Which patients are requesting, what symptom are they having, in which room they're located and how urgent is the request, their energy and wakefulness and distance away from being fired.
We chose to give the player this much infromation so that they will have all the information they need to decide which requests to tackle first while taking into account their resources.

6.
The player has control over their movement and over which requests they want to tackle. We chose to give them this much control since this is the bare minimum contorl they need to navigate the game and its challenges.

7.
- If there is a dominating strategy to win the game, we haven't discovered it yet and we haven't designed the game with one in mind. This of course assumes that proper resource and task management isn't a strategy but just the objective of the game.
- The "dominated" strategy is prioritizing one aspect of the game over the rest. For example, obsessing over the wakefulness and energy bars and negcting the patients will result in multiple penalties which will accumulate and lead to a game over.

