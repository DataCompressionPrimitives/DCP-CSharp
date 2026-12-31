# DCP-CSharp Examples

Run the examples with:

```bash
dotnet run --project examples/Dcp.Examples/Dcp.Examples.csproj -c Release
```

The console program currently demonstrates:

- Huffman encoding/decoding of a text payload;
- run-length encoding/decoding of repeated bytes;
- move-to-front transform round-trip;
- canonical Huffman round-trip.

Every example verifies its decoded bytes and exits with a non-zero status on failure.
