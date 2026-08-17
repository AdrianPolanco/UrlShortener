# Key Generation Service Contract

## Responsibility

The Key Generation Service continuously maintains the pool of available short keys.

It is an independent background process.

It does not expose an HTTP API.

It does not consume messages from a queue.

It must operate independently from the Shortening and Redirect services.

### Key Pool

Redis stores available short codes in the key-pool data structure.

The pool must support:

Atomic key insertion
Atomic key consumption
Concurrent producers/consumers

The exact Redis commands and data structure are implementation details of the service.

### Pool Thresholds

The worker maintains three thresholds:

POOL_MIN
POOL_TARGET
POOL_MAX

The invariant is:

POOL_MIN <= POOL_TARGET <= POOL_MAX

When:

available_keys < POOL_MIN

the leader generates keys until:

available_keys >= POOL_TARGET

The worker must never intentionally exceed POOL_MAX.

### Leader Election

Multiple instances may run simultaneously.

Exactly one instance is allowed to modify the key pool.

etcd provides leader election using leases.

                 etcd
                   │
            Leader Election
              ┌────┴────┐
              ▼         ▼
           Leader     Standby
              │
              ▼
            Redis

The leader maintains an active etcd lease.

Only the instance holding the valid leadership lease may generate or insert keys.

Leadership Loss

If the worker:

loses its etcd lease,
cannot renew its lease,
cannot verify leadership,

it must immediately stop modifying Redis.

A standby instance may acquire leadership after the previous lease expires.

### Failure Isolation

The Key Generation Service does not depend on:

Auth Service
Shortening Service
Redirect Service
Analytics Consumer
Analytics API

The service only requires:

Redis
etcd

Previously generated keys remain available if the Key Generation Service stops.

### Shutdown

On graceful shutdown:

Stop generating new keys.
Stop modifying the key pool.
Release leadership when possible.
Terminate the process.

---

#### Redis Contract

The Key Generation Service produces keys into the Redis key pool.

The Shortening Service consumes keys from this pool.

```text
Key Generation Service
          │
          ▼
        Redis
          │
          ▼
 Shortening Service
```

