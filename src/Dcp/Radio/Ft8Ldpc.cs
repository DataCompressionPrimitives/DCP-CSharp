using System;

namespace Dcp.Radio
{
    /// <summary>
    /// FT8/FT4 LDPC(174,91) systematic encoder and parity-check verifier.
    /// The 91-bit message (77-bit payload plus 14-bit CRC) is followed by 83 parity bits generated
    /// from the standard FT8/FT4 generator matrix. The sparse parity-check matrix verifies each
    /// codeword by requiring every row XOR to zero.
    /// </summary>
    public static class Ft8Ldpc
    {
        /// <summary>Number of systematic message bits.</summary>
        public const int MessageBits = 91;

        /// <summary>Number of generated parity bits.</summary>
        public const int ParityBitCount = 83;

        /// <summary>Total codeword bits (message plus parity).</summary>
        public const int CodewordBits = MessageBits + ParityBitCount;

        private static readonly int[][] RowBits = new int[][]
        {
            new int[] { 3, 30, 58, 90, 91, 95, 152 },
            new int[] { 4, 31, 59, 92, 114, 145 },
            new int[] { 5, 23, 60, 93, 121, 150 },
            new int[] { 6, 32, 61, 94, 95, 142 },
            new int[] { 7, 24, 62, 82, 92, 95, 147 },
            new int[] { 5, 31, 63, 96, 125, 137 },
            new int[] { 4, 33, 64, 77, 97, 106, 153 },
            new int[] { 8, 34, 65, 98, 138, 145 },
            new int[] { 9, 35, 66, 99, 106, 125 },
            new int[] { 10, 36, 66, 86, 100, 138, 157 },
            new int[] { 11, 37, 67, 101, 104, 154 },
            new int[] { 12, 38, 68, 102, 148, 161 },
            new int[] { 7, 39, 69, 81, 103, 113, 144 },
            new int[] { 13, 40, 70, 87, 101, 122, 155 },
            new int[] { 14, 41, 58, 105, 122, 158 },
            new int[] { 0, 32, 71, 105, 106, 156 },
            new int[] { 15, 42, 72, 107, 140, 159 },
            new int[] { 16, 36, 73, 80, 108, 130, 153 },
            new int[] { 10, 43, 74, 109, 120, 165 },
            new int[] { 44, 54, 63, 110, 129, 160, 172 },
            new int[] { 7, 45, 70, 111, 118, 165 },
            new int[] { 17, 35, 75, 88, 112, 113, 142 },
            new int[] { 18, 37, 76, 103, 115, 162 },
            new int[] { 19, 46, 69, 91, 137, 164 },
            new int[] { 1, 47, 73, 112, 127, 159 },
            new int[] { 20, 44, 77, 82, 116, 120, 150 },
            new int[] { 21, 46, 57, 117, 126, 163 },
            new int[] { 15, 38, 61, 111, 133, 157 },
            new int[] { 22, 42, 78, 119, 130, 144 },
            new int[] { 18, 34, 58, 72, 109, 124, 160 },
            new int[] { 19, 35, 62, 93, 135, 160 },
            new int[] { 13, 30, 78, 97, 131, 163 },
            new int[] { 2, 43, 79, 123, 126, 168 },
            new int[] { 18, 45, 80, 116, 134, 166 },
            new int[] { 6, 48, 57, 89, 99, 104, 167 },
            new int[] { 11, 49, 60, 117, 118, 143 },
            new int[] { 12, 50, 63, 113, 117, 156 },
            new int[] { 23, 51, 75, 128, 147, 148 },
            new int[] { 24, 52, 68, 89, 100, 129, 155 },
            new int[] { 19, 45, 64, 79, 119, 139, 169 },
            new int[] { 20, 53, 76, 99, 139, 170 },
            new int[] { 34, 81, 132, 141, 170, 173 },
            new int[] { 13, 29, 82, 112, 124, 169 },
            new int[] { 3, 28, 67, 119, 133, 172 },
            new int[] { 0, 3, 51, 56, 85, 135, 151 },
            new int[] { 25, 50, 55, 90, 121, 136, 167 },
            new int[] { 51, 83, 109, 114, 144, 167 },
            new int[] { 6, 49, 80, 98, 131, 172 },
            new int[] { 22, 54, 66, 94, 171, 173 },
            new int[] { 25, 40, 76, 108, 140, 147 },
            new int[] { 1, 26, 40, 60, 61, 114, 132 },
            new int[] { 26, 39, 55, 123, 124, 125 },
            new int[] { 17, 48, 54, 123, 140, 166 },
            new int[] { 5, 32, 84, 107, 115, 155 },
            new int[] { 27, 47, 69, 84, 104, 128, 157 },
            new int[] { 8, 53, 62, 130, 146, 154 },
            new int[] { 21, 52, 67, 108, 120, 173 },
            new int[] { 2, 12, 47, 77, 94, 122 },
            new int[] { 30, 68, 132, 149, 154, 168 },
            new int[] { 11, 42, 65, 88, 96, 134, 158 },
            new int[] { 4, 38, 74, 101, 135, 166 },
            new int[] { 1, 53, 85, 100, 134, 163 },
            new int[] { 14, 55, 86, 107, 118, 170 },
            new int[] { 9, 43, 81, 90, 110, 143, 148 },
            new int[] { 22, 33, 70, 93, 126, 152 },
            new int[] { 10, 48, 87, 91, 141, 156 },
            new int[] { 28, 33, 86, 96, 146, 161 },
            new int[] { 29, 49, 59, 85, 136, 141, 161 },
            new int[] { 9, 52, 65, 83, 111, 127, 164 },
            new int[] { 21, 56, 84, 92, 139, 158 },
            new int[] { 27, 31, 71, 102, 131, 165 },
            new int[] { 27, 28, 83, 87, 116, 142, 149 },
            new int[] { 0, 25, 44, 79, 127, 146 },
            new int[] { 16, 26, 88, 102, 115, 152 },
            new int[] { 50, 56, 97, 162, 164, 171 },
            new int[] { 20, 36, 72, 137, 151, 168 },
            new int[] { 15, 46, 75, 129, 136, 153 },
            new int[] { 2, 23, 29, 71, 103, 138 },
            new int[] { 8, 39, 89, 105, 133, 150 },
            new int[] { 14, 57, 59, 73, 110, 149, 162 },
            new int[] { 17, 41, 78, 143, 145, 151 },
            new int[] { 24, 37, 64, 98, 121, 159 },
            new int[] { 16, 41, 74, 128, 169, 171 }
        };

