# Adstruo.ApiResponse — v2 update plan

[`Adstruo.ApiResponse`](https://github.com/raibtoffoletto/adstruo-apiresponse) v1 targets .NET 7, is
built on MVC (`IActionResult`) and serializes with Newtonsoft. Current apps run on .NET 10 with
**minimal APIs** and **System.Text.Json**. This plan brings the package in line.

v2.0.0 is a **breaking** release: the JSON shape stays, the C# API changes.

> **Status (2026-12-16): implemented.** Where the build differs from the first draft, the section says
> so in a _Decision_ note; §12 lists them all.

---

## 1. Target and dependencies

- `TargetFramework` → `net10.0`; `global.json` → SDK 10; GitHub workflows (tests, publish) → .NET 10.
- Keep `<FrameworkReference Include="Microsoft.AspNetCore.App" />`.
- **Remove `Newtonsoft.Json`.**
- **Remove MVC support:** `ApiResponse : IActionResult`, `ApiInvalidModel`,
  `AddControllersWithInvalidModel`. Minimal APIs only.
- _Decision:_ **LTS releases only**: `net10.0`, `global.json` SDK `10.0.100` with `latestFeature`.
- _Decision:_ CSharpier 0.25 → 1.x (0.25 can't parse primary constructors / collection expressions);
  husky task is now `csharpier format`. Workflow actions → v4 (`upload-artifact@v3` no longer runs).
- _Decision:_ Moq dropped from the tests.

## 2. Result shape

Same JSON as v1, plus `details`:

```json
{ "status": "ok", "code": 200, "data": { } }

{
  "status": "error",
  "code": 422,
  "error": "VALIDATION_FAILED",
  "message": "One or more fields are invalid",
  "details": { "price": ["Must be greater than 0."] }
}
```

| Property | Type | Notes |
| --- | --- | --- |
| `status` | `string` | `ok` / `error`. |
| `code` | `int` | Same as the HTTP status code. |
| `data` | `T?` | Only on `ApiResult<T>`. |
| `error` | `string?` | Error key, UPPER_SNAKE. |
| `message` | `string?` | Human-readable description. |
| `details` | `IDictionary<string, string[]>?` | **New.** Validation errors: field → messages. |

- `ApiResultStatus` becomes `const string` (today it's `static readonly`, so it can't be used in `switch`
  or attributes).

## 3. Serialization: System.Text.Json

- Don't create private serializer settings. Write with the app's options
  (`IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions>`, set through `ConfigureHttpJsonOptions`), so
  naming, enum converters and `DateOnly` handling match the rest of the API.
- ~~`AddApiResponse()` sets the defaults the envelope needs, which the app can still change: camelCase,
  `DefaultIgnoreCondition = WhenWritingNull`.~~
- _Decision:_ `AddApiResponse()` doesn't touch `JsonOptions`. A global `WhenWritingNull` would also drop
  null properties inside every `data` DTO, which changes the OpenAPI schema that clients generate
  code from. Instead the envelope fixes its own shape with attributes: `[JsonPropertyName]`, and
  `[JsonIgnore(WhenWritingNull)]` on `data`/`error`/`message`/`details` (`data` also has
  `[JsonPropertyOrder(1)]` so it comes after `status`/`code`).
  The contents of `data` follow the app's options.

## 4. Minimal API results

- `ApiResult` and `ApiResult<T>` implement **`IResult`** (`ExecuteAsync(HttpContext)` sets the status
  code and writes the JSON).
- They also implement **`IEndpointMetadataProvider`**, so OpenAPI documents the real response schema
  (`ApiResult<EventDetail>`, not `object`). Clients generate code from `/openapi/v1.json`,
  so this matters.
- Static helpers:

  ```cs
  public static class ApiResults
  {
      public static ApiResult<T> Ok<T>(T data);
      public static ApiResult<T> Created<T>(string location, T data); // 201 + Location header
      public static ApiResult Ok();                                  // 200, no data
      public static NoContent NoContent();                           // 204, no body (TypedResults)
  }
  ```

- _Decision:_ `Created` returns `ApiCreatedResult<T> : ApiResult<T>` (it carries `Location`), so its
  metadata documents **201** instead of 200.
- _Decision (2.0.1):_ the metadata uses plain internal types with the same JSON shape (`Envelope<T>`,
  `StatusEnvelope`, `ErrorEnvelope`), not `ApiResult` itself. ApiExplorer ignores metadata whose type is
  both an `IResult` and an `IEndpointMetadataProvider`, so in 2.0.0 no schema reached the document.
- _Decision (simplicity review):_ no public error factory (errors are thrown, as in v1), and no
  `IStatusCodeHttpResult` / `IValueHttpResult<T>` (`Code` / `Data` are already public). The handler and
  the problem details writer are internal.

- Endpoints return results and throw `ApiException`s for errors:

  ```cs
  app.MapGet("/events/{id:guid}", async (Guid id, EventService events) =>
      ApiResults.Ok(await events.GetDetail(id) ?? throw new NotFoundException()));
  ```

## 5. Remove auth from the response

- Drop the `session` / `isPublic` parameters and the check that throws `UnauthenticatedException`.
  Authorization belongs to ASP.NET Core (`RequireAuthorization`, policies).
- Drop the `Func<T>` / `Func<Task<T>>` / `Action` constructor wrappers: endpoints just `await` their work
  and return a result.
- The `ILogger` constructor parameter goes too. Logging is done in one place, the exception handler (§7).

## 6. Errors

### Fix existing codes

| Key | v1 | v2 | Why |
| --- | --- | --- | --- |
| `UNAUTHORIZED` | 401 | **403** | 401 means "not signed in" (`UNAUTHENTICATED`). "Signed in but not allowed" is 403. Or remove it and keep `FORBIDDEN` only. |
| `ALL_FIELDS_REQUIRED` | 406 | **400** | 406 is content negotiation (`Accept`). Or remove it in favour of `VALIDATION_FAILED`. |
| `FAILED_TO_PARSE_REQUEST` | 422 | **400** | Malformed body (bad JSON, wrong types). 422 goes to validation. |
| `INVALID_USER_CREDENTIALS` | 400 | 401 | Optional. Apps without passwords won't use it. |

_Decision:_ applied the v2 column as written, all four keys kept (no removals).

### Fix unknown exceptions

v1 `SetError(Exception)` returns **400** and puts `ex.Message` in the response:

- return **500** `UNKNOWN` with the generic description. Never send the exception message to the client
  (it can contain SQL, paths, secrets);
- log it at **Error** level with the exception (`LogError(ex, ...)`), not `LogDebug`.

`ApiException`s keep their own message (written for the client) and are logged at Debug/Information.
_Decision:_ Debug.

### New keys

| Key | Code | Use |
| --- | --- | --- |
| `CONFLICT` | 409 | Invalid state transition (editing an archived event, publishing twice, ...). |
| `PAYLOAD_TOO_LARGE` | 413 | Upload over the limit. |
| `UNSUPPORTED_MEDIA_TYPE` | 415 | Upload of a file type that isn't accepted. |
| `VALIDATION_FAILED` | 422 | Validation errors, with `details`. |
| `TOO_MANY_REQUESTS` | 429 | Rate limiter rejections. |

### App-defined keys

Apps need their own keys (e.g. `INVALID_TOKEN`, `EMAIL_NOT_VERIFIED`, `EMAIL_PENDING`, ...). Today
`ApiException` is abstract with abstract `Code` and `Error`, so each key needs a class. Add a public
constructor:

```cs
public class ApiException(int code, string error, string? message = null,
                          IDictionary<string, string[]>? details = null) : Exception(message)
{
    public int Code { get; } = code;
    public string Error { get; } = error;
    public IDictionary<string, string[]>? Details { get; } = details;
}
```

The built-in exceptions (`NotFoundException`, ...) become thin subclasses of it. `ValidationException`
carries `details`.

- _Decision:_ named **`ValidationFailedException`**, not `ValidationException`: that one clashes with
  `System.ComponentModel.DataAnnotations.ValidationException`, and DataAnnotations is the namespace the
  .NET 10 validation attributes live in. The name also follows the key (`VALIDATION_FAILED`). It has a
  `(field, params messages)` shortcut.
- _Decision:_ with no message, `ApiException` uses the description of its status code
  (`new ApiException(401, "INVALID_TOKEN")` → "User unauthenticated for this request"), never .NET's
  "Exception of type ... was thrown".

## 7. One handler for every error

Every error response, whether thrown by our code or written by the framework, must use the envelope.

1. **`ApiExceptionHandler : IExceptionHandler`**, registered with `AddExceptionHandler<>()`, used with
   `UseExceptionHandler()`. It replaces `ApiExceptionMiddleware`.
   - `ApiException` → its code, key, message, details.
   - `BadHttpRequestException` → 400 `FAILED_TO_PARSE_REQUEST` (or 413 when its status code is 413).
   - anything else → 500 `UNKNOWN` (§6).
2. **`IProblemDetailsWriter`** that writes the envelope instead of `application/problem+json`. The
   framework sends its own errors through `IProblemDetailsService`, so this one writer covers:
   - the built-in .NET 10 minimal API validation (`AddValidation()`): `HttpValidationProblemDetails` →
     422 `VALIDATION_FAILED` with `details` taken from its `Errors`;
   - `UseStatusCodePages()`: empty 401/403/404/405/415 responses get a body (auth challenges, unknown
     routes, wrong methods);
   - the exception handler itself, if it falls back to problem details.
   Map the status code to the matching key (`401 → UNAUTHENTICATED`, `403 → FORBIDDEN`,
   `404 → NOT_FOUND`, `405 → METHOD_NOT_ALLOWED` (new), ...).
   - _Decision:_ the built-in validation answers **400**; the writer changes it to 422.
   - _Decision:_ validation reports C# property names (`Items[1].Price`). The writer converts each part
     of the key with the app's JSON naming policy (`items[1].price`), so `details` matches what the
     client sent. Keys passed to `ValidationFailedException` are written as given.
   - _Gotcha:_ `AddValidation()` silently skips non-`public` request types (found while writing the
     README samples).
   - _Decision:_ other `BadHttpRequestException` status codes (415 wrong content type, 413, ...) use the
     same status → key table; unmatched 4xx → `BAD_REQUEST`, 5xx → `UNKNOWN`. Problem details `Detail`,
     when set, becomes the message.
   - _Decision:_ `AddApiResponse()` inserts the writer at the front of the service collection, so it wins
     over the default writer even when the app called `AddProblemDetails()` first.
3. Set `RouteHandlerOptions.ThrowOnBadRequest = true`, so binding failures (malformed JSON, a bad route
   value) reach the exception handler instead of becoming a silent empty 400.

## 8. Pagination

```cs
public record ApiPage<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalItems)
{
    public int TotalPages => (int)Math.Ceiling(TotalItems / (double)PageSize);
}
```

Returned as `data` (`ApiResults.Ok(page)`). Optional: an `IQueryable<T>.ToApiPageAsync(page, pageSize)`
extension, if it can be written without an EF Core dependency (otherwise it stays in the app).

- _Decision:_ no `ToApiPageAsync`. Async `Count`/`ToList` on `IQueryable` are EF Core APIs, so it stays in
  the app. `TotalPages` is 0 when `PageSize <= 0` (instead of a division by zero).

## 9. OpenAPI

- Success schemas come from `IEndpointMetadataProvider` (§4).
- An extension documents the error envelope on an endpoint:

  ```cs
  app.MapPut("/events/{id:guid}", ...).ProducesApiErrors(400, 404, 409, 422);
  ```

  It adds `ProducesResponseTypeMetadata(code, typeof(ErrorEnvelope), "application/json")` for each code
  (_Decision (2.0.1)_, see §4).
- The tests read the generated `/openapi/v1.json`, because correct metadata doesn't prove a correct document.

## 10. Setup

```cs
builder.Services.AddApiResponse();   // exception handler, problem details writer, JSON defaults
...
app.UseApiResponse();                // UseExceptionHandler + UseStatusCodePages
```

`UseApiResponse()` must run early (before auth and the endpoints), so it catches everything after it.

- _Decision / gotcha:_ `WebApplication` adds its own `UseAuthentication()`/`UseAuthorization()`
  **before** all user middleware unless the app calls them. So the app must call both explicitly,
  after `UseApiResponse()`; otherwise 401/403 go out with an empty body (verified by test).
- _Decision:_ `AddValidation()` is not called by `AddApiResponse()`: its source generator must run in
  the app's project to find the validatable types.

## 11. Tests and docs

- Update the tests to the new API: results through `ExecuteAsync` on a `DefaultHttpContext`, the handler
  through `TestServer` / `WebApplicationFactory`. Cover: success with and without data, 201 + Location,
  each built-in exception, unknown exception (500, no leaked message), validation (422 + details),
  malformed JSON (400), unknown route (404 with envelope), and auth challenge (401 with envelope).
- README: new usage, a migration section from v1, `details`, pagination.
- Version **2.0.0**.

## 12. Implementation notes

Done on branch `error-middleware`. 42 tests pass on .NET 10.0.15. A simplicity review afterwards
trimmed the public surface (see §4).

- Files (one namespace, folders by role): `ApiResponseExtensions.cs` (was `HttpResponseExtensions.cs`);
  `Results/` (`ApiResult.cs` with `ApiResult`, `ApiResult<T>`, `ApiCreatedResult<T>`; `ApiResults.cs`;
  `ApiResultStatus.cs`; `ApiPage.cs`); `Exceptions/` (`ApiException.cs`, `ApiExceptionError.cs`,
  `BuiltInExceptions.cs`); `Handling/` (`ApiExceptionHandler.cs`, `ApiProblemDetailsWriter.cs`);
  `Assets/` (icons). Removed: `ApiResponse.cs`, `ApiInvalidModel.cs`, `ApiExceptionMiddleware.cs`.
- Tests: `ResultTests` (results on `DefaultHttpContext`) and `HandlerTests` (`TestServer`, through
  `TestApp`). The test csproj sets `InterceptorsNamespaces` for the validation generator (plain
  `Microsoft.NET.Sdk`, not Web).
- Deviations from the draft: see the _Decision_ notes in §1, §3, §4, §6, §7, §8, §10.

