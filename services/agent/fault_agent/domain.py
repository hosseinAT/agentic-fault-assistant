"""Signals, fault classes and the diagnostic model that links them."""

from __future__ import annotations

from dataclasses import dataclass
from enum import StrEnum


class State(StrEnum):
    """What a signal does compared with its reference window."""

    NORMAL = "normal"
    HIGH = "high"
    LOW = "low"
    UNSTABLE = "unstable"
    FLAT = "flat"


@dataclass(frozen=True)
class Signal:
    label: str
    unit: str
    nominal: float
    noise: float


SIGNALS: dict[str, Signal] = {
    "vibration": Signal("Schwinggeschwindigkeit", "mm/s", 2.2, 0.15),
    "bearing_temp": Signal("Lagertemperatur", "°C", 58.0, 0.8),
    "motor_current": Signal("Motorstrom", "A", 41.0, 0.9),
    "hydraulic_pressure": Signal("Hydraulikdruck", "bar", 180.0, 1.6),
    "oil_temp": Signal("Öltemperatur", "°C", 46.0, 0.6),
    "lube_flow": Signal("Schmierstoffdurchfluss", "l/min", 3.4, 0.08),
    "cycle_time": Signal("Zykluszeit", "s", 6.2, 0.07),
}

HEALTHY = "no_fault"

FAULTS: dict[str, str] = {
    HEALTHY: "Kein Fehler in den Messdaten erkennbar",
    "bearing_wear": "Lagerverschleiß",
    "lubrication_failure": "Ausfall der Schmierung",
    "hydraulic_leak": "Leckage im Hydrauliksystem",
    "pump_cavitation": "Kavitation der Hydraulikpumpe",
    "motor_overload": "Mechanische Überlast des Antriebs",
    "cooling_failure": "Ausfall der Ölkühlung",
    "sensor_fault": "Defekter Schwingungssensor",
}

# Expected state per fault. Signals that are not listed are expected to stay normal.
SIGNATURES: dict[str, dict[str, State]] = {
    HEALTHY: {},
    "bearing_wear": {"vibration": State.HIGH, "bearing_temp": State.HIGH},
    "lubrication_failure": {
        "lube_flow": State.LOW,
        "bearing_temp": State.HIGH,
        "vibration": State.HIGH,
        "motor_current": State.HIGH,
    },
    "hydraulic_leak": {"hydraulic_pressure": State.LOW, "cycle_time": State.HIGH},
    "pump_cavitation": {
        "hydraulic_pressure": State.UNSTABLE,
        "vibration": State.HIGH,
        "cycle_time": State.HIGH,
    },
    "motor_overload": {"motor_current": State.HIGH, "cycle_time": State.HIGH},
    "cooling_failure": {"oil_temp": State.HIGH, "bearing_temp": State.HIGH},
    "sensor_fault": {"vibration": State.FLAT},
}

# Engineering estimates, not values learned from the evaluation scenarios.
P_EXPECTED_FAULT_SIGN = 0.80  # an expected deviation is actually visible
P_MISSED = 0.15  # it is present, but too weak to be classified
P_NORMAL = 0.92  # an unaffected signal looks normal


def likelihood(state: State, fault: str, signal: str) -> float:
    """P(state | fault) for one signal."""
    expected = SIGNATURES[fault].get(signal, State.NORMAL)
    if expected is State.NORMAL:
        return P_NORMAL if state is State.NORMAL else (1 - P_NORMAL) / 4
    if state is expected:
        return P_EXPECTED_FAULT_SIGN
    if state is State.NORMAL:
        return P_MISSED
    return (1 - P_EXPECTED_FAULT_SIGN - P_MISSED) / 3
