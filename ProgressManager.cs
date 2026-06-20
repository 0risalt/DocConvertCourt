using System.IO;
using System.Text.Json;

namespace DocConvertCourt
{
    public static class ProgressManager
    {
        private static readonly string ProgressFile = "progress.json";

        public static void SaveProgress(ProgressState state)
        {
            var json = JsonSerializer.Serialize(state);
            File.WriteAllText(ProgressFile, json);
        }

        public static ProgressState LoadProgress()
        {
            if (!File.Exists(ProgressFile)) return null;
            var json = File.ReadAllText(ProgressFile);
            return JsonSerializer.Deserialize<ProgressState>(json);
        }

        public static void ClearProgress()
        {
            if (File.Exists(ProgressFile)) File.Delete(ProgressFile);
        }
    }
}