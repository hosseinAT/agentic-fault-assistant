import csv
import json
from datetime import UTC, datetime, timedelta

import httpx
import numpy as np
import pytest
from fastapi.testclient import TestClient

from fault_agent.agent import InvestigationAgent
from fault_agent.analysis import analyze
from fault_agent.api import create_app
from fault_agent.domain import FAULTS, HEALTHY, SIGNALS, State, likelihood
from fault_agent.evaluation import run
from fault_agent.planner import InformationGainPlanner, LlmPlanner, information_gain, update
from fault_agent.retrieval import KnowledgeBase
from fault_agent.telemetry import (
    DEMO_MACHINES,
    CsvTelemetry,
    SimulatedTelemetry,
    TelemetryUnavailable,
    Window,
)

START, END = datetime(2026, 1, 1, 8, tzinfo=UTC), datetime(2026, 1, 1, 9, tzinfo=UTC)
UNIFORM = dict.fromkeys(FAULTS, 1 / len(FAULTS))


def make_agent(telemetry=None, planner=None):
    return InvestigationAgent(
        telemetry or SimulatedTelemetry(), KnowledgeBase(), planner or InformationGainPlanner()
    )


# --- analysis -----------------------------------------------------------------


@pytest.mark.parametrize(
    ("change", "expected"),
    [
        (lambda x, rng: x, State.NORMAL),
        (lambda x, rng: x + 8, State.HIGH),
        (lambda x, rng: x - 8, State.LOW),
        (lambda x, rng: x + rng.normal(0, 6, len(x)), State.UNSTABLE),
        (lambda x, rng: np.full(len(x), x[0]), State.FLAT),
    ],
)
def test_analysis_classifies_each_state(change, expected):
    rng = np.random.default_rng(1)
    reference, current = rng.normal(50, 1, 300), rng.normal(50, 1, 300)
    assert analyze(Window(reference, change(current, rng)), 1.0).state is expected


def test_single_outliers_do_not_change_the_state():
    rng = np.random.default_rng(2)
    current = rng.normal(50, 1, 300)
    current[-5:] = 500
    assert analyze(Window(rng.normal(50, 1, 300), current), 1.0).state is State.NORMAL


def test_one_step_of_a_coarse_sensor_is_not_a_fault():
    """Regression: whole degrees gave zero measured noise, so 58 -> 59 °C looked like a fault."""
    rng = np.random.default_rng(0)
    reference, current = np.round(rng.normal(58, 0.25, 360)), np.round(rng.normal(58, 0.25, 360))
    current[240:] = np.round(rng.normal(58.6, 0.25, 120))
    noise = SIGNALS["bearing_temp"].noise
    assert analyze(Window(reference, current), noise).state is State.NORMAL
    assert analyze(Window(reference, current + 8), noise).state is State.HIGH


def test_window_rejects_nan():
    """Regression: a single NaN hid a clear fault behind the state "normal"."""
    with pytest.raises(ValueError):
        Window(np.ones(3), np.array([1.0, np.nan, 1.0]))


# --- diagnostic model and planner ----------------------------------------------


@pytest.mark.parametrize("fault", FAULTS)
@pytest.mark.parametrize("signal", SIGNALS)
def test_likelihoods_sum_to_one(fault, signal):
    assert sum(likelihood(s, fault, signal) for s in State) == pytest.approx(1)


def test_information_gain_is_never_negative():
    assert all(information_gain(UNIFORM, s) >= 0 for s in SIGNALS)


def test_planner_stops_when_confident():
    sure = {f: 0.98 if f == "bearing_wear" else 0.02 / 7 for f in FAULTS}
    assert InformationGainPlanner().next_signal("", sure, list(SIGNALS)) is None


def test_update_moves_belief_towards_matching_fault():
    assert update(UNIFORM, "lube_flow", State.LOW)["lubrication_failure"] > 0.6


def llm(handler):
    client = httpx.Client(base_url="http://llm/v1/", transport=httpx.MockTransport(handler))
    return LlmPlanner(client, "test", InformationGainPlanner())


def answer(content):
    return lambda request: httpx.Response(
        200, json={"choices": [{"message": {"content": content}}]}
    )


def test_llm_planner_uses_valid_choice():
    planner = llm(answer('{"signal": "oil_temp"}'))
    assert planner.next_signal("x", UNIFORM, list(SIGNALS)) == "oil_temp"


@pytest.mark.parametrize(
    "handler",
    [
        answer('{"signal": "stop_machine"}'),
        answer('{"signal": ["oil_temp"]}'),
        answer("no json"),
        answer("[]"),
        lambda request: httpx.Response(500),
    ],
)
def test_llm_planner_falls_back_on_bad_output(handler):
    expected = InformationGainPlanner().next_signal("x", UNIFORM, list(SIGNALS))
    assert llm(handler).next_signal("x", UNIFORM, list(SIGNALS)) == expected


# --- retrieval ----------------------------------------------------------------


