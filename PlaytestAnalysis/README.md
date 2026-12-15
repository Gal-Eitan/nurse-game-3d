# Playtest analysis

`analyze.py` turns the raw bot-playtest CSVs in [`../PlaytestResults/`](../PlaytestResults/) into the statistics, graphs and validation report used by [`../bot_feedback.md`](../bot_feedback.md). It only reads the CSVs and never modifies them.

## Reproduce

From the repository root, with Python 3.10 or newer:

```
python -m venv .venv
.venv\Scripts\activate          (Windows; on macOS/Linux: source .venv/bin/activate)
pip install -r PlaytestAnalysis/requirements.txt
python PlaytestAnalysis/analyze.py
```

The options `--input <folder>` (default `PlaytestResults`) and `--output <folder>` (default `PlaytestAnalysis`) change the folders. The script uses `git log` to record who last committed each CSV. Without git it writes "unknown".

Close any CSV from `summaries/` that is open in Excel before running: Excel locks open files, and the script then stops with a `PermissionError`.

## Outputs

| Path | Contents |
|---|---|
| `validation_report.md` | Files, schema and consistency checks, excluded runs (technical failures), baseline-replication tests |
| `summaries/overview.csv` | Shifts, valid runs, technical failures and victories per file |
| `summaries/q1_summary.csv` … `q5_summary.csv` | One row per level, setting and bot: win rate with 95% Wilson interval, defeats by cause, and means of the key measurements |
| `summaries/setting_statistics.csv` / `_full.csv` | Every measurement per setting and bot (mean, median, std, min/max, 25th/75th/90th percentiles, 95% t-interval) |
| `summaries/trend_tests.csv` | Spearman correlation of each parameter with per-shift outcomes, per level and bot |
| `summaries/bot_comparison_tests.csv` | Simple vs Advanced on the same setting and seed (paired Wilcoxon) |
| `summaries/baseline_replications.csv`, `baseline_replication_tests.csv` | The unchanged levels as replayed by each experiment, and Kruskal-Wallis tests of whether those replays agree |
| `summaries/design_target_checks.csv` | Each setting against the design targets in `DESIGN_TARGETS` (assumptions, not measurements) |
| `summaries/excluded_runs.csv` | Runs excluded as technical failures, with the reason |
| `graphs/*.png` | One figure per question, plus distributions, the bot comparison and the baseline replications |

## Assumptions in the script

- `LEVEL_BASELINE` holds each level's built values (from the level builders and vending machine prefabs). A blank configuration cell in a CSV means "left at this value". Update it if a level is rebuilt with different values.
- `QUESTION_FILES` maps each raw file to its question. New experiment files must be added there.
- `DESIGN_TARGETS` are proposed difficulty targets, not requirements. Edit them and rerun.
- Shifts whose outcome is `TechnicalFailure` are excluded from gameplay statistics and listed in the report. Defeats are kept.
