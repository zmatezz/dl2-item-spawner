using System;
using System.Collections.Generic;
using System.Globalization;

namespace DL2ItemSpawner
{
    internal static class AobScanner
    {
        public struct Pattern
        {
            public byte[] Bytes;
            public bool[] Mask; // true = must match, false = wildcard
            public int Length { get { return Bytes.Length; } }
        }

        public static Pattern Parse(string patternText)
        {
            string[] tokens = patternText.Trim().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            byte[] bytes = new byte[tokens.Length];
            bool[] mask = new bool[tokens.Length];

            for (int i = 0; i < tokens.Length; i++)
            {
                string t = tokens[i];
                if (t == "??" || t == "?")
                {
                    bytes[i] = 0;
                    mask[i] = false;
                }
                else
                {
                    bytes[i] = byte.Parse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    mask[i] = true;
                }
            }

            return new Pattern { Bytes = bytes, Mask = mask };
        }

        /// <summary>
        /// Scans a module's executable memory region for an AOB pattern.
        /// Reads in chunks with overlap to avoid missing boundary matches.
        /// </summary>
        public static List<long> ScanModule(IntPtr hProcess, long baseAddress, long moduleSize, string patternText, int maxResults = 4)
        {
            Pattern pat = Parse(patternText);
            var results = new List<long>();
            if (pat.Length == 0 || moduleSize <= 0)
                return results;

            const int chunkSize = 0x100000; // 1 MB chunks
            int overlap = Math.Max(0, pat.Length - 1);
            byte[] buffer = new byte[chunkSize + overlap];

            long offset = 0;
            while (offset < moduleSize && results.Count < maxResults)
            {
                int toRead = (int)Math.Min(buffer.Length, moduleSize - offset);
                if (toRead < pat.Length)
                    break;

                IntPtr bytesReadPtr;
                if (NativeMethods.ReadProcessMemory(hProcess, new IntPtr(baseAddress + offset), buffer, toRead, out bytesReadPtr))
                {
                    int readLen = bytesReadPtr.ToInt32();
                    int limit = readLen - pat.Length;
                    byte first = pat.Bytes[0];
                    bool firstMask = pat.Mask[0];

                    for (int i = 0; i <= limit; i++)
                    {
                        if (firstMask && buffer[i] != first)
                            continue;

                        bool matched = true;
                        for (int j = 1; j < pat.Length; j++)
                        {
                            if (pat.Mask[j] && buffer[i + j] != pat.Bytes[j])
                            {
                                matched = false;
                                break;
                            }
                        }

                        if (matched)
                        {
                            results.Add(baseAddress + offset + i);
                            if (results.Count >= maxResults)
                                break;
                        }
                    }
                }

                offset += chunkSize;
            }

            return results;
        }
    }
}
