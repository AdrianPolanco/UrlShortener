# Analytics API
The Analytics API accesses ClickHouse for read operations.

## Base Path
`/analytics`

---
## Authentication

Analytics endpoints require:

```http
Authorization: Bearer <JWT>
```

Kong validates the JWT.

The Analytics API performs domain-level authorization.

---
## Endpoints
GET /analytics/links/{shortCode}/summary
Content-Type: application/json
Authorization: Bearer <JWT>
Returns aggregated analytics for a shortened URL.

Responses:

Success:

200 OK
```json
{
  "errors": [],
  "isSuccess": true,
  "data": {
    "shortCode": "abc123",
    "totalClicks": 15243
  }
}
```

GET /analytics/links/{shortCode}/clicks
Content-Type: application/json
Authorization: Bearer <JWT>

Returns click events associated with a shortened URL.

Success:
200 OK
```json
{
  "errors": [],
  "isSuccess": true,
  "data": {
    "shortCode": "abc123",
    "clicks": []
  }
}
```

Errors
401 Unauthorized

The request does not contain a valid authenticated identity.

```json
{
  "errors": [
    {
      "code": "UNAUTHORIZED",
      "description": "Authentication is required.",
      "value": null
    }
  ],
  "isSuccess": false,
  "data": null
}
```

403 Forbidden

The authenticated user is not authorized to access analytics for the requested short URL.

```json
{
  "errors": [
    {
      "code": "FORBIDDEN",
      "description": "You are not authorized to access analytics for this short URL.",
      "value": null
    }
  ],
  "isSuccess": false,
  "data": null
}
```

404 Not Found

The requested short URL does not exist.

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

## Data Source

The Analytics API reads analytical data from ClickHouse.

It does not consume Redpanda events directly.

Redpanda
    │
    ▼
Analytics Consumer
    │
    ▼
ClickHouse
    │
    ▼
Analytics API