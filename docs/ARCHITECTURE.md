# System Architecture

## 1. Overview

This project is a distributed URL-shortening platform designed to practice:

- Backend engineering
- Distributed systems
- Event-driven architecture
- API gateways
- Authentication and authorization
- Background workers
- Leader election
- Caching
- High-throughput persistence
- Analytical workloads
- Observability
- Containerized infrastructure

The system is intentionally split into independently deployable services.

---

## 2. High-Level Topology

```text
                                      CLIENT
                                         │
                                         ▼
                              ┌─────────────────────┐
                              │        KONG         │
                              │ API Gateway + LB     │
                              └──────────┬──────────┘
                                         │
              ┌──────────────────────────┼──────────────────────────┐
              │                          │                          │
              ▼                          ▼                          ▼
       ┌─────────────┐            ┌─────────────┐            ┌─────────────┐
       │    AUTH     │            │ SHORTENING  │            │  REDIRECT   │
       │    .NET     │            │   FastAPI   │            │    .NET     │
       └──────┬──────┘            └──────┬──────┘            └──────┬──────┘
              │                          │                          │
              ▼                          │                    ┌─────┴─────┐
           User DB                       │                    │           │
                                         ▼                    ▼           ▼
                                    ┌─────────┐           Redis       ScyllaDB
                                    │  Redis  │
                                    │Key Pool │
                                    └────▲────┘
                                         │
                                         │
                              ┌──────────┴──────────┐
                              │  KEY GENERATION     │
                              │       Python        │
                              │      asyncio        │
                              └──────────┬──────────┘
                                         │
                                         ▼
                                      ┌──────┐
                                      │ etcd │
                                      │      │
                                      │Leader│
                                      │Elect.│
                                      └──────┘


       REDIRECT
          │
          │ ClickEvent
          ▼
     ┌──────────┐
     │ Redpanda │
     └────┬─────┘
          │
          ▼
     ┌──────────────┐
     │   Analytics  │
     │   Consumer   │
     │    Python    │
     │confluent-kafka│
     └──────┬───────┘
            │
            ▼
      ┌────────────┐
      │ ClickHouse │
      └──────┬─────┘
             │
             ▼
      ┌─────────────┐
      │ Analytics   │
      │ API FastAPI │
      └─────────────┘