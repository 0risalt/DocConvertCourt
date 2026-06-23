using System;

namespace DocConvertCourt
{
    public class ProgressState
    {
        public int CurrentStep { get; set; }
        public string? TempPdfPath { get; set; }
        public string? SourceFolder { get; set; }
        public string? SingleFilePath { get; set; }
        public bool IsSingleFile { get; set; }
        public string? TargetFolder { get; set; }
        public string? CaseNumberInput { get; set; }
        public DateTime LastUpdate { get; set; }
    }
}