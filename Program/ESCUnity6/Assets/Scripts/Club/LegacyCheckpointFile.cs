using System.IO;
using System.Threading;

namespace ESportsClub.Club
{
    internal static class LegacyCheckpointFile
    {
        // The caller holds the slot lock. Windows can briefly refuse an atomic replacement
        // while a reader still has the previous generation open without delete sharing.
        internal static void Replace(string temporary, string path, string previous, bool previousReleaseSave)
        {
            string backup = path + ".pre-release.bak";
            string keep = !previousReleaseSave && !File.Exists(backup) ? backup : null;
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    File.Replace(temporary, path, keep);
                    return;
                }
                catch (IOException) when (attempt < 3 && Path.DirectorySeparatorChar == '\\')
                {
                    Thread.Sleep(10 << attempt);
                    // Never fall back to deleting the target. A changed slot or a partially
                    // completed replacement must be reloaded before any new write.
                    if (!File.Exists(temporary) || !File.Exists(path) ||
                        keep != null && File.Exists(keep) || File.ReadAllText(path) != previous)
                        throw;
                }
            }
        }
    }
}
