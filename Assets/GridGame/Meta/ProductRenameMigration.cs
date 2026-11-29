using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.Shared.Core;

namespace Convergence.Meta
{
    /// <summary>What <see cref="ProductRenameMigration.Run"/> did.</summary>
    public sealed class ProductRenameResult
    {
        /// <summary>False when there was nothing to do; <see cref="Reason"/> says why.</summary>
        public bool Ran;
        public string Reason;
        /// <summary>The old data folder it copied from.</summary>
        public string From;
        /// <summary>Files copied, relative to the data folder (e.g. <c>Profiles/Default/Saves/slot1.json</c>).</summary>
        public readonly List<string> Copied = new List<string>();
        /// <summary>Files left alone because the new folder already had one by that name.</summary>
        public readonly List<string> Skipped = new List<string>();
    }

    /// <summary>
    /// GG-T2248: on Windows, Unity's persistentDataPath is <c>LocalLow\&lt;companyName&gt;\&lt;productName&gt;</c>, so when
    /// productName changes from <see cref="OldProductName"/> the player's data is left in the old sibling folder. On the
    /// first launch under the new name this copies its <see cref="Folders"/> across: Profiles is copied into a staging
    /// folder, every file checked against its source, then renamed into place, so a crash never leaves a half-copied
    /// Profiles that would stop the next launch from trying again; the other folders merge in, keeping any file the new
    /// folder already has. The old folder is never changed or deleted. A marker file records the run so it happens once.
    /// Android and iOS key their data by package/bundle id, not productName, so the old folder never exists there.
    /// </summary>
    public static class ProductRenameMigration
    {
        public const string OldProductName = "GridGame";
        public const string MarkerFile = "migrated-from-" + OldProductName + ".txt";
        /// <summary>Profiles first; Telemetry (GameTelemetry), Diagnostics (CrashReporter) and feedback (FeedbackNotes).</summary>
        public static readonly string[] Folders = { ProfileStore.FolderName, "Telemetry", "Diagnostics", "feedback" };
        private const string StagingSuffix = ".migrating";

        /// <summary>The old product's data folder beside <paramref name="dataPath"/>, or null when this already is it.</summary>
        public static string OldDataPath(string dataPath)
        {
            if (string.IsNullOrEmpty(dataPath)) return null;
            var full = Path.GetFullPath(dataPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (string.Equals(Path.GetFileName(full), OldProductName, StringComparison.OrdinalIgnoreCase)) return null;
            var parent = Path.GetDirectoryName(full);
            return parent == null ? null : Path.Combine(parent, OldProductName);
        }

        public static ProductRenameResult Run(string dataPath) => Run(dataPath, OldDataPath(dataPath));

        public static ProductRenameResult Run(string dataPath, string oldPath)
        {
            var result = new ProductRenameResult { From = oldPath };
            if (oldPath == null) return Skip(result, "this is the old product's folder");
            if (!Directory.Exists(oldPath)) return Skip(result, "no old folder");
            if (File.Exists(Path.Combine(dataPath, MarkerFile))) return Skip(result, "already migrated");
            string profiles = Path.Combine(dataPath, ProfileStore.FolderName);
            if (HasEntries(profiles)) return Skip(result, "the new folder already has profiles");
            if (!HasEntries(Path.Combine(oldPath, ProfileStore.FolderName))) return Skip(result, "the old folder has no profiles");

            Directory.CreateDirectory(dataPath);
            string staging = profiles + StagingSuffix;
            if (Directory.Exists(staging)) Directory.Delete(staging, true); // an earlier run that crashed mid-copy
            CopyTree(Path.Combine(oldPath, ProfileStore.FolderName), staging, ProfileStore.FolderName, result);
            if (Directory.Exists(profiles)) Directory.Delete(profiles); // empty (HasEntries above), so it can be replaced
            Directory.Move(staging, profiles);

            foreach (var folder in Folders.Skip(1))
            {
                string from = Path.Combine(oldPath, folder);
                if (Directory.Exists(from)) CopyTree(from, Path.Combine(dataPath, folder), folder, result);
            }

            File.WriteAllLines(Path.Combine(dataPath, MarkerFile),
                new[] { "Copied from " + oldPath + " (GG-T2248):" }.Concat(result.Copied));
            result.Ran = true;
            return result;
        }

        /// <summary>Copies every file under <paramref name="from"/> into <paramref name="to"/> (through a temp name, then
        /// checked for the source's length), keeping files <paramref name="to"/> already has. Throws on a bad copy.</summary>
        private static void CopyTree(string from, string to, string label, ProductRenameResult result)
        {
            foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string rel = file.Substring(from.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string target = Path.Combine(to, rel);
                string name = label + "/" + rel.Replace('\\', '/');
                if (File.Exists(target)) { result.Skipped.Add(name); continue; }
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                string tmp = target + StagingSuffix;
                File.Copy(file, tmp, true);
                if (new FileInfo(tmp).Length != new FileInfo(file).Length)
                {
                    File.Delete(tmp);
                    throw new IOException("copy of " + name + " came out a different size");
                }
                File.Move(tmp, target);
                File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(file)); // keeps "Continue" on the same slot
                result.Copied.Add(name);
            }
        }

        private static bool HasEntries(string dir) => Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any();

        private static ProductRenameResult Skip(ProductRenameResult r, string reason)
        {
            r.Reason = reason;
            return r;
        }

        /// <summary>The registry value name Unity's Windows PlayerPrefs stores <paramref name="key"/> under
        /// (<c>key_h&lt;hash&gt;</c> in <c>HKCU\Software\&lt;companyName&gt;\&lt;productName&gt;</c>).</summary>
        public static string PrefValueName(string key) => key + "_h" + PrefHash(key);

        /// <summary>Unity's PlayerPrefs name hash: djb2 with xor, over the key's UTF-16 chars.</summary>
        public static uint PrefHash(string key)
        {
            uint h = 5381;
            foreach (char c in key) h = unchecked(h * 33) ^ c;
            return h;
        }

        /// <summary>The value from <c>reg query ... /v NAME</c> output when it is a REG_DWORD, else null.</summary>
        public static int? ParseRegDword(string regQueryOutput)
        {
            if (string.IsNullOrEmpty(regQueryOutput)) return null;
            foreach (var line in regQueryOutput.Split('\n'))
            {
                var parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                int at = Array.IndexOf(parts, "REG_DWORD");
                if (at < 0 || at + 1 >= parts.Length) continue;
                var hex = parts[at + 1].Trim();
                if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) hex = hex.Substring(2);
                if (uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var v)) return unchecked((int)v);
            }
            return null;
        }
    }
}
