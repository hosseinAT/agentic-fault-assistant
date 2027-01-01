"""Classifies a signal window against its reference window."""

from __future__ import annotations

from dataclasses import dataclass

import numpy as np

from .domain import State
from .telemetry import Array, Window

SHIFT_LIMIT = 3.0  # robust standard deviations
SPREAD_LIMIT = 2.2  # ratio of short-term variation


@dataclass(frozen=True)
class Finding:
    state: State
    reference_level: float
    current_level: float
    shift: float
    spread_ratio: float


def _step_noise(values: Array) -> float:
    """Short-term noise from successive differences, so ramps do not count as noise."""
    steps = np.diff(values)
    mad = float(np.median(np.abs(steps - np.median(steps))))
    return 1.4826 * mad / float(np.sqrt(2))


def analyze(window: Window, typical_noise: float) -> Finding:
    """Classifies the window.

    Coarse sensors often repeat the same value, which makes the measured noise zero and every
    small step look huge. The typical noise of the signal is therefore the lower limit.
    """
    reference, current = window.reference, window.current
    # Faults develop during the window, so its last third says most about the present state.
    recent = current[-max(len(current) // 3, 5) :]
    ref_level, level = float(np.median(reference)), float(np.median(recent))
    ref_noise = max(_step_noise(reference), typical_noise)
    noise = _step_noise(recent)
    ratio = noise / ref_noise
    shift = (level - ref_level) / ref_noise

    if float(np.ptp(recent)) <= ref_noise * 1e-3:
        state = State.FLAT
    elif ratio >= SPREAD_LIMIT:
        state = State.UNSTABLE
    elif shift >= SHIFT_LIMIT:
        state = State.HIGH
    elif shift <= -SHIFT_LIMIT:
        state = State.LOW
    else:
        state = State.NORMAL
    return Finding(state, ref_level, level, shift, ratio)
