# Changelog

All notable changes to DCP-CSharp are documented in this file.

## [0.2.0] - 2026-12-31

### Added

- Complete remaining DCP surface: columnar codecs (ALP, frame-of-reference, byte-stream split,
  FSST, Roaring bitmap, token arithmetic, Int64), signal transforms, succinct structures,
  specialized primitives, graphics/video/audio/radio families, lossy family, latent entropy
  models, iterators, numeric/Mix64 utilities, seekable chunk codec and symbol sequence codec.
- N-gram, ACB, CABAC, DMC, PPM, CTW, tANS, Tunstall, arithmetic, range and ANS codecs.
- Full tests for the added families.

## [0.1.0] - 2026-12-31

### Added

- Initial C# implementation targeting `netstandard2.0` and `net8.0` with C# 7.3 source compatibility.
- Streaming bit I/O: `Bit`, `BitBuffer`, `BitStreamMetrics`, `IBitInputStream`, `IBitOutputStream`,
  byte-array, `Stream` and mock stream implementations.
- Fixed-width and variable-length integer primitives: `UnsignedInteger`, `Integer`, `DcpBoolean`,
  `Base128Varint`, unary, Elias Gamma/Delta/Omega, Golomb, Gamma-Golomb, Rice, Exponential-Golomb,
  Fibonacci, Even-Rodeh, Levenstein, Comma, Taboo, Escape, Start-Stop, Adaptive Rice and
  Boldi-Vigna codes.
- Foundational codecs: run-length, move-to-front, delta, Huffman, canonical Huffman, Shannon-Fano,
  Burrows-Wheeler, LZ77, LZW, Snappy, BPE, Zstandard raw/RLE, Brotli-style LZ77, adaptive Huffman, arithmetic, range, rANS/interleaved rANS, tANS, Tunstall, N-gram, ACB, CABAC, DMC, PPM, CTW and shared prefix-tree support.
- Bit/entropy/Golomb/ZigZag helpers, `ProgressiveHint`, constants and version metadata.
- Array, sparse/indexed array, trie, symbol table, map SerDe and transform-chain primitives.
- Big integer/decimal/Decimal primitives, ObjectSerDe and Morse/Varicode/Smaz/VariableName codecs.
- CRC-32/FT8, SHA-256, stream delta and RFC 9842 DCB/DCZ shared-dictionary framing helpers.
- xUnit tests with coverage reporting, runnable examples, CI and release workflows.

### Known limitations

- Cross-language fixture-backed examples and broader property/fuzz testing are follow-up hardening work.
- Public NuGet/GitHub Packages publication is not performed until the first release tag is pushed.
