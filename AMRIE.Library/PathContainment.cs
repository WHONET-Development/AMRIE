using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace AMRIE.Library
{
    /// <summary>
    ///     Enforces directory containment and rejects path traversal, reparse points, and disallowed UNC paths.
    /// </summary>
    internal static class PathContainment
    {
        public static string ResolveWithinDirectory(string baseDirectory, string candidatePath, bool allowUnc = false)
        {
            if (string.IsNullOrWhiteSpace(baseDirectory) || baseDirectory.IndexOf('\0') >= 0)
            {
                throw new ArgumentException("A valid base directory is required.", nameof(baseDirectory));
            }

            if (string.IsNullOrWhiteSpace(candidatePath) || candidatePath.IndexOf('\0') >= 0)
            {
                throw new ArgumentException("A valid path is required.", nameof(candidatePath));
            }

            if (!allowUnc && (IsUncPath(baseDirectory) || IsUncPath(candidatePath)))
            {
                throw new UnauthorizedAccessException("UNC paths are not permitted in this context.");
            }

            string baseFull = Path.GetFullPath(baseDirectory)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

            if (!allowUnc && IsUncPath(baseFull))
            {
                throw new UnauthorizedAccessException("UNC base directories are not permitted in this context.");
            }

            string combined = Path.IsPathRooted(candidatePath)
                ? candidatePath
                : Path.Combine(baseFull, candidatePath);
            string candidateFull = Path.GetFullPath(combined);

            if (!allowUnc && IsUncPath(candidateFull))
            {
                throw new UnauthorizedAccessException("Resolved path escapes to a UNC location.");
            }

            if (!candidateFull.StartsWith(baseFull, StringComparison.OrdinalIgnoreCase) || candidateFull.Length <= baseFull.Length)
            {
                throw new UnauthorizedAccessException(string.Format(CultureInfo.InvariantCulture, "Path '{0}' escapes base directory '{1}'.", candidatePath, baseDirectory));
            }

            VerifyNoReparsePointsWithinBase(baseFull, candidateFull);
            return candidateFull;
        }

        private static bool IsUncPath(string path)
        {
            return path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal);
        }

        private static void VerifyNoReparsePointsWithinBase(string baseFullWithTrailingSlash, string candidateFull)
        {
            string relative = candidateFull.Substring(baseFullWithTrailingSlash.Length);
            string[] segments = relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);
            string current = baseFullWithTrailingSlash.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            foreach (string segment in segments)
            {
                current = Path.Combine(current, segment);
                if (Directory.Exists(current) || File.Exists(current))
                {
                    FileAttributes attrs = File.GetAttributes(current);
                    if ((attrs & FileAttributes.ReparsePoint) != 0)
                    {
                        throw new UnauthorizedAccessException(string.Format(CultureInfo.InvariantCulture, "Reparse point detected along path '{0}'.", current));
                    }
                }
            }
        }
    }

    internal static class SafeFileName
    {
        private static readonly HashSet<char> s_invalidChars = BuildInvalidChars();
        private static readonly HashSet<string> s_reservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        };

        public static string SanitizeSegment(string rawSegment, string fallback = "_")
        {
            string safeFallback = string.IsNullOrWhiteSpace(fallback) ? "_" : fallback;
            if (string.IsNullOrWhiteSpace(rawSegment))
            {
                return safeFallback;
            }

            StringBuilder sb = new(rawSegment.Length);
            foreach (char c in rawSegment)
            {
                if (c < 32 || c == 127 || s_invalidChars.Contains(c))
                {
                    sb.Append('_');
                }
                else
                {
                    sb.Append(c);
                }
            }

            string cleaned = sb.ToString();
            while (cleaned.Contains(".."))
            {
                cleaned = cleaned.Replace("..", "_");
            }

            cleaned = cleaned.Trim().TrimEnd('.', ' ');
            if (string.IsNullOrWhiteSpace(cleaned))
            {
                return safeFallback;
            }

            int dotIndex = cleaned.IndexOf('.');
            string stem = dotIndex >= 0 ? cleaned.Substring(0, dotIndex) : cleaned;
            if (s_reservedDeviceNames.Contains(stem))
            {
                cleaned = "_" + cleaned;
            }

            return cleaned;
        }

        private static HashSet<char> BuildInvalidChars()
        {
            HashSet<char> set = [.. Path.GetInvalidFileNameChars()];
            set.Add('/');
            set.Add('\\');
            set.Add(':');
            set.Add('*');
            set.Add('?');
            set.Add('"');
            set.Add('<');
            set.Add('>');
            set.Add('|');
            return set;
        }
    }
}

