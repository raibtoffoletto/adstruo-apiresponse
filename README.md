# Adstruo.ApiResponse [![All Tests](https://github.com/raibtoffoletto/adstruo-apiresponse/actions/workflows/run-tests.yml/badge.svg)](https://github.com/raibtoffoletto/adstruo-apiresponse/actions/workflows/run-tests.yml) [![Publish NuGet](https://github.com/raibtoffoletto/adstruo-apiresponse/actions/workflows/publish.yml/badge.svg)](https://github.com/raibtoffoletto/adstruo-apiresponse/actions/workflows/publish.yml)

> Adstruo _(from the latin: to add, to contribute)_ is a name I use for different support packages I create in different languages and contexts. It's from far a coherent project namespace =)

This `dotNet` package provides a consistent structured json response for **minimal APIs** (.NET 10). Successes, thrown exceptions, validation errors and the framework's own errors (unknown routes, auth challenges, malformed bodies) all use the same envelope. Each error has its HTTP code, a key and a description.

## Setup

```cs
builder.Services.AddApiResponse();
builder.Services.AddValidation(); // optional: .NET 10 minimal API validation
builder.Services.AddAuthentication().AddJwtBearer(); // any scheme
builder.Services.AddAuthorization();
...
app.UseApiResponse();             // first, so it covers everything after it
app.UseAuthentication();          // explicitly, after UseApiResponse()
app.UseAuthorization();
```

`UseApiResponse()` replaces v1's error middleware. It turns on ASP.NET Core's exception handler and status code pages, and both write the envelope:

- thrown exceptions → the exception's code, key and message;
- empty error responses (404 unknown route, 401 challenge, 405 wrong method, ...) → the key for that status code;
- `AddValidation()` errors → 422 `VALIDATION_FAILED` with `details`;
- malformed requests (bad JSON, bad query values) → 400 `FAILED_TO_PARSE_REQUEST`.

> Call `UseAuthentication()` and `UseAuthorization()` yourself. Otherwise `WebApplication` adds them **before** your middleware, and 401/403 are sent with an empty body.

## Api Result

Every response body has the same shape:

| Property  | When          | Content                                                       |
| --------- | ------------- | ------------------------------------------------------------- |
| `status`  | always        | `ok` or `error` (`ApiResultStatus`)                           |
| `code`    | always        | the HTTP status code                                          |
| `data`    | success       | the payload, written with the app's JSON options              |
| `error`   | error         | the error key, e.g. `NOT_FOUND` (`ApiExceptionError`)         |
| `message` | error         | a description of the error, for humans                        |
| `details` | validation    | the invalid fields: field → messages                          |

Properties without a value are left out. The only response without a body is `204 No Content`.

## Returning results

```cs
app.MapGet("/health", () => ApiResults.Ok());
```

```json
// 200 OK
{ "status": "ok", "code": 200 }
```

```cs
app.MapGet("/events/{id:guid}", async (Guid id, EventService events) =>
    ApiResults.Ok(await events.GetDetail(id) ?? throw new NotFoundException("Event not found")));
```

```json
// 200 OK
{
  "status": "ok",
  "code": 200,
  "data": { "id": "3f2b8c1e-0d4a-4e8b-9a6f-1c2d3e4f5a6b", "title": "Summer fair", "date": "2026-07-04" }
}

// 404 Not Found (no event with that id)
{ "status": "error", "code": 404, "error": "NOT_FOUND", "message": "Event not found" }
```

```cs
app.MapPost("/events", async (NewEvent body, EventService events) =>
{
    EventDetail created = await events.Create(body);

    return ApiResults.Created($"/events/{created.Id}", created);
});
```

```json
// 201 Created
// Location: /events/3f2b8c1e-0d4a-4e8b-9a6f-1c2d3e4f5a6b
{
  "status": "ok",
  "code": 201,
  "data": { "id": "3f2b8c1e-0d4a-4e8b-9a6f-1c2d3e4f5a6b", "title": "Winter fair", "date": "2026-07-04" }
}
```

```cs
app.MapDelete("/events/{id:guid}", async (Guid id, EventService events) =>
{
    await events.Delete(id);

    return ApiResults.NoContent();
});
```

```
204 No Content (no body)
```

| Helper                               | Status | Body                          |
| ------------------------------------ | ------ | ----------------------------- |
| `ApiResults.Ok()`                    | 200    | `status`, `code`              |
| `ApiResults.Ok(data)`                | 200    | `status`, `code`, `data`      |
| `ApiResults.Created(location, data)` | 201    | `status`, `code`, `data` + `Location` header |
| `ApiResults.NoContent()`             | 204    | none                          |

## Public and private routes

A route is public unless it asks for authorization. Private routes use ASP.NET Core's own `RequireAuthorization()`, which replaces v1's `session` argument. Their 401 and 403 responses come out in the envelope too.

