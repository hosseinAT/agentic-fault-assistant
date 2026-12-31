# Agentic Fault Assistant
**Agentic-AI-Assistent für industrielle Fehleranalyse mit AutoGen, Hybrid-RAG und Kubernetes**

A portfolio-grade reference implementation for investigating industrial incidents from telemetry, maintenance notes, manuals and historical tickets. The system combines an ASP.NET Core API, a Python agent service, hybrid retrieval, streamed investigation events and Kubernetes deployment manifests.

> This is an independently developed portfolio project. It is not presented as the Iranian customer project or as production-proven customer work. External model providers and vector stores are adapter boundaries; configure credentials and infrastructure before using them.

## Architecture

```mermaid
flowchart LR
  UI[Operator UI / CLI] --> API[ASP.NET Core API]
  API -->|SSE investigation events| UI
  API -->|HTTP| AG[Python Agent Orchestrator]
  API --> DB[(PostgreSQL)]
  AG --> RET[Hybrid Retriever]
  RET --> VEC[(Vector index adapter)]
  RET --> LEX[BM25 lexical index]
  AG --> TOOLS[Diagnostic tools]
  TOOLS --> TEL[Telemetry adapter]
  TOOLS --> KB[Knowledge base]
  AG --> LLM[LLM provider adapter]
```

## Main capabilities in this repository

- ASP.NET Core 8 REST API with explicit dependency-injection registrations.
- Server-Sent Events (SSE) endpoint for incremental investigation updates.
- Bounded asynchronous event pipeline using `Channel<T>` and a hosted background service.
- Python FastAPI agent service with a role-based investigation workflow and AutoGen integration boundary.
- Hybrid retrieval: lexical BM25-style scoring plus vector similarity, reciprocal-rank fusion and source attribution.
- Structured incident, evidence, hypothesis and recommendation models.
- Tool contracts for telemetry inspection, maintenance history and manual lookup.
- Unit tests for validation, fusion ranking, event streaming and investigation orchestration.
- Docker Compose for local development and Kubernetes manifests with probes, resource requests/limits and configuration separation.
- GitHub Actions workflow for build and test.

## Repository layout

- `src/Api` — ASP.NET Core API, contracts, DI, streaming and background dispatch.
- `services/agent` — Python agent service, retrieval pipeline, AutoGen adapter and tests.
- `deploy/docker` — local multi-service environment.
- `deploy/kubernetes` — deployment, service, config and ingress examples.
- `docs` — architecture, threat model, API and runbooks.

## Quick start

Requirements: .NET 8 SDK, Python 3.11+, Docker Compose.

```bash
docker compose -f deploy/docker/compose.yaml up --build
```

API: `http://localhost:8080/health`
Agent service: `http://localhost:8090/health`

The default local configuration uses deterministic demo adapters. To enable a real LLM or vector database, implement/configure the provider adapters and supply credentials through environment variables or Kubernetes Secrets. Do not commit secrets.

## Run tests

```bash
dotnet test AgenticFaultAssistant.sln
cd services/agent
python -m pip install -e ".[dev]"
pytest -q
```

## Investigation flow

1. An operator submits an incident with machine ID, symptom and optional time range.
2. API validates and persists the request, then starts an asynchronous investigation.
3. Agent retrieves maintenance documents and historical cases using lexical and vector rankings.
4. Diagnostic tools collect relevant telemetry summaries and machine context.
5. Agents formulate competing hypotheses and request additional evidence where needed.
6. Evidence is fused into a traceable report with confidence, citations and safe next actions.
7. Progress is streamed to the client as typed events; the final report is available through the incident resource.

## Engineering principles

- Evidence before conclusions: every hypothesis must reference retrieved evidence or tool output.
- Human approval for actions: the assistant recommends; it does not operate machinery or execute control commands.
- Deterministic tests: tests use fake LLM, embedding, telemetry and persistence adapters.
- Resilience: bounded queues, cancellation, timeouts, retries with limits and health probes.
- Security: no secrets in source; input validation; operator identity and authorization are extension points.

## Current implementation status

This repository is a substantial reference implementation and architecture baseline. Demo adapters are intentionally deterministic. A real AutoGen model runtime, production vector database, identity provider, telemetry protocol and operational hardening require environment-specific configuration and integration validation. Do not describe those integrations as production deployments unless you implement and verify them.
