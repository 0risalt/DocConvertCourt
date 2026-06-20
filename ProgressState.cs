using System;

namespace DocConvertCourt
{
    [Serializable]
    public class ProgressState
    {
        public int CurrentStep { get; set; } // 0=начало, 1=после объединения, 2=после автоочистки, 3=после ручной чистки, 4=после сохранения
        public string TempPdfPath { get; set; }
        public string SourceFolder { get; set; }      // для нескольких файлов
        public string SingleFilePath { get; set; }    // для одного файла
        public bool IsSingleFile { get; set; }        // флаг, что был выбран один файл
        public string TargetFolder { get; set; }
        public string CaseNumberInput { get; set; }
        public DateTime LastUpdate { get; set; }
    }
}