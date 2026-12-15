"""
Last Shift: analysis of the automated playtesting results.

Reads the raw per-shift CSVs that the Unity Test Framework bot experiments wrote to PlaytestResults/
(one row per simulated shift), validates them, and writes:

    summaries/   aggregated statistics per experimental setting and bot, statistical tests,
                 baseline-replication checks, design-target checks, and excluded runs
    graphs/      PNG figures
    validation_report.md   data-quality findings and every exclusion

The original CSV files are only read, never modified. The script holds no conclusions: the
recommendations in bot_feedback.md are written from its outputs.

Usage (from the repository root):
    python PlaytestAnalysis/analyze.py [--input PlaytestResults] [--output PlaytestAnalysis]
"""
from __future__ import annotations

import argparse
import subprocess
from pathlib import Path

import matplotlib

matplotlib.use("Agg")  # files only, no display needed

import matplotlib.pyplot as plt  # noqa: E402
import numpy as np  # noqa: E402
import pandas as pd  # noqa: E402
import seaborn as sns  # noqa: E402
from scipy import stats  # noqa: E402
from statsmodels.stats.proportion import proportion_confint  # noqa: E402

SCRIPT_DIR = Path(__file__).resolve().parent
REPO_ROOT = SCRIPT_DIR.parent

# ---------------------------------------------------------------------------------------------
# Game configuration (facts from the Unity project, not results)
# ---------------------------------------------------------------------------------------------

# Each level as built, from Assets/Scripts/Editor/{Easy,Medium,Hard}LevelBuilder.cs and the
# VendingMachine_Food / _Drink prefabs. A blank configuration cell in a CSV means "left at this value".
LEVEL_BASELINE = {
    "Easy": dict(patients=3, energy_restore=20.0, wake_restore=20.0, min_interval=10.0, max_interval=20.0,
                 deadline=120.0, max_concurrent=0, expiry_penalty=10.0, wrong_penalty=0.0, shift_s=300.0),
    "Medium": dict(patients=5, energy_restore=20.0, wake_restore=20.0, min_interval=8.0, max_interval=16.0,
                   deadline=90.0, max_concurrent=0, expiry_penalty=12.0, wrong_penalty=0.0, shift_s=360.0),
    "Hard": dict(patients=6, energy_restore=20.0, wake_restore=20.0, min_interval=8.0, max_interval=16.0,
                 deadline=75.0, max_concurrent=0, expiry_penalty=15.0, wrong_penalty=0.0, shift_s=420.0),
}

# CSV configuration column -> key in LEVEL_BASELINE.
CONFIG_COLUMNS = {
    "patients_cfg": "patients", "energy_restore": "energy_restore", "wake_restore": "wake_restore",
    "min_interval": "min_interval", "max_interval": "max_interval", "deadline": "deadline",
    "max_concurrent_cfg": "max_concurrent", "expiry_penalty": "expiry_penalty", "wrong_penalty": "wrong_penalty",
}

# Which raw file answers which research question. Files not listed here are reported but not analysed.
QUESTION_FILES = {
    "e1_patient_count.csv": "Q1",
    "e2_resource_restore.csv": "Q2",
    "e3_request_interval.csv": "Q3",
    "e4_deadline.csv": "Q4",
    "e5_max_concurrent.csv": "Q5",
}
FRAMEWORK_FILES = {"e0_framework_probe.csv", "e0_speedup_check.csv", "smoke_simple.csv", "smoke_advanced.csv"}

# Research question -> (series name, effective-configuration column that is varied, axis label).
QUESTION_SERIES = {
    "Q1": [("patients", "eff_patients", "Patients in the level")],
    "Q2": [("energy_restore", "eff_energy_restore", "Food machine restore (% of the hunger bar)"),
           ("wake_restore", "eff_wake_restore", "Coffee machine restore (% of the wakefulness bar)")],
    "Q3": [("min_interval", "eff_min_interval", "Minimum time between a patient's requests (s)")],
    "Q4": [("deadline", "eff_deadline", "Time before a request expires (s)")],
    "Q5": [("max_concurrent", "eff_max_concurrent", "Maximum simultaneous requests")],
}

TECHNICAL_FAILURE = "TechnicalFailure"

# Design targets used to judge settings. These are ASSUMPTIONS proposed for this report (the assignment
# gives no difficulty targets); change them here and re-run. The Simple bot stands in for a less
# efficient player and the Advanced bot for an efficient one. Bounds are inclusive; None = no bound.
DESIGN_TARGETS = {
    "Easy": {
        "Simple win rate": ("Simple", "win_rate", 0.8, None),
        "Simple mean Shift Penalty (pp)": ("Simple", "penalty_total_mean", None, 25.0),
        "Simple idle share of the shift": ("Simple", "idle_share_mean", None, 0.25),
    },
    "Medium": {
        "Advanced win rate": ("Advanced", "win_rate", 0.8, None),
        "Simple win rate": ("Simple", "win_rate", 0.6, None),
        "Simple mean Shift Penalty (pp)": ("Simple", "penalty_total_mean", 10.0, 60.0),
        "Simple idle share of the shift": ("Simple", "idle_share_mean", None, 0.25),
    },
    "Hard": {
        "Advanced win rate": ("Advanced", "win_rate", 0.8, None),
        "Advanced mean Shift Penalty (pp)": ("Advanced", "penalty_total_mean", 20.0, None),
        "Simple win rate": ("Simple", "win_rate", None, 0.6),
        "Simple idle share of the shift": ("Simple", "idle_share_mean", None, 0.25),
    },
}

