using System;
using System.IO;

namespace Convergence.Meta
{
    /// <summary>
    /// GG-T3771: the files outside the profiles folder that Delete all game data erases (<c>GameApp.DeleteAllData</c>), and the
    /// words its two questions use. Pure file work on the folders it is given, so tests run it on temp ones.
    /// <para>Unity's own <c>Player.log</c> (Windows) is held open by the engine until the game closes, so it can't be erased
    /// here. <see cref="Run"/> leaves <see cref="LogMarker"/> beside it instead; Unity renames that log to
    /// <c>Player-prev.log</c> on the next start, and <see cref="FinishLogs"/> erases it then.</para>
    /// </summary>
    public static class GameDataErase
    {
        /// <summary>Everything the game writes in its data folder besides Profiles: the error log (CrashReporter), the battle
        /// records (BattleScreen), and what only development and playtest builds write (telemetry, walkthrough notes,
        /// automation screenshots). "Saves" is the pre-profile folder.</summary>
        public static readonly string[] Folders = { "Diagnostics", "battle-records", "Telemetry", "feedback", "artifacts", LegacySaveMigration.LegacyFolderName };
        /// <summary>In the temp folder: Unity's Windows crash reports and the bots' throwaway profiles.</summary>
        public static readonly string[] TempFolders = { "Crashes", "ThrowawayProfiles" };
        public const string PlayerLog = "Player.log", PreviousPlayerLog = "Player-prev.log";
        public const string LogMarker = "erase-previous-log.txt";

        /// <summary>Erases all of it. True when nothing is left except an open <see cref="PlayerLog"/>; each path that couldn't be
        /// erased goes to <paramref name="failed"/>.</summary>
        public static bool Run(string dataPath, string tempPath, Action<string, Exception> failed = null)
        {
            bool ok = true;
            foreach (var folder in Folders) ok &= Remove(Path.Combine(dataPath, folder), failed);
            if (Directory.Exists(dataPath))
                foreach (var dir in Directory.GetDirectories(dataPath, LegacySaveMigration.MigratedFolderName + "*")) ok &= Remove(dir, failed);
            if (!string.IsNullOrEmpty(tempPath))
                foreach (var folder in TempFolders) ok &= Remove(Path.Combine(tempPath, folder), failed);
            ok &= Remove(Path.Combine(dataPath, PreviousPlayerLog), failed);
            // Emptied, not deleted: the file's presence is what stops the old folder being copied in again.
            ok &= Try(Path.Combine(dataPath, ProductRenameMigration.MarkerFile), p => { if (File.Exists(p)) File.WriteAllText(p, ""); }, failed);
            if (File.Exists(Path.Combine(dataPath, PlayerLog))) ok &= Try(Path.Combine(dataPath, LogMarker), p => File.WriteAllText(p, ""), failed);
            return ok;
        }

        /// <summary>At start-up: erases the log of the run that asked for it. False (and asked again next start) when it is
        /// still held.</summary>
        public static bool FinishLogs(string dataPath, Action<string, Exception> failed = null)
        {
            var marker = Path.Combine(dataPath, LogMarker);
            return !File.Exists(marker) || Remove(Path.Combine(dataPath, PreviousPlayerLog), failed) && Remove(marker, failed);
        }

        /// <summary>Deletes a file or a whole folder; true when it is gone or was never there.</summary>
        public static bool Remove(string path, Action<string, Exception> failed = null) => Try(path, p =>
        {
            if (Directory.Exists(p)) Directory.Delete(p, true);
            else if (File.Exists(p)) File.Delete(p);
        }, failed);

        private static bool Try(string path, Action<string> act, Action<string, Exception> failed)
        {
            try { act(path); return true; }
            catch (Exception e) { failed?.Invoke(path, e); return false; }
        }

        /// <summary>The first question's ui: id: cloud copies are named only when this device has a cloud to erase them from.</summary>
        public static string AskId(bool cloud) => cloud ? "settings/delete-all-ask" : "settings/delete-all-ask-device";

        /// <summary>The second question's ui: id: purchases and refunds only while the product sells something
        /// (<see cref="Features.Monetized"/>).</summary>
        public static string LastAskId => Features.Monetized ? "settings/delete-all-ask-paid" : "settings/delete-all-ask-last";
    }
}
