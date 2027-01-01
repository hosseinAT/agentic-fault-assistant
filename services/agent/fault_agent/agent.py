"""The investigation loop: plan, inspect, update belief, report."""

from __future__ import annotations

from collections.abc import Iterator
from dataclasses import dataclass
from datetime import datetime
from typing import Any

import numpy as np

from .analysis import Finding, analyze
from .domain import FAULTS, HEALTHY, SIGNALS, State
from .planner import Belief, Planner, update
from .retrieval import KnowledgeBase
from .telemetry import Array, TelemetrySource, TelemetryUnavailable

CONCLUSIVE = 0.70
SAFETY_NOTICE = (
    "Vor Arbeiten an der Maschine: stillsetzen, gegen Wiedereinschalten sichern und "
    "Restenergie abbauen. Die Freigabe erteilt ausschließlich befugtes Fachpersonal."
)
STATE_TEXT = {
    State.NORMAL: "unauffällig",
    State.HIGH: "erhöht",
    State.LOW: "zu niedrig",
    State.UNSTABLE: "stark schwankend",
    State.FLAT: "eingefroren",
}


@dataclass(frozen=True)
class Event:
    type: str
    message: str
    data: dict[str, Any]


class InvestigationAgent:
    def __init__(
        self, telemetry: TelemetrySource, knowledge: KnowledgeBase, planner: Planner
    ) -> None:
        self._telemetry = telemetry
        self._knowledge = knowledge
        self._planner = planner

    def prior(self, symptom: str) -> Belief:
        """The symptom text shifts the starting belief but can never rule a fault out."""
        scores = {h.document.fault: h.score for h in self._knowledge.search(symptom, len(FAULTS))}
        total = sum(scores.values())
        uniform = 1 / len(FAULTS)
        if total == 0:
            return dict.fromkeys(FAULTS, uniform)
        return {f: 0.6 * uniform + 0.4 * scores.get(f, 0.0) / total for f in FAULTS}

    def investigate(
        self, machine_id: str, symptom: str, start: datetime, end: datetime
    ) -> Iterator[Event]:
        belief = self.prior(symptom)
        yield Event(
            "plan",
            f"Untersuchung von {machine_id} gestartet",
            {"planner": self._planner.name, "hypotheses": _ranked(belief)},
        )
        remaining = list(SIGNALS)
        findings: dict[str, Finding] = {}
        unavailable: list[str] = []
        while (signal := self._planner.next_signal(symptom, belief, remaining)) is not None:
            remaining.remove(signal)
            spec = SIGNALS[signal]
            yield Event("tool_call", f"Prüfe {spec.label}", {"signal": signal})
            try:
                window = self._telemetry.read(machine_id, signal, start, end)
            except TelemetryUnavailable as error:
                unavailable.append(signal)
                yield Event("observation", str(error), {"signal": signal, "state": "unavailable"})
                continue
            finding = findings[signal] = analyze(window, spec.noise)
            belief = update(belief, signal, finding.state)
            yield Event(
                "observation",
                f"{spec.label} {STATE_TEXT[finding.state]}: {_german(finding.current_level)} "
                f"{spec.unit} (Referenz {_german(finding.reference_level)} {spec.unit})",
                {
                    "signal": signal,
                    "state": finding.state.value,
                    "current": round(finding.current_level, 3),
                    "reference": round(finding.reference_level, 3),
                    "unit": spec.unit,
                    "label": spec.label,
                    "series": {
                        "reference": _thin(window.reference),
                        "current": _thin(window.current),
                    },
                    "hypotheses": _ranked(belief),
                },
            )
        yield self._report(belief, findings, unavailable)

    def _report(
        self, belief: Belief, findings: dict[str, Finding], unavailable: list[str]
    ) -> Event:
        fault = max(belief, key=lambda f: belief[f])
        conclusive = bool(findings) and belief[fault] >= CONCLUSIVE
        document = self._knowledge.get(fault) if conclusive else None
        if conclusive:
            message = FAULTS[fault]
        elif findings:
            message = f"Nicht eindeutig, wahrscheinlichste Ursache: {FAULTS[fault]}"
        else:
            message = "Keine Diagnose möglich: keine Messdaten verfügbar"
        return Event(
            "report",
            message,
            {
                "conclusive": conclusive,
                "fault": fault if conclusive else None,
                "confidence": round(belief[fault], 4) if findings else 0.0,
                "hypotheses": _ranked(belief),
                "evidence": [
                    {"signal": SIGNALS[s].label, "state": STATE_TEXT[f.state]}
                    for s, f in findings.items()
                    if f.state is not State.NORMAL
                ],
                "unavailableSignals": unavailable,
                "source": f"knowledge/{fault}.md" if document else None,
                "checks": list(document.checks) if document else [],
                "actions": list(document.actions) if document else [],
                "safetyNotice": SAFETY_NOTICE if fault != HEALTHY or not conclusive else None,
                "humanApprovalRequired": True,
            },
        )


def _german(value: float) -> str:
    return f"{value:.1f}".replace(".", ",")


def _thin(values: Array, limit: int = 60) -> list[float]:
    """Picks evenly spaced samples. Averaging would hide the very instability we look for."""
    picked = np.linspace(0, len(values) - 1, min(limit, len(values))).round().astype(int)
    return [round(float(v), 3) for v in values[picked]]


def _ranked(belief: Belief, limit: int = 3) -> list[dict[str, Any]]:
    top = sorted(belief.items(), key=lambda item: item[1], reverse=True)[:limit]
    return [{"fault": f, "label": FAULTS[f], "probability": round(p, 4)} for f, p in top]
