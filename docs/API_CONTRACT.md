# Unity License Security — API Contract

**Implementation:** ASP.NET Core Web API (.NET 10), EF Core, SQLite, JWT bearer authentication  
**Reference server commit:** `282ef5b` (`feature/server`)  
**Scope:** Local academic prototype; secure server variant.

## 1. Local development setup

Base URL: `https://localhost:7210` (verify the address printed by the server). JSON uses camelCase. Use HTTPS for authentication and protected requests. Do not disable certificate validation. The ASP.NET Core development certificate must be trusted by the client runtime; if Unity does not trust it, resolve certificate trust before proceeding.

Each developer can run a local server. `localhost` refers to the computer running the client, not another developer's computer. No signing key or SQLite database should be shared through Git. Demo credentials are for local experiments only.

From Windows CMD, after cloning the repository and installing .NET 10 SDK and Python only if needed for database inspection:

```cmd
cd unity-license-security
cd server\LicenseServer.Api
dotnet restore
dotnet tool install --global dotnet-ef --version 10.0.15
dotnet dev-certs https --trust
```

If `dotnet-ef` is already installed, check `dotnet ef --version` and use the compatible 10.0.15 tool version. The existing project already has a User Secrets ID. Run the following commands from the API project directory on a fresh local setup:

```cmd
dotnet user-secrets set "Seed:Player1Password" "LicenseDemo1@2026"
dotnet user-secrets set "Seed:Player2Password" "LicenseDemo2@2026"
powershell -NoProfile -Command "$key = New-Object byte[] 32; $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create(); $rng.GetBytes($key); $rng.Dispose(); dotnet user-secrets set 'Jwt:SigningKey' ([Convert]::ToBase64String($key))"
dotnet ef database update
dotnet run -- --SeedDemo=true
dotnet run --launch-profile https
```

Generate the signing key only for initial setup (regeneration invalidates previously issued tokens). Seeding is intended for Development and does not reset existing accounts or licenses. Use the test credentials only with the local demo database.

## 2. Endpoints

| Method | Path | Bearer token required | Purpose |
|---|---|---|---|
| GET | `/api/health` | No | Basic application liveness |
| POST | `/api/auth/login` | No | Authenticate and obtain JWT |
| GET | `/api/auth/me` | Yes | Read authenticated identity |
| GET | `/api/license/status` | Yes | Read current license status |
| POST | `/api/game/start` | Yes | Authorize and create a server-side game session |

### GET /api/health

Response: `200 OK`

```json
{"status":"healthy","service":"License Server"}
```

This is a liveness endpoint, not proof that all dependencies are healthy.

### POST /api/auth/login

Header: `Content-Type: application/json`

Request:

```json
{"username":"player1","password":"<local-demo-password>"}
```

Response: `200 OK`

```json
{"token":"<JWT>","tokenType":"Bearer","expiresIn":900}
```

Invalid credentials: `401 Unauthorized`, body `{"message":"Invalid credentials."}`. Invalid request model: `400 Bad Request`. Both licensed and unlicensed accounts can authenticate. The default token lifetime is 900 seconds; the development experiment may override it. Use the returned `expiresIn` rather than hard-coding it in the client.

### GET /api/auth/me

Header: `Authorization: Bearer <JWT>`

Response: `200 OK`

```json
{"userId":"1","username":"player1"}
```

`userId` is returned as a string. Missing, invalid or expired token: `401 Unauthorized`.

### GET /api/license/status

Header: `Authorization: Bearer <JWT>`

Response: `200 OK`

```json
{"hasActiveLicense":true}
```

An authenticated user without a current active license receives `200 OK` with `{"hasActiveLicense":false}`. Missing, invalid or expired token: `401 Unauthorized`. The status response is informational and is not a grant of access to the protected operation.

### POST /api/game/start

Header: `Authorization: Bearer <JWT>`

Request body: none. The server derives the user ID from the validated JWT and checks the license in its database, not from any client-provided user ID or license flag.

Response: `200 OK` (illustrative values)

```json
{
  "message":"Game session created.",
  "sessionId":"5d70bba8-89dd-47ce-9df5-cdd693cfa8c9",
  "requestId":"e98ddcf0-cd81-4531-bd61-98e1513f84aa",
  "createdAt":"2026-12-09T00:19:41.5178886Z"
}
```

