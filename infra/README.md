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

## Credentials / versions

Dev-only values live in `.env` at the repo root and are loaded automatically
by `docker compose`. They are committed on purpose so a fresh clone works
with zero setup — never reuse these values outside local development.
