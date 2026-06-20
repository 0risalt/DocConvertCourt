using System;
using System.IO;
using System.Linq;

namespace DocConvertCourt
{
    public class Logger
    {
        private static Logger? _instance;
        private readonly string logPath;
        private const int MaxLogAgeDays = 30;

        private Logger()
        {
            logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DocConvert.log");
            CleanOldLogs();
        }

        public static Logger Instance => _instance ??= new Logger();

        public void Info(string message) => Write("INFO", message);
        public void Error(string message) => Write("ERROR", message);
        public void Warning(string message) => Write("WARN", message);

        private void Write(string level, string message)
        {
            try
            {
                string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} [{level}] {message}";
                File.AppendAllText(logPath, line + Environment.NewLine);
            }
            catch { /* игнорируем ошибки записи */ }
        }

        private void CleanOldLogs()
        {
            try
            {
                if (!File.Exists(logPath)) return;
                var lines = File.ReadAllLines(logPath).ToList();
                var cutoff = DateTime.Now.AddDays(-MaxLogAgeDays);
                var filtered = lines.Where(line =>
                {
                    try
                    {
                        var dateStr = line.Substring(0, 10);
                        if (DateTime.TryParse(dateStr, out var date))
                            return date >= cutoff;
                        return true;
                    }
                    catch { return true; }
                }).ToList();

                if (filtered.Count < lines.Count)
                {
                    File.WriteAllLines(logPath, filtered);
                }
            }
            catch { /* игнорируем ошибки */ }
        }
    }
}