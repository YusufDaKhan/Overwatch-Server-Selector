using System.IO;

namespace OverwatchServerSelector.Services
{
    public class GamePathService
    {
        public static bool IsValidOverwatchExe(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return false;
            }

            string fileName = Path.GetFileName(path);
            return fileName.Equals("Overwatch.exe", StringComparison.OrdinalIgnoreCase)
                   && File.Exists(path);
        }

        public string? FindOverwatchExe(string? savedPath = null, IEnumerable<string>? additionalRoots = null)
        {
            if (IsValidOverwatchExe(savedPath))
            {
                return Path.GetFullPath(savedPath!);
            }

            var roots = new List<string>();

            void AddRoot(string? root)
            {
                if (!string.IsNullOrWhiteSpace(root))
                {
                    roots.Add(root);
                }
            }

            AddRoot(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
            AddRoot(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles));

            if (additionalRoots is not null)
            {
                foreach (var root in additionalRoots)
                {
                    AddRoot(root);
                }
            }

            string[] relativeCandidates =
            [
                Path.Combine("Overwatch", "_retail_", "Overwatch.exe"),
                Path.Combine("Steam", "steamapps", "common", "Overwatch", "Overwatch.exe"),
                Path.Combine("SteamLibrary", "steamapps", "common", "Overwatch", "Overwatch.exe"),
                Path.Combine("Overwatch", "Overwatch.exe")
            ];

            foreach (var root in roots.Distinct(StringComparer.OrdinalIgnoreCase))
            {

                foreach (var relative in relativeCandidates)
                {
                    string candidate = Path.Combine(root, relative);

                    if (IsValidOverwatchExe(candidate))
                    {
                        try
                        {
                            return Path.GetFullPath(candidate);
                        }
                        catch (Exception ex) when (ex is IOException
                                                      or UnauthorizedAccessException
                                                      or ArgumentException)
                        {

                        }
                    }

                }

            }


            return null;
        }
    }
}
