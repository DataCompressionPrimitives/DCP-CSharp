using System;
using System.Text;
using Dcp.Codecs;

namespace Dcp.Examples
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            byte[] input = Encoding.UTF8.GetBytes("compression primitives compression primitives compression primitives");

            HuffmanCodec huffman = new HuffmanCodec();
            byte[] huffmanEncoded = huffman.Encode(input);
            byte[] huffmanDecoded = huffman.Decode(huffmanEncoded, input.Length);
            Console.WriteLine("Huffman: {0} bytes -> {1} bytes", input.Length, huffmanEncoded.Length);
            if (!BytesEqual(input, huffmanDecoded))
            {
                Console.Error.WriteLine("Huffman round-trip failed.");
                return 1;
            }

            RunLengthCodec rle = new RunLengthCodec();
            byte[] rleInput = Encoding.UTF8.GetBytes("aaaaaaaaaabbbbbbbbccccccccdddddddd");
            byte[] rleEncoded = rle.Encode(rleInput);
            byte[] rleDecoded = rle.Decode(rleEncoded, rleInput.Length);
            Console.WriteLine("Run-length: {0} bytes -> {1} bytes", rleInput.Length, rleEncoded.Length);
            if (!BytesEqual(rleInput, rleDecoded))
            {
                Console.Error.WriteLine("Run-length round-trip failed.");
                return 1;
            }

            MoveToFrontCodec mtf = new MoveToFrontCodec();
            byte[] mtfEncoded = mtf.Encode(input);
            if (!BytesEqual(input, mtf.Decode(mtfEncoded, input.Length)))
            {
                Console.Error.WriteLine("Move-to-front round-trip failed.");
                return 1;
            }

            CanonicalHuffmanCodec canonical = new CanonicalHuffmanCodec();
            byte[] canonicalEncoded = canonical.Encode(input);
            if (!BytesEqual(input, canonical.Decode(canonicalEncoded, input.Length)))
            {
                Console.Error.WriteLine("Canonical Huffman round-trip failed.");
                return 1;
            }

            Console.WriteLine("All DCP C# examples passed.");
            return 0;
        }

        private static bool BytesEqual(byte[] first, byte[] second)
        {
            if (first.Length != second.Length)
            {
                return false;
            }

            for (int index = 0; index < first.Length; index++)
            {
                if (first[index] != second[index])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
