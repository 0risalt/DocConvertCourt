using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace DocConvertCourt
{
    public class FolderMonitor
    {
        private FileSystemWatcher _watcher;
        private readonly MainWizardForm _mainForm;

        public FolderMonitor(MainWizardForm mainForm, string folderPath)
        {
            _mainForm = mainForm;
            _watcher = new FileSystemWatcher(folderPath)
            {
                Filter = "*.pdf",
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite,
                EnableRaisingEvents = true
            };
            _watcher.Created += OnFileCreated;
        }

        private async void OnFileCreated(object sender, FileSystemEventArgs e)
        {
            // Ждём завершения записи файла
            await Task.Delay(500);
            _mainForm.AddFileToProcessing(e.FullPath);
        }

        public void Dispose() => _watcher?.Dispose();
    }
}