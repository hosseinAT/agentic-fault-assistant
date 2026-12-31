# Agentic Fault Assistant
**Agentic-AI-Assistent für industrielle Fehleranalyse – ASP.NET Core, Dependency Injection, Streaming und Unit-Tests**

Dieses Portfolio-Projekt demonstriert einen modularen Backend-Aufbau für die nachvollziehbare Analyse industrieller Störungen. Der Schwerpunkt des .NET-Backends liegt ausdrücklich auf **ASP.NET Core 8**, **Dependency Injection (DI)**, **asynchronem Streaming mit Server-Sent Events (SSE)** und **automatisierten Unit-Tests mit xUnit und Moq**. Ein separater Python-Dienst bildet die Agenten- und Retrieval-Seite ab.

> Eigenständiges Portfolio-Projekt. Es wird nicht als Kundenprojekt oder produktiver Industrieeinsatz ausgegeben. Externe LLM-, Vektor- und Telemetrieanbieter sind Integrationspunkte und müssen für einen realen Betrieb konfiguriert und geprüft werden.

## Technische Schwerpunkte

### 1. ASP.NET Core 8
- Minimal API mit REST-Endpunkten zum Anlegen und Abrufen von Störfällen.
- Request-Validierung und strukturierte HTTP-Antworten.
- Health-Check-Endpunkt und Swagger/OpenAPI-Oberfläche.
- Asynchrone Verarbeitung mit `async/await` und `CancellationToken`.

### 2. Dependency Injection
- Explizite Registrierung der Services in `Program.cs`.
- Konstruktor-Injection für `IncidentService`, Repository, Gateway und Event-Bus.
- Abstraktionen über Interfaces, damit Infrastruktur in Tests durch Mocks ersetzt werden kann.
- Benannte `HttpClient`-Registrierung über `IHttpClientFactory`.
- Beispielhafte Lebenszeiten: Singleton für gemeinsam genutzte Infrastruktur, Scoped für den Anwendungsservice.

### 3. Streaming und asynchrone Verarbeitung
- SSE-Endpunkt: `GET /api/incidents/{id}/events`.
- `IAsyncEnumerable<T>` zum fortlaufenden Lesen von Ereignissen.
- `System.Threading.Channels` als asynchroner Event-Puffer mit begrenzter Kapazität.
- `BackgroundService` als Host-Erweiterungspunkt für spätere Broker-Anbindung.
- Flush nach jedem Ereignis, damit Clients neue Statusmeldungen zeitnah erhalten.
- Cancellation-Unterstützung beim Abbruch der HTTP-Verbindung.

### 4. Unit-Tests
- xUnit als Testframework und Moq für isolierte Abhängigkeiten.
- Tests für Pflichtfeldvalidierung, ungültige Zeitbereiche und erfolgreichen Serviceablauf.
- Verifikation, dass Repository und Gateway nur im Erfolgsfall aufgerufen werden.
- Tests für Event-Publishing und Subscription im Streaming-Bus.
- Ausführung: `dotnet test AgenticFaultAssistant.sln`.

## Architekturüberblick

```text
Client
  | REST: POST /api/incidents
  v
ASP.NET Core Minimal API
  | Dependency Injection
  v
IncidentService ----> IIncidentRepository
  |
  +---------------> IInvestigationGateway ----HTTP----> Python Agent Service
  |
  +---------------> IInvestigationEventBus
                         |
                         +---- Channel<T> ----> SSE endpoint
                                                   |
                                                   v
                                                Client
```

## Repository-Struktur

- `src/Api` – ASP.NET Core API, Domain, Application Services, HTTP-Gateway, DI und SSE-Streaming.
- `src/Api.Tests` – xUnit/Moq-Unit-Tests für Service- und Streaminglogik.
- `services/agent` – Python FastAPI-Agent, Retrieval-Pipeline und Tests.
- `deploy/docker` – Dockerfiles und Compose-Konfiguration.
- `deploy/kubernetes` – Kubernetes Namespace, Deployments und Services.
- `docs` – Architektur, API und Threat Model.
- `.github/workflows/ci.yml` – CI-Pipeline für .NET und Python.

## Lokaler Start

Voraussetzungen: .NET 8 SDK, Python 3.11+ und Docker Compose.

```bash
dotnet restore AgenticFaultAssistant.sln
dotnet test AgenticFaultAssistant.sln
docker compose -f deploy/docker/compose.yaml up --build
```

API Health: `http://localhost:8080/health`
Agent Health: `http://localhost:8090/health`

## API-Beispiel

```http
POST /api/incidents
Content-Type: application/json

{
  "machineId": "PRESS-07",
  "symptom": "Ungewöhnliche Vibration am Hauptlager",
  "from": "2026-01-01T08:00:00Z",
  "to": "2026-01-01T09:00:00Z"
}
```

Nach dem Anlegen liefert die API `202 Accepted` mit der Incident-URL. Der Client kann anschließend den Ereignisstrom abonnieren:

```http
GET /api/incidents/{id}/events
Accept: text/event-stream
```

## Testen

```bash
dotnet test AgenticFaultAssistant.sln --logger "console;verbosity=normal"
cd services/agent
python -m pip install -e ".[dev]"
pytest -q
```

## Implementierungsstatus und Grenzen

Die .NET-Beispiele zeigen konkrete ASP.NET-Core-Endpunkte, DI-Registrierungen, einen SSE-Stream, einen Channel-basierten Event-Bus und xUnit/Moq-Tests. Das Repository und der Agent sind als erweiterbare Referenzimplementierung angelegt. Der aktuelle Repository-Adapter ist In-Memory; der Event-Dispatcher ist ein Platzhalter für die spätere Broker-Integration. Die Agenten-/LLM-Laufzeit und eine produktive Vektordatenbank benötigen zusätzliche Konfiguration und Integrationstests. Ein .NET-Build oder Testlauf gilt erst dann als bestanden, wenn er tatsächlich mit dem .NET SDK ausgeführt wurde.

## Sicherheit
- Keine Zugangsdaten oder API-Schlüssel im Quellcode speichern.
- Für produktiven Einsatz Authentifizierung, Autorisierung, Rate Limiting und Auditierung ergänzen.
- Das System gibt Diagnoseempfehlungen aus und führt keine Maschinensteuerbefehle aus.