```cs
// public: anyone can call it
app.MapGet("/events/{id:guid}", ...);

// private: needs a signed-in user
app.MapGet("/me", (ClaimsPrincipal user) => ApiResults.Ok(new { Name = user.Identity!.Name }))
    .RequireAuthorization();

// private: needs the "admin" role
app.MapDelete("/events/{id:guid}", ...)
    .RequireAuthorization(policy => policy.RequireRole("admin"));

// a whole group of private routes
RouteGroupBuilder admin = app.MapGroup("/admin").RequireAuthorization("admin-policy");
```

```json
// GET /me, signed in → 200 OK
{ "status": "ok", "code": 200, "data": { "name": "ana" } }

// GET /me, not signed in → 401 Unauthorized
{ "status": "error", "code": 401, "error": "UNAUTHENTICATED", "message": "User unauthenticated for this request" }

// DELETE /events/{id}, signed in without the "admin" role → 403 Forbidden
{ "status": "error", "code": 403, "error": "FORBIDDEN", "message": "Access forbidden to this resource" }
```

## Errors

Throw an exception and the handler writes it. There's no need to catch it or build an error result:

```cs
throw new ConflictException("This event is already published");
```

```json
// 409 Conflict
{ "status": "error", "code": 409, "error": "CONFLICT", "message": "This event is already published" }
```

Without a message, the exception's default description is used (see the table below).

| Key                        | Code | Exception                         | Default message                                        |
| -------------------------- | ---- | --------------------------------- | ------------------------------------------------------ |
| `ALL_FIELDS_REQUIRED`      | 400  | `AllFieldsRequiredException`      | The required fields for this method were not provided  |
| `BAD_REQUEST`              | 400  | `BadRequestException`             | Something is wrong, is it me? Or you?                  |
| `FAILED_TO_PARSE_REQUEST`  | 400  | `FailedToParseRequestException`   | Failed to properly parse this request's contents       |
| `INVALID_USER_CREDENTIALS` | 401  | `InvalidUserCredentialsException` | The provided user credentials are invalid              |
| `UNAUTHENTICATED`          | 401  | `UnauthenticatedException`        | User unauthenticated for this request                  |
| `FORBIDDEN`                | 403  | `ForbiddenException`              | Access forbidden to this resource                      |
| `UNAUTHORIZED`             | 403  | `UnauthorizedException`           | User unauthorized for this request                     |
| `NOT_FOUND`                | 404  | `NotFoundException`               | Couldn't find what you were looking for                |
| `METHOD_NOT_ALLOWED`       | 405  | (framework only)                  | This method is not allowed for the requested resource  |
| `CONFLICT`                 | 409  | `ConflictException`               | The request conflicts with the current state of the resource |
| `PAYLOAD_TOO_LARGE`        | 413  | `PayloadTooLargeException`        | The request payload is too large                       |
| `UNSUPPORTED_MEDIA_TYPE`   | 415  | `UnsupportedMediaTypeException`   | This media type is not supported                       |
| `VALIDATION_FAILED`        | 422  | `ValidationFailedException`       | One or more fields are invalid                         |
| `TOO_MANY_REQUESTS`        | 429  | `TooManyRequestsException`        | Too many requests, try again later                     |
| `UNKNOWN`                  | 500  | `UnknownException`                | An unknown error occurred                              |
| `NETWORK_ERROR`            | 503  | `NetworkErrorException`           | Network service unreachable                            |

The keys are constants in `ApiExceptionError`, useful for translating messages in the front-end.

### App-defined keys

Apps can define their own keys without a class per key:

```cs
throw new ApiException(401, "INVALID_TOKEN", "The token has expired");
```

```json
// 401 Unauthorized
{ "status": "error", "code": 401, "error": "INVALID_TOKEN", "message": "The token has expired" }
```

### Unknown exceptions

Any exception that isn't an `ApiException` becomes a 500. Its message is **never** sent to the client, because it can contain SQL, paths or secrets. It is logged at `Error` level with the full exception instead.

```cs
throw new InvalidOperationException("db password=123");
```

```json
// 500 Internal Server Error
{ "status": "error", "code": 500, "error": "UNKNOWN", "message": "An unknown error occurred" }
```

### Validation

With `AddValidation()`, the data annotations on request types are checked before the endpoint runs:

```cs
public record NewEvent([property: Required] string Title, [property: Range(1, 500)] int Capacity);

app.MapPost("/events", (NewEvent body) => ...);
```

```json
// POST /events  { "title": "", "capacity": 0 }  → 422 Unprocessable Entity
{
  "status": "error",
  "code": 422,
  "error": "VALIDATION_FAILED",
  "message": "One or more fields are invalid",
  "details": {
    "title": ["The Title field is required."],
    "capacity": ["The field Capacity must be between 1 and 500."]
  }
}
```

The keys in `details` use the app's JSON naming policy (camelCase by default), so they match the names the client sent, including nested ones such as `items[1].price`. The messages come from the data annotations as written.

