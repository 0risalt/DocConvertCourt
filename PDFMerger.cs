using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using iTextSharp.text;
using iTextSharp.text.pdf;

namespace DocConvertCourt
{
    public class PDFMerger
    {
        public string Merge(string sourceFolder, Func<string, int, bool> onFileError)
        {
            var pdfFiles = Directory.GetFiles(sourceFolder, "*.pdf")
                .OrderBy(f => File.GetCreationTime(f))
                .ToList();
            return MergeFiles(pdfFiles, onFileError);
        }

        public string MergeFiles(List<string> filePaths, Func<string, int, bool> onFileError)
        {
            if (filePaths == null || filePaths.Count == 0)
                throw new Exception("Список файлов для объединения пуст.");

            string tempFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".pdf");

            using (var outputStream = new FileStream(tempFile, FileMode.Create))
            {
                var document = new Document();
                var copy = new PdfCopy(document, outputStream);
                document.Open();

                foreach (var filePath in filePaths)
                {
                    if (!IsPdfFile(filePath))
                    {
                        Logger.Instance.Warning($"Файл не является PDF: {filePath}");
                        if (!onFileError(filePath, filePaths.IndexOf(filePath)))
                            throw new Exception($"Обработка отменена пользователем из-за неверного формата файла {filePath}");
                        continue;
                    }

                    try
                    {
                        using (var reader = new PdfReader(filePath))
                        {
                            for (int p = 1; p <= reader.NumberOfPages; p++)
                            {
                                copy.AddPage(copy.GetImportedPage(reader, p));
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Instance.Error($"Ошибка при открытии файла {filePath}: {ex.Message}");
                        if (!onFileError(filePath, filePaths.IndexOf(filePath)))
                            throw new Exception($"Обработка отменена пользователем из-за ошибки в файле {filePath}", ex);
                    }
                }

                document.Close();
            }
            return tempFile;
        }

        private bool IsPdfFile(string filePath)
        {
            try
            {
                using (var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read))
                {
                    byte[] buffer = new byte[4];
                    fs.Read(buffer, 0, 4);
                    string header = System.Text.Encoding.ASCII.GetString(buffer);
                    return header.StartsWith("%PDF");
                }
            }
            catch { return false; }
        }
    }
}