namespace Dcp
{
    /// <summary>
    /// Shared bit, byte and segment widths used across DCP primitives and codecs.
    /// </summary>
    public static class DcpConstants
    {
        /// <summary>The number of bits in a byte.</summary>
        public const int BitsInAByte = 8;

        /// <summary>The number of bits in a 16-bit short.</summary>
        public const int BitsInAShort = 16;

        /// <summary>The number of bytes in a 16-bit short.</summary>
        public const int BytesInAShort = 2;

        /// <summary>The number of bits in a 32-bit integer.</summary>
        public const int BitsInAnInt = 32;

        /// <summary>The number of bytes in a 32-bit integer.</summary>
        public const int BytesInAnInt = 4;

        /// <summary>The number of bits in a 64-bit long.</summary>
        public const int BitsInALong = 64;

        /// <summary>The number of bytes in a 64-bit long.</summary>
        public const int BytesInALong = 8;

        /// <summary>The default DCP integer width.</summary>
        public const int BitsInAnInteger = BitsInALong;

        /// <summary>The default DCP integer byte width.</summary>
        public const int BytesInAnInteger = BytesInALong;

        /// <summary>The number of bytes in a bit buffer segment.</summary>
        public const int BytesInASegment = 8;

        /// <summary>The number of bits in a bit buffer segment.</summary>
        public const int BitsInASegment = BitsInAByte * BytesInASegment;

        /// <summary>The number of byte symbols.</summary>
        public const int SymbolCount = 1 << BitsInAByte;

        /// <summary>The largest byte symbol.</summary>
        public const int MaximumSymbolValue = SymbolCount - 1;

        /// <summary>The default buffered I/O size in bytes.</summary>
        public const int BytesInABuffer = 4096;

        /// <summary>The default buffered I/O size in bits.</summary>
        public const int BitsInABuffer = BitsInAByte * BytesInABuffer;

        /// <summary>The largest 32-bit signed integer value.</summary>
        public const int IntegerMaxValue = int.MaxValue;

        /// <summary>The smallest 32-bit signed integer value.</summary>
        public const int IntegerMinValue = int.MinValue;

        /// <summary>The largest unary value accepted by <see cref="Primitives.UnaryInteger"/>.</summary>
        public const int MaximumUnaryValue = 1048576;
    }

    /// <summary>
    /// Version information for the DCP C# assembly.
    /// </summary>
    public static class DcpVersion
    {
        /// <summary>The current DCP C# release version.</summary>
        public const string Version = "0.2.0";
    }
}
