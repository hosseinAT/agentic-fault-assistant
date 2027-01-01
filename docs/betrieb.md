# Betrieb

## API

| Variable | Standard | Zweck |
|---|---|---|
| `Security__ApiKey` | – | Pflicht außerhalb von Development |
| `ConnectionStrings__Incidents` | `Data Source=incidents.db` | SQLite-Datei |
| `Agent__BaseUrl` | `http://localhost:8090/` | Adresse des Agenten |
| `Agent__TimeoutSeconds` | `120` | Höchstdauer einer Untersuchung |
| `Worker__Parallelism` | `4` | Gleichzeitige Untersuchungen |
| `RateLimit__PerMinute` | `120` | Anfragen je IP, in Docker Compose über `RATE_LIMIT` |
| `Stream__HeartbeatSeconds` | `15` | Abstand der Lebenszeichen im Stream |

## Agent

| Variable | Zweck |
|---|---|
| `TELEMETRY_CSV_DIR` | Ordner mit echten Messdaten. Ohne Angabe läuft der Simulator |
| `LLM_BASE_URL`, `LLM_MODEL`, `LLM_API_KEY` | OpenAI-kompatibler Dienst für die Signalauswahl, optional |

## Eigene Messdaten

Eine Datei je Maschine, zum Beispiel `PRESS-07.csv`:

```csv
timestamp,signal,value
2026-01-01T08:00:00+00:00,vibration,2.31
```

Signale: `vibration`, `bearing_temp`, `motor_current`, `hydraulic_pressure`, `oil_temp`, `lube_flow`, `cycle_time`. Nötig sind je mindestens 20 Werte im Störungszeitraum und im gleich langen Zeitraum davor. Leere Werte und `NaN` werden übersprungen. Ist eine Zeile unlesbar, gilt das Signal als nicht verfügbar.

## Datenbank ändern

```bash
dotnet tool install -g dotnet-ef --version 8.*
```

```bash
Security__ApiKey=x dotnet ef migrations add NameDerAenderung --project src/Api --output-dir Infrastructure/Migrations
```

Eine Datenbank aus einer Version ohne Migrationen muss vorher gelöscht werden.
