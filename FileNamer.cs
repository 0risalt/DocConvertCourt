using System;
using System.IO;

namespace DocConvertCourt
{
    public class FileNamer
    {
        private string targetFolder;

        public void SetTargetFolder(string folder) => targetFolder = folder;

        /// <summary>
        /// Генерирует имя файла по шаблону: А19-{номер}-{год} ИСК.pdf
        /// Входной номер может содержать слеш (например, "15515/2026").
        /// Слеш заменяется на дефис для безопасности имени файла.
        /// </summary>
        public string GenerateFileName(string caseNumberWithSlash)
        {
            // Заменяем '/' на '-'
            string safeNumber = caseNumberWithSlash.Replace('/', '-');
            return $"{safeNumber} ИСК.pdf";
        }

        // Альтернативно, если передаётся только номер и год отдельно
        public string GenerateFileName(int caseNumber, int year)
        {
            return $"А19-{caseNumber}-{year} ИСК.pdf";
        }

        public string GetUniqueFilePath(string desiredPath)
        {
            string dir = Path.GetDirectoryName(desiredPath);
            string name = Path.GetFileNameWithoutExtension(desiredPath);
            string ext = Path.GetExtension(desiredPath);
            int counter = 1;
            string newPath = desiredPath;
            while (File.Exists(newPath))
            {
                newPath = Path.Combine(dir, $"{name}_{counter}{ext}");
                counter++;
            }
            return newPath;
        }
    }
}