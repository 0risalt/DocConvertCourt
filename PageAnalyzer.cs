using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using iTextSharp.text.pdf;
using iTextSharp.text.pdf.parser;
using PdfiumViewer;

namespace DocConvertCourt
{
    public class PageAnalyzer
    {
        /// <summary>
        /// Проверяет, содержит ли страница PDF какой-либо текст.
        /// </summary>
        public bool IsPageEmpty(string pdfPath, int pageNumber = 1)
        {
            using (var reader = new PdfReader(pdfPath))
            {
                if (pageNumber < 1 || pageNumber > reader.NumberOfPages)
                    return true;
                string text = PdfTextExtractor.GetTextFromPage(reader, pageNumber, new SimpleTextExtractionStrategy());
                return string.IsNullOrWhiteSpace(text);
            }
        }

        /// <summary>
        /// Возвращает список индексов пустых страниц (0‑based) в PDF.
        /// </summary>
        public List<int> GetEmptyPages(string pdfPath)
        {
            var empty = new List<int>();
            using (var reader = new PdfReader(pdfPath))
            {
                for (int i = 1; i <= reader.NumberOfPages; i++)
                {
                    string text = PdfTextExtractor.GetTextFromPage(reader, i, new SimpleTextExtractionStrategy());
                    if (string.IsNullOrWhiteSpace(text))
                        empty.Add(i - 1);
                }
            }
            return empty;
        }

        /// <summary>
        /// Извлекает заголовок документа из первой страницы PDF (первые 100 символов первой строки).
        /// </summary>
        public string GetDocumentTitle(string pdfPath)
        {
            try
            {
                using (var reader = new PdfReader(pdfPath))
                {
                    if (reader.NumberOfPages == 0)
                        return "Документ";
                    string firstPageText = PdfTextExtractor.GetTextFromPage(reader, 1, new SimpleTextExtractionStrategy());
                    if (string.IsNullOrWhiteSpace(firstPageText))
                        return "Документ";
                    var lines = firstPageText.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
                    if (lines.Length > 0)
                    {
                        string firstLine = lines[0].Trim();
                        if (firstLine.Length > 100)
                            firstLine = firstLine.Substring(0, 100);
                        return firstLine;
                    }
                    return "Документ";
                }
            }
            catch
            {
                return "Документ";
            }
        }
    }
}