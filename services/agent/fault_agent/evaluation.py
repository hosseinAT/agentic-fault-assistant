"""Reproducible evaluation on randomised simulated faults.

Run with ``python -m fault_agent.evaluation --out ../../docs/evaluation.md``.
"""

from __future__ import annotations

import argparse
from collections import Counter, defaultdict
from dataclasses import dataclass
from datetime import UTC, datetime
from pathlib import Path

import numpy as np

from .agent import InvestigationAgent
from .domain import FAULTS, HEALTHY, SIGNALS
from .planner import Belief, InformationGainPlanner, Planner
from .retrieval import KnowledgeBase
from .telemetry import Scenario, SimulatedTelemetry

START, END = datetime(2026, 1, 1, 8, tzinfo=UTC), datetime(2026, 1, 1, 9, tzinfo=UTC)

VAGUE = ["Maschine läuft unrund", "Störung an der Anlage", "Bitte prüfen, irgendetwas stimmt nicht"]
SPECIFIC = {
    HEALTHY: ["Routinekontrolle nach Schichtwechsel"],
    "bearing_wear": ["Brummen am Hauptlager", "Starke Vibration im Lagerbereich"],
    "lubrication_failure": ["Lager quietscht und wird heiß", "Schmierung scheint auszufallen"],
    "hydraulic_leak": ["Ölfleck unter der Presse", "Presskraft wird nicht erreicht"],
    "pump_cavitation": ["Pumpe rasselt laut", "Druck an der Pumpe schwankt"],
    "motor_overload": ["Motorschutz hat ausgelöst", "Antrieb läuft schwergängig"],
    "cooling_failure": ["Warnung Öltemperatur", "Lüfter am Kühler steht"],
    "sensor_fault": ["Anzeige der Vibration eingefroren", "Schwingungswert ändert sich nicht"],
}


class ExhaustivePlanner:
    """Baseline: inspects every signal in a fixed order."""

    name = "exhaustive"

    def next_signal(self, symptom: str, belief: Belief, remaining: list[str]) -> str | None:
        return remaining[0] if remaining else None


@dataclass(frozen=True)
class Outcome:
    truth: str
    severity: float
    predicted: str | None
    confidence: float
    calls: int
    symptom_only: str


def symptom_for(fault: str, rng: np.random.Generator) -> str:
    """50 % fitting, 30 % vague, 20 % misleading operator reports."""
    kind = rng.random()
    if kind < 0.3:
        return str(rng.choice(VAGUE))
    source = fault if kind < 0.8 else str(rng.choice([f for f in FAULTS if f != fault]))
    return str(rng.choice(SPECIFIC[source]))


def run(planner: Planner, per_fault: int, seed: int) -> list[Outcome]:
    rng = np.random.default_rng(seed)
    knowledge = KnowledgeBase()
    outcomes = []
    for fault in FAULTS:
        for index in range(per_fault):
            scenario = Scenario(
                fault,
                severity=float(rng.uniform(0.15, 1.2)),
                onset=float(rng.uniform(0.0, 0.7)),
                noise=float(rng.uniform(0.8, 1.6)),
            )
            symptom = symptom_for(fault, rng)
            telemetry = SimulatedTelemetry({"M": scenario}, seed=seed * 100_000 + index)
            agent = InvestigationAgent(telemetry, knowledge, planner)
            events = list(agent.investigate("M", symptom, START, END))
            report = events[-1].data
            prior = agent.prior(symptom)
            outcomes.append(
                Outcome(
                    fault,
                    scenario.severity,
                    report["fault"],
                    report["confidence"],
                    sum(e.type == "tool_call" for e in events),
                    max(prior, key=lambda f: prior[f]),
                )
            )
    return outcomes


def share(flags: list[bool]) -> str:
    return f"{100 * sum(flags) / len(flags):.1f} %" if flags else "–"


def render(per_fault: int, seed: int) -> str:
    agent = run(InformationGainPlanner(), per_fault, seed)
    full = run(ExhaustivePlanner(), per_fault, seed)
    out = [
        "# Auswertung",
        "",
        f"{len(agent)} simulierte Fälle, {per_fault} je Klasse, Seed {seed}. "
        "Erzeugt mit `python -m fault_agent.evaluation`.",
        "",
        "> Simulator und Diagnosemodell beruhen auf denselben fachlichen Annahmen über "
        "Fehlerbilder. Die Zahlen zeigen, dass das Verfahren bei Rauschen, schwachen Fehlern und "
        "irreführenden Meldungen funktioniert. Sie sagen nichts über die Trefferquote an echten "
        "Maschinen aus.",
        "",
        "## Vergleich",
        "",
        "| Verfahren | Richtig | Falsch | Nicht eindeutig | Geprüfte Signale |",
        "|---|---:|---:|---:|---:|",
    ]
    for name, results in (("Agent (Informationsgewinn)", agent), ("Alle Signale prüfen", full)):
        out.append(
            f"| {name} | {share([r.predicted == r.truth for r in results])} "
            f"| {share([r.predicted not in (None, r.truth) for r in results])} "
            f"| {share([r.predicted is None for r in results])} "
            f"| {np.mean([r.calls for r in results]):.2f} von {len(SIGNALS)} |"
        )
    symptom_right = [r.symptom_only == r.truth for r in agent]
    out.append(
        f"| Nur Störungstext | {share(symptom_right)} "
        f"| {share([not right for right in symptom_right])} | – | 0 |"
    )
    out += ["", "## Nach Fehlerstärke", "", "| Stärke | Fälle | Richtig |", "|---|---:|---:|"]
    for low, high in ((0.15, 0.4), (0.4, 0.7), (0.7, 1.21)):
        part = [r for r in agent if low <= r.severity < high and r.truth != HEALTHY]
        out.append(
            f"| {low:.2f} bis {min(high, 1.2):.2f} | {len(part)} "
            f"| {share([r.predicted == r.truth for r in part])} |"
        )
    out += [
        "",
        "## Nach Fehlerklasse",
        "",
        "| Klasse | Richtig | Häufigste Verwechslung |",
        "|---|---:|---|",
    ]
    groups: dict[str, list[Outcome]] = defaultdict(list)
    for r in agent:
        groups[r.truth].append(r)
    for fault, group in groups.items():
        wrong = Counter(r.predicted for r in group if r.predicted not in (None, fault))
        worst = "–"
        if wrong:
            label, count = wrong.most_common(1)[0]
            worst = f"{FAULTS[str(label)]} ({count}×)"
        out.append(
            f"| {FAULTS[fault]} | {share([r.predicted == fault for r in group])} | {worst} |"
        )
    out += [
        "",
        "## Kalibrierung",
        "",
        "Eine angegebene Sicherheit von 90 % sollte in etwa 90 % der Fälle stimmen.",
        "",
        "| Angegebene Sicherheit | Fälle | Tatsächlich richtig |",
        "|---|---:|---:|",
    ]
    for low, high in ((0.7, 0.9), (0.9, 0.97), (0.97, 1.01)):
        part = [r for r in agent if r.predicted is not None and low <= r.confidence < high]
        out.append(
            f"| {low:.0%} bis {min(high, 1.0):.0%} | {len(part)} "
            f"| {share([r.predicted == r.truth for r in part])} |"
        )
    return "\n".join(out) + "\n"


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--per-fault", type=int, default=250)
    parser.add_argument("--seed", type=int, default=7)
    parser.add_argument("--out", type=Path)
    args = parser.parse_args()
    report = render(args.per_fault, args.seed)
    if args.out:
        args.out.write_text(report, encoding="utf-8")
    print(report)


if __name__ == "__main__":
    main()
