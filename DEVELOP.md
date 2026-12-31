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
python scripts/check_coverage.py TestResults --line 85 --branch 78
```

The coverage gate starts at the current measured floor and must be ratcheted upward as the surface
grows. Tests should cover successful round trips, empty inputs, known bit vectors, all parameter
boundaries, malformed input, truncation, invalid arguments and convenience wrappers.

## CI and release

- `.github/workflows/ci.yml` builds and tests on Ubuntu, Windows and macOS with current supported
  .NET SDKs, runs the coverage gate, packs the library and uploads package artifacts.
- `.github/workflows/release.yml` runs for `v*.*.*` tags, rebuilds/tests/packs, publishes `Dcp` to
  GitHub Packages with `--skip-duplicate`, and attaches `.nupkg`/`.snupkg` and checksums to the
  GitHub Release.
- Before tagging: update `Version` in `src/Dcp/Dcp.csproj`, `DcpVersion.Version`, `CHANGELOG.md`,
  `README.md` status and `IMPLEMENTATIONS.md`; run the full gate on all CI OSes; then create and push
  the annotated release tag.
