FROM python:3.12-slim
WORKDIR /app
COPY services/agent .
RUN pip install --no-cache-dir -e . && useradd --uid 10001 agent
USER 10001
EXPOSE 8090
CMD ["uvicorn", "--factory", "fault_agent.api:create_app", "--host", "0.0.0.0", "--port", "8090"]
