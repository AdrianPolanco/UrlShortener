# Auth Service
Auth Service owns:

User identity
Credentials
Authentication
JWT issuance
Refresh-token lifecycle

Kong is responsible for JWT validation.

Backend services remain responsible for their own domain authorization.
---

## API Versioning

Endpoints are versioned by URL segment: `/api/v{version}/auth/...`. The
current version is `v1`. A request can alternatively pin a version via the
`X-Api-Version` header; the URL segment takes precedence when both are
present. Responses include an `api-supported-versions` header listing the
versions available on that route.

## Endpoints

POST /api/v1/auth/register
Content-Type: application/json
Request:

Request:

```json
{
  "name": "user",
  "email": "user@example.com",
  "password": "..."
}
```
Responses: 

Success:  201 Created

```json
{
  "errors": [],
  "isSuccess": true,
  "data": "user@example.com"
}
```

Errors:

400 Bad Request — one entry per violated password rule (minimum/maximum length,
lowercase, uppercase, numeric, special character), plus `EMAIL_REQUIRED` /
`INVALID_EMAIL` / `NAME_REQUIRED` / `PASSWORD_REQUIRED` for missing fields.
```json
{
  "errors": [
    {
        "code": "PASSWORD_MINIMUM_LENGTH_NOT_MET",
        "description": "The password must have at least 8 characters."
    }
  ],
  "isSuccess": false,
  "data": null
}
```

409 Conflict
```json
{
  "errors": [
    {
        "code": "USER_ALREADY_EXISTING",
        "description": "Email already exists.",
        "value": "user@example.com"
    }
  ],
  "isSuccess": false,
  "data": null
}
```

POST /api/v1/auth/login
Content-Type: application/json

Requests: 

```json
{
  "email": "user@example.com",
  "password": "..."
}
```

Responses:

Success:

200 OK
```json
{
  "errors": [],
  "isSuccess": true,
  "data": {
    "accessToken": "...",
    "refreshToken": {
      "token": "...",
      "expiresIn": 2592000,
      "createdAt": "..."
    },
    "tokenType": "Bearer",
    "expiresIn": 1800
  }
}
```

`expiresIn` at the top level is the access token's lifetime in seconds
(`Jwt:AccessTokenLifetimeMinutes` × 60 — 1800 for the current 30-minute default).
`refreshToken.expiresIn` is the refresh token's lifetime in seconds
(`Jwt:RefreshTokenLifetimeDays` × 86400).

Errors:

400 Bad Request
```json
{
  "errors": [
    {
        "code": "INVALID_EMAIL",
        "description": "The email provided is not a valid email address."
    }
  ],
  "isSuccess": false,
  "data": null
}
```

401 Unauthorized — no response body. Returned for both an unknown email and a
correct-email-wrong-password attempt, so the response never discloses which
emails exist. `INVALID_CREDENTIALS` is the internal error code recorded in
traces/metrics for this outcome but is not part of the wire response.

POST /api/v1/auth/refresh

**Not yet implemented.** `RefreshToken.IsRevoked` and the access token's `jti`
claim exist as groundwork for it, but no route exists yet. When it lands, its
response `refreshToken` must use the same `{token, expiresIn, createdAt}` shape
as `/login`'s, not a bare string — the two are documented together for that
reason.