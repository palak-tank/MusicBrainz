# MusicBrainz Challenge

A web API that searches the [MusicBrainz](https://musicbrainz.org/) open music encyclopedia by artist or band name, with a small React front end.

- When several artists match the name, the API returns the possible matches.
- When exactly one artist matches, it returns that artist's releases. *(Pending: see [Open questions](#open-questions).)*

> **Status:** the solution structure, MusicBrainz client, artist search endpoint, error handling, tests, Docker and CI are in place. The single-match → releases behaviour will be added once the clarifying questions are answered.

## Tech stack

| Area | Choice |
| --- | --- |
| API | ASP.NET Core 10 (minimal APIs), .NET 10 LTS |
| HTTP resilience | `Microsoft.Extensions.Http.Resilience` (timeouts, retries with backoff, circuit breaker) |
| Rate limiting | Outbound: token bucket shared across the app. Inbound: per-client fixed window (ASP.NET Core rate limiting middleware) |
| Front end | React 19, TypeScript, Vite |
| Tests | xUnit, `WebApplicationFactory` integration tests, Vitest |
| Delivery | Docker, Docker Compose, GitHub Actions, CodeQL, Trivy |

## Project structure

```
MusicBrainz.slnx
├── src/
│   ├── MusicBrainz.Api/             HTTP endpoints, validation, error handling, health checks
│   ├── MusicBrainz.Core/            Domain models and the IMusicBrainzClient abstraction
│   └── MusicBrainz.Infrastructure/  MusicBrainz HTTP client, rate limiting, resilience
├── tests/
│   ├── MusicBrainz.UnitTests/               Client mapping, query escaping, rate limiting
│   └── MusicBrainz.Api.IntegrationTests/    Full HTTP pipeline with a fake MusicBrainz client
└── client/                          React front end
```

Dependencies point inwards: `Api → Infrastructure → Core`. Core has no dependency on ASP.NET Core or HTTP, so the matching rules can be unit tested without either.

## Running locally

**Prerequisites:** .NET 10 SDK, Node.js 22 or later.

### From the command line

```bash
dotnet test                                     # build and run all .NET tests
dotnet run --project src/MusicBrainz.Api        # API on http://localhost:5080

cd client
npm install
npm test                                        # front-end tests
npm run dev                                     # client on http://localhost:5173
```

`src/MusicBrainz.Api/MusicBrainz.Api.http` has ready-made requests you can send from VS Code's REST Client extension or Visual Studio.

### With Docker

```bash
docker compose up --build                       # client on http://localhost:3000, API on http://localhost:5080 (localhost only)
```

## API

| Method | Path | Description |
| --- | --- | --- |
| `GET` | `/api/v1/artists/search?name={name}&limit={1-100}&offset={0+}` | Search artists by name, one page at a time. `limit` (page size) defaults to 25 and `offset` (results to skip) to 0. The response includes `total`, `offset` and `limit` for paging. |
| `GET` | `/api/v1/artists/suggestions?name={text}` | Up to 5 artists whose names start with the text, for search-as-you-type. Needs at least 3 characters. |
| `GET` | `/health/live` | Liveness probe |
| `GET` | `/health/ready` | Readiness probe |
| `GET` | `/openapi/v1.json` | OpenAPI document (Development only) |

Errors use [RFC 9457 Problem Details](https://www.rfc-editor.org/rfc/rfc9457):

- `400` for invalid input (missing name, name over 200 characters, limit outside 1–100, negative offset, suggestion text under 3 characters)
- `429` with a `Retry-After` header when a client exceeds its rate limit
- `503` with a `Retry-After` header when MusicBrainz is unavailable or its rate limit can't be met
- `504` when a request takes longer than 30 seconds

## Configuration

Settings live in `appsettings.json` and can be overridden with environment variables (e.g. `MusicBrainz__UserAgent`).

| Setting | Default | Notes |
| --- | --- | --- |
| `MusicBrainz:BaseAddress` | `https://musicbrainz.org/ws/2/` | Point at a mirror if self-hosting |
| `MusicBrainz:UserAgent` | placeholder | **Set this.** MusicBrainz requires an app name, version and contact |
| `MusicBrainz:RequestsPerSecond` | `1` | MusicBrainz allows an average of 1 request per second per IP |
| `MusicBrainz:MaxQueuedRequests` | `5` | Requests waiting for a slot before new ones are rejected |
| `Cors:AllowedOrigins` | `[]` (Development: `http://localhost:5173`) | |
| `RateLimiting:PermitLimit` | `30` | Requests allowed per client IP in each window |
| `RateLimiting:SuggestionPermitLimit` | `60` | Suggestion requests allowed per client IP in each window, counted separately from searches |
| `RateLimiting:WindowSeconds` | `60` | |
| `ForwardedHeaders:KnownProxyNetworks` | `[]` | CIDR ranges of trusted proxies, e.g. `10.0.0.0/8`. `X-Forwarded-For` is ignored from anywhere else |
| `AllowedHosts` | `*` | Set to the real host names in production |

Settings are validated at startup, so a missing User-Agent stops the app from starting rather than failing on the first request.

## Design decisions

- **Respecting the MusicBrainz rate limit.** All outgoing calls share one token-bucket limiter. The resilience handler sits outside it, so retries are rate limited too. When the queue is full, the API fails fast instead of piling up requests.
- **Resilience.** The standard resilience pipeline adds a total timeout, per-attempt timeouts, retries with exponential backoff and jitter, and a circuit breaker. A MusicBrainz outage becomes a clear `503` rather than a `500`.
- **Separate API contracts.** Response records in the API project are separate from the Core models, so the public contract stays stable when internals change.
- **Safe search queries.** The name is sent as an escaped Lucene phrase query, so input such as `AC/DC` or names with quotes can't change the query.
- **Search suggestions that can't crowd out searches.** Typing sends many more requests than searching, so:
  - The client asks only after 3 characters and a 400 ms pause in typing, cancels stale requests and remembers recent answers.
  - The API caches suggestions for 10 minutes (`HybridCache`), ignoring case and spacing. Concurrent requests for the same text share one MusicBrainz call.
  - Suggestions have their own per-client limit, so typing never uses up a client's search allowance.
  - Suggestions are low priority on the shared MusicBrainz limiter. They run only if a slot is free right now and no search is waiting; otherwise they get a fast `503`, which the UI ignores.
  - The text is split into words the way MusicBrainz indexes names, and the last word becomes a prefix (`red hot chil` → `artist:(red AND hot AND chil*)`), so no Lucene syntax from the user reaches the query.
- **No external call in the readiness check.** Probing MusicBrainz from health checks would use up the shared rate limit.
- **Tests never call MusicBrainz.** Unit tests use a stub HTTP handler; integration tests replace the client with an in-memory fake.

## Security

### Built in

**Input and outbound calls**
- All input is validated; invalid requests are rejected with `400` before MusicBrainz is called.
- The artist name is sent as an escaped Lucene phrase and URL-encoded, so it can't change the search query.
- The MusicBrainz address comes only from configuration, so callers can't make the API call other hosts (no server-side request forgery).
- Calls to MusicBrainz use HTTPS, identify the app with a User-Agent, and are protected by a shared rate limiter, timeouts and a circuit breaker.

**Protecting the API**
- **Per-client rate limiting.** Each client IP gets 30 requests a minute by default. Without it, one caller could use up the shared 1 request/second MusicBrainz budget and lock everyone else out. Health checks are not limited.
- **Trusted proxies only.** The real client IP is read from `X-Forwarded-For` only when the request comes from a configured proxy network, so clients can't fake their IP to get around the rate limit.
- **Request timeout.** Every request is capped at 30 seconds.
- **Errors** are Problem Details with generic messages; no stack traces or internal details are returned.
- **CORS** allows only configured origins, for `GET` only, and none outside Development by default.

**Browser protection**
- API responses send `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Referrer-Policy: no-referrer` and a deny-all `Content-Security-Policy`.
- nginx serves the front end with a strict `Content-Security-Policy` (own scripts, styles and API only), plus `nosniff`, frame protection, `Referrer-Policy` and `Permissions-Policy`.
- React escapes all rendered text; the front end uses no `dangerouslySetInnerHTML`.

**Supply chain and delivery**
- NuGet packages, including transitive ones, are audited on every restore; with warnings as errors, a known vulnerability fails the build.
- CI also runs `npm audit`, scans both Docker images with Trivy, and runs CodeQL analysis for C# and TypeScript. Dependabot keeps NuGet, npm and GitHub Actions dependencies up to date.
- Both containers run as non-root users. CI jobs have read-only repository permissions.
- No secrets in the repository: settings come from configuration and environment variables, and the API is set up for user secrets.

### Left to the deployment

These depend on where and how the service runs, so they are documented rather than built:

- **Authentication.** Not added, because the API serves public, read-only data. If needed: API keys for service-to-service calls, or JWT bearer tokens from Microsoft Entra ID with `AddAuthentication().AddJwtBearer()` and `RequireAuthorization()` on the endpoint group.
- **HTTPS and HSTS.** The API listens on HTTP and expects TLS to end at a load balancer or ingress (e.g. Azure Application Gateway or Azure Container Apps ingress). Add `UseHsts()` there, and set `ForwardedHeaders:KnownProxyNetworks` so the scheme and client IP are read correctly.
- **`AllowedHosts`.** Set to the real host names instead of `*`.
- **Distributed rate limiting.** The per-client and MusicBrainz limits are held in memory, so they apply per instance. With several instances, use a shared store (e.g. Azure Cache for Redis) or put rate limiting in the gateway (e.g. Azure API Management).
- **Edge protection.** A web application firewall and DDoS protection in front of the service (e.g. Azure Front Door with Azure Web Application Firewall).

## Assumptions

- .NET and React are acceptable choices (no stack was specified).
- Searching names and aliases as a phrase is the right default; ranking follows the MusicBrainz relevance score.

## Open questions

Sent to Coles; the answer decides how "single match" works:

1. **What counts as a single match?** Several artists can share the exact same name (there is more than one band called Nirvana), and MusicBrainz search is fuzzy. Options: one exact name match ignoring case, one result above a score threshold, or literally one search result.

Planned default if there's no answer: return releases only when exactly one artist's name or alias matches exactly (ignoring case), and return release groups (albums, EPs, singles) rather than every edition and pressing, with full releases available as an option.

## Next steps

- [ ] Implement the single match → releases behaviour, with paging
- [ ] Cache MusicBrainz responses (in-memory by default, Redis behind the same interface)
- [ ] OpenTelemetry traces and metrics, including rate-limit rejections
- [ ] Contract tests against recorded MusicBrainz responses