> Request types must be **`public`**: `AddValidation()` silently skips internal types. Also call it in the app project: its source generator only finds types in the project that calls it.

Errors found in code use the same shape. The keys you pass are written as given, so use the JSON names:

```cs
throw new ValidationFailedException("capacity", "The venue only fits 300 people.");
```

### Errors sent by the framework

These need no code. They come from ASP.NET Core and are written in the envelope:

```json
// GET /nowhere (unknown route) → 404 Not Found
{ "status": "error", "code": 404, "error": "NOT_FOUND", "message": "Couldn't find what you were looking for" }

// PATCH /health (route exists, method doesn't) → 405 Method Not Allowed
{ "status": "error", "code": 405, "error": "METHOD_NOT_ALLOWED", "message": "This method is not allowed for the requested resource" }

// POST /events  { "title":   (malformed JSON) → 400 Bad Request
// GET /events?page=two      (value of the wrong type) → 400 Bad Request
{ "status": "error", "code": 400, "error": "FAILED_TO_PARSE_REQUEST", "message": "Failed to properly parse this request's contents" }
```

For the rate limiter, set `RejectionStatusCode = 429` to get `TOO_MANY_REQUESTS`. Its default of 503 becomes `NETWORK_ERROR`.

## Pagination

`ApiPage<T>` is a page of items plus the numbers a client needs to build a pager. Return it as `data`:

```cs
public record ApiPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalItems)
{
    public int TotalPages { get; } // computed: TotalItems / PageSize, rounded up
}
```

```cs
app.MapGet("/events", async (int page, int pageSize, AppDb db) =>
{
    IQueryable<Event> query = db.Events.OrderBy(e => e.Date);

    List<EventSummary> items = await query
        .Skip((page - 1) * pageSize)
        .Take(pageSize)
        .Select(e => new EventSummary(e.Id, e.Title))
        .ToListAsync();

    return ApiResults.Ok(new ApiPage<EventSummary>(items, page, pageSize, await query.CountAsync()));
});
```

```json
// GET /events?page=2&pageSize=3 (45 events in total) → 200 OK
{
  "status": "ok",
  "code": 200,
  "data": {
    "items": [
      { "id": 4, "title": "Event 4" },
      { "id": 5, "title": "Event 5" },
      { "id": 6, "title": "Event 6" }
    ],
    "page": 2,
    "pageSize": 3,
    "totalItems": 45,
    "totalPages": 15
  }
}
```

The page numbering (1-based above) and the query are up to the app. `ApiPage<T>` only carries the result. `TotalPages` is 0 when `PageSize` is 0.

## OpenAPI

Endpoints returning `ApiResult<T>` document their real response schema in `/openapi/v1.json`, and `ApiResults.Created` documents a 201. Document the error responses with:

```cs
app.MapPut("/events/{id:guid}", ...).ProducesApiErrors(400, 404, 409, 422);
```

| Response              | Schema           | Properties                                       |
| --------------------- | ---------------- | ------------------------------------------------ |
| `ApiResult<T>`        | `EnvelopeOf{T}`  | `status`, `code`, `data`                         |
| `ApiResult`           | `StatusEnvelope` | `status`, `code`                                 |
| `ProducesApiErrors()` | `ErrorEnvelope`  | `status`, `code`, `error`, `message`, `details?` |

`data` is documented as always present, but `ApiResults.Ok<T>(null)` omits it. When there is nothing to return, throw `NotFoundException` or return `ApiResults.Ok()`.

## Migrating from v1

- .NET 7 + MVC controllers → .NET 10 minimal APIs. Newtonsoft.Json → System.Text.Json.
- `new ApiResponse<T>(() => ..., _logger)` → `ApiResults.Ok(await ...)`. `new ApiResponse(_logger)` → `ApiResults.Ok()`.
- Private routes: the `session` argument → `RequireAuthorization()` (see [Public and private routes](#public-and-private-routes)). The `ILogger` argument goes away (errors are logged by the handler).
- `UseApiExceptionMiddleware()` → `UseApiResponse()`. `AddControllersWithInvalidModel()` → `AddApiResponse()` + `AddValidation()`.
- Unknown exceptions: 400 with `ex.Message` → 500 `UNKNOWN` with the generic description.
- `ApiException` is no longer abstract and has `Details`. `ApiResultStatus` members are `const`.
- Status codes: `UNAUTHORIZED` 401 → 403, `ALL_FIELDS_REQUIRED` 406 → 400, `FAILED_TO_PARSE_REQUEST` 422 → 400, `INVALID_USER_CREDENTIALS` 400 → 401.
- New keys: `CONFLICT`, `METHOD_NOT_ALLOWED`, `PAYLOAD_TOO_LARGE`, `TOO_MANY_REQUESTS`, `UNSUPPORTED_MEDIA_TYPE`, `VALIDATION_FAILED`.