        private static readonly uint[][] Generator = new uint[][]
        {
            new uint[] { 0x00000000U, 0x04194e70U, 0x8df98f57U, 0xa84f93feU },
            new uint[] { 0x00000000U, 0x03b0e132U, 0x712e12c9U, 0x9aa49899U },
            new uint[] { 0x00000000U, 0x06e132c8U, 0x17d93be3U, 0x20850deeU },
            new uint[] { 0x00000000U, 0x00d9fa0bU, 0xc2c6696eU, 0x99f63fb1U },
            new uint[] { 0x00000000U, 0x004fed27U, 0xf7020cafU, 0xe81a3c1dU },
            new uint[] { 0x00000000U, 0x003be666U, 0x08dc439fU, 0x6ae1ea45U },
            new uint[] { 0x00000000U, 0x014db157U, 0xf1e501b7U, 0xa7f0d4edU },
            new uint[] { 0x00000000U, 0x0302a7d7U, 0xaf9aecb6U, 0x9d86461fU },
            new uint[] { 0x00000000U, 0x07103cc7U, 0x21887769U, 0x3c425748U },
            new uint[] { 0x00000000U, 0x03bae4e0U, 0x47407136U, 0xed72b18cU },
            new uint[] { 0x00000000U, 0x0585c088U, 0x14615fccU, 0xb909a43eU },
            new uint[] { 0x00000000U, 0x00c50649U, 0x18fe3056U, 0xfae2f519U },
            new uint[] { 0x00000000U, 0x03b238f4U, 0x18150390U, 0xf00d895cU },
            new uint[] { 0x00000000U, 0x07fde65cU, 0x06541a0fU, 0xd7da3d97U },
            new uint[] { 0x00000000U, 0x03353950U, 0xac7c992dU, 0x15fb38b8U },
            new uint[] { 0x00000000U, 0x062121b4U, 0x4ff42d8eU, 0x289b1d0cU },
            new uint[] { 0x00000000U, 0x006ffb9cU, 0xa0a68d0dU, 0x9a58e138U },
            new uint[] { 0x00000000U, 0x00ada441U, 0x831b645cU, 0xcc4a4b97U },
            new uint[] { 0x00000000U, 0x014d44e0U, 0x69ef40ebU, 0x32a44d87U },
            new uint[] { 0x00000000U, 0x02789379U, 0xbfd28e5fU, 0x30deb5caU },
            new uint[] { 0x00000000U, 0x04ce2391U, 0xce86cbe9U, 0xe42704a0U },
            new uint[] { 0x00000000U, 0x00c8cdbaU, 0x88cbb2b1U, 0x0dda78f4U },
            new uint[] { 0x00000000U, 0x004ed896U, 0xb98fd770U, 0x5c36fb5cU },
            new uint[] { 0x00000000U, 0x02447e19U, 0xefa1fdefU, 0x752757daU },
            new uint[] { 0x00000000U, 0x0413a11fU, 0x7205b3afU, 0xbab75affU },
            new uint[] { 0x00000000U, 0x055f0cbeU, 0x24265ba3U, 0xab8a254dU },
            new uint[] { 0x00000000U, 0x015a8072U, 0x5e0762d3U, 0x695edee8U },
            new uint[] { 0x00000000U, 0x0623a552U, 0x9eb810c3U, 0xb0b349b0U },
            new uint[] { 0x00000000U, 0x0475d0d0U, 0x9ed99c85U, 0xeb38c676U },
            new uint[] { 0x00000000U, 0x03a9c223U, 0x39d13bc1U, 0x66210097U },
            new uint[] { 0x00000000U, 0x0037fc1dU, 0x0a2e1b81U, 0xad2e0934U },
            new uint[] { 0x00000000U, 0x01d9ba0bU, 0xc2c6616eU, 0x99f61fb1U },
            new uint[] { 0x00000000U, 0x04d252d1U, 0x4770be54U, 0xe1924216U },
            new uint[] { 0x00000000U, 0x05e14fa3U, 0x2984e4bbU, 0xf44b0852U },
            new uint[] { 0x00000000U, 0x01331d73U, 0x6efc5ae7U, 0x15d94a44U },
            new uint[] { 0x00000000U, 0x0237918fU, 0x7f22b81aU, 0x60c0a20cU },
            new uint[] { 0x00000000U, 0x01fd9674U, 0x2d5f4d86U, 0x397037dfU },
            new uint[] { 0x00000000U, 0x06f43a40U, 0xf94160a9U, 0xcb8d0517U },
            new uint[] { 0x00000000U, 0x07e6be67U, 0x91e34fd4U, 0xcddd0a09U },
            new uint[] { 0x00000000U, 0x078130a2U, 0x3f4a4865U, 0x4723a676U },
            new uint[] { 0x00000000U, 0x0220808aU, 0xc0c0cb7cU, 0xae6eb809U },
            new uint[] { 0x00000000U, 0x00447e18U, 0xefa5fdefU, 0x152757daU },
            new uint[] { 0x00000000U, 0x05c7f78dU, 0xb183b94fU, 0xd8503c60U },
            new uint[] { 0x00000000U, 0x02d7f53dU, 0x6665bbddU, 0xe4eccd48U },
            new uint[] { 0x00000000U, 0x024d380bU, 0x56329fb2U, 0xf66e483bU },
            new uint[] { 0x00000000U, 0x00ca2684U, 0x2df273edU, 0x46b663e8U },
            new uint[] { 0x00000000U, 0x0128fb15U, 0x6e201978U, 0x7738a001U },
            new uint[] { 0x00000000U, 0x02b238fcU, 0x38150390U, 0xf005895cU },
            new uint[] { 0x00000000U, 0x015c7249U, 0x1f96ea8fU, 0x16a9bfd0U },
            new uint[] { 0x00000000U, 0x035aa852U, 0x05337a3aU, 0xaef4ae13U },
            new uint[] { 0x00000000U, 0x050c5694U, 0x6a713ff4U, 0x9527b642U },
            new uint[] { 0x00000000U, 0x0086172cU, 0x31c465c1U, 0x51ec03acU },
            new uint[] { 0x00000000U, 0x0779a520U, 0xc0bf7010U, 0x99ed9758U },
            new uint[] { 0x00000000U, 0x03f4e062U, 0xa192d4e0U, 0xac1b7000U },
            new uint[] { 0x00000000U, 0x01b49f2bU, 0x968fef26U, 0x6f83cf43U },
            new uint[] { 0x00000000U, 0x05fd9676U, 0x2d5f0d86U, 0x39703fdfU },
            new uint[] { 0x00000000U, 0x03f70c11U, 0x862c1e66U, 0x62bea584U },
            new uint[] { 0x00000000U, 0x05033659U, 0x7f6d7e4fU, 0xa9332093U },
            new uint[] { 0x00000000U, 0x05d91b92U, 0xd5e23e62U, 0xfa662669U },
            new uint[] { 0x00000000U, 0x06f6ceddU, 0x1df72062U, 0xcdab04daU },
            new uint[] { 0x00000000U, 0x06cd380bU, 0x56329f36U, 0xf66e481bU },
            new uint[] { 0x00000000U, 0x04d6a357U, 0x6afb83f9U, 0x4055afe2U },
            new uint[] { 0x00000000U, 0x072c90e3U, 0xbc112c39U, 0x8b6be9e1U },
            new uint[] { 0x00000000U, 0x0278a6d4U, 0x121545c3U, 0x6e5399a9U },
            new uint[] { 0x00000000U, 0x045c5a83U, 0xd6a33ea2U, 0x20efbb87U },
            new uint[] { 0x00000000U, 0x011418e4U, 0xe788b4a3U, 0x3d6825b4U },
            new uint[] { 0x00000000U, 0x0109dc1cU, 0x7f1572a6U, 0x1c7738c0U },
            new uint[] { 0x00000000U, 0x02ec935bU, 0x6eb8f842U, 0x8c0d2709U },
            new uint[] { 0x00000000U, 0x03355bceU, 0xa594f737U, 0x34a84f2bU },
            new uint[] { 0x00000000U, 0x04ac0a43U, 0x416ba451U, 0xc6eb45d5U },
            new uint[] { 0x00000000U, 0x05c67010U, 0x67834e19U, 0x5391d58aU },
            new uint[] { 0x00000000U, 0x07a198ebU, 0x6a30b03fU, 0x4aba93a3U },
            new uint[] { 0x00000000U, 0x036d11ddU, 0x2125cacbU, 0x099e7ce4U },
            new uint[] { 0x00000000U, 0x0531b5e5U, 0xe3d9862fU, 0xdf5733ffU },
            new uint[] { 0x00000000U, 0x02e586c3U, 0x503efb2aU, 0x54844d10U },
            new uint[] { 0x00000000U, 0x0788f883U, 0x4243c07eU, 0x4f66ec05U },
            new uint[] { 0x00000000U, 0x00fdda9bU, 0x27dc6964U, 0xeb986addU },
            new uint[] { 0x00000000U, 0x07e5c35eU, 0x3852864eU, 0x8152e81aU },
            new uint[] { 0x00000000U, 0x0529a219U, 0x814f560aU, 0xf99171a6U },
            new uint[] { 0x00000000U, 0x064c4eceU, 0x3e1e9dc6U, 0x2aeba898U },
            new uint[] { 0x00000000U, 0x03dd9c59U, 0x780c36a3U, 0x321d74b1U },
            new uint[] { 0x00000000U, 0x0132275dU, 0x6f5a25caU, 0x33e8fa16U },
            new uint[] { 0x00000000U, 0x03046642U, 0xbaca5fddU, 0xaaeb4b00U }
        };