# Per-run measurements summarised for every setting (column -> description, unit).
METRICS = {
    "requests": ("Requests generated", "count"),
    "treated": ("Requests treated", "count"),
    "expired": ("Requests expired", "count"),
    "open_at_end": ("Requests still open when the shift ended", "count"),
    "completion_rate": ("Treated / (treated + expired)", "ratio"),
    "treated_of_generated": ("Treated / generated", "ratio"),
    "requests_per_min": ("Requests generated per minute played", "1/min"),
    "penalty_total": ("Final Shift Penalty", "percentage points"),
    "avg_wait_s": ("Mean time a request stayed open (treated or expired)", "s"),
    "max_wait_s": ("Longest time a request stayed open", "s"),
    "avg_treat_s": ("Mean time from request to treatment (treated only)", "s"),
    "avg_concurrent": ("Time-averaged open requests", "count"),
    "max_concurrent": ("Peak open requests", "count"),
    "energy_visits": ("Food machine uses", "count"),
    "wake_visits": ("Coffee machine uses", "count"),
    "restoring_s": ("Time spent on refuelling errands", "s"),
    "restoring_share": ("Share of the shift on refuelling errands", "ratio"),
    "idle_s": ("Time with nothing to do", "s"),
    "idle_share": ("Share of the shift with nothing to do", "ratio"),
    "min_energy": ("Lowest hunger bar", "% of bar"),
    "min_wake": ("Lowest wakefulness bar", "% of bar"),
    "played_s": ("Shift time played", "s"),
    "survived_share": ("Share of the shift survived", "ratio"),
    "distance_m": ("Distance walked", "m"),
    "wrong_treatments": ("Wrong items delivered", "count"),
}

BOT_ORDER = ["Simple", "Advanced"]
BOT_COLORS = {"Simple": "#D9822B", "Advanced": "#2E6DA4"}
LEVEL_ORDER = ["Easy", "Medium", "Hard"]


# ---------------------------------------------------------------------------------------------
# Loading and validation
# ---------------------------------------------------------------------------------------------

def git_author(path: Path) -> str:
    """Who committed the file last (identifies which team member produced it); 'unknown' without git."""
    try:
        out = subprocess.run(["git", "log", "-1", "--format=%an (%h, %ad)", "--date=short", "--", str(path)],
                             cwd=REPO_ROOT, capture_output=True, text=True, timeout=20)
        return out.stdout.strip() or "uncommitted"
    except (OSError, subprocess.SubprocessError):
        return "unknown"


def load_raw_results(input_dir: Path) -> tuple[pd.DataFrame, list[dict]]:
    """All raw per-shift CSVs (not the *_summary.csv files, which are derived) in one table."""
    frames, files = [], []
    for path in sorted(input_dir.glob("*.csv")):
        if path.name.endswith("_summary.csv"):
            continue
        frame = pd.read_csv(path)
        frame["source_file"] = path.name
        frames.append(frame)
        files.append(dict(file=path.name, rows=len(frame), columns=len(frame.columns) - 1,
                          header=tuple(c for c in frame.columns if c != "source_file"),
                          committed_by=git_author(path),
                          role=QUESTION_FILES.get(path.name, "framework check" if path.name in FRAMEWORK_FILES else "unknown")))
    if not frames:
        raise SystemExit(f"No result CSVs found in {input_dir}")
    return pd.concat(frames, ignore_index=True), files


def add_effective_configuration(df: pd.DataFrame) -> pd.DataFrame:
    """Fills blank configuration cells with the level's built value (eff_* columns)."""
    df = df.copy()
    for column, key in CONFIG_COLUMNS.items():
        base = df["level"].map(lambda level, k=key: LEVEL_BASELINE[level][k])
        df["eff_" + key] = df[column].where(df[column].notna(), base)
    df["eff_shift_s"] = df["level"].map(lambda level: LEVEL_BASELINE[level]["shift_s"])
    return df


def add_derived_metrics(df: pd.DataFrame) -> pd.DataFrame:
    """Per-run rates and shares. Ratios with a zero denominator stay missing (never treated as zero)."""
    df = df.copy()
    df["valid"] = df["outcome"] != TECHNICAL_FAILURE
    df["won"] = df["outcome"] == "Victory"
    resolved = df["treated"] + df["expired"]
    df["completion_rate"] = (df["treated"] / resolved).where(resolved > 0)
    df["treated_of_generated"] = (df["treated"] / df["requests"]).where(df["requests"] > 0)
    df["open_at_end"] = df["requests"] - df["treated"] - df["expired"]
    played_min = df["played_s"] / 60.0
    df["requests_per_min"] = (df["requests"] / played_min).where(df["played_s"] > 0)
    df["idle_share"] = (df["idle_s"] / df["played_s"]).where(df["played_s"] > 0)
    df["restoring_share"] = (df["restoring_s"] / df["played_s"]).where(df["played_s"] > 0)
    df["survived_share"] = df["played_s"] / df["shift_s"]
    return df


