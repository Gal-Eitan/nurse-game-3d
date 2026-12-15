# Last Shift: Automated Playtesting Feedback

Preliminary answers to the five balancing questions, from 720 bot-played shifts (719 valid). Every number below comes from
[`PlaytestAnalysis/analyze.py`](PlaytestAnalysis/analyze.py) run on the raw CSVs in [`PlaytestResults/`](PlaytestResults/).
Data-quality findings and the one excluded run are in [`PlaytestAnalysis/validation_report.md`](PlaytestAnalysis/validation_report.md).

## Executive Summary

- **Experiments.** Two bots (Simple and Advanced) played whole shifts through the player's own controls. Five experiments varied one parameter at a time, each setting 5 times per bot: E1 to E5, 720 shifts, of which 719 were valid. E1 and E2 ran on one team member's computer, and E3 to E5 on the other's, after the latest level changes.
- **Main finding: the levels as built are close to their intended difficulty.** Easy is won by both bots without penalties. Medium is won by both bots, and only the Simple bot accumulates a moderate penalty. Hard is won by the Advanced bot and lost by the Simple bot.
- **The strongest difficulty levers are, in order:** the request deadline (Q4), the number of patients (Q1) and the cap on simultaneous requests (Q5). The request interval (Q3) mostly controls how busy the shift feels. The vending restore amounts (Q2) only change the Simple bot's penalty.
- **Recommended values.** Keep the current values everywhere except where noted in the [recommended configuration](#recommended-gameplay-configuration). Easy needs no change. Medium could raise the coffee restore to 25 if it should be gentler. Hard can use a cap of 4 simultaneous requests as an optional "assist" setting.
- **Main caveat: the two computers' results differ.** On the replays of the unchanged levels, the bots on the E1/E2 computer did measurably worse (see [Limitations](#limitations)), so E1/E2 results make Medium and Hard look harder than E3 to E5 do. Compare settings within an experiment, not across them.

## Experimental Methodology

**Purpose.** The bots replace many hours of manual playtesting. They show where a parameter turns a level from comfortable to overwhelming, and how a less and a more efficient player are affected.

**The bots.** Both act only through a virtual keyboard and mouse (walk, sprint, look, press E) and use only what a player can see.
- **Simple bot** ([`SimpleBotStrategy.cs`](Assets/Tests/PlayMode/Bots/SimpleBotStrategy.cs)): reactive. It treats the oldest request, checks the supply closets in a fixed order, refuels when a bar falls below a fixed threshold, never sprints, and has no memory or route planning. It stands in for a less efficient player.
- **Advanced bot** ([`AdvancedBotStrategy.cs`](Assets/Tests/PlayMode/Bots/AdvancedBotStrategy.cs)): planning. It estimates each request's completion time and treats the one with the least slack that can still be saved. It remembers closet contents, refuels proactively when nothing is urgent, sprints when time is short, and re-plans if a more urgent request appears. It stands in for an efficient player.
- Both bots always identify the correct item from the item descriptions (no deliberate mistakes in these experiments), so the diagnostic puzzle is not measured (see [Diagnostic Puzzle Analysis](#diagnostic-puzzle-analysis)).

**Procedure** ([`BalancingExperiments.cs`](Assets/Tests/PlayMode/BalancingExperiments.cs), runner [`BotShiftRunner.cs`](Assets/Tests/PlayMode/Bots/BotShiftRunner.cs)):
- Each shift loads the real level scene and applies one setting through [`LevelConfigurator.cs`](Assets/Tests/PlayMode/Bots/LevelConfigurator.cs). All other values stay at the level's built value.
- The shift is played to its normal end (victory, or defeat by Shift Penalty or an empty bar) at 12x game speed.
- Every setting is played with seeds 1 to 5 for each bot, so all settings and both bots face the same random request sequences.
- A stuck bot, an unreachable target, a shift that doesn't end, or a penalty applied the wrong number of times is recorded as a *technical failure*, not as a defeat.

**Measurements (per shift)**, collected from game events by [`ShiftStatsCollector.cs`](Assets/Tests/PlayMode/Bots/ShiftStatsCollector.cs):
- outcome and defeat cause;
- requests generated, treated, expired and still open;
- final Shift Penalty;
- mean and longest request wait;
- time-averaged and peak open requests;
- food and coffee machine uses, and the lowest hunger and wakefulness bars;
- time spent refuelling and idle;
- distance walked;
- wrong deliveries.

**Statistics** ([`analyze.py`](PlaytestAnalysis/analyze.py)):
- Per setting and bot: win rate with a 95% Wilson interval, and means with 95% t-intervals, medians, standard deviations, minima/maxima and percentiles of the per-shift values ([`setting_statistics_full.csv`](PlaytestAnalysis/summaries/setting_statistics_full.csv)).
- Trends: Spearman rank correlation between the parameter and per-shift outcomes ([`trend_tests.csv`](PlaytestAnalysis/summaries/trend_tests.csv)).
- Bot comparison: paired Wilcoxon signed-rank tests on the same setting and seed ([`bot_comparison_tests.csv`](PlaytestAnalysis/summaries/bot_comparison_tests.csv)).
- Cross-experiment check: a Kruskal-Wallis test on the replays of the unchanged levels ([`baseline_replication_tests.csv`](PlaytestAnalysis/summaries/baseline_replication_tests.csv)).
- With 5 runs per cell, a single win-rate cell has a wide interval (5/5 wins gives 57% to 100%). Conclusions therefore rest on consistent trends across neighbouring settings and on the trend tests, not on single cells.

**Data cleaning.**
- The original CSVs are read only.
- All 9 files share one 44-column schema, and there are no missing measurement values or duplicate (file, setting, bot, seed) keys.
- Blank configuration cells mean "the level's built value" and are filled from the level builders.
- One run is excluded as a technical failure: E4, Hard, deadline 45, Simple, seed 3. Its 8th request expired after the bot had already been dismissed, so the runner's consistency check misfired. The check has since been corrected, and the row is kept in the CSV.
- Defeats from penalties or empty bars are valid results and are kept.
- The stored summary CSVs match a recomputation from the raw rows.

**Design targets (assumptions, not measurements).** The assignment gives no difficulty targets, so the analysis uses these proposed ones ([`design_target_checks.csv`](PlaytestAnalysis/summaries/design_target_checks.csv)):

| Level | Advanced bot | Simple bot | Idle time (Simple) |
|---|---|---|---|
| Easy | – | wins ≥ 80%, mean penalty ≤ 25 | ≤ 25% of the shift |
| Medium | wins ≥ 80% | wins ≥ 60%, mean penalty 10–60 | ≤ 25% |
| Hard | wins ≥ 80%, mean penalty ≥ 20 | wins ≤ 60% | ≤ 25% |

## Research Question 1: Ideal Number of Patients

### Objective
Find the patient count per level at which the workload is right for that difficulty.

### Experimental Configuration
[`E1_PatientCount`](Assets/Tests/PlayMode/BalancingExperiments.cs#L129):
- Easy: 2, 3, 4 and 5 patients.
- Medium: 4, 5, 6 and 7 patients.
- Hard: 6, 7, 8 and 9 patients.

That is 120 shifts in total, with 0 technical failures, all run on the E1/E2 computer. Built values: Easy 3, Medium 5, Hard 6.

### Measurements
Win rate, final Shift Penalty, completion rate (treated / (treated + expired)), mean request wait, and idle share.

### Results and Visualizations

| Level | Patients | Win: Simple | Win: Advanced | Penalty: Simple | Penalty: Advanced | Completion: Simple | Completion: Advanced | Mean wait (s), Simple |
|---|---|---|---|---|---|---|---|---|
| Easy | 2 | 100% | 100% | 0 | 0 | 1.00 | 1.00 | 23 |
| Easy | **3** | 100% | 100% | 0 | 0 | 1.00 | 1.00 | 39 |
| Easy | 4 | 100% | 100% | 0 | 0 | 1.00 | 1.00 | 54 |
| Easy | 5 | 100% | 100% | 0 | 0 | 1.00 | 1.00 | 69 |
| Medium | 4 | 100% | 100% | 0 | 0 | 1.00 | 1.00 | 54 |
| Medium | **5** | 100% | 100% | 33.6 | 2.4 | 0.86 | 0.99 | 65 |
| Medium | 6 | 100% | 100% | 67.2 | 16.8 | 0.74 | 0.94 | 72 |
| Medium | 7 | 40% | 80% | 93.6 | 38.4 | 0.64 | 0.87 | 74 |
| Hard | **6** | 0% | 100% | 100 | 66.0 | 0.57 | 0.86 | 62 |
| Hard | 7 | 0% | 20% | 86.0 | 84.0 | 0.57 | 0.79 | 61 |
| Hard | 8 | 0% | 0% | 100 | 100 | 0.55 | 0.70 | 58 |
| Hard | 9 | 0% | 0% | 100 | 89.0 | 0.55 | 0.66 | 60 |

Bold rows are the built values. Penalties are mean final Shift Penalty in percentage points. Full table: [`q1_summary.csv`](PlaytestAnalysis/summaries/q1_summary.csv).

![Q1: number of patients](PlaytestAnalysis/graphs/q1_patients.png)

### Analysis
- **Easy.** Patient count isn't a difficulty lever here. From 2 to 5 patients both bots win every shift with no penalty. The only effect is the mean wait, which rises from 23 to 69 s (Spearman ρ = 0.97, p < 0.001), while requests stay well inside Easy's 120 s deadline.
- **Medium.** The workload threshold lies between 4 and 6 patients:
  - The Simple bot's penalty climbs steeply: 0, then 33.6, 67.2 and 93.6 (ρ = 0.97, p < 0.001).
  - At 7 patients the Simple bot wins only 40%, and the Advanced bot loses for the first time (80%).
  - The bots differ significantly (Wilcoxon p < 0.001 for both treated and penalty). The Advanced bot stays near zero penalty at 5 patients.
- **Hard.** The drop-off is sharp:
  - At 6 patients the Advanced bot wins every shift, but with a 66 penalty.
  - At 7 patients it wins 20% of the time, and from 8 it never wins.
  - The Simple bot never wins at any count.
  - Adding patients beyond 6 lowers the Advanced bot's treated count (27.2 at 6, 12.0 at 9; ρ = –0.77, p < 0.001). Requests pile up faster than they can be worked through, and refuelling errands get squeezed out.

### Preliminary Answer
- **Easy: 3** (keep). Every tested count meets the Easy targets, and 3 keeps waits short. Use the deadline or interval, not patient count, if Easy should be harder.
- **Medium: 5** (keep). It's the only tested count that meets all Medium targets: Simple wins with a 33.6 penalty, and Advanced is nearly penalty-free. 4 removes all pressure, and 6 pushes the Simple penalty to 67, above the assumed 60 limit.
- **Hard: 6** (keep). It's the largest count the efficient bot can still win (5/5), while the less efficient bot always loses. 7 is already too many in this data.

### Limitations
- Run on the slower E1/E2 computer, so the measured penalties are likely higher than on the E3–E5 computer. On the E3–E5 computer, Hard with 6 patients gave the Advanced bot a penalty of 18–30 instead of 66.
- Whether 7 Hard patients is winnable there is untested.

### Test References
[`BalancingExperiments.E1_PatientCount`](Assets/Tests/PlayMode/BalancingExperiments.cs#L129) · raw data [`e1_patient_count.csv`](PlaytestResults/e1_patient_count.csv) · Unity summary [`e1_patient_count_summary.csv`](PlaytestResults/e1_patient_count_summary.csv)

## Research Question 2: Ideal Energy and Wakefulness Restoration

### Objective
Find how much the food (hunger) and coffee (wakefulness) machines should restore, so that managing them matters without being frustrating.

### Experimental Configuration
[`E2_ResourceRestore`](Assets/Tests/PlayMode/BalancingExperiments.cs#L140), Medium only:
- Food restore 15, 25, 35 and 50, with coffee at its built 20.
- Separately, coffee restore 15, 25, 35 and 50, with food at 20.
- Plus the level as built (20 / 20).

Each amount is a percentage of the bar. The two resources are varied **separately**, so their effects can be isolated. That is 90 shifts with 0 technical failures, run on the E1/E2 computer.

### Measurements
Win rate, defeats by an empty bar, machine uses, share of the shift spent refuelling, lowest bars, requests treated, and final penalty.

### Results and Visualizations

| Varied | Amount | Win: Simple | Win: Advanced | Penalty: Simple | Penalty: Advanced | Uses of the varied machine (Simple) | Refuelling share (Simple) | Treated (Simple) |
|---|---|---|---|---|---|---|---|---|
| Food | 15 | 100% | 100% | 40.8 | 4.8 | 14.4 | 28% | 17.0 |
| Food / Coffee | **20** | 100% | 100% | 36.0 | 2.4 | 10.8 (food) / 14.6 (coffee) | 28% | 17.2 |
| Food | 25 | 100% | 100% | 33.6 | 0.0 | 9.0 | 28% | 18.4 |
| Food | 35 | 100% | 100% | 26.4 | 4.8 | 6.4 | 28% | 18.2 |
| Food | 50 | 100% | 100% | 19.2 | 0.0 | 4.8 | 25% | 18.6 |
| Coffee | 15 | 100% | 100% | 40.8 | 16.8 | 19.0 | 28% | 16.4 |
| Coffee | 25 | 100% | 100% | 19.2 | 0.0 | 11.4 | 24% | 20.4 |
| Coffee | 35 | 100% | 80% | 14.4 | 2.4 | 8.4 | 23% | 19.8 |
| Coffee | 50 | 100% | 100% | 14.4 | 2.4 | 6.0 | 23% | 19.8 |

Bold row: the built value. Full table: [`q2_summary.csv`](PlaytestAnalysis/summaries/q2_summary.csv).

![Q2: restore amounts](PlaytestAnalysis/graphs/q2_restore.png)
![Q2: lowest bars](PlaytestAnalysis/graphs/q2_lowest_bars.png)

### Analysis
- **No setting made the game unwinnable.** In 90 shifts there was a single defeat by an empty bar: the Advanced bot fell asleep once, at coffee 35. That's an unexpected outlier, since it's a *more* generous setting, and is most likely a planning slip rather than a trend (coffee 50 has no defeats).
- **Bigger refills mean fewer trips, not less refuelling time.**
  - Food uses fall from 14.4 to 4.8 as the food restore rises from 15 to 50, and coffee uses fall from 19.0 to 6.0.
  - The share of the shift spent on refuelling only drops from about 28% to 23–25%. Each trip tops up more, so the bots go less often but still spend roughly a quarter of the shift on it.
  - In other words, refuelling remains a meaningful part of the game at every tested amount.
- **Effect on patient care.**
  - Coffee matters more than food. Coffee 25 halves the Simple bot's penalty compared with 20 (36.0 to 19.2). Food needs 50 to reach the same level.
  - Both trends are significant for the Simple bot: food ρ = –0.50 (p = 0.010), coffee ρ = –0.62 (p < 0.001).
  - Coffee shows **diminishing returns** above 35 (14.4 at both 35 and 50).
  - The Advanced bot is hardly affected (penalty 0–5) except at coffee 15 (16.8). A low coffee restore is the setting that starts to hurt even an efficient player.

### Preliminary Answer
- **Food restore: 20** (keep). Lowering it to 15 adds trips without adding challenge, and raising it barely helps until 50.
- **Coffee restore: 20 (keep), or 25 if Medium should be gentler for weaker players.** 25 is the knee of the curve: it halves the Simple bot's penalty, with little gain beyond 35. Don't go below 20, because 15 is the only setting that noticeably hurts the efficient bot.
- **Easy and Hard: undetermined.** Only Medium was tested. Keep 20 until E2 is rerun on all levels (the test now covers all three).

### Limitations
- Medium only, on the slower E1/E2 computer.
- A partial all-levels rerun was stopped and not merged, so it isn't analysed. Its Easy part (90 shifts, all won) is in commit `aaa3349` only.
- The bots refuel by fixed rules (thresholds), whereas players may refuel earlier or later.

### Test References
[`BalancingExperiments.E2_ResourceRestore`](Assets/Tests/PlayMode/BalancingExperiments.cs#L140) · raw data [`e2_resource_restore.csv`](PlaytestResults/e2_resource_restore.csv) · Unity summary [`e2_resource_restore_summary.csv`](PlaytestResults/e2_resource_restore_summary.csv)

## Research Question 3: Ideal Minimum Time Between Requests

### Objective
Find the minimum gap between one patient's consecutive requests: long enough to avoid a flood of requests, short enough to avoid idle time.

### Experimental Configuration
[`E3_RequestInterval`](Assets/Tests/PlayMode/BalancingExperiments.cs#L155), on all three levels:
- Minimum gap of 15, 30, 45, 60 and 90 s, plus each level's built value (Easy 10, Medium 8, Hard 8).
- The maximum gap is the minimum plus the level's spread (Easy +10 s, Medium and Hard +8 s).

That is 180 shifts with 0 technical failures, run on the E3–E5 computer.

### Measurements
Requests generated (per shift and per minute), completion rate, penalty, win rate, idle share, and average number of open requests.

### Results and Visualizations

| Level | Min gap (s) | Requests/min (Simple) | Win: Simple | Win: Advanced | Penalty: Simple | Penalty: Advanced | Idle: Simple | Idle: Advanced | Open requests (avg) |
|---|---|---|---|---|---|---|---|---|---|
| Easy | **10** | 3.6 | 100% | 100% | 0 | 0 | 4% | 4% | 2.1 |
| Easy | 15 | 3.4 | 100% | 100% | 0 | 0 | 6% | 6% | 1.8 |
| Easy | 30 | 3.0 | 100% | 100% | 0 | 0 | 13% | 14% | 1.2 |
| Easy | 45 | 2.4 | 100% | 100% | 0 | 0 | 24% | 33% | 0.8 |
| Easy | 60 | 1.9 | 100% | 100% | 0 | 0 | 39% | 47% | 0.6 |
| Easy | 90 | 1.2 | 100% | 100% | 0 | 0 | 61% | 66% | 0.5 |
| Medium | **8** | 4.4 | 100% | 100% | 4.8 | 2.4 | 2% | 2% | 4.1 |
| Medium | 15 | 4.1 | 100% | 100% | 0 | 0 | 4% | 4% | 3.7 |
| Medium | 30 | 3.8 | 100% | 100% | 0 | 0 | 9% | 8% | 2.7 |
| Medium | 45 | 3.4 | 100% | 100% | 0 | 0 | 13% | 11% | 2.1 |
| Medium | 60 | 3.0 | 100% | 100% | 0 | 0 | 17% | 19% | 1.5 |
| Medium | 90 | 2.2 | 100% | 100% | 0 | 0 | 35% | 46% | 1.0 |
| Hard | **8** | 3.5 | 0% | 100% | 100 | 30.0 | 3% | 2% | 4.9 |
| Hard | 15 | 3.4 | 0% | 100% | 100 | 12.0 | 6% | 4% | 4.5 |
| Hard | 30 | 3.9 | 60% | 100% | 91.0 | 6.0 | 8% | 7% | 3.7 |
| Hard | 45 | 3.6 | 100% | 100% | 51.0 | 3.0 | 11% | 10% | 3.0 |
| Hard | 60 | 3.1 | 100% | 100% | 48.0 | 0 | 15% | 14% | 2.4 |
| Hard | 90 | 2.5 | 100% | 100% | 42.0 | 0 | 27% | 38% | 1.6 |

- Requests per minute are requests generated divided by the shift length (Easy 5, Medium 6, Hard 7 min).
- Hard Simple at gaps of 8–15 s generates *fewer* requests per minute, because the bot is dismissed early and the shift stops. Compare the Advanced bot there (5.7/min at 8 s).
- Full table: [`q3_summary.csv`](PlaytestAnalysis/summaries/q3_summary.csv).

![Q3: request interval](PlaytestAnalysis/graphs/q3_interval.png)

### Analysis
- **Longer gaps mean more idle time on every level.** The trend is very strong (ρ ≈ 0.98, p < 0.001), and idle time passes the assumed 25% limit at:
  - Easy: 60 s (the Simple bot is at 24% already at 45 s);
  - Medium: 90 s;
  - Hard: 90 s.
- **Pressure only matters on Hard.**
  - Easy and Medium have no or negligible penalties at every gap. The Medium baseline has 4.8 for Simple on this computer, and the gap has no significant effect on Medium penalties (p = 0.15).
  - On Hard, the gap decides whether the Simple bot survives: 0% wins at 8–15 s, 60% at 30 s, 100% from 45 s (ρ = 0.84, p < 0.001).
  - The Advanced bot's penalty falls from 30 to 0 over the same range.
- **Trade-off.** Short gaps keep the nurse busy (2–6% idle) and the backlog high (4–5 open requests on Medium and Hard). Gaps of 60 s or more make the shift feel empty without adding any challenge.

### Preliminary Answer
- **Easy: 10 s** (keep; anything up to 30 s works). It's busy enough to stay engaging, with no penalties. 45 s or more makes Easy idle.
- **Medium: 8 s** (keep). Medium's pressure comes from patient count and deadline. Lengthening the gap only adds idle time.
- **Hard: 8 s** (keep). This is the only gap where Hard meets all assumed targets: the Advanced bot wins with a 30 penalty, and the Simple bot loses. At 15 s, Hard stays unbeatable for the Simple bot but becomes too comfortable for the Advanced bot (12 penalty). At 30 s or more, the Simple bot starts winning.

### Limitations
- The interval interacts with patient count, since total request load ≈ patients ÷ mean gap. The interval was varied at each level's built patient count only.
- Run on the E3–E5 computer, which on the Medium baseline gives lower Simple-bot penalties than the E1/E2 computer (4.8 here versus 33.6–36.0 there).

### Test References
[`BalancingExperiments.E3_RequestInterval`](Assets/Tests/PlayMode/BalancingExperiments.cs#L155) · raw data [`e3_request_interval.csv`](PlaytestResults/e3_request_interval.csv) · Unity summary [`e3_request_interval_summary.csv`](PlaytestResults/e3_request_interval_summary.csv)

## Research Question 4: Ideal Time Before a Penalty

### Objective
Find how long a request should last before it expires and adds Shift Penalty: enough pressure to matter, while leaving time to read the symptom, find the item and deliver it.

### Experimental Configuration
[`E4_Deadline`](Assets/Tests/PlayMode/BalancingExperiments.cs#L165), on all three levels:
- Deadlines of 20, 30, 45, 60 and 90 s, plus each level's built value (Easy 120, Medium 90, Hard 75).

That is 170 shifts. One was excluded as a technical failure (Hard 45 s, Simple, seed 3), leaving 169 valid. Run on the E3–E5 computer.

### Measurements
Win rate, penalty, completion rate, mean request wait, and mean time to treatment (treated requests only).

### Results and Visualizations

| Level | Deadline (s) | Win: Simple | Win: Advanced | Penalty: Simple | Penalty: Advanced | Completion: Simple | Completion: Advanced | Mean wait (s), Simple / Advanced |
|---|---|---|---|---|---|---|---|---|
| Easy | 20 | 0% | 0% | 100 | 100 | 0.35 | 0.53 | 17 / 17 |
| Easy | 30 | 60% | 100% | 84.0 | 56.0 | 0.56 | 0.76 | 26 / 22 |
| Easy | 45 | 100% | 100% | 36.0 | 14.0 | 0.78 | 0.93 | 34 / 28 |
| Easy | 60 | 100% | 100% | 0 | 0 | 1.00 | 1.00 | 37 / 34 |
| Easy | 90 | 100% | 100% | 0 | 0 | 1.00 | 1.00 | 37 / 40 |
| Easy | **120** | 100% | 100% | 0 | 0 | 1.00 | 1.00 | 37 / 39 |
| Medium | 20 | 0% | 0% | 100 | 100 | 0.41 | 0.52 | 18 / 16 |
| Medium | 30 | 0% | 0% | 100 | 100 | 0.44 | 0.62 | 26 / 23 |
| Medium | 45 | 0% | 60% | 100 | 95.2 | 0.53 | 0.77 | 39 / 34 |
| Medium | 60 | 40% | 100% | 91.2 | 43.2 | 0.66 | 0.88 | 49 / 42 |
| Medium | **90** | 100% | 100% | 7.2 | 2.4 | 0.97 | 0.99 | 62 / 56 |
| Hard | 20 | 0% | 0% | 100 | 100 | 0.29 | 0.55 | 18 / 16 |
| Hard | 30 | 0% | 0% | 100 | 98.0 | 0.39 | 0.60 | 24 / 23 |
| Hard | 45 | 0% (4 runs) | 0% | 100 | 100 | 0.44 | 0.71 | 39 / 35 |
| Hard | 60 | 0% | 60% | 100 | 77.0 | 0.46 | 0.86 | 51 / 45 |
| Hard | **75** | 0% | 100% | 100 | 21.0 | 0.54 | 0.96 | 60 / 56 |
| Hard | 90 | 20% | 100% | 72.0 | 6.0 | 0.77 | 0.99 | 68 / 60 |

Full table, including the median and the 25th/75th/90th percentiles of the per-shift mean wait and mean treatment time: [`q4_summary.csv`](PlaytestAnalysis/summaries/q4_summary.csv), [`setting_statistics_full.csv`](PlaytestAnalysis/summaries/setting_statistics_full.csv).

![Q4: deadline](PlaytestAnalysis/graphs/q4_deadline.png)

### Analysis
- **The deadline is the strongest lever tested.** Every level has a cliff:
  - **Easy** collapses between 45 and 60 s. At 45 s the Simple bot still wins but with a 36 penalty; from 60 s there are no penalties at all.
  - **Medium** collapses between 60 and 90 s. At 60 s the Simple bot wins only 40% (91 penalty); at 90 s both win (7.2 / 2.4).
  - **Hard** collapses between 60 and 75 s for the Advanced bot (60% to 100% wins). The Simple bot only starts to survive at 90 s (20%).
- The trends are significant on all levels for both bots (penalty ρ from –0.77 to –0.94, p < 0.001), except Hard/Simple, which loses at almost every deadline (ρ = –0.40, p = 0.034).
- **Easy at 120 s puts no time pressure on the player.** Requests are answered in about 37 s on average, so 60, 90 and 120 s give identical results.
- At the built deadlines, even the efficient bot's requests stay open about 39–56 s on average (Easy to Hard; the time rises with the number of open requests). Deadlines of 30 s or less are unwinnable everywhere: there's not enough time to walk to a closet and back, before any diagnosis time.

### Preliminary Answer
- **Easy: 90–120 s** (keep 120, or lower to 90). Every value ≥ 60 s performs identically. 60 s sits right at the cliff and leaves no margin for a slower human or slower hardware.
- **Medium: 90 s** (keep). It meets all targets except the assumed minimum 10 Simple penalty (7.2 here; 33.6–36.0 on the E1/E2 computer). 60 s is far too harsh. An intermediate 75 s was not tested and would be the next thing to try if Medium should be harder.
- **Hard: 75 s** (keep). This is the only tested deadline that meets all Hard targets: the Advanced bot wins with a 21 penalty, and the Simple bot loses. 90 s makes Hard comfortable for an efficient player (6 penalty).

### Limitations
- Individual request times are not recorded, only per-shift means and maxima. The percentiles are therefore of per-shift means, not of single requests.
- The bots diagnose instantly. Humans also need reading and reasoning time, so a human-friendly deadline is probably somewhat longer than these results suggest, especially on Easy.

### Test References
[`BalancingExperiments.E4_Deadline`](Assets/Tests/PlayMode/BalancingExperiments.cs#L165) · raw data [`e4_deadline.csv`](PlaytestResults/e4_deadline.csv) · Unity summary [`e4_deadline_summary.csv`](PlaytestResults/e4_deadline_summary.csv)

## Research Question 5: Ideal Number of Simultaneous Requests

### Objective
Find the cap on how many patients may need the nurse at once (`PatientRequestTracker.maxSimultaneousRequests`; 0 = no cap). A patient due to request while the cap is reached waits for its next interval.

### Experimental Configuration
[`E5_MaxSimultaneousRequests`](Assets/Tests/PlayMode/BalancingExperiments.cs#L173):
- Caps from 1 up to the level's patient count, plus "no cap" (the built value).
- A cap equal to the patient count behaves like no cap (for example, Hard 6).

That is 160 shifts with 0 technical failures, run on the E3–E5 computer.

### Measurements
Win rate, penalty, completion rate, mean wait, configured cap versus observed peak and average open requests, and idle share.

### Results and Visualizations

| Level | Cap | Peak open (observed) | Avg open | Win: Simple | Win: Advanced | Penalty: Simple | Penalty: Advanced | Mean wait (s), Simple | Idle (Simple) |
|---|---|---|---|---|---|---|---|---|---|
| Easy | 1 | 1 | 0.7 | 100% | 100% | 0 | 0 | 15 | 12% |
| Easy | 2 | 2 | 1.5 | 100% | 100% | 0 | 0 | 27 | 4% |
| Easy | 3 | 3 | 2.1 | 80% | 100% | 0 | 0 | 36 | 5% |
| Easy | **none** | 3 | 2.1 | 100% | 100% | 0 | 0 | 36 | 4% |
| Medium | 1 | 1 | 0.8 | 100% | 100% | 0 | 0 | 15 | 8% |
| Medium | 2 | 2 | 1.8 | 100% | 100% | 0 | 0 | 29 | 2% |
| Medium | 3 | 3 | 2.7 | 100% | 100% | 0 | 0 | 44 | 2% |
| Medium | 4 | 4 | 3.5 | 100% | 100% | 0 | 0 | 53 | 2% |
| Medium | 5 | 5 | 4.2 | 100% | 100% | 12.0 | 2.4 | 62 | 2% |
| Medium | **none** | 5 | 4.2 | 100% | 100% | 16.8 | 0 | 63 | 2% |
| Hard | 2 | 2 | 1.8 | 80% | 100% | 0 | 0 | 35 | 3% |
| Hard | 3 | 3 | 2.8 | 100% | 100% | 12.0 | 0 | 50 | 2% |
| Hard | 4 | 4 | 3.6 | 80% | 100% | 65.0 | 6.0 | 58 | 2% |
| Hard | 5 | 5 | 4.5 | 0% | 80% | 100 | 6.0 | 61 | 3% |
| Hard | 6 | 6 | 4.9 | 0% | 100% | 100 | 27.0 | 62 | 3% |
| Hard | **none** | 6 | 4.9 | 0% | 100% | 100 | 18.0 | 60 | 4% |

The observed peak always equals the cap, so the cap is respected and always reached. Full table: [`q5_summary.csv`](PlaytestAnalysis/summaries/q5_summary.csv).

![Q5: maximum simultaneous requests](PlaytestAnalysis/graphs/q5_max_concurrent.png)

### Analysis
- **Easy and Medium.** The cap changes how the shift *feels*, not whether it's won:
  - A cap of 1 halves the mean wait or more (Easy 36 to 15 s, Medium 63 to 15 s) and adds idle time.
  - The only losses are single "fell asleep" defeats: Easy cap 3 (Simple) and Hard cap 2 and 5 (one bot each). They come from refuelling, not from the cap.
  - On Medium, caps of 1–4 remove the Simple bot's penalty entirely (16.8 down to 0; ρ = 0.65, p < 0.001), making Medium easier than the assumed targets.
- **Hard.** The cap is a strong difficulty dial for the less efficient player:
  - Simple wins 80–100% at caps 2–4 and 0% at a cap of 5 or more. Its penalty climbs from 0 to 12, 65 and then 100 (ρ = 0.92, p < 0.001).
  - The Advanced bot wins at every cap, and its penalty only rises above 6 with a cap of 6 or no cap (18–27).
  - The bots differ most here (Wilcoxon p < 0.001).

### Preliminary Answer
- **Easy: no cap** (keep). With 3 patients a cap has no gameplay effect, and a cap of 1 only adds idle time.
- **Medium: no cap** (keep). Any cap of 4 or less removes the penalty pressure that gives Medium its challenge.
- **Hard: no cap** (keep) for the standard difficulty. It's the setting where the efficient player is pressed (18–27 penalty) and the less efficient one loses. **A cap of 4** is the best candidate if Hard should be survivable for a weaker player (Simple 80% wins, 65 penalty) while staying challenging (Advanced 6 penalty).

### Limitations
- A cap changes the effective request rate, so it interacts with the interval (Q3) and the patient count (Q1).
- The "fell asleep" defeats at caps 2, 3 and 5 are single events in 5 runs, so they can't be distinguished from chance.

### Test References
[`BalancingExperiments.E5_MaxSimultaneousRequests`](Assets/Tests/PlayMode/BalancingExperiments.cs#L173) · raw data [`e5_max_concurrent.csv`](PlaytestResults/e5_max_concurrent.csv) · Unity summary [`e5_max_concurrent_summary.csv`](PlaytestResults/e5_max_concurrent_summary.csv)

## Diagnostic Puzzle Analysis

The existing data **doesn't support any conclusion about the diagnostic puzzle.**
- In every experiment, both bots chose the correct item every time. The `wrong_treatments` and `deliberate_wrong_picks` columns are 0 in all 730 rows, and diagnosis takes the bots no measurable time.
- The experiment designed to simulate wrong choices, [`E6b_WrongTreatmentPenalty`](Assets/Tests/PlayMode/BalancingExperiments.cs#L190) (bots pick a wrong item 25% of the time), was not run.
- Its logical correctness (each symptom has at least one treating item, and descriptions never name the item) is covered by the treatment-data validation and the EditMode tests, not by these experiments.
- A simulated error rate would show what wrong deliveries *cost*, but not how hard the puzzle is for people. That needs human playtests measuring time to choose an item and wrong-item rates per symptom.

## Recommended Gameplay Configuration

Values are per level; **bold** marks a recommended change, and every other value is "keep as built".

| Parameter | Current Value (E / M / H) | Recommended Easy | Recommended Medium | Recommended Hard | Evidence and Justification |
|---|---|---|---|---|---|
| Number of patients | 3 / 5 / 6 | 3 | 5 | 6 | Q1: Easy is penalty-free at 2–5. Medium 5 is the only count meeting all targets (6 gives a Simple penalty of 67). Hard 6 is the most the Advanced bot can win (7 gives 20% wins). |
| Energy (food) restore | 20 / 20 / 20 | undetermined (keep 20) | 20 | undetermined (keep 20) | Q2 (Medium only): no defeats at 15–50. Higher amounts mainly reduce trips (14.4 to 4.8). Simple penalty 36.0 at 20 vs 19.2 at 50. |
| Wakefulness (coffee) restore | 20 / 20 / 20 | undetermined (keep 20) | 20, or **25** for a gentler Medium | undetermined (keep 20) | Q2: coffee is the bigger lever. 25 halves the Simple penalty (36.0 to 19.2), with diminishing returns above 35. 15 hurts even the Advanced bot (16.8). |
| Minimum request interval | 10 / 8 / 8 s | 10 s (≤ 30 s) | 8 s | 8 s | Q3: longer gaps add idle time (≥ 25% from 45–90 s) without adding challenge on Easy and Medium. Hard 8 s is the only gap meeting all Hard targets. |
| Time before a penalty | 120 / 90 / 75 s | 120 s (or **90 s**) | 90 s | 75 s | Q4: cliffs at Easy 45–60 s, Medium 60–90 s and Hard 60–75 s. Easy is identical from 60 to 120 s, so 90 keeps a safety margin. Medium 75 s is untested. |
| Maximum simultaneous requests | none / none / none | none | none | none (**4** as an optional easier Hard) | Q5: caps of 4 or less remove Medium's pressure. On Hard, cap 4 lets the Simple bot win 80% with the Advanced bot at a 6 penalty. |

**This combination hasn't been tested as a whole.** Because nearly all values are the current ones, the as-built replays are the closest existing check. Any change, such as coffee 25 together with the Hard cap of 4, needs a combined validation run.

## Limitations

- **Two machines, measurably different results.**
  - Every experiment replays the unchanged levels with the same seeds. Kruskal-Wallis tests show these replays differ ([`baseline_replications.csv`](PlaytestAnalysis/summaries/baseline_replications.csv), [graph](PlaytestAnalysis/graphs/baseline_replications.png)):
    - Medium: Advanced p = 0.003, Simple p = 0.012.
    - Hard Advanced: p = 0.010.
    - Easy Advanced: p = 0.003, though all Easy replays are penalty-free wins (treated counts 14.0 vs 15.2–15.6).
  - On the E1/E2 computer, the as-built results are worse:
    - Medium, Simple bot penalty: 33.6–36.0 there vs 4.8–16.8 on the E3–E5 computer.
    - Hard, Advanced bot penalty: 66.0 vs 18.0–30.0.
    - Hard, Advanced bot treated: 27.2 vs 32.4–32.8.
  - The most likely cause is a lower frame rate on the E1/E2 computer, which slows the bots per game second. This means:
    - Q1 and Q2 look harder than Q3–Q5 would on the same computer.
    - The analysis compares settings only within an experiment.
    - E1, and E2 on all levels, should be rerun on the E3–E5 computer.
- **Sample size.** 5 runs per bot and setting give wide intervals on single win rates (5/5 wins gives 57–100%). Neighbouring settings and trend tests carry the conclusions.
- **Technical failures.** 1 of 720 experiment shifts, a false alarm explained under Data cleaning. No navigation failures, stuck bots or timeouts.
- **Bot behaviour.**
  - Both bots diagnose perfectly and instantly, and refuel by fixed rules.
  - The Simple bot never sprints, and the Advanced bot uses perfect remaining-time information from the patient monitor.
  - Human players will be slower to diagnose and less consistent. Treat the bots as a lower and upper bound on efficiency, not as players.
- **Missing measurements.** There are no per-request timings (only per-shift means and maxima), no data on diagnostic errors, and no human data.
- **Partial coverage.** Q2 covers Medium only. Penalty sizes (E6a) and wrong-item costs (E6b) were not run.
- **One factor at a time.** Each experiment varied one parameter at the built values of the others. Patient count, interval, cap and deadline all change the same request load, so their effects add up, and their interactions were not measured.

## Conclusions and Future Work

The bots indicate that the built Easy, Medium and Hard configurations already sit close to sensible difficulty targets:
- Easy is forgiving.
- Medium pressures a less efficient player without beating them.
- Hard separates an efficient player (wins with a penalty) from a less efficient one (loses).

The deadline and patient count are the steepest levers and should be changed only in small steps. The request interval mostly tunes busyness. The vending amounts are a gentle lever, with coffee mattering more than food.

To raise confidence:
1. Rerun E1, and E2 on all levels, on the E3–E5 computer, so all five experiments share one machine.
2. Test the values left between the tested ones, especially Medium at 75 s and Hard with 7 patients on that computer.
3. Run E6a/E6b for penalty sizes and wrong-item costs.
4. Run a combined validation of the final configuration.
5. Run short human playtests on Easy and Medium to measure diagnosis time and wrong-item rates. The bots can't provide these.

## Reproducing the analysis

See [`PlaytestAnalysis/README.md`](PlaytestAnalysis/README.md). In short, from the repository root:

```
pip install -r PlaytestAnalysis/requirements.txt
python PlaytestAnalysis/analyze.py
```

The experiments themselves are run as described in [`tests_instruction.md`](tests_instruction.md).