        private static int Parity32(uint value)
        {
            uint bits = value;
            bits ^= bits >> 16;
            bits ^= bits >> 8;
            bits ^= bits >> 4;
            bits ^= bits >> 2;
            bits ^= bits >> 1;
            return (int)(bits & 1U);
        }

        /// <summary>Generates the 83 parity bits for a 91-bit message.</summary>
        public static bool[] ParityBits(bool[] messageBits)
        {
            ValidateMessage(messageBits);
            uint highLow = 0;
            uint lowHigh = 0;
            uint lowLow = 0;
            for (int bit = 0; bit < MessageBits; bit++)
            {
                if (!messageBits[bit])
                {
                    continue;
                }

                int position = MessageBits - 1 - bit;
                if (position >= 64)
                {
                    highLow |= 1U << (position - 64);
                }
                else if (position >= 32)
                {
                    lowHigh |= 1U << (position - 32);
                }
                else
                {
                    lowLow |= 1U << position;
                }
            }

            bool[] parity = new bool[ParityBitCount];
            for (int row = 0; row < ParityBitCount; row++)
            {
                uint[] generator = Generator[row];
                uint combined = (highLow & generator[1])
                    ^ (lowHigh & generator[2])
                    ^ (lowLow & generator[3]);
                parity[row] = Parity32(combined) != 0;
            }

            return parity;
        }

