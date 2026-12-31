"""End-to-end check against a running system. Usage: API_KEY=... smoke_test.py [base-url]"""

import json
import os
import sys
import time
import urllib.request
from datetime import UTC, datetime, timedelta

BASE = sys.argv[1] if len(sys.argv) > 1 else "http://localhost:8080"
HEADERS = {"X-Api-Key": os.environ.get("API_KEY", ""), "Content-Type": "application/json"}
EXPECTED = {
    "PRESS-07": "bearing_wear",
    "PRESS-08": "lubrication_failure",
    "PRESS-09": "hydraulic_leak",
    "PRESS-10": "pump_cavitation",
    "MILL-01": "motor_overload",
    "MILL-02": "cooling_failure",
    "MILL-03": "sensor_fault",
    "MILL-04": "no_fault",
}


def call(path, body=None):
    data = json.dumps(body).encode() if body else None
    request = urllib.request.Request(BASE + path, data, HEADERS)
    return urllib.request.urlopen(request, timeout=30)


def wait_until_healthy():
    for _ in range(30):
        try:
            return call("/health").close()
        except OSError:
            time.sleep(1)
    sys.exit("API is not healthy")


def main():
    wait_until_healthy()
    end = datetime.now(UTC)
    failed = False
    for machine, expected in EXPECTED.items():
        body = {
            "machineId": machine,
            "symptom": "Störung an der Anlage",
            "from": (end - timedelta(hours=1)).isoformat(),
            "to": end.isoformat(),
        }
        with call("/api/incidents", body) as response:
            location = response.headers["Location"]
        with call(location + "/events") as response:
            steps = response.read().decode().count("event: ")
        with call(location) as response:
            incident = json.load(response)
        fault = (incident["report"] or {}).get("fault")
        failed |= fault != expected
        print(f"{'ok  ' if fault == expected else 'FAIL'} {machine}: {fault}, {steps} events")
    sys.exit(failed)


if __name__ == "__main__":
    main()
