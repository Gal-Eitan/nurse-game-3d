# How to run the bot tests

Two bots (Simple and Advanced) play whole shifts of Last Shift through the player's own controls, and the tests record what happens. This file explains how to run the tests for each balancing question.

## Before you start

1. **Unity 6000.3.25f1**, the same version as the project.
2. **Git LFS** must be installed before you clone or pull, because the level models are stored in LFS. If you cloned without it, run `git lfs install` and then `git lfs pull`. Without the real models the levels are broken and the bots can't walk.
3. Open the project in Unity and wait until it finishes importing and compiling. The Console must have no red compile errors.
4. Open **Window → General → Test Runner** and select the **PlayMode** tab.

## While a test is running

- **Don't touch the mouse or keyboard over Unity.** The bots press keys and move the mouse through virtual devices, but the game also reads your real ones, so moving the mouse turns the bot's view.
- **Keep Unity in front and close heavy programs.** The shifts run at 12× speed. If the frame rate drops, the game runs slower than that, and a run can fail with "the shift didn't end in time".
- **Don't edit scripts while an experiment runs.** Unity recompiles, and the run is aborted.
- **To stop a run**, press the Play button in the editor toolbar to leave play mode. The partial CSV stays on disk, without a summary file.

## Where the results go

All results are written to the `PlaytestResults/` folder in the project root (next to `Assets/`). Each experiment writes:

- `<experiment>.csv`: one row per shift, with the outcome, requests, treated and expired patients, waits, vending visits, lowest hunger and wakefulness, Shift Penalty by cause, distance walked and idle time.
- `<experiment>_summary.csv`: the average of each setting's runs per bot.

**Running an experiment again overwrites its files.** If two people run the same experiment, the files will conflict in git, so agree on who runs what.

## When a test fails

A lost shift (dismissed, too hungry, fell asleep) is a valid result, not a failure. The test fails only when at least one run had a technical problem. Those rows have `TechnicalFailure` in the `outcome` column and a reason in `defeat_cause`:

