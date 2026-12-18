# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

`Adstruo.ApiResponse` is a small NuGet library that gives ASP.NET Core **minimal APIs** one JSON envelope for every response: `{ status, code, data?, error?, message?, details? }`. It targets `net10.0`. **Target LTS releases only.** `global.json` pins SDK 10 with `latestFeature`. The solution has two projects: the library and an xUnit test project. Keep it in the spirit of v1: a small public surface and one setup call, with errors thrown rather than returned. Prefer to leave something out rather than add an option. The v2 design and the decisions behind it are in `adstruo-apiresponse-update.md`.

## Commands

Run from the repo root.

```sh
dotnet tool restore                      # husky + csharpier (.config/dotnet-tools.json)
dotnet build
dotnet test /p:CollectCoverage=true      # same as CI and the pre-commit hook
dotnet test --filter "FullyQualifiedName~HandlerTests.MalformedJson_Writes400"   # single test
dotnet csharpier format .                # CSharpier 1.x
dotnet pack -c Release
```

The husky pre-commit hook runs `csharpier format` on staged `.cs` files and then the full test suite. On this machine, NuGet restore hangs unless `DOTNET_SYSTEM_NET_DISABLEIPV6=1` is set, because IPv6 is broken.

## Architecture

All library code is in `Adstruo.ApiResponse/`. Folders are grouped by role, and every file uses the one namespace `Adstruo.ApiResponse` (`dotnet_style_namespace_match_folder = false`), so consumers need a single `using`:

- the root holds `ApiResponseExtensions.cs`, the entry point;
- `Results/` holds what endpoints return;
- `Exceptions/` holds what endpoints throw (`ApiException.cs` is the base class, `BuiltInExceptions.cs` the built-ins);
- `Handling/` holds the internal plumbing;
- `Assets/` holds the package icon.

- **`ApiResult` / `ApiResult<T>` / `ApiCreatedResult<T>`** — the envelope (`IResult`). `ExecuteAsync` writes with `WriteAsJsonAsync`, which uses the app's `JsonOptions`. The envelope's property names and `WhenWritingNull` are fixed with attributes, so app-wide JSON settings don't change its shape. `Data` has `[JsonPropertyOrder(1)]`, because otherwise System.Text.Json writes derived properties first. `ApiResult.FromException` is the single internal way to build an error result. Each type also implements `IEndpointMetadataProvider` (a static abstract member), and each subclass re-declares the interface with its own `static new PopulateMetadata`. That is how OpenAPI documents `ApiResult<T>` as 200, and `ApiCreatedResult<T>` as 201.
- **`Envelope<T>` / `StatusEnvelope` / `ErrorEnvelope`** (internal, `Results/Envelopes.cs`) — plain types with the envelope's JSON shape, used only as the response types in the endpoint metadata. ApiExplorer ignores metadata whose type is both an `IResult` and an `IEndpointMetadataProvider`, so an `ApiResult` type there never reaches the OpenAPI document. Keep them in sync with `ApiResult`. Their names are the schema names that clients generate code from, so renaming one is a breaking change.
- **`ApiResults`** — success factories (`Ok`, `Created`, `NoContent`). There is deliberately no public error factory: errors are thrown, as in v1.
- **`ApiException`** — concrete, with a primary constructor `(code, error, message?, details?)`. The built-in exceptions are thin subclasses, each with a `const Description`. If no message is given, the message falls back to `ApiExceptionError.ForStatusCode(code)`.
- **`ApiExceptionError`** — the key constants plus the internal `ForStatusCode` table (status → key and description). The problem details writer and the `BadHttpRequestException` mapping both use that table. When you add a key, update the table, add the exception, add a row to `HandlerTests.BuiltIns`, and add it to the README tables.
- **`ApiExceptionHandler`** (internal `IExceptionHandler`) — turns every exception into an `ApiException` (`BadHttpRequestException` → `FAILED_TO_PARSE_REQUEST` or the key for its status code; anything else → `UnknownException`), then writes it. It never sends an unknown exception's message to the client. Unknown exceptions are logged at Error, everything else at Debug. This is the only place the library logs.
- **`ApiProblemDetailsWriter`** (internal `IProblemDetailsWriter`) — turns everything the framework sends through `IProblemDetailsService` into the envelope: status code pages (401/403/404/405/429...) and `AddValidation()` errors (→ 422 `VALIDATION_FAILED` with `details`). Validation keys arrive as C# property paths (`Items[1].Price`), and the writer converts each part with the app's JSON naming policy (`items[1].price`). `AddValidation()` ignores non-`public` types. `AddApiResponse()` inserts it at index 0 of the service collection, so it comes before the default writer.
- **`ApiResponseExtensions`** — `AddApiResponse()` (writer, `AddProblemDetails`, exception handler, `ThrowOnBadRequest = true`), `UseApiResponse()` (`UseExceptionHandler` + `UseStatusCodePages`) and `ProducesApiErrors(...)`.

Pipeline gotcha: `WebApplication` adds its own authentication/authorization middleware *before* user middleware unless the app calls `UseAuthentication()`/`UseAuthorization()` explicitly. Apps must call them after `UseApiResponse()`, otherwise 401/403 have an empty body. A test covers this.

## Tests

- `ResultTests` runs results through `ExecuteAsync` on a `DefaultHttpContext`.
- `HandlerTests` starts a real app on `TestServer` through `TestApp`. `TestApp` wires the pipeline as the README tells consumers to, and adds a header-based auth scheme. It also maps `/openapi/v1.json`: test the generated document, not the endpoint metadata, because ApiExplorer can drop metadata. It calls `AddValidation()`, which needs the `InterceptorsNamespaces` property in the test csproj, because the test project uses `Microsoft.NET.Sdk`, not the Web SDK.

## Conventions

- C# files use 4-space indentation and other files use 2. Use file-scoped namespaces and explicit types rather than `var` (`.editorconfig`).
- `GenerateDocumentationFile` is on, so every public member needs a `/// <summary>`.
- `ApiResultStatus` and `ApiExceptionError` are static classes of `const string` that act as string enums. Don't add C# `enum`s for them.
- `README.md` is packed into the NuGet package. Keep its examples and tables in sync with the public API.
- Publishing: `publish.yml` runs on a GitHub release and uses the tag as the package version. The csproj `<Version>` is the local default.