        /// <summary>Encodes a 91-bit message into a 174-bit systematic LDPC codeword.</summary>
        public static bool[] Encode(bool[] messageBits)
        {
            bool[] parity = ParityBits(messageBits);
            bool[] codeword = new bool[CodewordBits];
            for (int bit = 0; bit < MessageBits; bit++)
            {
                codeword[bit] = messageBits[bit];
            }

            for (int bit = 0; bit < ParityBitCount; bit++)
            {
                codeword[MessageBits + bit] = parity[bit];
            }

            return codeword;
        }

        /// <summary>Verifies all sparse parity-check rows of a 174-bit codeword.</summary>
        public static bool Verify(bool[] codewordBits)
        {
            if (codewordBits == null || codewordBits.Length != CodewordBits)
            {
                throw new ArgumentException("FT8 codeword must contain 174 bits.", nameof(codewordBits));
            }

            for (int rowIndex = 0; rowIndex < RowBits.Length; rowIndex++)
            {
                int[] row = RowBits[rowIndex];
                bool parity = false;
                for (int index = 0; index < row.Length; index++)
                {
                    if (codewordBits[row[index]])
                    {
                        parity = !parity;
                    }
                }

                if (parity)
                {
                    return false;
                }
            }

            return true;
        }

        private static void ValidateMessage(bool[] messageBits)
        {
            if (messageBits == null || messageBits.Length != MessageBits)
            {
                throw new ArgumentException("FT8 LDPC message must contain 91 bits.", nameof(messageBits));
            }
        }
    }
}