def validate(df: pd.DataFrame, files: list[dict], input_dir: Path) -> tuple[list[str], pd.DataFrame]:
    """Data-quality checks. Returns report lines and the table of excluded runs."""
    lines = []
    headers = {f["header"] for f in files}
    lines.append(f"- Raw files: {len(files)}; rows: {len(df)}. "
                 f"Schemas: {'identical' if len(headers) == 1 else 'DIFFERENT'} ({files[0]['columns']} columns).")

    # Configuration and identity columns must be present and parsable.
    numeric = df.select_dtypes(include="number").columns
    lines.append(f"- Numeric measurement columns: {len(numeric)}; non-numeric: "
                 f"{', '.join(c for c in df.columns if c not in numeric)}.")
    missing_measure = df[[c for c in numeric if c not in CONFIG_COLUMNS]].isna().sum()
    missing_measure = missing_measure[missing_measure > 0]
    lines.append("- Missing measurement values: " + ("none" if missing_measure.empty else missing_measure.to_dict().__repr__())
                 + ". Blank configuration cells mean 'left at the level's built value' (see LEVEL_BASELINE).")

    # Effective configuration must match what was measured.
    mismatch_patients = df[df["patients"] != df["eff_patients"]]
    lines.append(f"- Patients present vs configured: {len(mismatch_patients)} mismatches.")
    mismatch_shift = df[df["shift_s"] != df["eff_shift_s"]]
    lines.append(f"- Shift length vs level: {len(mismatch_shift)} mismatches.")

    # Duplicate keys (the same simulation twice) vs identical outcomes (allowed).
    key = ["source_file", "experiment", "setting", "bot", "seed"]
    dup_keys = df[df.duplicated(key, keep=False)]
    lines.append(f"- Duplicate simulation keys (file, setting, bot, seed): {len(dup_keys)} rows.")
    measure_cols = [c for c in numeric if c not in ("seed",) and not c.startswith("eff_")]
    same_outcomes = df[df.duplicated(["setting", "bot"] + measure_cols, keep=False)]
    lines.append(f"- Runs with identical measurements to another run of the same setting: {len(same_outcomes)} "
                 "(kept: independent simulations may coincide).")

    # Seeds per setting.
    seeds = df.groupby(["source_file", "setting", "bot"])["seed"].apply(lambda s: tuple(sorted(s)))
    lines.append("- Seeds per (file, setting, bot): " +
                 ", ".join(f"{k} x{v}" for k, v in seeds.value_counts().items()) +
                 ". The same seeds are used for every setting, so settings are compared on the same random request sequences.")

    # Internal consistency of the counters.
    checks = {
        "treated + expired <= requests": (df["treated"] + df["expired"] <= df["requests"]).all(),
        "expiry penalty events == expired requests": (df["penalty_events_expired"] == df["expired"]).all(),
        "Shift Penalty total == expired + wrong + other": np.allclose(
            df["penalty_total"], df["penalty_expired"] + df["penalty_wrong"] + df["penalty_other"], atol=0.05),
        "0 <= resources <= 100": df[["min_energy", "min_wake"]].apply(lambda c: c.between(0, 100)).all().all(),
        "peak open requests <= patients": (df["max_concurrent"] <= df["patients"]).all(),
        "cap respected (peak <= cap when capped)": (
            (df["eff_max_concurrent"] == 0) | (df["max_concurrent"] <= df["eff_max_concurrent"])).all(),
    }
    for name, ok in checks.items():
        lines.append(f"- Check '{name}': {'passed' if ok else 'FAILED'}.")
    lines.append("- Measurement units: times in game seconds (the shifts ran at 12x speed), distance in metres, "
                 "Shift Penalty and resource bars in percentage points of a 0-100 bar. All files share the units.")
    lines.append(f"- Constant columns (never varied or never non-zero): " + ", ".join(
        c for c in ["deaths", "wrong_treatments", "penalty_wrong", "penalty_other", "deliberate_wrong_picks",
                    "wrong_item_chance", "penalty_events_wrong"] if df[c].nunique() == 1) +
                 ". Patients cannot die and the bots never delivered a wrong item in these experiments.")

    # Outcomes.
    outcomes = df.groupby(["outcome", df["defeat_cause"].fillna("")]).size()
    lines.append("- Outcomes: " + "; ".join(f"{o}{' / ' + c if c else ''}: {n}" for (o, c), n in outcomes.items()
                                           if o != TECHNICAL_FAILURE) + ".")

    excluded = df.loc[~df["valid"], ["source_file", "experiment", "level", "bot", "setting", "seed",
                                       "defeat_cause", "played_s", "requests", "treated"]].rename(
        columns={"defeat_cause": "failure_reason"})
    lines.append(f"- Technical failures excluded from gameplay statistics: {len(excluded)} of {len(df)} runs.")

    # The summaries written by the Unity tests must agree with a recomputation from the raw rows.
    agreement = []
    for path in sorted(input_dir.glob("*_summary.csv")):
        summary = pd.read_csv(path)
        raw = df[(df["source_file"] == path.name.replace("_summary", "")) & df["valid"]]
        recomputed = raw.groupby(["setting", "bot"]).agg(runs=("seed", "size"), win_rate=("won", "mean"),
                                                         treated=("treated", "mean")).reset_index()
        merged = summary.merge(recomputed, on=["setting", "bot"], suffixes=("_file", "_raw"))
        ok = (len(merged) == len(summary) and (merged["runs_file"] == merged["runs_raw"]).all()
              and np.allclose(merged["win_rate_file"], merged["win_rate_raw"], atol=0.005)
              and np.allclose(merged["treated_file"], merged["treated_raw"], atol=0.01))
        agreement.append(f"{path.name}: {'matches' if ok else 'DIFFERS'}")
    lines.append("- Summary files vs recomputation from raw rows: " + "; ".join(agreement) + ".")
    return lines, excluded


# ---------------------------------------------------------------------------------------------
# Aggregation
# ---------------------------------------------------------------------------------------------

