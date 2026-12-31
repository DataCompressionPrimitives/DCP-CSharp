# Developing DCP-CSharp

## Goals

1. **Correct streaming semantics.** Codecs read and write through `IBitInputStream` and
   `IBitOutputStream`, use explicit hints for framing, and fail clearly on truncation or malformed
   data.
2. **Broad .NET compatibility.** The library multi-targets `netstandard2.0` and `net8.0`, uses
   C# 7.3 and has no runtime package dependencies. Do not add APIs that are unavailable on
   `netstandard2.0` without a carefully justified conditional implementation.
3. **Modern C# standards.** Follow the Microsoft .NET coding conventions where they fit C# 7.3:
   PascalCase public members, camelCase locals and parameters, `_`-free private fields, Allman
   braces, one statement per line, XML documentation on public APIs, `sealed` classes unless
   inheritance is designed, readonly data where practical, BCL exception types and no unexplained
   magic numbers.
4. **Prove behavior with tests.** Every codec and primitive needs round-trip tests, boundary and
   malformed-input tests, known-answer vectors where the format is standard, and an example when
   the feature is cross-cutting.

## Repository layout

```text
src/Dcp/                 library (netstandard2.0;net8.0)
  Bits/                  Bit, BitBuffer, metrics, codec contracts
  IO/                    bit input/output contracts and implementations
  Primitives/            integer codecs and bit/entropy helpers
  Codecs/                codec contracts and implementations
tests/Dcp.Tests/         xUnit tests and coverage
examples/Dcp.Examples/   runnable examples
```

## Compatibility policy

- **Target frameworks:** keep `netstandard2.0;net8.0` in `Dcp.csproj`. `netstandard2.0` is the
  desktop .NET/.NET Core compatibility target; `net8.0` is the modern target.
- **Language version:** `LangVersion` is 7.3 in `Directory.Build.props`. Avoid file-scoped
  namespaces, nullable annotations, records, `using var`, target-typed `new`, ranges/indices,
  raw string literals, `Span<T>`, `System.Memory`, `System.Text.Json` and default interface
  methods in library code.
- **Unsigned bit patterns:** use `ulong` for unsigned fields and fixed-width bit patterns.
  Variable-length integer primitives accept values up to `GolombUtil.MaximumValue` (`long.MaxValue`)
  so adding one for shifted codes cannot overflow. `UnsignedInteger` supports the full 0-64 bit
  field range.
- **Exceptions:** use `ArgumentNullException`, `ArgumentOutOfRangeException`, `ArgumentException`,
  `InvalidDataException`, `EndOfStreamException` and `OverflowException`. Do not throw generic
  `Exception` or hide errors with partial success.
- **Hints:** byte codecs implement `IBitStreamCodec<long?>` and `IByteCodec`. `EncodeTo`/`DecodeFrom`
  require a non-negative hint; convenience `Encode` defaults the hint to the input length and
  `Decode` requires the original length.
- **Buffering codecs:** codecs that read all input before emitting output implement
  `IBufferingBitStreamCodec` with `IsBufferingCodec == true`.

## Coding conventions

- Public types, members and parameters use XML documentation (`/// <summary>`); include
  `paramref`, `returns` and `exception` notes where they add useful contract information.
- Prefer explicit types when the type is not obvious from the right-hand side; use `var` only for
  obvious `new` expressions or literals, following Microsoft's C# conventions.
- Use `for` loops with explicit integer types; do not use implicit typing for `foreach` elements.
- Keep helpers `private static` where they do not need instance state. Avoid public setters unless
  mutation is part of the contract.
- Validate public inputs at the boundary, then use clear internal logic. Use `checked` for size
  arithmetic that can overflow `int`.
- Strings: use interpolation or `StringBuilder` in loops. For byte output use `byte[]`; do not
  leak platform-dependent encoding.
- Formatting is enforced by `.editorconfig` and CI warnings-as-errors for compiler diagnostics.

## Tests and coverage

```bash
dotnet test tests/Dcp.Tests/Dcp.Tests.csproj -c Release --collect:"XPlat Code Coverage" --results-directory TestResults
python scripts/check_coverage.py TestResults --line 87 --branch 79
```

