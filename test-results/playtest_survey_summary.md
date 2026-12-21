
# Dev Playthrough and Commentary


After playing through the medium and hard levels multiple times, here're our conclusions:
- The levels are still too easy to get lost in, even with the arrows on the floor.
- The game has the right amount of challenge for a newbie. It took me several attempts to beat medium and hard.
- As we've discussed, medical items should be classified into categories. Then when a level has multiple categories like in hard and medium, we could put only items from a certain category in each.
- A pause button is needed.
- There should be some cooldown on the vending machines inbetween uses.
- Spriting is too cheap. We need to bump the drain rate to 2 instead of 1.5.
- the easy level is too hard for new players


# Playtest Survey: Balance Check – Results and Conclusions

Source: `test-results/שאלון פלייטסט - בדיקת איזון.csv` (Google Form, 7 responses, all on 21 Dec 2026).

## Questions

The form is in Hebrew; these are translations.

1. Which difficulty level did you play?
2. Is the number of patients right for the difficulty? If not, should it be higher or lower?
3. Is the amount of hunger/wakefulness the vending machines restore too low, right or too high?
4. Was the wait between a patient's symptoms short enough to be challenging?
5. Was the time allowed to treat each symptom short enough to be challenging?
6. Was the number of requests open at the same time right for the difficulty?

## Answers by level

| # | Level | Patients | Vending restore | Gap between symptoms | Time to treat | Requests at once |
|---|---|---|---|---|---|---|
| 1 | (not given) | Right | Too low | No, "too little time"* | Yes | Yes |
| 3 | Easy | Right | Right | No, too long | No, they waited too long | Yes |
| 6 | Easy | Right | Right | No, too long ("too easy") | Yes | Yes |
| 4 | Medium | Right | Too high | No, too long | No, they waited too long | No, too few |
| 7 | Medium | Too low | Too low | Yes | No, too much time ("too easy") | No, too few ("too easy") |
| 2 | Hard | Too low | Right | Yes | Yes | No, too few |
| 5 | Hard | Too low | Too high | Yes | Yes | Yes |

\* The answer reads "No, there was less time" (with a typo). It probably means the gaps felt too short, the opposite of everyone else, but we can't be sure.

## Conclusions

- **Too easy overall.** No one said anything was too hard. Every complaint about pacing points toward "too easy" or "too much time".
- **Hard needs more patients.** Both Hard players said 6 patients is too few. On Easy, all three who answered said the patient count is right.
- **Gaps between requests are too long on Easy and Medium.** 3 of 4 Easy and Medium answers said so; both Hard players said the gaps are fine.
- **Deadlines are too long on Easy and Medium.** 3 of 4 said there's too much time to treat each symptom; both Hard players said it's fine.
- **Too few requests at once on Medium.** Both Medium players said so, and one of the two Hard players did too.
- **No agreement on the vending machines.** Answers are split 2 too low / 3 right / 2 too high, so the current restore amount of 20 seems about right.

## Limitations

With only 1–2 answers per level, these are hints rather than conclusions. One response didn't say which level was played.

## Comments from Guest Playtesters
- The levels are too easy to get lost in
- The game is too easy
- The tutorial UI is too overbearing at the start and should introduce elements gradually
- Some rooms are empty and without purpose
- The tutorial is unclear