def wilson_interval(successes: int, n: int) -> tuple[float, float]:
    if n == 0:
        return (np.nan, np.nan)
    low, high = proportion_confint(successes, n, alpha=0.05, method="wilson")
    return float(low), float(high)


def mean_ci95(values: pd.Series) -> tuple[float, float]:
    """95% t-interval for the mean (NaN when fewer than two values)."""
    v = values.dropna()
    if len(v) < 2:
        return (np.nan, np.nan)
    half = stats.t.ppf(0.975, len(v) - 1) * v.std(ddof=1) / np.sqrt(len(v))
    return float(v.mean() - half), float(v.mean() + half)


def long_form(df: pd.DataFrame) -> pd.DataFrame:
    """One row per (run, research-question series). Q2's baseline runs belong to both of its series."""
    parts = []
    for question, series_list in QUESTION_SERIES.items():
        runs = df[df["question"] == question]
        for series, column, _ in series_list:
            part = runs.copy()
            if question == "Q2":
                other = "wake_restore" if series == "energy_restore" else "energy_restore"
                part = part[part[other].isna()]  # runs that varied the other machine belong to the other series
            part["series"] = series
            part["value"] = part[column]
            parts.append(part)
    return pd.concat(parts, ignore_index=True)


def summarise_group(g: pd.DataFrame) -> pd.Series:
    valid = g[g["valid"]]
    n_valid, wins = len(valid), int(valid["won"].sum())
    low, high = wilson_interval(wins, n_valid)
    row = {
        "simulations": len(g), "valid": n_valid, "technical_failures": int((~g["valid"]).sum()),
        "victories": wins, "defeats": int((valid["outcome"] == "Defeat").sum()),
        "defeats_dismissed": int((valid["defeat_cause"] == "Dismissed").sum()),
        "defeats_fell_asleep": int((valid["defeat_cause"] == "FellAsleep").sum()),
        "defeats_too_hungry": int((valid["defeat_cause"] == "TooHungry").sum()),
        "win_rate": wins / n_valid if n_valid else np.nan, "win_rate_ci_low": low, "win_rate_ci_high": high,
    }
    for metric in METRICS:
        v = valid[metric].dropna()
        ci_low, ci_high = mean_ci95(v)
        row.update({f"{metric}_mean": v.mean() if len(v) else np.nan,
                    f"{metric}_median": v.median() if len(v) else np.nan,
                    f"{metric}_std": v.std(ddof=1) if len(v) > 1 else np.nan,
                    f"{metric}_min": v.min() if len(v) else np.nan,
                    f"{metric}_p25": v.quantile(0.25) if len(v) else np.nan,
                    f"{metric}_p75": v.quantile(0.75) if len(v) else np.nan,
                    f"{metric}_p90": v.quantile(0.90) if len(v) else np.nan,
                    f"{metric}_max": v.max() if len(v) else np.nan,
                    f"{metric}_ci_low": ci_low, f"{metric}_ci_high": ci_high})
    return pd.Series(row)


def aggregate(long_df: pd.DataFrame) -> pd.DataFrame:
    keys = ["question", "series", "level", "value", "bot"]
    stats_df = long_df.groupby(keys, sort=False).apply(summarise_group, include_groups=False).reset_index()
    stats_df["is_baseline"] = stats_df.apply(
        lambda r: r["value"] == LEVEL_BASELINE[r["level"]][r["series"]], axis=1)
    stats_df["bot"] = pd.Categorical(stats_df["bot"], BOT_ORDER)
    stats_df["level"] = pd.Categorical(stats_df["level"], LEVEL_ORDER)
    return stats_df.sort_values(["question", "series", "level", "value", "bot"]).reset_index(drop=True)


def compact_table(stats_df: pd.DataFrame) -> pd.DataFrame:
    """The columns the report's tables show."""
    t = stats_df[["question", "series", "level", "value", "bot", "valid", "technical_failures", "victories",
                  "win_rate", "win_rate_ci_low", "win_rate_ci_high", "defeats_dismissed", "defeats_fell_asleep",
                  "treated_mean", "treated_std", "expired_mean", "completion_rate_mean", "penalty_total_mean",
                  "penalty_total_max", "avg_wait_s_mean", "avg_treat_s_mean", "avg_concurrent_mean",
                  "max_concurrent_max", "requests_mean", "requests_per_min_mean", "idle_share_mean",
                  "restoring_share_mean", "energy_visits_mean", "wake_visits_mean", "min_energy_mean",
                  "min_wake_mean", "survived_share_mean", "is_baseline"]].copy()
    return t.round(3)


# ---------------------------------------------------------------------------------------------
# Statistical tests (exploratory; 5 runs per cell)
# ---------------------------------------------------------------------------------------------

def trend_tests(long_df: pd.DataFrame) -> pd.DataFrame:
    """Spearman rank correlation between the varied parameter and per-run outcomes, per bot and level."""
    rows = []
    outcomes = ["won", "treated", "penalty_total", "completion_rate", "avg_wait_s", "idle_share", "requests"]
    for (question, series, level, bot), g in long_df[long_df["valid"]].groupby(["question", "series", "level", "bot"]):
        x = g["value"].astype(float)
        if series == "max_concurrent":  # no cap behaves like a cap equal to the patient count
            x = x.where(x > 0, g["patients"]).clip(upper=g["patients"])
        for outcome in outcomes:
            y = g[outcome].astype(float)
            ok = x.notna() & y.notna()
            if ok.sum() < 4 or y[ok].nunique() < 2 or x[ok].nunique() < 2:
                rows.append(dict(question=question, series=series, level=level, bot=bot, outcome=outcome,
                                 n=int(ok.sum()), spearman_rho=np.nan, p_value=np.nan, note="constant or too few"))
                continue
            rho, p = stats.spearmanr(x[ok], y[ok])
            rows.append(dict(question=question, series=series, level=level, bot=bot, outcome=outcome,
                             n=int(ok.sum()), spearman_rho=rho, p_value=p, note=""))
    return pd.DataFrame(rows)


