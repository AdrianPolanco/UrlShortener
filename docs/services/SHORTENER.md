# Shortener Service
Creates a shortened URL taking a key generated from the key pool.

Shortener service -> Redis -> Key -> ScyllaDB
---

## Endpoints

POST /api/shorten
Authorization: Bearer <JWT>
Content-Type: application/json

Requests:

```json
{
  "url": "https://example.com/long/path"
}
```

Responses:

Success:

201 Created
```json
{
    "errors": [],
    "isSuccess": true,
    "data": {
        "shortCode": "abc123",
        "shortUrl": "https://example.com/abc123",
        "originalUrl": "https://example.com/long/path"
    }
}
```

Responses:

400 Bad Request
```json
{
  "errors": [
    {
      "code": "INVALID_URL",
      "description": "The supplied URL is invalid.",
      "value": "https://example.com/long/path"
    }
  ],
  "isSuccess": false,
  "data": null
}
```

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

503 Service Unavailable
```json
{
  "errors": [
    {
      "code": "KEY_POOL_UNAVAILABLE",
      "description": "No short keys are currently available.",
      "value": null
    }
  ],
  "isSuccess": false,
  "data": null
}
```