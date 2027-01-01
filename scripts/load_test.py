"""Measures complete investigations under load against a running system.

Usage: API_KEY=... load_test.py [base-url] [investigations] [parallel]
Start the API with RateLimit__PerMinute=100000, otherwise the rate limit is what gets measured.
"""

import json
import os
import statistics
import sys
import time
import urllib.request
from concurrent.futures import ThreadPoolExecutor
from datetime import UTC, datetime, timedelta

BASE = sys.argv[1] if len(sys.argv) > 1 else "http://localhost:8080"
TOTAL = int(sys.argv[2]) if len(sys.argv) > 2 else 200
PARALLEL = int(sys.argv[3]) if len(sys.argv) > 3 else 20
HEADERS = {"X-Api-Key": os.environ.get("API_KEY", ""), "Content-Type": "application/json"}
MACHINES = ["PRESS-07", "PRESS-08", "PRESS-09", "PRESS-10", "MILL-01", "MILL-02", "MILL-03"]


def investigate(index):
    end = datetime.now(UTC)
    body = {
        "machineId": MACHINES[index % len(MACHINES)],
        "symptom": "Störung an der Anlage",
        "from": (end - timedelta(hours=1)).isoformat(),
        "to": end.isoformat(),
    }
    began = time.perf_counter()
    request = urllib.request.Request(BASE + "/api/incidents", json.dumps(body).encode(), HEADERS)
    with urllib.request.urlopen(request, timeout=60) as response:
        location = response.headers["Location"]
    stream = urllib.request.Request(f"{BASE}{location}/events", headers=HEADERS)
    with urllib.request.urlopen(stream, timeout=60) as response:
        complete = "event: report" in response.read().decode()
    return (time.perf_counter() - began) * 1000, complete


def main():
    began = time.perf_counter()
    with ThreadPoolExecutor(PARALLEL) as pool:
        results = list(pool.map(investigate, range(TOTAL)))
    elapsed = time.perf_counter() - began
    times = sorted(t for t, _ in results)
    complete = sum(ok for _, ok in results)
    cuts = statistics.quantiles(times, n=100)
    print(f"{complete}/{TOTAL} complete, {PARALLEL} parallel, {TOTAL / elapsed:.1f} per second")
    print(f"p50 {cuts[49]:.0f} ms, p95 {cuts[94]:.0f} ms, max {times[-1]:.0f} ms")
    sys.exit(complete != TOTAL)


if __name__ == "__main__":
    main()