def bot_comparison_tests(df: pd.DataFrame) -> pd.DataFrame:
    """Simple vs Advanced on the same (setting, seed): paired Wilcoxon signed-rank tests per experiment."""
    rows = []
    valid = df[df["valid"] & df["question"].str.startswith("Q")]
    for (question, level), g in valid.groupby(["question", "level"]):
        paired = g.pivot_table(index=["setting", "seed"], columns="bot", values=["treated", "penalty_total", "won"])
        for outcome in ["treated", "penalty_total", "won"]:
            pair = paired[outcome].dropna()
            if len(pair) < 6 or "Simple" not in pair or "Advanced" not in pair:
                continue
            diff = pair["Advanced"] - pair["Simple"]
            if (diff == 0).all():
                p = np.nan
            else:
                p = stats.wilcoxon(pair["Advanced"], pair["Simple"], zero_method="wilcox").pvalue
            rows.append(dict(question=question, level=level, outcome=outcome, pairs=len(pair),
                             mean_simple=pair["Simple"].mean(), mean_advanced=pair["Advanced"].mean(),
                             mean_difference=diff.mean(), wilcoxon_p=p))
    return pd.DataFrame(rows)


def baseline_replications(df: pd.DataFrame) -> tuple[pd.DataFrame, pd.DataFrame]:
    """
    Each level's unmodified baseline was played in several experiments (by both team members), with the
    same seeds. Comparing those replications shows run-to-run variation and whether the two members'
    results are compatible.
    """
    def is_baseline(r):
        b = LEVEL_BASELINE[r["level"]]
        return all(r["eff_" + k] == b[k] for k in ("patients", "energy_restore", "wake_restore", "min_interval",
                                                     "deadline", "max_concurrent", "expiry_penalty"))
    base = df[df["valid"] & df["question"].str.startswith("Q")].copy()
    base = base[base.apply(is_baseline, axis=1)]
    table = base.groupby(["level", "bot", "source_file", "committed_by"]).agg(
        runs=("seed", "size"), win_rate=("won", "mean"), treated_mean=("treated", "mean"),
        treated_std=("treated", "std"), expired_mean=("expired", "mean"),
        penalty_mean=("penalty_total", "mean")).reset_index().round(3)
    tests = []
    for (level, bot), g in base.groupby(["level", "bot"]):
        groups = [x["treated"].values for _, x in g.groupby("source_file")]
        if len(groups) >= 2 and len(np.unique(np.concatenate(groups))) > 1:
            h, p = stats.kruskal(*groups)
            tests.append(dict(level=level, bot=bot, replications=len(groups), kruskal_h=h, p_value=p))
    return table, pd.DataFrame(tests)


def check_design_targets(stats_df: pd.DataFrame) -> pd.DataFrame:
    """Which settings meet the (assumed) difficulty targets of their level."""
    rows = []
    for (question, series, level, value), g in stats_df.groupby(["question", "series", "level", "value"], observed=True):
        targets = DESIGN_TARGETS.get(str(level), {})
        results, ok_all = [], True
        for name, (bot, column, low, high) in targets.items():
            sel = g[g["bot"] == bot]
            if sel.empty or pd.isna(sel[column].iloc[0]):
                results.append(f"{name}: n/a")
                ok_all = False
                continue
            v = float(sel[column].iloc[0])
            ok = (low is None or v >= low - 1e-9) and (high is None or v <= high + 1e-9)
            ok_all &= ok
            results.append(f"{name} = {v:.2f} {'ok' if ok else 'MISSES'}")
        rows.append(dict(question=question, series=series, level=level, value=value,
                         meets_all_targets=ok_all, details="; ".join(results)))
    return pd.DataFrame(rows)


# ---------------------------------------------------------------------------------------------
# Graphs
# ---------------------------------------------------------------------------------------------

def _bot_offsets(values: np.ndarray) -> dict:
    span = (values.max() - values.min()) if len(values) > 1 else 1.0
    step = span * 0.012 if span > 0 else 0.1
    return {"Simple": -step, "Advanced": step}


def _plot_series(ax, sub: pd.DataFrame, column: str, kind: str, xlabels: dict | None = None):
    """Lines per bot. kind 'rate' uses Wilson intervals, 'mean' uses 95% t-intervals."""
    values = np.sort(sub["value"].astype(float).unique())
    offsets = _bot_offsets(values)
    for bot in BOT_ORDER:
        b = sub[sub["bot"] == bot].sort_values("value")
        if b.empty:
            continue
        x = b["value"].astype(float).values + offsets[bot]
        if kind == "rate":
            y = b[column].values
            low, high = b[column + "_ci_low"].values, b[column + "_ci_high"].values
        else:
            y = b[column + "_mean"].values
            low, high = b[column + "_ci_low"].values, b[column + "_ci_high"].values
        yerr = np.vstack([np.where(np.isnan(low), 0, y - low), np.where(np.isnan(high), 0, high - y)])
        ax.errorbar(x, y, yerr=yerr, color=BOT_COLORS[bot], marker="o", capsize=3, lw=1.6, label=f"{bot} bot")
    for _, r in sub[sub["is_baseline"]].drop_duplicates("value").iterrows():
        ax.axvline(float(r["value"]), color="grey", ls=":", lw=1)
    ax.set_xticks(values)
    ax.set_xticklabels([xlabels.get(v, f"{v:g}") if xlabels else f"{v:g}" for v in values])
    ax.grid(alpha=0.3)


