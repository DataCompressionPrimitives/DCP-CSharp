using System;
using System.Collections.Generic;
using Dcp.Integrity;

namespace Dcp.Codecs
{
    /// <summary>HTTP header formatting, matching and rolling-hash coverage helpers for RFC 9842 shared dictionaries.</summary>
    public static class DictionaryTransportSupport
    {
        private const int WindowSize = 32;
        private const ulong RollingBase = 257UL;

        /// <summary>Builds the Available-Dictionary value :base64(sha256(dictionary)):.</summary>
        public static string AvailableDictionaryHeader(byte[] dictionary)
        {
            if (dictionary == null)
            {
                throw new ArgumentNullException(nameof(dictionary));
            }

            return ":" + Convert.ToBase64String(Sha256.Digest(dictionary)) + ":";
        }

        /// <summary>Returns whether an Available-Dictionary header carries the dictionary's digest.</summary>
        public static bool MatchesAvailableDictionary(string availableDictionaryHeader, byte[] dictionary)
        {
            if (availableDictionaryHeader == null)
            {
                throw new ArgumentNullException(nameof(availableDictionaryHeader));
            }

            if (dictionary == null)
            {
                throw new ArgumentNullException(nameof(dictionary));
            }

            string trimmed = availableDictionaryHeader.Trim();
            if (trimmed.Length < 2 || trimmed[0] != ':' || trimmed[trimmed.Length - 1] != ':')
            {
                return false;
            }

            try
            {
                byte[] advertised = Convert.FromBase64String(trimmed.Substring(1, trimmed.Length - 2));
                return Sha256.Matches(Sha256.Digest(dictionary), advertised);
            }
            catch (FormatException)
            {
                return false;
            }
        }

        /// <summary>Builds a simple Use-As-Dictionary header with a match pattern.</summary>
        public static string UseAsDictionaryHeader(string matchPattern)
        {
            if (matchPattern == null)
            {
                throw new ArgumentNullException(nameof(matchPattern));
            }

            if (matchPattern.Length == 0)
            {
                throw new ArgumentException("Match pattern must not be empty.", nameof(matchPattern));
            }

            if (matchPattern.IndexOf('"') >= 0)
            {
                throw new ArgumentException("Match pattern must not contain quotes.", nameof(matchPattern));
            }

            return "match=\"" + matchPattern + "\"";
        }

        /// <summary>Checks whether a Use-As-Dictionary header matches the requested path.</summary>
        public static bool UseAsDictionaryMatches(string useAsDictionaryHeader, string requestPath)
        {
            if (useAsDictionaryHeader == null)
            {
                throw new ArgumentNullException(nameof(useAsDictionaryHeader));
            }

            if (requestPath == null)
            {
                throw new ArgumentNullException(nameof(requestPath));
            }

            string pattern = ParseMatch(useAsDictionaryHeader);
            if (pattern == null)
            {
                return false;
            }

            if (pattern.Length > 0 && pattern[pattern.Length - 1] == '*')
            {
                return requestPath.StartsWith(pattern.Substring(0, pattern.Length - 1), StringComparison.Ordinal);
            }

            return requestPath == pattern;
        }

        /// <summary>Estimates how much of content is covered by rolling-hash windows present in dictionary.</summary>
        public static double DictionaryMatchRatio(byte[] dictionary, byte[] content)
        {
            if (dictionary == null)
            {
                throw new ArgumentNullException(nameof(dictionary));
            }

            if (content == null)
            {
                throw new ArgumentNullException(nameof(content));
            }

            if (dictionary.Length < WindowSize || content.Length < WindowSize)
            {
                return 0.0;
            }

            ulong basePower = 1UL;
            for (int index = 0; index < WindowSize - 1; index++)
            {
                basePower = unchecked(basePower * RollingBase);
            }

            HashSet<ulong> dictionaryHashes = new HashSet<ulong>();
            ulong rolling = 0UL;
            for (int index = 0; index < WindowSize; index++)
            {
                rolling = unchecked((rolling * RollingBase) + dictionary[index]);
            }

            dictionaryHashes.Add(rolling);
            for (int index = WindowSize; index < dictionary.Length; index++)
            {
                rolling = Slide(rolling, dictionary[index - WindowSize], dictionary[index], basePower);
                dictionaryHashes.Add(rolling);
            }

            rolling = 0UL;
            for (int index = 0; index < WindowSize; index++)
            {
                rolling = unchecked((rolling * RollingBase) + content[index]);
            }

            int matchedWindows = dictionaryHashes.Contains(rolling) ? 1 : 0;
            int totalWindows = 1;
            for (int index = WindowSize; index < content.Length; index++)
            {
                rolling = Slide(rolling, content[index - WindowSize], content[index], basePower);
                if (dictionaryHashes.Contains(rolling))
                {
                    matchedWindows++;
                }

                totalWindows++;
            }

            return (double)matchedWindows / totalWindows;
        }

        private static ulong Slide(ulong hash, byte outgoingByte, byte incomingByte, ulong basePower)
        {
            ulong outgoing = unchecked(basePower * outgoingByte);
            return unchecked(((hash - outgoing) * RollingBase) + incomingByte);
        }

        private static string ParseMatch(string header)
        {
            const string marker = "match=\"";
            int start = header.IndexOf(marker, StringComparison.Ordinal);
            if (start < 0)
            {
                return null;
            }

            int valueStart = start + marker.Length;
            int end = header.IndexOf('"', valueStart);
            if (end < 0)
            {
                return null;
            }

            return header.Substring(valueStart, end - valueStart);
        }
    }
}