The coverage gate starts at the current measured floor and must be ratcheted upward as the surface
grows. Tests should cover successful round trips, empty inputs, known bit vectors, all parameter
boundaries, malformed input, truncation, invalid arguments and convenience wrappers.

## Quality tools

The repository uses these checks in local development and CI:

| Check | Tool / command |
|---|---|
| Compiler warnings as errors | `TreatWarningsAsErrors` in `Directory.Build.props` |
| .NET code analyzers | `EnableNETAnalyzers=true`, `AnalysisMode=Default` |
| Style enforcement in build | `EnforceCodeStyleInBuild=true` + `.editorconfig` |
| Formatting | `dotnet format DCP.sln --verify-no-changes --no-restore` |
| Unit tests | `dotnet test tests/Dcp.Tests/Dcp.Tests.csproj -c Release` |
| Coverage collection | `coverlet.collector` via `--collect:"XPlat Code Coverage"` |
| Coverage gate | `dotnet run --project tools/Dcp.Tools -- coverage TestResults --line 87 --branch 79` |
| Packaging | `dotnet pack src/Dcp/Dcp.csproj -c Release` |
| Documentation | `dotnet tool restore; dotnet docfx docs/docfx.json; dotnet run --project tools/Dcp.Tools -- docs docs/_site site` |

Run the full local gate from a clean checkout:

```bash
dotnet restore DCP.sln
dotnet format DCP.sln --verify-no-changes --no-restore
dotnet build DCP.sln -c Release --no-restore
dotnet test tests/Dcp.Tests/Dcp.Tests.csproj -c Release --no-build
dotnet run --project examples/Dcp.Examples/Dcp.Examples.csproj -c Release --no-build
dotnet test tests/Dcp.Tests/Dcp.Tests.csproj -c Release --collect:"XPlat Code Coverage" --results-directory TestResults
dotnet run --project tools/Dcp.Tools -- coverage TestResults --line 87 --branch 79
dotnet pack src/Dcp/Dcp.csproj -c Release --no-build -o artifacts/packages
```

On Windows, if the shell exports `Platform=x86`, clear it (`$env:Platform=$null`) or pass
`-p:Platform="Any CPU"` to solution commands. CI runs on Ubuntu, Windows and macOS with .NET 8 and
.NET 9 SDKs; the coverage and format gates run on Ubuntu with .NET 8.

## Branching and release workflow

Never develop directly on `main`.

1. Start from `develop` (`git checkout develop; git pull --ff-only`). Create a short-lived feature
   branch for a coherent primitive/codec batch; merge it into `develop` after local checks pass.
2. On `develop`, keep the build, tests, examples, formatting and coverage gate green. Fix failures
   by amending/re-squashing the feature work rather than layering fix commits.
3. For a release, update version references in `src/Dcp/Dcp.csproj`, `DcpVersion.Version`,
   `CHANGELOG.md`, `README.md` status and `IMPLEMENTATIONS.md`. Squash the release work into one
   commit on top of the previous release commit, with the version in the commit message.
4. Force-push `develop` with lease, wait for the full CI matrix and coverage gate to pass, then test
   again on `develop` (build, tests, examples, pack and a consumer install smoke test).
5. Push `main` to the verified `develop` commit, then create and push an annotated tag
   `vX.Y.Z`. The release workflow builds, tests, packs, publishes `Dcp` to GitHub Packages with
   `--skip-duplicate`, and attaches `.nupkg`/`.snupkg` and checksums to the GitHub Release.
6. Verify the tag workflow, release assets, package install from the registry/release asset, and any
   documentation site/Pages deployment before announcing the release.

## CI and release automation

- `.github/workflows/ci.yml` builds and tests on Ubuntu, Windows and macOS with current supported
  .NET SDKs, checks formatting, runs the coverage gate, packs the library and uploads coverage
  artifacts.
- `.github/workflows/release.yml` runs for `v*.*.*` tags, rebuilds/tests/packs, publishes `Dcp` to
  GitHub Packages with `--skip-duplicate`, and attaches `.nupkg`/`.snupkg` and checksums to the
  GitHub Release.
- Tags are immutable once published. If a release is wrong, bump the patch/minor version and ship
  a new tag instead of moving an existing release tag.
