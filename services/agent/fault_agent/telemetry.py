"""Telemetry sources: a simulator for demos and evaluation, and CSV files for real data."""

from __future__ import annotations

import csv
import math
import re
import zlib
from dataclasses import dataclass
from datetime import UTC, datetime
from pathlib import Path
from typing import Protocol

import numpy as np
from numpy.typing import NDArray

from .domain import HEALTHY, SIGNALS

Array = NDArray[np.float64]


class TelemetryUnavailable(Exception):
    """The source has no usable data for this machine, signal or period."""


@dataclass(frozen=True)
class Window:
    reference: Array  # equally long period directly before the incident window
    current: Array

    def __post_init__(self) -> None:
        # NaN compares false with every limit and would silently count as "normal".
        if not (np.isfinite(self.reference).all() and np.isfinite(self.current).all()):
            raise ValueError("Window contains values that are not finite")


class TelemetrySource(Protocol):
    def read(self, machine_id: str, signal: str, start: datetime, end: datetime) -> Window: ...


# (signal, shape, change). "shift"/"ramp" are relative to nominal, "noise" is a noise multiplier.
EFFECTS: dict[str, list[tuple[str, str, float]]] = {
    HEALTHY: [],
    "bearing_wear": [("vibration", "ramp", 1.3), ("bearing_temp", "ramp", 0.24)],
    "lubrication_failure": [
        ("lube_flow", "shift", -0.55),
        ("bearing_temp", "ramp", 0.35),
        ("vibration", "ramp", 0.7),
        ("motor_current", "ramp", 0.16),
    ],
    "hydraulic_leak": [("hydraulic_pressure", "ramp", -0.18), ("cycle_time", "ramp", 0.15)],
    "pump_cavitation": [
        ("hydraulic_pressure", "noise", 6.0),
        ("vibration", "shift", 0.55),
        ("cycle_time", "shift", 0.09),
    ],
    "motor_overload": [("motor_current", "shift", 0.3), ("cycle_time", "shift", 0.14)],
    "cooling_failure": [("oil_temp", "ramp", 0.45), ("bearing_temp", "ramp", 0.15)],
    "sensor_fault": [("vibration", "flat", 0.0)],
}


@dataclass(frozen=True)
class Scenario:
    fault: str
    severity: float = 1.0
    onset: float = 0.3  # share of the window that passes before the fault starts
    noise: float = 1.0
    missing: str | None = None  # signal on which the fault unexpectedly leaves no trace
    unrelated: tuple[str, str, float] | None = None  # additional effect with another cause


DEMO_MACHINES: dict[str, Scenario] = {
    "PRESS-07": Scenario("bearing_wear"),
    "PRESS-08": Scenario("lubrication_failure"),
    "PRESS-09": Scenario("hydraulic_leak"),
    "PRESS-10": Scenario("pump_cavitation"),
    "MILL-01": Scenario("motor_overload"),
    "MILL-02": Scenario("cooling_failure"),
    "MILL-03": Scenario("sensor_fault"),
    "MILL-04": Scenario(HEALTHY),
}


class SimulatedTelemetry:
    """Deterministic: the same machine, signal and seed always give the same data."""

    def __init__(
        self, machines: dict[str, Scenario] | None = None, seed: int = 0, samples: int = 360
    ) -> None:
        self._machines = DEMO_MACHINES if machines is None else machines
        self._seed = seed
        self._samples = samples

    def read(self, machine_id: str, signal: str, start: datetime, end: datetime) -> Window:
        scenario = self._machines.get(machine_id)
        if scenario is None:
            raise TelemetryUnavailable(f"Unbekannte Maschine: {machine_id}")
        spec = SIGNALS[signal]
        key = zlib.crc32(f"{machine_id}/{signal}".encode())
        rng = np.random.default_rng([self._seed, key])
        n = self._samples
        # Machines are never exactly at nominal, and load varies slowly over a shift.
        level = spec.nominal * (1 + rng.normal(0, 0.03))
        phase = rng.uniform(0, 2 * np.pi)
        drift = np.sin(np.linspace(0, 4 * np.pi, 2 * n) + phase) * spec.noise * 0.6
        series = level + drift + rng.normal(0, spec.noise * scenario.noise, 2 * n)
        reference, current = series[:n].copy(), series[n:].copy()

        begin = min(int(n * scenario.onset), n - 1)
        effects = [effect for effect in EFFECTS[scenario.fault] if effect[0] != scenario.missing]
        if scenario.unrelated:
            effects.append(scenario.unrelated)
        for name, shape, change in effects:
            if name != signal:
                continue
            tail = n - begin
            size = change * scenario.severity
            if shape == "shift":
                current[begin:] += spec.nominal * size
            elif shape == "ramp":
                current[begin:] += spec.nominal * size * np.linspace(0, 1, tail)
            elif shape == "noise":
                current[begin:] += rng.normal(0, spec.noise * size, tail)
            else:
                current[begin:] = current[begin]
        return Window(reference, current)


class CsvTelemetry:
    """Reads ``<root>/<machine>.csv`` with the columns timestamp, signal, value.

    Gaps written as empty fields or NaN are skipped. Any other unreadable row makes the signal
    unavailable, because guessing what it meant could hide a fault.
    """

    MIN_SAMPLES = 20

    def __init__(self, root: Path) -> None:
        self._root = root

    def read(self, machine_id: str, signal: str, start: datetime, end: datetime) -> Window:
        if not re.fullmatch(r"[A-Za-z0-9_-]{1,64}", machine_id):
            raise TelemetryUnavailable("Ungültige Maschinenkennung")
        path = self._root / f"{machine_id}.csv"
        if not path.is_file():
            raise TelemetryUnavailable(f"Keine Messdaten für {machine_id}")
        begin = start - (end - start)
        rows: list[tuple[datetime, float]] = []
        with path.open(encoding="utf-8", newline="") as handle:
            reader = csv.DictReader(handle)
            try:
                for row in reader:
                    if row["signal"] != signal:
                        continue
                    value = float(row["value"] or "nan")
                    time = datetime.fromisoformat(row["timestamp"])
                    if time.tzinfo is None:
                        time = time.replace(tzinfo=UTC)
                    if begin <= time <= end and math.isfinite(value):
                        rows.append((time, value))
            except (KeyError, TypeError, ValueError) as error:
                raise TelemetryUnavailable(
                    f"Messdatei für {machine_id} fehlerhaft in Zeile {reader.line_num}"
                ) from error
        rows.sort(key=lambda row: row[0])  # the noise estimate depends on the order
        reference = [value for time, value in rows if time < start]
        current = [value for time, value in rows if time >= start]
        if min(len(reference), len(current)) < self.MIN_SAMPLES:
            raise TelemetryUnavailable(f"Zu wenige Messwerte für {signal}")
        return Window(np.array(reference), np.array(current))
