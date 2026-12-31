"""HTTP interface. Streams one JSON event per line."""

from __future__ import annotations

import json
import os
from collections.abc import Iterator
from dataclasses import asdict
from pathlib import Path

import httpx
from fastapi import FastAPI
from fastapi.responses import StreamingResponse
from pydantic import AwareDatetime, BaseModel, Field, model_validator

from .agent import InvestigationAgent
from .planner import InformationGainPlanner, LlmPlanner, Planner
from .retrieval import KnowledgeBase
from .telemetry import CsvTelemetry, SimulatedTelemetry, TelemetrySource


class InvestigationRequest(BaseModel):
    machineId: str = Field(pattern=r"^[A-Za-z0-9_-]{1,64}$")
    symptom: str = Field(min_length=3, max_length=2000)
    start: AwareDatetime = Field(alias="from")
    end: AwareDatetime = Field(alias="to")

    @model_validator(mode="after")
    def check_range(self) -> InvestigationRequest:
        if self.end <= self.start:
            raise ValueError("'to' must be after 'from'")
        return self


def build_agent() -> InvestigationAgent:
    """Configuration comes from the environment, see docs/betrieb.md."""
    root = os.environ.get("TELEMETRY_CSV_DIR")
    telemetry: TelemetrySource = CsvTelemetry(Path(root)) if root else SimulatedTelemetry()
    planner: Planner = InformationGainPlanner()
    if url := os.environ.get("LLM_BASE_URL"):
        client = httpx.Client(
            base_url=url.rstrip("/") + "/",
            headers={"Authorization": f"Bearer {os.environ.get('LLM_API_KEY', '')}"},
            timeout=20,
        )
        planner = LlmPlanner(client, os.environ["LLM_MODEL"], planner)
    return InvestigationAgent(telemetry, KnowledgeBase(), planner)


def create_app(agent: InvestigationAgent | None = None) -> FastAPI:
    app = FastAPI(title="Fault Agent", version="1.0.0")
    active = agent or build_agent()

    @app.get("/health")
    def health() -> dict[str, str]:
        return {"status": "ok"}

    @app.post("/v1/investigations")
    def investigate(request: InvestigationRequest) -> StreamingResponse:
        def lines() -> Iterator[str]:
            for event in active.investigate(
                request.machineId, request.symptom, request.start, request.end
            ):
                yield json.dumps(asdict(event), ensure_ascii=False) + "\n"

        return StreamingResponse(lines(), media_type="application/x-ndjson")

    return app
