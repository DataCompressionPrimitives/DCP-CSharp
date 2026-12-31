# Data Compression Primitives (DCP) for C# and .NET

[![CI](https://github.com/DataCompressionPrimitives/DCP-CSharp/actions/workflows/ci.yml/badge.svg)](https://github.com/DataCompressionPrimitives/DCP-CSharp/actions/workflows/ci.yml)
[![Release](https://github.com/DataCompressionPrimitives/DCP-CSharp/actions/workflows/release.yml/badge.svg)](https://github.com/DataCompressionPrimitives/DCP-CSharp/actions/workflows/release.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE.md)

**DCP-CSharp** is the C# implementation of the Data Compression Primitives project. It provides
streaming bit I/O, variable-length integer codes, prefix and transform codecs behind a small,
consistent bit-stream API. It is designed for modern C# code quality while staying usable from
both .NET Core/.NET 5+ and .NET Framework desktop applications.

## Compatibility

| Item | Choice |
|---|---|
| Target frameworks | `netstandard2.0` and `net8.0` (multi-targeted) |
| Runtime compatibility | .NET Framework 4.6.1+, .NET Core 2.0+, .NET 5-9, Mono, Unity, Xamarin, modern .NET |
| Language version | C# 7.3, so the source builds with older compilers as well as current SDKs |
| Runtime dependencies | None; BCL only |
| Package ID | `Dcp` |

The `netstandard2.0` target is the compatibility contract for desktop .NET and older toolchains.
The `net8.0` target provides the same API with a modern runtime target. Code avoids `Span<T>`,
`System.Memory`, nullable-reference annotations, `System.Text.Json` and other packages that would
raise the minimum dependency or compiler version.

## Quick start

```csharp
using System.Text;
using Dcp.Codecs;

byte[] input = Encoding.UTF8.GetBytes("compression primitives");
HuffmanCodec codec = new HuffmanCodec();

byte[] compressed = codec.Encode(input);
byte[] restored = codec.Decode(compressed, input.Length);
```

For explicit stream control use the streaming contract:

```csharp
using Dcp.Bits;
using Dcp.Codecs;
using Dcp.IO;

IBitStreamCodec<long?> codec = new HuffmanCodec();
ByteArrayBitOutputStream output = new ByteArrayBitOutputStream();
codec.EncodeTo(output, new ByteArrayBitInputStream(input), input.Length);
byte[] compressed = output.ToByteArray();
```

All codecs accept `IBitInputStream` and `IBitOutputStream`; in-memory byte-array streams,
`Stream` adapters and mock streams implement the same contracts. Hints are `long?` for byte
codecs; the value is the number of input bytes to encode and the number of bytes to produce on
decode.

## Build and test

```bash
dotnet build DCP.sln -c Release
dotnet test tests/Dcp.Tests/Dcp.Tests.csproj -c Release
dotnet run --project examples/Dcp.Examples/Dcp.Examples.csproj -c Release
```

On Windows environments that inherit a non-AnyCPU `Platform` variable, pass
`-p:Platform="Any CPU"` or clear `Platform` first.

See [DEVELOP.md](DEVELOP.md) for architecture, C# conventions, coverage, compatibility rules and
release steps. [CHANGELOG.md](CHANGELOG.md) records releases, and
[IMPLEMENTATIONS.md](IMPLEMENTATIONS.md) lists the primitives and codecs currently implemented.

## What is included in 0.1.0

| Area | Included |
|---|---|
| Bit I/O | `Bit`, `BitBuffer`, `BitStreamMetrics`, `IBitInputStream`/`IBitOutputStream`, `ByteArrayBitInputStream`, `ByteArrayBitOutputStream`, `StreamBitInputStream`, `StreamBitOutputStream`, mock streams |
| Fixed-width integers | `UnsignedInteger` (0-64 bits), `Integer` (sign-magnitude), `BitUtil`, `GolombUtil`, `EntropyUtil`, `ZigZagUtil` |
| Variable-length integers | `Base128Varint`, `UnaryInteger`, `EliasGammaInteger`, `EliasDeltaInteger`, `EliasOmegaInteger`, `GolombInteger`, `GammaGolombInteger`, `RiceInteger`, `ExponentialGolombInteger`, `FibonacciInteger`, `EvenRodehInteger`, `LevensteinInteger`, `CommaInteger`, `TabooInteger`, `EscapeInteger`, `StartStopInteger`, `AdaptiveRiceInteger`, `BoldiVignaInteger`, `DcpBoolean`; arbitrary precision `BigUnsignedInteger`, `BigInteger`, `BigDecimal`, `Decimal` |
| Codecs | `RunLengthCodec`, `MoveToFrontCodec`, `DeltaCodec`, `HuffmanCodec`, `CanonicalHuffman`, `CanonicalHuffmanCodec`, `BurrowsWheelerCodec`, `LzCodec`, `Lz77MatchFinder`, `LzwCodec`, `SnappyCodec`, `ShannonFanoCodec`, `BpeCodec`, `ZstandardCodec`, `BrotliCodec`, `AdaptiveHuffmanCodec`, `ArithmeticCodec`, `RangeCodec`, `AnsCodec`, `InterleavedAnsCodec`, `TansCodec`, `TunstallCodec`, `NgramCodec`, `AcbCodec`, `CabacCodec`, `DmcCodec`, `PpmCodec`, `CtwCodec`, `MorseCodec`, `VaricodeCodec`, `SmazCodec`, `VariableNameCodec`, `StreamDeltaEncoder`, `DcbCodec`, `DczCodec`, `PrefixCodecSupport` |
| Containers & symbols | `Array<T>`, `IndexedArray<T>`, `SparseArray<T>`, `Trie<T>`, `StringTrie`, `SymbolTable`, `Symbol`, `SymbolMultiton`, `MapSerDe<K,V>`, `ObjectSerDe` |
| Transforms | `IBitStreamTransform<T>`, `ChainedBitStreamCodec<T>`, `TransformGraphCodec<T>` |
| Integrity & transport | `Crc` (CRC-32/FT8), `Sha256`, `SharedDictionaryHint`, `DictionaryCodecSupport`, `DictionaryTransportSupport` |
| Utilities | `ProgressiveHint`, `DcpConstants`, `DcpVersion`, `TextCodec` |
| Examples | Runnable console examples for Huffman, run-length, move-to-front and canonical Huffman |

## Use from another project

Releases are published to GitHub Packages (`Dcp`) and attached to GitHub Releases as
`Dcp-<version>.nupkg` plus checksums. Configure a NuGet source for GitHub Packages with a token that
has `read:packages`:

```bash
dotnet nuget add source "https://nuget.pkg.github.com/DataCompressionPrimitives/index.json" \
  --name github --username <github-user> --password <token> --store-password-in-clear-text
dotnet add package Dcp
```

## Documentation

| Resource | Link |
|---|---|
| Online documentation and API reference | https://datacompressionprimitives.github.io/DCP-CSharp/ |
| DocFX API reference | https://datacompressionprimitives.github.io/DCP-CSharp/api/index.html |
| Developer guide | https://datacompressionprimitives.github.io/DCP-CSharp/develop.html |
| Implementation status | https://datacompressionprimitives.github.io/DCP-CSharp/implementations.html |
| Examples | https://datacompressionprimitives.github.io/DCP-CSharp/examples.html |

Build the documentation site locally:

```bash
dotnet tool restore
dotnet build src/Dcp/Dcp.csproj -c Release
dotnet docfx docs/docfx.json
dotnet run --project tools/Dcp.Tools/Dcp.Tools.csproj -- docs docs/_site site
```

## Roadmap

The remaining DCP surface is being ported in dependency order:

1. Remaining statistical codecs (Tunstall, TANS, PPM, N-gram, ACB, CABAC, DMC, CTW) and
   specialized signal/video/audio/graphics/lossy/succinct families.
2. Columnar/analytical and specialized families: ALP, FOR, ByteStreamSplit, FSST, RoaringBitmap,
   signal/video/audio/graphics/lossy/succinct and remaining utilities.
3. Specialized families: ALP, frame-of-reference, byte-stream split, FSST, Roaring bitmaps,
   DCB/DCZ, progressive/seekable transforms, integrity (CRC/SHA-256).
4. Signal, video, audio, radio, graphics, lossy, succinct, entropy and learned-compression
   primitives, followed by fixture-backed examples and documentation site.

## License

MIT; see [LICENSE.md](LICENSE.md).