@pytest.mark.parametrize(
    ("query", "fault"),
    [
        ("Ölfleck unter der Presse", "hydraulic_leak"),
        ("Motorschutz ausgelöst", "motor_overload"),
        ("Anzeige eingefroren", "sensor_fault"),
    ],
)
def test_search_finds_matching_document(query, fault):
    assert KnowledgeBase().search(query)[0].document.fault == fault


def test_search_without_match_is_empty():
    assert KnowledgeBase().search("xyzzy") == []


# --- agent --------------------------------------------------------------------


@pytest.mark.parametrize(("machine", "scenario"), DEMO_MACHINES.items())
def test_demo_machines_are_diagnosed(machine, scenario):
    events = list(make_agent().investigate(machine, "Störung an der Anlage", START, END))
    assert events[0].type == "plan"
    assert events[-1].type == "report"
    assert events[-1].data["fault"] == scenario.fault
    assert events[-1].data["humanApprovalRequired"] is True


def test_actions_come_from_the_cited_document():
    report = list(make_agent().investigate("PRESS-07", "Vibration", START, END))[-1].data
    document = KnowledgeBase().get("bearing_wear")
    assert report["source"] == "knowledge/bearing_wear.md"
    assert report["actions"] == list(document.actions)
    assert report["safetyNotice"]


def test_observations_carry_a_plottable_series():
    events = list(make_agent().investigate("PRESS-07", "Vibration", START, END))
    series = next(e for e in events if e.type == "observation").data["series"]
    assert len(series["reference"]) == len(series["current"]) == 60


def test_unknown_machine_gives_no_diagnosis():
    report = list(make_agent().investigate("NOPE-1", "Vibration", START, END))[-1].data
    assert report["conclusive"] is False
    assert report["fault"] is None
    assert report["actions"] == []
    assert report["confidence"] == 0


def test_evaluation_quality_gate():
    results = run(InformationGainPlanner(), per_fault=40, seed=3)
    assert np.mean([r.predicted == r.truth for r in results]) >= 0.75
    healthy = [r for r in results if r.truth == HEALTHY]
    assert np.mean([r.predicted not in (None, HEALTHY) for r in healthy]) <= 0.10


def test_evaluation_survives_wrong_assumptions():
    results = run(InformationGainPlanner(), per_fault=40, seed=3, deviating=True)
    assert np.mean([r.predicted == r.truth for r in results]) >= 0.5


# --- CSV telemetry ------------------------------------------------------------


def write_csv(path, values, signal="oil_temp"):
    """One value per minute, starting one hour before the incident window."""
    with path.open("w", newline="") as handle:
        writer = csv.writer(handle)
        writer.writerow(["timestamp", "signal", "value"])
        for minute, value in values:
            time = START - timedelta(hours=1) + timedelta(minutes=minute)
            writer.writerow([time.isoformat(), signal, value])


def test_csv_splits_sorts_and_skips_gaps(tmp_path):
    values = [(m, m) for m in reversed(range(120)) if m != 70] + [(70, ""), (71, "nan")]
    write_csv(tmp_path / "M-1.csv", values)
    window = CsvTelemetry(tmp_path).read("M-1", "oil_temp", START, END)
    assert list(window.reference) == list(range(60))
    assert list(window.current) == [m for m in range(60, 120) if m != 70]


@pytest.mark.parametrize("text", ["timestamp,signal,value\nx,oil_temp,1\n", "signal\noil_temp\n"])
def test_broken_csv_ends_in_a_report_without_diagnosis(tmp_path, text):
    (tmp_path / "M-1.csv").write_text(text)
    agent = make_agent(CsvTelemetry(tmp_path))
    report = list(agent.investigate("M-1", "Vibration", START, END))[-1]
    assert report.type == "report"
    assert report.data["fault"] is None
    assert "oil_temp" in report.data["unavailableSignals"]


@pytest.mark.parametrize("machine", ["../secret", "missing"])
def test_csv_rejects_bad_machines(tmp_path, machine):
    with pytest.raises(TelemetryUnavailable):
        CsvTelemetry(tmp_path).read(machine, "oil_temp", START, END)


# --- HTTP ---------------------------------------------------------------------

BODY = {
    "machineId": "PRESS-07",
    "symptom": "Vibration am Hauptlager",
    "from": START.isoformat(),
    "to": END.isoformat(),
}


def test_api_streams_json_lines():
    response = TestClient(create_app(make_agent())).post("/v1/investigations", json=BODY)
    events = [json.loads(line) for line in response.text.splitlines()]
    assert response.status_code == 200
    assert events[-1]["data"]["fault"] == "bearing_wear"


@pytest.mark.parametrize(
    "change",
    [{"machineId": "../x"}, {"symptom": ""}, {"to": BODY["from"]}, {"from": "2026-01-01T08:00:00"}],
)
def test_api_rejects_invalid_requests(change):
    client = TestClient(create_app(make_agent()))
    assert client.post("/v1/investigations", json=BODY | change).status_code == 422
