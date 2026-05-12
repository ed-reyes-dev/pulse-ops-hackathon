# PulseOps APM (Hackathon Edition)

Lightweight Datadog-like APM sample built with ASP.NET Core and clean architecture layers.

## What it does

- Captures request telemetry (method, route, status, latency, trace id, service, environment)
- Captures all HTTP routes (API + static assets + root/dashboard paths), not just `/api/*`
- Aggregates core KPIs over a rolling window (RPS, error rate, p50, p95, Apdex)
- Provides AI-assisted troubleshooting suggestions based on telemetry anomalies and issue text
- Includes demo workload endpoints to simulate fast, slow, and flaky behavior

## Architecture

- `PulseOps.Api` → HTTP API + demo controllers
- `PulseOps.Application` → interfaces + KPI and troubleshooting services
- `PulseOps.Domain` → telemetry and KPI models
- `PulseOps.Infrastructure` → middleware, in-memory store, dependency injection

## Run

1. Ensure .NET 8 SDK is installed and available as `dotnet`.
2. From the workspace root:

```powershell
dotnet run --project PulseOps.Api/PulseOps.Api.csproj
```

3. Open Swagger at `http://localhost:5000/swagger` (or the URL printed by Kestrel).

4. Open dashboard UI at `http://localhost:5000/dashboard`.

## Demo flow

One-click telemetry seed (recommended):

```powershell
Invoke-RestMethod -Method Post -Uri "http://localhost:5000/api/demo/seed"
```

Or use the dashboard UI button **Seed Demo Traffic** and then watch KPIs update live.

Generate load:

```powershell
1..40 | ForEach-Object { Invoke-RestMethod "http://localhost:5000/api/demo/work/fast" > $null }
1..20 | ForEach-Object { Invoke-RestMethod "http://localhost:5000/api/demo/work/slow" > $null }
1..20 | ForEach-Object {
  try { Invoke-RestMethod "http://localhost:5000/api/demo/work/flaky" > $null } catch { }
}
```

Custom seed profile:

```powershell
Invoke-RestMethod -Method Post -Uri "http://localhost:5000/api/demo/seed" -ContentType "application/json" -Body '{"fast":100,"slow":40,"flaky":35,"flakyFailureRate":0.45}'
```

Inspect KPIs:

```powershell
Invoke-RestMethod "http://localhost:5000/api/observability/kpi?windowMinutes=5"
```

Dashboard payload for charts (timeseries + top offenders):

```powershell
Invoke-RestMethod "http://localhost:5000/api/observability/dashboard?windowMinutes=15&bucketSeconds=30"
```

Inspect AI provider readiness:

```powershell
Invoke-RestMethod "http://localhost:5000/api/observability/ai-health"
```

Run synthetic provider probe (connectivity + auth + endpoint):

```powershell
Invoke-RestMethod "http://localhost:5000/api/observability/ai-health?probe=true"
```

AI-assisted troubleshooting:

```powershell
Invoke-RestMethod -Method Post -Uri "http://localhost:5000/api/observability/troubleshoot" -ContentType "application/json" -Body '{"issueDescription":"Users are reporting timeout errors on checkout","windowMinutes":5}'
```

## Enable real AI output (OpenAI + Azure OpenAI)

By default, troubleshooting uses deterministic rule-based analysis.

Set these values in `PulseOps.Api/appsettings.json` or environment variables:

```json
"AiAssistant": {
  "Enabled": true,
  "ProviderMode": "Auto",
  "Endpoint": "https://api.openai.com/v1/chat/completions",
  "ApiKey": "YOUR_API_KEY",
  "Model": "gpt-4.1-mini",
  "AzureDeployment": "",
  "AzureApiVersion": "2024-10-21",
  "Temperature": 0.2,
  "ProbeTimeoutSeconds": 5
}
```

`ProviderMode` supports `Auto`, `OpenAI`, or `AzureOpenAI`.

- `Auto` detects Azure mode when endpoint contains `openai.azure.com` or `/openai/`.
- In Azure mode, auth uses `api-key` header and endpoint is normalized to:
  `/openai/deployments/{deployment}/chat/completions?api-version=...`

Environment variable format:

```powershell
$env:AiAssistant__Enabled = "true"
$env:AiAssistant__ProviderMode = "Auto"
$env:AiAssistant__ApiKey = "YOUR_API_KEY"
$env:AiAssistant__Endpoint = "https://api.openai.com/v1/chat/completions"
$env:AiAssistant__Model = "gpt-4.1-mini"
```

Azure OpenAI example:

```powershell
$env:AiAssistant__Enabled = "true"
$env:AiAssistant__ProviderMode = "AzureOpenAI"
$env:AiAssistant__ApiKey = "YOUR_AZURE_OPENAI_KEY"
$env:AiAssistant__Endpoint = "https://YOUR-RESOURCE.openai.azure.com"
$env:AiAssistant__AzureDeployment = "gpt-4o-mini"
$env:AiAssistant__AzureApiVersion = "2024-10-21"
```

If AI config is missing or the provider call fails, the API automatically falls back to rule-based troubleshooting so the demo remains stable.

## Notes

- Designed for hackathon speed: in-memory telemetry store, no external dependencies
- Easy extension path: swap `IRequestTelemetryStore` with Redis/Postgres, plug LLM provider behind `ITroubleshootingAssistant`