def _finish(fig, path: Path, note: str = "Error bars: 95% Wilson interval (win rates) or 95% t-interval (means); "
                                         "5 runs per bot and setting. Dotted line: the level's current value."):
    fig.text(0.5, 0.005, note, ha="center", fontsize=8, color="dimgray")
    fig.tight_layout(rect=(0, 0.03, 1, 1))
    fig.savefig(path, dpi=150)
    plt.close(fig)


def plot_question_grid(stats_df, question, series_list, panels, title, path, xlabels=None):
    """Rows: levels (or series); columns: panels of (column, kind, y label, y limits)."""
    sub_q = stats_df[stats_df["question"] == question]
    row_keys = ([(s, lvl) for s, _, _ in series_list for lvl in LEVEL_ORDER
                 if not sub_q[(sub_q["series"] == s) & (sub_q["level"] == lvl)].empty])
    fig, axes = plt.subplots(len(row_keys), len(panels), figsize=(4.6 * len(panels), 3.3 * len(row_keys)),
                             squeeze=False)
    labels = {s: lab for s, _, lab in series_list}
    for i, (series, level) in enumerate(row_keys):
        sub = sub_q[(sub_q["series"] == series) & (sub_q["level"] == level)]
        row_labels = xlabels
        if series == "max_concurrent":
            # "No cap" behaves like a cap above the patient count: draw it at the right end of the axis.
            sub = sub.copy()
            beyond = float(sub["value"].max()) + 1.0
            sub.loc[sub["value"] == 0, "value"] = beyond
            row_labels = {beyond: "none"}
        for j, (column, kind, ylabel, ylim) in enumerate(panels):
            ax = axes[i][j]
            _plot_series(ax, sub, column, kind, row_labels)
            ax.set_ylabel(ylabel)
            if ylim:
                ax.set_ylim(*ylim)
            ax.set_xlabel(labels[series])
            ax.set_title(f"{level}: {ylabel}", fontsize=10)
    axes[0][0].legend(loc="best", fontsize=8)
    fig.suptitle(title, fontsize=12, fontweight="bold")
    _finish(fig, path)


def plot_distributions(long_df: pd.DataFrame, path: Path):
    """Box plots of final Shift Penalty and treated requests for the settings with the widest spread."""
    valid = long_df[long_df["valid"]]
    fig, axes = plt.subplots(1, 3, figsize=(15, 4.2))
    specs = [("Q4", "deadline", "Medium", "penalty_total", "Q4 (Medium): final Shift Penalty (pp)"),
             ("Q1", "patients", "Hard", "penalty_total", "Q1 (Hard): final Shift Penalty (pp)"),
             ("Q5", "max_concurrent", "Hard", "treated", "Q5 (Hard): requests treated per shift")]
    for ax, (q, s, lvl, col, title) in zip(axes, specs):
        d = valid[(valid["question"] == q) & (valid["series"] == s) & (valid["level"] == lvl)].copy()
        d["x"] = d["value"].map(lambda v: "none" if (s == "max_concurrent" and v == 0) else f"{v:g}")
        order = [("none" if (s == "max_concurrent" and v == 0) else f"{v:g}")
                 for v in sorted(d["value"].unique(), key=lambda v: (v == 0 and s == "max_concurrent", v))]
        sns.boxplot(data=d, x="x", y=col, hue="bot", order=order, hue_order=BOT_ORDER, palette=BOT_COLORS,
                    ax=ax, fliersize=0, linewidth=1)
        sns.stripplot(data=d, x="x", y=col, hue="bot", order=order, hue_order=BOT_ORDER, palette=BOT_COLORS,
                      dodge=True, ax=ax, size=3.5, edgecolor="black", linewidth=0.4, legend=False)
        ax.set_title(title, fontsize=10)
        ax.set_xlabel({"deadline": "Time before expiry (s)", "patients": "Patients",
                       "max_concurrent": "Maximum simultaneous requests"}[s])
        ax.set_ylabel(METRICS[col][0] + (" (pp)" if col == "penalty_total" else ""))
        ax.grid(alpha=0.3, axis="y")
        ax.legend(title=None, fontsize=8)
    fig.suptitle("Run-to-run spread (each dot is one simulated shift)", fontsize=12, fontweight="bold")
    _finish(fig, path, note="Boxes: quartiles of the 5 runs per bot and setting.")


