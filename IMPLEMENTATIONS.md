# DCP-CSharp Implementation Status

Status legend: **Done** means implemented and tested in this repository; **Planned** means part of
the DCP reference surface and queued for the next porting phases.

## Bit I/O and core

| Feature | Status | Type |
|---|---|---|
| Bit, BitBuffer, BitStreamMetrics | Done | `Dcp.Bits` |
| IBitInputStream, IBitOutputStream | Done | `Dcp.IO` |
| ByteArrayBitInputStream/OutputStream | Done | `Dcp.IO` |
| StreamBitInputStream/OutputStream | Done | `Dcp.IO` |
| MockBitInputStream/OutputStream | Done | `Dcp.IO` |
| ProgressiveHint | Done | `Dcp` |
| IBitStreamCodec, IByteCodec, buffering marker | Done | `Dcp.Bits` |

## Integer primitives

| Primitive | Status | Type |
|---|---|---|
| UnsignedInteger (0-64 bits) | Done | `Dcp.Primitives.UnsignedInteger` |
| Integer (sign-magnitude) | Done | `Dcp.Primitives.Integer` |
| DcpBoolean | Done | `Dcp.Primitives.DcpBoolean` |
| Base128Varint (unsigned/signed) | Done | `Dcp.Primitives.Base128Varint` |
| UnaryInteger | Done | `Dcp.Primitives.UnaryInteger` |
| EliasGammaInteger / EliasDeltaInteger / EliasOmegaInteger | Done | `Dcp.Primitives` |
| GolombInteger / GammaGolombInteger | Done | `Dcp.Primitives` |
| RiceInteger / AdaptiveRiceInteger | Done | `Dcp.Primitives` |
| ExponentialGolombInteger | Done | `Dcp.Primitives.ExponentialGolombInteger` |
| FibonacciInteger | Done | `Dcp.Primitives.FibonacciInteger` |
| EvenRodehInteger | Done | `Dcp.Primitives.EvenRodehInteger` |
| LevensteinInteger | Done | `Dcp.Primitives.LevensteinInteger` |
| CommaInteger | Done | `Dcp.Primitives.CommaInteger` |
| TabooInteger | Done | `Dcp.Primitives.TabooInteger` |
| EscapeInteger | Done | `Dcp.Primitives.EscapeInteger` |
| StartStopInteger | Done | `Dcp.Primitives.StartStopInteger` |
| BoldiVignaInteger | Done | `Dcp.Primitives.BoldiVignaInteger` |
| BigUnsignedInteger / BigInteger / BigDecimal / Decimal | Done | `Dcp.Primitives` |

## Arrays, symbols, objects and transforms

| Feature | Status | Type |
|---|---|---|
| Array, IndexedArray, SparseArray | Done | `Dcp.Arrays` |
| Trie<T>, StringTrie, SymbolTable, Symbol, SymbolMultiton | Done | `Dcp.Symbols` |
| MapSerDe | Done | `Dcp.Objects.MapSerDe` |
| TextCodec | Done | `Dcp.Objects.TextCodec` |
| BitStreamTransform, ChainedBitStreamCodec, TransformGraphCodec | Done | `Dcp.Transform` |
| ObjectSerDe | Done | `Dcp.Objects.ObjectSerDe` |

## Codecs

| Codec | Status | Type |
|---|---|---|
| Run-length | Done | `Dcp.Codecs.RunLengthCodec` |
| Move-to-front | Done | `Dcp.Codecs.MoveToFrontCodec` |
| Delta | Done | `Dcp.Codecs.DeltaCodec` |
| Huffman | Done | `Dcp.Codecs.HuffmanCodec` |
| Canonical Huffman | Done | `Dcp.Codecs.CanonicalHuffman`, `CanonicalHuffmanCodec` |
| Prefix tree support | Done | `Dcp.Codecs.PrefixCodecSupport` |
| BWT | Done | `Dcp.Codecs.BurrowsWheelerCodec` |
| LZ77 | Done | `Dcp.Codecs.LzCodec`, `Lz77MatchFinder` |
| LZW | Done | `Dcp.Codecs.LzwCodec` |
| Snappy | Done | `Dcp.Codecs.SnappyCodec` |
| Zstandard (raw/RLE subset) | Done | `Dcp.Codecs.ZstandardCodec` |
| Brotli-style LZ77 | Done | `Dcp.Codecs.BrotliCodec` |
| BPE | Done | `Dcp.Codecs.BpeCodec` |
| Shannon-Fano | Done | `Dcp.Codecs.ShannonFanoCodec` |
| Adaptive Huffman | Done | `Dcp.Codecs.AdaptiveHuffmanCodec` |
| Arithmetic | Done | `Dcp.Codecs.ArithmeticCodec` |
| Range | Done | `Dcp.Codecs.RangeCodec` |
| ANS / interleaved ANS | Done | `Dcp.Codecs.AnsCodec`, `InterleavedAnsCodec` |
| TANS | Done | `Dcp.Codecs.TansCodec` |
| Tunstall | Done | `Dcp.Codecs.TunstallCodec` |
| PPM, N-gram, ACB, CABAC, DMC, CTW | Done | `Dcp.Codecs` |
| Morse, Varicode, Smaz, VariableName | Done | `Dcp.Codecs` |
| PPM, N-gram, ACB, CABAC, DMC, CTW | Done | `Dcp.Codecs` |
| Stream delta, DCB/DCZ shared-dictionary framing | Done | `Dcp.Codecs` |
| ALP, FOR, ByteStreamSplit, FSST, RoaringBitmap | Done | `Dcp.Codecs` |
| CRC/SHA-256, shared-dictionary transport helpers | Done | `Dcp.Integrity`, `Dcp.Codecs.DictionaryTransportSupport` |
| Seekable chunk codec | Done | `Dcp.Bits.SeekableChunkCodec` |
| Latent entropy models and residual codec | Done | `Dcp.Entropy` |
| Iterators, Mix64 and numeric utilities | Done | `Dcp.Iterator`, `Dcp.Utilities` |
| Signal, video, audio, radio, graphics, lossy, succinct, entropy and learned codecs | Done | `Dcp.Signal`, `Dcp.Video`, `Dcp.Audio`, `Dcp.Radio`, `Dcp.Graphics`, `Dcp.Lossy`, `Dcp.Succinct`, `Dcp.Entropy` |
| Specialized primitives | Done | `Dcp.Specialized` |

## Examples and documentation

| Item | Status |
|---|---|
| Huffman, RLE, MTF, canonical Huffman, BWT, LZ, LZW and Snappy round-trip tests | Done |
| Runnable console examples for Huffman, RLE, MTF and canonical Huffman | Done (`examples/Dcp.Examples`) |
| Fixture-backed examples matching other DCP implementations | Planned |
| Public API reference / documentation site | Done |
| Organization website links and quickstart card | Planned |
