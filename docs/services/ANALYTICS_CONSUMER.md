# Analytics Consumer

## Responsibility

The Analytics Consumer is a long-running background process that consumes `ClickEvent` messages from Redpanda and persists them into ClickHouse.

It does not expose an HTTP API.

---
## Redpanda 

### Topic
click-events

### Producer
Redirect Service

### Consumer group
analytics-consumers

---
## Events ingesting

### Contract event

```json
{
  "eventType": "ClickEvent",
  "eventVersion": 1,
  "eventId": "018f1b4a-7c0a-7abc-8f31-123456789abc",
  "timestamp": "2026-08-17T20:00:00Z",
  "shortCode": "abc123",
  "urlId": "018f1b4a-7c0a-7abc-8f31-123456789abc",
  "userAgent": "Mozilla/5.0", // OPTIONAL
  "referrer": "https://google.com", // OPTIONAL
  "ipAddress": "192.168.1.1", // OPTIONAL
  "country": "DO" // OPTIONAL
}
```

### Processing Semantics

The consumer operates with at-least-once delivery.

Processing order:

Consume event
     │
     ▼
Deserialize
     │
     ▼
Validate
     │
     ▼
Persist to ClickHouse
     │
     ▼
Commit offset

The offset must not be committed before successful persistence.

### Duplicate Events

The same event may be delivered more than once.

eventId is the idempotency identifier.

The ClickHouse ingestion strategy must prevent duplicate logical events from corrupting analytics.