def plot_bot_comparison(stats_df: pd.DataFrame, path: Path):
    """Advanced minus Simple per setting, for the three main outcome measures."""
    s = stats_df.pivot_table(index=["question", "series", "level", "value"], columns="bot",
                             values=["win_rate", "treated_mean", "penalty_total_mean"], observed=True).dropna()
    diff = pd.DataFrame({m: s[m]["Advanced"] - s[m]["Simple"] for m in ["win_rate", "treated_mean", "penalty_total_mean"]})
    diff = diff.reset_index()
    diff["label"] = diff.apply(lambda r: f"{r['question']} {r['level']} {r['series']}={r['value']:g}", axis=1)
    fig, axes = plt.subplots(1, 3, figsize=(15, 0.22 * len(diff) + 1.6), sharey=True)
    for ax, (col, title) in zip(axes, [("win_rate", "Win rate (Advanced - Simple)"),
                                       ("treated_mean", "Requests treated (Advanced - Simple)"),
                                       ("penalty_total_mean", "Final Shift Penalty, pp (Advanced - Simple)")]):
        colors = [BOT_COLORS["Advanced"] if v > 0 else BOT_COLORS["Simple"] for v in diff[col]]
        ax.barh(diff["label"], diff[col], color=colors)
        ax.axvline(0, color="black", lw=0.8)
        ax.set_title(title, fontsize=10)
        ax.grid(alpha=0.3, axis="x")
        ax.tick_params(axis="y", labelsize=7)
    axes[0].invert_yaxis()
    fig.suptitle("Advanced bot vs Simple bot, per setting (blue: Advanced higher, orange: Simple higher)",
                 fontsize=12, fontweight="bold")
    _finish(fig, path, note="Differences of the 5-run means; same seeds for both bots.")


def plot_baseline_replications(df: pd.DataFrame, path: Path):
    base_rows = []
    for _, r in df[df["valid"] & df["question"].str.startswith("Q")].iterrows():
        b = LEVEL_BASELINE[r["level"]]
        if all(r["eff_" + k] == b[k] for k in ("patients", "energy_restore", "wake_restore", "min_interval",
                                                 "deadline", "max_concurrent", "expiry_penalty")):
            base_rows.append(r)
    base = pd.DataFrame(base_rows)
    levels = [lvl for lvl in LEVEL_ORDER if lvl in set(base["level"])]
    fig, axes = plt.subplots(1, len(levels), figsize=(5 * len(levels), 4.2), squeeze=False)
    for ax, level in zip(axes[0], levels):
        d = base[base["level"] == level].copy()
        d["replication"] = d["source_file"].str.replace(".csv", "", regex=False)
        sns.stripplot(data=d, x="replication", y="treated", hue="bot", hue_order=BOT_ORDER, palette=BOT_COLORS,
                      dodge=True, ax=ax, size=5, edgecolor="black", linewidth=0.4)
        ax.set_title(f"{level} as built: requests treated", fontsize=10)
        ax.set_xlabel("Experiment that replayed the baseline")
        ax.set_ylabel("Requests treated per shift")
        ax.tick_params(axis="x", labelrotation=20, labelsize=8)
        ax.grid(alpha=0.3, axis="y")
        ax.legend(fontsize=8)
    fig.suptitle("The unchanged levels, replayed in several experiments (same seeds 1-5)", fontsize=12,
                 fontweight="bold")
    _finish(fig, path, note="Each dot is one shift. e1/e5 were run by one team member, e2-e4 by the other.")


# ---------------------------------------------------------------------------------------------
# Main
# ---------------------------------------------------------------------------------------------

