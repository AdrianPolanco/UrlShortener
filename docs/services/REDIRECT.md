# Redirect Service

The endpoint resolves a short code and redirects the client to the associated URL.

No authentication is required (V1).

GET /{shortCode} -> Redis -> Kafka publish (click-event topic) -> Redirection
GET /{shortCode} -> Redis -> Cache miss -> ScyllaDB -> Kafka publish (click-event topic) -> Redirection

---

## Endpoints

GET /{shortCode}

Success:

302 Found
Location: https://example.com/long/path

Errors:

404 Not Found
```json
{
  "errors": [
    {
      "code": "SHORT_CODE_NOT_FOUND",
      "description": "The short code {shortCode} does not exist.",
      "value": "abc123"
    }
  ],
  "isSuccess": false,
  "data": null
}
```

503 Service Unavailable
```json
{
  "errors": [
    {
      "code": "URL_RESOLUTION_UNAVAILABLE",
      "description": "The URL could not be resolved because the storage service is unavailable.",
      "value": null
    }
  ],
  "isSuccess": false,
  "data": null
}
```

Click event schema:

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