- the level or one of its systems is missing;
- a bot got stuck (no successful interaction for 30 game-seconds, or a target it can't reach);
- the shift didn't end in time;
- a penalty was applied a different number of times than its events.

Failed runs are left out of the summary's averages, so check the `runs` column: a setting with fewer runs than the others had a failure.

## Quick check: smoke tests

**Run this first** to check that the bots work on your computer.

- **Tests:** `BotSmokeTests.SimpleBot_PlaysAWholeEasyShift` and `BotSmokeTests.AdvancedBot_PlaysAWholeEasyShift`.
- **How:** they're part of the normal suite, so click **Run All** in the PlayMode tab, or select `BotSmokeTests` and click **Run Selected**.
- **Takes:** about 40 seconds per bot.
- **Output:** `smoke_simple.csv` and `smoke_advanced.csv`.
- **Passes when:** the shift ends without a technical failure, and the bot received and treated requests and walked.

## The balancing experiments

The experiments are in `BalancingExperiments`. They're marked **Explicit**, so **Run All skips them**. To run one:

1. Expand `BalancingExperiments` in the PlayMode tab.
2. Click the experiment's name.
3. Click **Run Selected**.

Every setting is played **5 times per bot** (seeds 1–5), at 12× speed, with every other value at the level's normal setting. Questions 2, 3, 4 and 6 use the **Medium** level; questions 1 and 5 test each level.

Medium's normal values, for reference: 5 patients, a 6-minute shift, 90 s per request, 12% penalty per expired request, 8–16 s between requests, vending machines restore 20%, no penalty for a wrong item, and no cap on simultaneous requests.

### Question 1: How many patients per level?

- **Test:** `BalancingExperiments.E1_PatientCount`
- **Values:** Easy 2, 3, 4, 5; Medium 4, 5, 6, 7; Hard 6, 7, 8, 9 patients. The extra beds go into empty rooms, so these are each level's maximums.
- **Shifts:** 12 settings × 2 bots × 5 = 120, about 55–65 minutes.
- **Output:** `e1_patient_count.csv`, `e1_patient_count_summary.csv`
- **Look at:** the win rate, expired requests and final Shift Penalty per level and bot.

### Question 2: How much should the vending machines restore?

- **Test:** `BalancingExperiments.E2_ResourceRestore`
- **Values:**
  - the normal setting (20% for both machines);
  - food at 15, 25, 35, 50%;
  - coffee at 15, 25, 35, 50%.

  Only one machine changes at a time.
- **Shifts:** 9 settings × 2 bots × 5 = 90, about 50–60 minutes.
- **Output:** `e2_resource_restore.csv`, `e2_resource_restore_summary.csv`
- **Look at:** food and coffee visits, time spent refuelling, lowest hunger and wakefulness, and losses from hunger or sleep.

### Question 3: What's the minimum time between requests?

- **Test:** `BalancingExperiments.E3_RequestInterval`
- **Values:** minimum gap of 8, 15, 30, 45, 60, 90 s. Each patient's gap is random, from the minimum to the minimum + 8 s.
- **Shifts:** 6 settings × 2 bots × 5 = 60, about 35 minutes.
- **Output:** `e3_request_interval.csv`, `e3_request_interval_summary.csv`
- **Look at:** the average number of requests open at once, idle time, waits and expired requests.

### Question 4: How long should a patient wait before the request expires?

- **Test:** `BalancingExperiments.E4_Deadline`
- **Values:** deadline of 20, 30, 45, 60, 90 s.
- **Shifts:** 5 settings × 2 bots × 5 = 50, about 25 minutes (lost shifts end early).
- **Output:** `e4_deadline.csv`, `e4_deadline_summary.csv`
- **Look at:** the win rate per bot, expired requests, final Shift Penalty and average wait.

### Question 5: How many requests can be open at the same time?

- **Test:** `BalancingExperiments.E5_MaxSimultaneousRequests`
- **Values:** each level with no cap, plus a cap of Easy 1, 2, 3; Medium 1, 2, 3, 4, 5; Hard 2, 3, 4, 5, 6. When the cap is reached, a patient who is due to ask waits for their next turn.
- **Shifts:** 16 settings × 2 bots × 5 = 160, about 75 minutes.
- **Output:** `e5_max_concurrent.csv`, `e5_max_concurrent_summary.csv`
- **Look at:** the win rate, requests per shift, the peak and average number open at once, and idle time.

### Question 6: How big should the Shift Penalties be?

There are two tests: one for expired requests and one for wrong items.

**6a. Penalty per expired request**

- **Test:** `BalancingExperiments.E6a_ExpiryPenalty`
- **Values:** 5, 10, 12, 15, 20% per expired request. This test uses a **60 s deadline** instead of 90 s: at 90 s almost nothing expires, so the penalty wouldn't matter.
- **Shifts:** 5 settings × 2 bots × 5 = 50, about 25 minutes.
- **Output:** `e6a_expiry_penalty.csv`, `e6a_expiry_penalty_summary.csv`

**6b. Penalty per wrong item**

- **Test:** `BalancingExperiments.E6b_WrongTreatmentPenalty`
- **Values:** 0, 2, 5, 10, 15% per wrong item delivered. Here the bots play as an **imperfect player**: each time they take an item from a closet, there's a 25% chance they take a wrong one on purpose (counted in `deliberate_wrong_picks`).
- **Shifts:** 5 settings × 2 bots × 5 = 50, about 25 minutes.
- **Output:** `e6b_wrong_penalty.csv`, `e6b_wrong_penalty_summary.csv`

For both, look at the win rate, the final Shift Penalty and how it splits by cause (`penalty_expired`, `penalty_wrong`).

**A death penalty can't be tested:** patients can't die in the current game.

### Setup checks (optional)

- `BalancingExperiments.E0_SpeedUpCheck`: plays Easy at 8× and at 12×, to check that the speed-up doesn't change the results. Output `e0_speedup_check.csv`.
- `BalancingExperiments.E0_FrameworkProbe`: one run per bot with each level's maximum patients (Easy 5, Medium 7, Hard 9). Output `e0_framework_probe.csv`.

## Gameplay rule tests

These check the rules the experiments rely on, and run with the normal suite (PlayMode → **Run All**):

- `GameplayRulesTests`: penalties are applied once per cause, the wrong-item penalty, the cap on simultaneous requests, wakefulness drain and vending machine use.
- In the EditMode tab, `LevelSealTests`: the dead-end walls in the level models.

## Splitting the work between two computers

Each experiment writes only its own files, so different people can run different experiments at the same time. Make sure both computers have the same commit before you start, and commit only the result files of the experiments you ran.
