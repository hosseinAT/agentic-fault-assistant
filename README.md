# Agentic Fault Assistant

[![CI](https://github.com/hosseinAT/agentic-fault-assistant/actions/workflows/ci.yml/badge.svg)](https://github.com/hosseinAT/agentic-fault-assistant/actions/workflows/ci.yml)

Ein KI-Agent, der Störungen an Industriemaschinen schrittweise untersucht. Er wählt selbst, welchen Messwert er als Nächstes prüft, aktualisiert seine Hypothesen und liefert eine begründete Diagnose mit Prüfschritten.

**Vue 3/TypeScript · ASP.NET Core 8 · Python/FastAPI · SSE-Streaming · EF Core/SQLite · Docker · Kubernetes**

![Oberfläche mit einer abgeschlossenen Untersuchung](docs/dashboard.png)

> Eigenständiges Portfolio-Projekt, kein Kundenprojekt und kein produktiver Einsatz. Die Maschinendaten sind simuliert.

## Ergebnis

2.000 simulierte Fälle mit Rauschen, schwachen Fehlern und teils irreführenden Störungsmeldungen:

| Verfahren | Richtig | Geprüfte Signale |
|---|---:|---:|
| **Agent** | **88,3 %** | **4,29 von 7** |
| Alle Signale prüfen | 88,3 % | 7 von 7 |
| Nur Störungstext | 47,2 % | 0 |

Der Agent ist so treffsicher wie eine vollständige Prüfung und braucht dafür 39 % weniger Messungen.

**Grenzen der Aussage.** Simulator und Diagnosemodell teilen dieselben Annahmen über Fehlerbilder. Stimmen diese nicht, sinkt der Anteil richtiger Diagnosen: auf 59,3 %, wenn ein typisches Merkmal fehlt, und auf 71,1 %, wenn ein fremdes Signal gestört ist. Auf echte Maschinen lassen sich die Zahlen nicht übertragen. Alle Details stehen in der [Auswertung](docs/evaluation.md).

Im Lasttest wurden alle 600 Untersuchungen abgeschlossen, bei 10 gleichzeitigen im Median nach 53 ms ([Messung](docs/leistung.md)).

## Funktionsweise

1. Die Störungsmeldung verschiebt die Anfangswahrscheinlichkeiten der acht Klassen (BM25-Suche in der Wissensbasis).
2. Der Agent berechnet für jedes Signal den erwarteten Informationsgewinn und prüft das nützlichste.
3. Die Signalanalyse vergleicht das Zeitfenster mit dem Zeitraum davor: erhöht, zu niedrig, schwankend, eingefroren oder unauffällig.
4. Ein Bayes-Update passt die Hypothesen an. Der Agent hört auf, wenn er sicher genug ist oder weitere Messungen wenig bringen.
5. Unter 70 % Sicherheit gibt er keine Diagnose aus, sondern meldet „nicht eindeutig“.

Ein Beispiel zum Nachrechnen: [docs/diagnoseverfahren.md](docs/diagnoseverfahren.md)

Optional wählt ein Sprachmodell das nächste Signal. Es kann nur aus der Liste offener Signale wählen, ungültige Antworten werden verworfen. Dieser Teil ist mit simulierten Antworten getestet, nicht mit einem echten Modell.

```mermaid
flowchart LR
  UI[Vue-Oberfläche] -->|REST| API[ASP.NET Core API]
  API -->|SSE| UI
  API --> DB[(SQLite)]
  API --> Q[Queue und Worker]
  Q -->|NDJSON-Stream| A[Python-Agent]
  A --> T[Telemetrie: Simulator oder CSV]
  A --> K[Wissensbasis]
```

## Oberfläche

Vue 3 mit TypeScript, Composition API, Pinia und Vue Router:

- **Übersicht** mit Kennzahlen, Meldeformular und den letzten Störungen
- **Störungsliste** mit Filtern nach Maschine und Status
- **Untersuchung live**: Hypothesen, Verlauf und Messkurven aktualisieren sich, während der Agent arbeitet
- **Rückmeldung**: Die tatsächliche Ursache wird eingetragen, daraus entsteht die Trefferquote
- Verbindungsabbrüche setzen den Stream an der letzten Stelle fort
- Diagramme als eigene SVG-Komponente, mit Tastatur bedienbar, dazu eine Tabellenansicht
- Heller und dunkler Modus, auch für schmale Bildschirme

![Störungsübersicht](docs/overview.png)

Entscheidungen und Grenzen: [docs/architektur.md](docs/architektur.md)

## Starten

Mit Docker:

```bash
API_KEY=mein-schluessel docker compose -f deploy/docker/compose.yaml up --build
```

Danach `http://localhost:8080` öffnen und den Schlüssel eintragen.

Ohne Docker, mit .NET 8 SDK, Python 3.11+ und Node.js 22, in drei Terminals:

```bash
cd services/agent && pip install -e ".[dev]" && uvicorn --factory fault_agent.api:create_app --port 8090
```

```bash
cd src/Api && ASPNETCORE_ENVIRONMENT=Development dotnet run --urls http://localhost:8080
```

```bash
cd frontend && npm ci && npm run dev
```

Die Oberfläche läuft dann unter `http://localhost:5173`. Die API-Beschreibung liegt unter `http://localhost:8080/swagger`.

## API

| Methode | Pfad | Zweck |
|---|---|---|
| POST | `/api/incidents` | Störung melden, Antwort `202` |
| GET | `/api/incidents` | Liste, Filter `machineId`, `limit` |
| GET | `/api/incidents/{id}` | Status und Bericht |
| GET | `/api/incidents/{id}/events` | Live-Schritte als SSE, fortsetzbar mit `Last-Event-ID` |
| PUT | `/api/incidents/{id}/confirmation` | Tatsächliche Ursache eintragen |
| GET | `/api/statistics` | Kennzahlen, auch bestätigte Diagnosen |
| GET | `/health` | Zustand, ohne Schlüssel |

## Testen

```bash
dotnet test AgenticFaultAssistant.sln
```

```bash
cd services/agent && pytest && python -m fault_agent.evaluation
```

```bash
API_KEY=mein-schluessel python3 scripts/smoke_test.py http://localhost:8080
```

```bash
cd frontend && npm run lint && npm test
```

```bash
cd frontend && npx playwright install chromium && API_KEY=mein-schluessel npm run e2e
```

32 .NET-Tests (xUnit, Moq, Integrationstests mit echter SQLite-Datei), 100 Python-Tests und 21 Frontend-Tests (Vitest). Smoke-Test und Browsertest (Playwright) prüfen das laufende Gesamtsystem.

## Struktur

```text
src/Api            Domain, Application, Infrastructure, Endpoints
src/Api.Tests      Unit- und Integrationstests
frontend           Vue-Oberfläche mit Unit- und Browsertests
services/agent     Agent, Signalanalyse, Wissensbasis, Auswertung
deploy             Docker Compose und Kubernetes
scripts            Smoke-Test und Lasttest
docs               Architektur, Diagnoseverfahren, Auswertung, Leistung, Betrieb
```