def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--input", type=Path, default=REPO_ROOT / "PlaytestResults", help="folder with the raw CSVs")
    parser.add_argument("--output", type=Path, default=SCRIPT_DIR, help="folder for summaries/, graphs/ and the report")
    args = parser.parse_args()

    summaries, graphs = args.output / "summaries", args.output / "graphs"
    summaries.mkdir(parents=True, exist_ok=True)
    graphs.mkdir(parents=True, exist_ok=True)
    sns.set_theme(style="whitegrid", context="notebook")

    raw, files = load_raw_results(args.input)
    raw["question"] = raw["source_file"].map(lambda f: QUESTION_FILES.get(f, "framework"))
    raw["committed_by"] = raw["source_file"].map({f["file"]: f["committed_by"] for f in files})
    df = add_derived_metrics(add_effective_configuration(raw))

    report, excluded = validate(df, files, args.input)
    excluded.to_csv(summaries / "excluded_runs.csv", index=False)

    long_df = long_form(df)
    stats_df = aggregate(long_df)
    stats_df.round(4).to_csv(summaries / "setting_statistics_full.csv", index=False)
    compact = compact_table(stats_df)
    compact.to_csv(summaries / "setting_statistics.csv", index=False)
    for question in QUESTION_SERIES:
        compact[compact["question"] == question].to_csv(summaries / f"{question.lower()}_summary.csv", index=False)

    trends = trend_tests(long_df)
    trends.round(4).to_csv(summaries / "trend_tests.csv", index=False)
    bots = bot_comparison_tests(df)
    bots.round(4).to_csv(summaries / "bot_comparison_tests.csv", index=False)
    replications, replication_tests = baseline_replications(df)
    replications.to_csv(summaries / "baseline_replications.csv", index=False)
    replication_tests.round(4).to_csv(summaries / "baseline_replication_tests.csv", index=False)
    targets = check_design_targets(stats_df)
    targets.to_csv(summaries / "design_target_checks.csv", index=False)

    # Overall counts per experiment.
    overview = df.groupby(["source_file", "question"]).agg(
        simulations=("seed", "size"), valid=("valid", "sum"), technical_failures=("valid", lambda v: int((~v).sum())),
        victories=("won", "sum")).reset_index()
    overview.to_csv(summaries / "overview.csv", index=False)

    # Graphs.
    plot_question_grid(stats_df, "Q1", QUESTION_SERIES["Q1"],
                       [("win_rate", "rate", "Win rate", (-0.05, 1.05)),
                        ("penalty_total", "mean", "Final Shift Penalty (pp)", (-5, 105)),
                        ("completion_rate", "mean", "Treated / (treated + expired)", (0.3, 1.05)),
                        ("avg_wait_s", "mean", "Mean request wait (s)", None)],
                       "Q1: number of patients", graphs / "q1_patients.png")
    plot_question_grid(stats_df, "Q2", QUESTION_SERIES["Q2"],
                       [("win_rate", "rate", "Win rate", (-0.05, 1.05)),
                        ("energy_visits", "mean", "Food machine uses", (0, 20)),
                        ("wake_visits", "mean", "Coffee machine uses", (0, 22)),
                        ("restoring_share", "mean", "Share of shift refuelling", (0, 0.4)),
                        ("treated", "mean", "Requests treated", (10, 30))],
                       "Q2: vending machine restore amounts (Medium)", graphs / "q2_restore.png")
    plot_question_grid(stats_df, "Q2", QUESTION_SERIES["Q2"],
                       [("min_energy", "mean", "Lowest hunger bar (%)", (0, 40)),
                        ("min_wake", "mean", "Lowest wakefulness bar (%)", (0, 40))],
                       "Q2: how low the bars got (Medium)", graphs / "q2_lowest_bars.png")
    plot_question_grid(stats_df, "Q3", QUESTION_SERIES["Q3"],
                       [("win_rate", "rate", "Win rate", (-0.05, 1.05)),
                        ("requests_per_min", "mean", "Requests per minute", (0, 5)),
                        ("completion_rate", "mean", "Treated / (treated + expired)", (0.8, 1.02)),
                        ("idle_share", "mean", "Share of shift idle", (0, 0.5)),
                        ("avg_concurrent", "mean", "Mean open requests", (0, 5))],
                       "Q3: minimum time between requests (Medium)", graphs / "q3_interval.png")
    plot_question_grid(stats_df, "Q4", QUESTION_SERIES["Q4"],
                       [("win_rate", "rate", "Win rate", (-0.05, 1.05)),
                        ("penalty_total", "mean", "Final Shift Penalty (pp)", (-5, 105)),
                        ("completion_rate", "mean", "Treated / (treated + expired)", (0.2, 1.05)),
                        ("avg_treat_s", "mean", "Mean time to treatment (s)", (0, 70)),
                        ("survived_share", "mean", "Share of shift survived", (0, 1.05))],
                       "Q4: time before a request expires (Medium)", graphs / "q4_deadline.png")
    plot_question_grid(stats_df, "Q5", QUESTION_SERIES["Q5"],
                       [("win_rate", "rate", "Win rate", (-0.05, 1.05)),
                        ("penalty_total", "mean", "Final Shift Penalty (pp)", (-5, 105)),
                        ("completion_rate", "mean", "Treated / (treated + expired)", (0.4, 1.05)),
                        ("avg_concurrent", "mean", "Mean open requests (observed)", (0, 6)),
                        ("avg_wait_s", "mean", "Mean request wait (s)", (0, 75))],
                       "Q5: maximum simultaneous requests", graphs / "q5_max_concurrent.png")
    plot_distributions(long_df, graphs / "distributions.png")
    plot_bot_comparison(stats_df, graphs / "bot_comparison.png")
    plot_baseline_replications(df, graphs / "baseline_replications.png")

    # Validation report.
    lines = ["# Data validation report", "",
             "Generated by `analyze.py`; regenerate it rather than editing it by hand.", "",
             "## Files", "", "| File | Rows | Used for | Last committed by |", "|---|---|---|---|"]
    lines += [f"| `{f['file']}` | {f['rows']} | {f['role']} | {f['committed_by']} |" for f in files]
    lines += ["", "## Checks", ""] + report
    lines += ["", "## Excluded runs (technical failures)", ""]
    if excluded.empty:
        lines.append("None.")
    else:
        lines += ["| File | Bot | Setting | Seed | Reason |", "|---|---|---|---|---|"]
        lines += [f"| `{r.source_file}` | {r.bot} | {r.setting} | {r.seed} | {r.failure_reason} |"
                  for r in excluded.itertuples()]
    lines += ["", "## Settings with fewer valid runs than simulated", ""]
    short = stats_df[stats_df["technical_failures"] > 0][["question", "series", "level", "value", "bot", "valid",
                                                          "technical_failures"]]
    lines += ["| Question | Series | Level | Value | Bot | Valid runs | Failures |", "|---|---|---|---|---|---|---|"]
    lines += [f"| {r.question} | {r.series} | {r.level} | {r.value:g} | {r.bot} | {r.valid} | {r.technical_failures} |"
              for r in short.itertuples()]
    lines += ["", "## Baseline replications", "",
              "The unchanged levels were replayed by several experiments with the same seeds. Kruskal-Wallis tests "
              "of requests treated across those replications (no difference expected if runs are comparable):", ""]
    lines += ["| Level | Bot | Replications | H | p |", "|---|---|---|---|---|"]
    lines += [f"| {r.level} | {r.bot} | {r.replications} | {r.kruskal_h:.2f} | {r.p_value:.3f} |"
              for r in replication_tests.itertuples()]
    (args.output / "validation_report.md").write_text("\n".join(lines) + "\n", encoding="utf-8")

    print(f"Analysed {len(df)} simulations from {len(files)} raw files "
          f"({int((~df['valid']).sum())} technical failures excluded).")
    print(f"Outputs: {summaries} and {graphs}")


if __name__ == "__main__":
    main()
