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
  "data": {
    "email": "..."
  }
}
```

Errors:

404 Bad Request
```json
{
  "errors": [
    {
        "code": "INSECURE_PASSWORD",
        "description": "The password must have at least an uppercase and lowercase character, numbers, special characters and 8 character length."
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
        "code": "USERNAME_ALREADY_EXISTS",
        "description": "The username {user} already exists.",
        "value": "user"
    },
    {
        "code": "USER_EMAIL_ALREADY_EXISTS",
        "description": "The email {user} already exists.",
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
      "expiresIn": "...",
      "createdAt" "..."
    },
    "tokenType": "Bearer",
    "expiresIn": 3600
  }
}
```

Errors:

401 Unauthorized
```json
{
  "errors": [
    {
        "code": "INVALID_CREDENTIALS",
        "description": "Your credentials are invalid.",
        "value": "user"
    }
  ],
  "isSuccess": false,
  "data": null
}
```

POST /api/v1/auth/refresh
Content-Type: application/json

Requests:

```json
{
    "refreshToken": "..."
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
    "refreshToken": "...",
    "tokenType": "Bearer",
    "expiresIn": 3600
  }
}
```

Errors:

401 Unauthorized
```json
{
  "errors": [
    {
        "code": "INVALID_CREDENTIALS",
        "description": "The refresh token is invalid.",
        "value": "user"
    }
  ],
  "isSuccess": false,
  "data": null
}
```