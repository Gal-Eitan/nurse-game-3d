1.
The main objects in the game and the numeric characteristics that control the balance are:

| Object | Numeric characteristics | Starter value (Easy / Medium / Hard) |
|---|---|---|
| Nurse (player) | Walking speed; sprint speed | 2.6 m/s; 4.4 m/s |
| Hunger bar (energy) | Maximum; drain while moving; sprint drain multiplier | 100; 1 per second; x1.5 (we recommend x2, see below) |
| Wakefulness bar | Maximum; drain over shift time | 100; 1 per second |
| Food / coffee vending machine | Amount restored per use | 20 |
| Patient | Number of patients; time between requests (min–max); base time before a request expires (deadline) | 3 / 5 / 6; 10–20 s / 8–16 s / 8–16 s; 120 / 90 / 75 s |
| Symptom severity (from the level's patient JSON) | Deadline multiplier for severity 1 / 2 / 3; chance that a wrong item kills the patient, for severity 1 / 2 / 3 | x1.25 / x1 / x0.7; 10% / 45% / 85% (0% in the Tutorial) |
| Request urgency | Moderate / Urgent / Critical, as a share of the time left | 60% / 35% / 15% |
| Shift Penalty bar | Maximum; penalty per expired request; penalty when a wrong item kills the patient; penalty when the patient survives a wrong item | 100; 10 / 12 / 15; 10 / 12 / 15; 0 |
| Patient tracker | Maximum simultaneous requests | no cap |
| Shift | Shift length | 5 / 6 / 7 minutes |
| Medical cart | Capacity | 6 items |
| Supply closets | Which items each closet has (not numeric). Only the treatments for the admitted patients' symptoms are stocked. | 1 / 2 / 3 closets |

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

**Severity and the deadline.** Each symptom has a severity (1–3) in the level's patient JSON, and it scales the deadline: x1.25 for mild, x1 for moderate and x0.7 for severe. A severe request on Hard has 75 · 0.7 = 52.5 s, a slack of 52.5 / 64 = 0.82. That is below 1, so severe requests can only be saved by serving them first, which turns the order of tasks into a real decision. A mild request on Hard has 94 s and can wait.
- Averaged over all the symptoms in the JSON files, the multiplier is 0.98 / 1.02 / 1.02 (Easy / Medium / Hard). So the average deadline, and the slack table above, stay the same. Severity only spreads the deadlines around that average.
- The bot experiments above were run before severity existed, with every request at the base deadline.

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

So the margin for mistakes shrinks with difficulty, both in how many requests can be missed and in what share.

**Wrong items.** A wrong item is used up. The patient then survives or dies, depending on how severe the symptom is: 10% death chance for mild, 45% for moderate and 85% for severe.
- If the patient survives, there is no penalty (0); the cost is only the time lost walking back for the right item. We want the puzzle to be learned by trying, so a guess on a mild symptom is cheap.
- If the patient dies, the penalty equals one expired request (10 / 12 / 15), and that bed makes no more requests for the rest of the shift.
- So guessing is almost free on a mild symptom but very risky on a severe one, which is exactly where the player should slow down and read the item descriptions. In the Tutorial the death chance is 0%.

**Urgency colours.** A request turns Moderate at 60% of its time left, Urgent at 35% and Critical at 15%. On Hard (75 s), Critical starts with 11 s left. At sprint speed that's about 48 m, roughly one closet trip. The colour therefore tells the player that a request can only still be saved if they already have the item or are on their way. Easy (120 s) gives 18 s at Critical, more time to react. Because severity shortens the deadline, a severe request reaches each colour sooner, and the patient monitor shows the severity next to the symptom so the player can see why.

**Maximum simultaneous requests.** A cap C limits how many requests wait in line, so a request waits at most about C·S. To guarantee that every request can be served in time, C ≤ D / S.
- Hard for a slower player: 75 / 20 = 3.75.
- So a cap of 3–4 makes Hard survivable for a slower player. The bots confirmed this: with a cap of 3 the slower bot won every shift; with a cap of 4 it won 80%, with a 65 penalty.

We start with **no cap** on every level, because the cap removes most of the pressure. We keep a cap of 4 on Hard as an optional assist setting.

**Medical cart.** Capacity 6 equals the largest number of patients (Hard). A player can stock one item per patient in advance, but can't hoard a whole closet. With more than 6 slots, players could carry a closet's stock around and skip most of the walking, which is the core of the game.

2.
**Main objects.** Every level has the same set of objects:

| Object | What it does |
|---|---|
| Entrance and player spawn | The nurse starts just inside the front door, in the middle of the south wall, facing north (into the building). The door is closed, so the building is the whole play area. |
| Patient beds (rooms) | One patient per room. Each room has a sign by its door with the room number, plus a strip in the patient's urgency colour while they're requesting. |
| Supply closets | Hold the medical items. Taking an item never runs out. |
| Medical cart | A small, portable storage of 6 items the nurse can fill in advance. Not a supply source. |
| Vending machines | Food (hunger) and coffee (wakefulness), side by side in the break room. |
| Floor lines | Coloured lines painted on the floor from the entrance and every patient door to each closet (blue, purple, green) and to the break room (orange), with arrows and the destination's name. |

**How to read the maps.** Each map shows the level as the player sees it after walking in: the entrance is at the bottom, north (away from the entrance) is at the top, and left and right are the player's left and right. The maps are schematic, not to scale. The coordinates are Unity world positions in metres: x runs from left (about −24) to right (0), z from the entrance (0) to the back wall (about 16).

Legend: `P` patient bed, `S` supply closet, `C` medical cart, `V` vending machines, `@` player spawn, `==` door in the outside wall, `..` room door.

**Tutorial** (3 patients, 1 closet, 5:00 shift that starts after the tutorial)

```
+--------------+--------+---------------+
|  Room 102    |   V V  |  Room 101     |
|     P        | (nook) |      P        |
+-----..-------+--------+-----..--------+
|                corridor          C    |
+------------+-------------+------------+
|  Storage   |             |  Room 103  |
|         S  |    Hall     ..      P    |
+------------+      @      |            |
             +-----==------+------------+
```

| Object | Position (x, z) |
|---|---|
| Spawn | (−10.7, 1.6) |
| Room 101 (Mr. Cohen, the first tutorial patient) | (−6.1, 13.6) |
| Room 102 | (−16.0, 13.6) |
| Room 103 | (−1.2, 4.0) |
| Supply Closet (all 7 items) | (−20.9, 4.0) |
| Vending machines (food, coffee) | (−10.6, 14.3), (−11.6, 14.3) |
| Medical cart | (−5.8, 8.2) |

**Easy** (3 patients, 1 closet, 5:00 shift)

```
+----------------+----------------+----------------+
|  Room 203      |   Room 202     |   Room 201     |
|        P       |  P             |  P             |
+-------..-------+-------..----C--+-------..-------+
|                     corridor                     |
+----------+                            +----------+
| Break  V |    +------------------+    | Storage  |
| room   V ..   |       Hall       |   ..       S |
+----------+    |                  |    +----------+
|  (empty) |    |        @         |    |  (empty) |
+----------+    +--------==--------+    +----------+
```

| Object | Position (x, z) |
|---|---|
| Spawn | (−11.4, 1.6) |
| Room 201 / 202 / 203 | (−3.8, 13.6) / (−9.5, 13.6) / (−19.3, 13.6) |
| Supply Closet | (−0.4, 6.6) |
| Vending machines | (−22.6, 6.0), (−22.6, 7.1) |
| Medical cart | (−7.6, 9.2) |

**Medium** (5 patients, 2 closets, 6:00 shift)

```
+------------+------------+------------+------------+
|  Room 304  |  Room 303  |  Room 302  |  Room 301  |
|         P  |         P  |         P  |  P         |
+-----..-----+-----..-----+C----..-----+-----..-----+
|                    north corridor                 |
+----------+                               +--------+
| Break  V |     +-------------------+    .. Room   |
| room   V ..    |  Station          |     |  305 P |
+----------+     |                   |     +--------+
|  (empty) |     |          Pharmacy S     | (empty)|
+----------+     +-------------------+     +--------+
|                                          | Supply |
|                 south hall     @         ..Room  S|
+-------------------------------==---------+--------+
```

| Object | Position (x, z) |
|---|---|
| Spawn | (−12.2, 1.2) |
| Room 301 / 302 / 303 / 304 | (−3.3, 14.5) / (−11.2, 14.5) / (−16.4, 14.5) / (−21.5, 14.5) |
| Room 305 | (−1.2, 9.2) |
| Pharmacy (in the open central station): Paracetamol, Antihistamine, Ointment | (−8.0, 3.6) |
| Supply Room (front right corner): Water, IV Bag, Bandage, Disinfectant | (−2.3, 3.2) |
| Vending machines | (−23.3, 5.5), (−23.3, 6.5) |
| Medical cart | (−12.4, 10.6) |

**Hard** (6 patients, 3 closets, 7:00 shift)

```
          +------------+------------+------------+
          |  Room 403  |  Room 402  |  Room 401  |
          |         P  |         P  |  P         |
+---------+-----..-----+-----..-----+-----..-----+---------+
| Room 406                ring corridor                     |
|      P ..   +--------------------------------+  .. P Room |
+---------+   | C          Station      S      |  | 404     |
| Break  V|   |                     Pharmacy   |  +---------+
| room   V..  |                                |  .. P Room |
+---------+   +--------------------------------+  | 405     |
          |                                       +---------+
          |                                       | Supply  |
          |               ring corridor          ..Room   S |
+---------+-----------+----------+-----+-----------+---------+
|  (empty)            | Wound    |  @  |  (empty)  | (empty) |
|                     | Care   S |     |           |         |
+---------------------+----------+-==--+-----------+---------+
```

| Object | Position (x, z) |
|---|---|
| Spawn | (−11.9, 1.2) |
| Room 401 / 402 / 403 | (−5.4, 14.7) / (−13.3, 14.7) / (−18.4, 14.7) |
| Room 404 / 405 (right wing) | (−1.2, 12.0) / (−1.2, 8.9) |
| Room 406 (left wing) | (−22.6, 12.0) |
| Pharmacy (central station): Paracetamol, Antihistamine | (−8.6, 9.5) |
| Supply Room (right wing): Water, IV Bag | (−0.4, 5.4) |
| Wound Care (next to the entrance): Bandage, Disinfectant, Ointment | (−15.1, 0.4) |
| Vending machines | (−23.3, 6.0), (−23.3, 7.0) |
| Medical cart | (−16.5, 9.5) |

Since the latest change, each closet only stocks the items needed for the symptoms of the patients admitted that level; the lists above are the most each closet can hold. Which patient lies in which bed is drawn at random from the level's JSON (except in the Tutorial).

**Walking distances.** These are the shortest walking paths on the NavMesh, in metres, measured in the four scenes.

| Level | Patient → main closet | Patient → other closets | Patient → vending | Patient → cart | Patient → patient |
|---|---|---|---|---|---|
| Tutorial | 14.5–19.5 (the only closet) | – | 12.8–16.9 | 7.6–13.0 | 16.5–19.9 |
| Easy | 13.2–22.7 (the only closet) | – | 13.6–21.2 | 6.2–15.0 | 15.2–21.3 |
| Medium | 9.6–17.1 (Pharmacy) | 12.6–25.7 (Supply Room) | 12.2–22.4 | 6.2–11.4 | 10.3–22.2 |
| Hard | 7.8–14.2 (Pharmacy) | 9.7–23.5 (Supply Room), 14.2–18.8 (Wound Care) | 10.7–22.5 | 8.2–15.5 | 8.9–21.9 |

**How we placed the objects, and why.**

1. **Patients on one side, supplies and food on the others.** In every level the patient rooms line the back (north) wall, and the closets and break room are on the sides and the front. So every request is a real round trip of about 15–50 m: patient, then closet, then patient again. Walking is the game's main cost; if the items were next to the beds, there would be no decisions to make.

2. **Closets and break room on opposite sides.** On Easy the supply closet is at the far right and the vending machines at the far left, 22 m apart. Refuelling is never "on the way" to a closet; it's a detour the player has to plan, and it costs about a quarter of the shift (see question 1). The patients sit between the two, so no single room is close to both.

3. **Distance spread makes the order of tasks matter.** Each level has patients near the supplies and patients far from them. On Medium, Room 305 is 9.6 m from the Pharmacy while Room 304 is 25.7 m from the Supply Room. On Hard, Room 406 is 10.7 m from the vending machines but 23.5 m from the Supply Room, and Rooms 404/405 are the reverse. So the same symptom takes different amounts of time depending on who has it, and the player has to choose who to serve first. Combined with the severity-based deadlines, this is the core decision of the game.

4. **The worst trip still fits in the deadline.** We checked that the longest trip in each level can be made in time by a player who goes there directly:

   | Level | Longest round trip | Walking (2.6 m/s) | Sprinting (4.4 m/s) | Shortest deadline (severity 3) |
   |---|---|---|---|---|
   | Easy | Room 203 ↔ closet, 2 × 22.7 = 45 m | 17 s | 10 s | 84 s |
   | Medium | Room 304 ↔ Supply Room, 2 × 25.7 = 51 m | 20 s | 12 s | 63 s |
   | Hard | Room 406 ↔ Supply Room, 2 × 23.5 = 47 m | 18 s | 11 s | 52.5 s |

   No request is impossible on its own. A request is lost only because the player was busy elsewhere or chose the wrong order, which is the challenge we want.

5. **Splitting the supplies grows the difficulty.** Easy has one closet with everything, so the player only has to learn which item treats which symptom. Medium splits the items between two closets by type: pills and creams in the Pharmacy, fluids and dressings in the Supply Room, four of the eight symptoms each. Hard splits them three ways: pills (Pharmacy), fluids (Supply Room) and wound care (Wound Care). The player now has to know where each item is, not just what it does. The floor lines help here: they show the way to each closet from every door.

6. **The most used closet is in the centre.** On Medium and Hard the Pharmacy, which holds Paracetamol (Headache and Fever, the most common pair), is in the central station. It's 7.8–14.2 m from every Hard patient, so it's fair to every room. The Supply Room and Wound Care closets are off to the sides and take longer, so they push the player to plan.

7. **The cart is close to the patients.** Every cart is in the patient corridor or the station, 6–15 m from the beds, which is about half the distance to a closet. It holds 6 items, one per patient on Hard. A player who stocks it ahead of time saves trips; one who doesn't loses nothing. It rewards planning without being required.

8. **The spawn is in the middle.** The nurse starts in the centre of the front wall, 4.5–14.5 m from every closet and 12–14 m from the vending machines. No patient or closet starts with an advantage, and the first request is about the same distance away wherever it comes from.

9. **The building grows with the level.** The Tutorial and Easy have one corridor and three rooms. Medium adds a second wing (Room 305) and an open station in the middle. Hard has a ring corridor around the station with three wings. More patients come with more ways to walk around, so the extra pressure comes from more choices, not from longer corridors. The empty rooms are left open as real side rooms. They make the building feel like a hospital and give wrong turns a cost, but no objects are placed in them.

**Considerations when building the project.**

- **Levels are generated from code.** Each level is built by an editor script (`Tools/Last Shift/Build <Level> Level`). The script copies the original scene and places the building model, beds, closets, vending machines, cart, spawn and lights from a list of coordinates, then bakes the NavMesh. That means a level can be rebuilt the same way at any time, and changing a position is a one-line change. All objects use the same prefabs, so they look and behave the same in every level.
- **The level models.** The buildings come from `.obj` models. Unity's OBJ importer mirrors the X axis, so all positions are planned from the imported model, not the raw file. We also edited the models: corridors that ran past the last door now end in a wall, a broken corner on Medium was squared off, and the front entrance is closed by a door so the player can't walk out into the void.
- **Placement is tested automatically.** Tests check that the cart stands on the floor, clear of walls and reachable; that every corridor end is sealed and the gaps behind it can't be entered; and that the entrance is closed. Beds are placed head to wall and clear of their room's door, and every closet and patient is reachable on the NavMesh, which the bots also confirm by playing whole shifts.
- **Wayfinding instead of a minimap.** The player is in first person and can't see the whole map. Instead, room signs show each room number and urgency colour, and the floor lines lead from every door to each closet and the break room. The routes are computed from the baked NavMesh, preferring corridor centres and few turns, and lines that share a corridor get parallel lanes.
- **Data, not hard-coded rules.** Patients, their symptoms, severities and treatments come from one JSON file per level, and the closets stock only what those patients can need. A designer can rebalance a level by editing the JSON and the level config, without touching code or moving objects.
- **Balancing with bots.** Two bots (a simple walker and an efficient planner) play whole shifts with the same keyboard and mouse input as a player. Their measurements (time per request, idle time, refuelling time, wins and penalties) were used to check the numbers in question 1 and the distances here.
- **Low-poly hospital style.** All props reuse the hospital kit's models and materials, and new models (the medical cart) were generated in the same style, so the levels look consistent.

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