The server writes a corresponding `GameSessions` row. Every successful request can create a new session; no idempotency mechanism is implemented. Prevent duplicate clicks and avoid automatic retries of this POST after ambiguous network failures.

Authenticated user without an active license: `403 Forbidden`

```json
{"message":"Active license required.","requestId":"<request-id>"}
```

Missing, invalid or expired token: `401 Unauthorized`; the response body may be empty. Do not assume every error response contains JSON.

## 3. Request tracking

The server includes `X-Request-Id` in tracked HTTP responses. For successful game-start requests and license denials, the header matches the JSON `requestId`. The successful request ID also matches the database row. Record this identifier for experiment evidence; do not record passwords or bearer tokens. A connection failure before the request reaches the server has no server-generated request identifier.

## 4. Unity client behavior

1. Authenticate and keep the returned token in memory.
2. Optionally retrieve the current license status for the UI.
3. When starting a server-authorized game session, send `POST /api/game/start` with the bearer token.
4. Treat the operation as successful only if the server returns HTTP 200 and a valid session identifier.
5. On HTTP 401, clear the invalid/expired authentication state and request login again. On HTTP 403, display a license-required message. On a network, TLS, timeout, unexpected response or other server error, display a suitable error and do not grant server-authorized access.
6. Do not embed the server signing key in Unity, log credentials, or treat a local license flag as authoritative.

For the research demonstration, keep the local menu behavior separate from proof of server session creation. The server cannot prevent all modifications of an entirely local game. The deliberately vulnerable server variant is excluded from this integration contract.

## 5. Integration acceptance tests

| Scenario | Expected client/server outcome | Expected new session rows |
|---|---|---:|
| `player1`, active license, valid JWT | HTTP 200; session ID displayed | 1 |
| `player2`, no license, valid JWT | HTTP 403; license-required message | 0 |
| Expired JWT | HTTP 401; reauthentication required | 0 |
| Server unavailable | Connection error; no session ID displayed | 0 |

Backend preliminary tests have exercised these behaviors; Unity end-to-end acceptance tests are still pending. Repeat tests under controlled starting conditions and record HTTP status, request ID (if available), and the database session count change.

## 6. Server-side security hardening (`feature/server-security`)

The hardened server adds defense-in-depth controls while staying backward-compatible with the existing Unity `ServerApi` client:

| Control | Endpoint / Scope | Behavior |
|---|---|---|
| **Rate limiting** | `POST /api/auth/login` (5 req/min per IP), `POST /api/game/start` (10 req/min per user) | Returns `429 Too Many Requests` + `Retry-After` + `{ message, requestId }` |
| **Account lockout** | `POST /api/auth/login` | 5 consecutive bad passwords lock the account for 5 minutes (`423 Locked` + `Retry-After`) |
| **Constant-time login** | `POST /api/auth/login` | Runs dummy PBKDF2 verification on unknown usernames to prevent timing enumeration |
| **JWT revocation (`jti`)** | `POST /api/auth/logout` (`[Authorize]`) + `OnTokenValidated` | Revokes the token's `jti` in `RevokedTokens` and closes its active sessions; subsequent use returns `401 Unauthorized` |
| **Single active session & expiry** | `POST /api/game/start`, `POST /api/game/end` | Closes prior active sessions for the same user on new start; sessions carry `ExpiresAt` (default 30 min) |
| **Optional `Idempotency-Key`** | `POST /api/game/start` | Replaying the same key returns the existing session (`idempotentReplay: true`) without creating duplicate rows |
| **Security headers & body limit** | All responses / Kestrel | `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Cache-Control: no-store`, `Content-Security-Policy: default-src 'none'`, `Server` header suppressed, 16 KB body cap |
| **Security audit trail** | SQLite `SecurityEvents` | Persists `LoginSuccess`, `LoginFailed`, `AccountLocked`, `RateLimitHit`, `LicenseDenied`, `SessionStarted`, `SessionEnded`, `TokenRevoked`, `TokenRejectedRevoked`, and `UnhandledException` with `RequestId` and IP |

Automated verification script: `python experiments/server/verify_security.py`.

## 7. Remaining scope boundaries

This local academic server does not yet include distributed rate limiting (Redis), client certificate pinning, platform store attestation (Steamworks / Play Integrity), or server-authoritative gameplay simulation. The secure server must be used for normal integration; do not merge or deploy any intentionally weakened experimental branch.
