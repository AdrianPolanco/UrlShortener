# Local development infrastructure

`docker-compose.yaml` at the repo root brings up every backing dependency the
platform needs.

## Start / stop

```bash
docker compose up -d       # start everything, in dependency order
docker compose ps          # check health
docker compose down        # stop (data persists in named volumes)
docker compose down -v     # stop and wipe all data
```

`scylla` takes ~60-90s to report healthy on first boot; `scylla-init` waits
for it and then creates the `urlshortener` keyspace, so don't be alarmed if
the stack takes a minute to fully converge.

## Port map (host)

| Port(s)      | Service            | Notes                                   |
| ------------ | ------------------ | ---------------------------------------- |
| 6379         | Redis              | key pool + Redirect cache               |
| 5432         | PostgreSQL         | Auth Service user store                 |
| 9042         | ScyllaDB           | URL mappings                            |
| 2379         | etcd               | Key Generation leader election          |
| 19092        | Redpanda (Kafka)   | external listener for host-run services |
| 9644         | Redpanda admin     | metrics / admin API                     |
| 8090         | Redpanda Console   | http://localhost:8090                   |
| 8123 / 9000  | ClickHouse         | HTTP / native protocol                  |
| 8000 / 8443  | Kong proxy         | http / https                            |
| 8001         | Kong admin API     | http://localhost:8001                   |
| 4317 / 4318  | OTel Collector     | OTLP gRPC / HTTP — services export here |
| 3200         | Tempo              | traces (queried via Grafana)            |
| 3100         | Loki                | logs (queried via Grafana)             |
| 9090         | Prometheus         | http://localhost:9090                   |
| 3000         | Grafana            | http://localhost:3000 (anonymous admin) |

Reserved for the application services (not started by this compose file):
Auth `5276`, Redirect `5151`, Shortening `8010`, Analytics API `8020`.

## Kong routing

Kong is configured DB-less from `infra/kong/kong.yml`. It routes to the
host-run services via `host.docker.internal`:

| Path            | Upstream            |
| ---------------- | -------------------- |
| `/api/v{n}/auth/*` | Auth (host `5276`)   |
| `/api/urls/*`     | Shortening (host `8010`) |
| `/api/analytics/*`| Analytics API (host `8020`) |
| `/*` (catch-all) | Redirect (host `5151`) |

The `jwt` plugin is defined but commented out on the Shortening and
Analytics routes — enable it once Auth Service issues JWTs signed with the
matching dev secret (see `infra/kong/kong.yml`).

## Observability wiring

Point each service's OTLP exporter at `http://localhost:4318` (HTTP) or
`localhost:4317` (gRPC). The collector fans traces out to Tempo, logs to
Loki, and exposes metrics for Prometheus to scrape. All three are
pre-wired as Grafana datasources — nothing to click through on first login.

### .NET services: the shared contract

`UrlShortener.Auth` and `UrlShortener.Redirect` each reference the
`UrlShortener.ServiceDefaults` project, which owns the actual wiring
(`AddDefaultObservability`) — traces, metrics, and logs, all tagged with the
same resource so the three signals correlate by `service.name` in Grafana.
Endpoint/protocol/sampling are configuration, not code — see each service's
`appsettings.json` under `"OpenTelemetry"`; override the endpoint from a
container with `OpenTelemetry__Endpoint` (`localhost` doesn't resolve to the
collector inside Docker).

Each service still owns what's genuinely its own:

* Domain-specific tracing/metrics instrumentation (e.g. Auth adds Npgsql
  tracing+metrics; Redirect will add Redis/Scylla/Kafka instrumentation once
  it has a redirect path to instrument).
* Its own span/event/metric name constants (`Constants/TelemetryNames.cs`)
  and health checks (`AddHealthChecks()` + the shared
  `MapDefaultHealthChecks()` for the `/health/live` and `/health/ready`
  routes).

This is duplicated by convention across services rather than centralized
further, on purpose: the platform is polyglot (3 of 6 services are Python,
where none of this C# code applies), and the two .NET services' dependencies
already diverge enough (Postgres vs. Redis/Scylla/Redpanda) that forcing a
single shared instrumentation surface would fight the grain more than it
would help. Revisit this once there's a third .NET service.

Health-check endpoints are excluded from tracing (see
`ObservabilityDefaults.HealthPathPrefix`) so a liveness/readiness prober
doesn't flood Tempo with single-span traces — nothing polls them in local
dev today, but a Npgsql `SELECT 1` health check on `/health/ready` would
still show up as an orphaned root span once something does.

### Grafana correlation

The Loki and Tempo datasources are provisioned with cross-links
(`infra/grafana/provisioning/datasources/datasources.yaml`): a log line
carries `trace_id`/`span_id` as structured metadata (from the Serilog OTLP
sink's default `IncludedData`), which becomes a "View trace" link into
Tempo; a Tempo span links back to its logs and to a Prometheus request-rate
query, matched by `service.name`. Grafana's provisioning loader expands
`${VAR}`-style placeholders against environment variables before storing a
datasource — Grafana's own template placeholders in that same YAML
(`${__value.raw}`, `$__tags`) must be escaped as `$${__value.raw}` /
`$$__tags` or they get silently eaten. After editing this file, restart
Grafana (`docker compose restart grafana`) — provisioning is only read on
startup.

Python services (Shortening, Key Generation, Analytics) have no
instrumentation yet — none of them have any application code yet either.

## Credentials / versions

Dev-only values live in `.env` at the repo root and are loaded automatically
by `docker compose`. They are committed on purpose so a fresh clone works
with zero setup — never reuse these values outside local development.
