using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using iTextSharp.text.pdf;
using iTextSharp.text.pdf.parser;
using PdfiumViewer;
using SysPath = System.IO.Path;

namespace DocConvertCourt
{
    public partial class MainWizardForm : Form
    {
        private readonly PDFMerger merger = new PDFMerger();
        private readonly PageAnalyzer analyzer = new PageAnalyzer();
        private readonly FileNamer namer = new FileNamer();
        private readonly SettingsManager settings = new SettingsManager();

        private string? currentPdfPath;
        private string? finalPdfPath;
        private ProgressState? progress;

        private FolderMonitor? _monitor;
        private readonly List<string> _pendingFiles = new();
        private bool _isProcessing = false;
        private readonly object _fileLock = new();

        private PreviewForm? _activePreview;

        private PictureBox? pbGerb;
        private Label? lblTitle;
        private Label? lblStatus;
        private Button? btnStart;
        private Button? btnSettings;
        private Button? btnHistory;
        private Button? btnHelp;
        private Panel? headerPanel;
        private Panel? footerPanel;

        public MainWizardForm()
        {
            InitializeComponent();
            SetupCustomDesign();
            settings.Load();
            namer.SetTargetFolder(settings.TargetFolder ??
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop));
            CheckForSavedProgress();

            if (!string.IsNullOrEmpty(settings.DefaultSourceFolder) &&
                Directory.Exists(settings.DefaultSourceFolder))
            {
                _monitor = new FolderMonitor(this, settings.DefaultSourceFolder);
                Logger.Instance.Info($"Мониторинг входной папки {settings.DefaultSourceFolder} запущен");
            }
            else
            {
                Logger.Instance.Warning("Входная папка не задана, мониторинг не запущен");
            }
        }

        public void AddFileToProcessing(string filePath)
        {
            lock (_fileLock)
            {
                if (_activePreview != null && !_activePreview.IsDisposed)
                {
                    _activePreview.Invoke((MethodInvoker)(() =>
                    {
                        try
                        {
                            _activePreview.AppendPages(filePath);
                            _pendingFiles.Remove(filePath);
                            Logger.Instance.Info($"Файл {SysPath.GetFileName(filePath)} добавлен к текущему документу");
                        }
                        catch (Exception ex)
                        {
                            Logger.Instance.Error($"Ошибка при добавлении файла {filePath}: {ex.Message}");
                            MessageBox.Show($"Не удалось добавить файл: {ex.Message}", "Ошибка",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }));
                    return;
                }

                if (!_pendingFiles.Contains(filePath))
                {
                    _pendingFiles.Add(filePath);
                    Logger.Instance.Info($"Файл добавлен в ожидание: {SysPath.GetFileName(filePath)}");
                }
            }

            if (!_isProcessing)
            {
                _ = ProcessPendingFilesAsync();
            }
        }

        private async Task ProcessPendingFilesAsync()
        {
            if (_isProcessing) return;
            lock (_fileLock) { if (_pendingFiles.Count == 0) return; }

            _isProcessing = true;
            try
            {
                while (true)
                {
                    List<string> filesToProcess;
                    lock (_fileLock)
                    {
                        if (_pendingFiles.Count == 0) break;
                        filesToProcess = new List<string>(_pendingFiles);
                        _pendingFiles.Clear();
                    }

                    Logger.Instance.Info($"Начинаем обработку {filesToProcess.Count} файлов");
                    await StartProcessingWithFiles(filesToProcess);
                }
            }
            finally
            {
                _isProcessing = false;
                Logger.Instance.Info("Обработка завершена, мониторинг продолжается");
            }
        }

        private async Task StartProcessingWithFiles(List<string> filesToProcess)
        {
            string tempFolder = SysPath.Combine(SysPath.GetTempPath(), Guid.NewGuid().ToString());
            Directory.CreateDirectory(tempFolder);

            foreach (var file in filesToProcess)
            {
                string dest = SysPath.Combine(tempFolder, SysPath.GetFileName(file));
                File.Copy(file, dest, true);
            }

            progress = new ProgressState
            {
                SourceFolder = tempFolder,
                CurrentStep = 0,
                LastUpdate = DateTime.Now,
                IsSingleFile = (filesToProcess.Count == 1)
            };

            if (filesToProcess.Count == 1)
            {
                progress.SingleFilePath = SysPath.Combine(tempFolder, SysPath.GetFileName(filesToProcess[0]));
            }

            ProgressManager.SaveProgress(progress);
            await StartProcessing(tempFolder, isResume: false);

            try { Directory.Delete(tempFolder, true); }
            catch (Exception ex) { Logger.Instance.Warning($"Не удалось удалить временную папку: {ex.Message}"); }
        }

        private void SetupCustomDesign()
        {
            Color darkBlue = Color.FromArgb(26, 43, 76);
            Color gold = Color.FromArgb(196, 167, 71);

            this.Size = new Size(550, 460);
            this.MinimumSize = this.Size;
            this.MaximumSize = this.Size;
            this.BackColor = Color.White;
            this.Font = new System.Drawing.Font("Segoe UI", 10, System.Drawing.FontStyle.Regular);
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.StartPosition = FormStartPosition.CenterScreen;

            try
            {
                string iconPath = SysPath.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "gerb.ico");
                if (File.Exists(iconPath))
                    this.Icon = new Icon(iconPath);
            }
            catch { }

            headerPanel = new Panel { Dock = DockStyle.Top, Height = 100, BackColor = darkBlue };

            pbGerb = new PictureBox
            {
                SizeMode = PictureBoxSizeMode.Zoom,
                Location = new Point(20, 15),
                Size = new Size(70, 70),
                Image = LoadGerbImage()
            };
            headerPanel.Controls.Add(pbGerb);

            lblTitle = new Label
            {
                Text = "DocConvert‑Court\nАвтоматизированная обработка судебных документов",
                ForeColor = Color.White,
                BackColor = Color.Transparent,
                Font = new System.Drawing.Font("Segoe UI", 14, System.Drawing.FontStyle.Bold),
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Location = new Point(110, 20),
                Size = new Size(400, 60)
            };
            headerPanel.Controls.Add(lblTitle);
            Controls.Add(headerPanel);

            lblStatus = new Label
            {
                Text = "Готов к работе.\nФайлы, помещённые во входную папку, обрабатываются автоматически.",
                ForeColor = darkBlue,
                Font = new System.Drawing.Font("Segoe UI", 10, System.Drawing.FontStyle.Regular),
                TextAlign = ContentAlignment.MiddleCenter,
                Size = new Size(400, 70),
                Location = new Point(75, 120),
                BackColor = Color.Transparent
            };
            Controls.Add(lblStatus);

            int centerX = this.ClientSize.Width / 2;

            btnStart = new Button
            {
                Text = "Выбрать файлы вручную",
                FlatStyle = FlatStyle.Flat,
                BackColor = gold,
                ForeColor = Color.White,
                Font = new System.Drawing.Font("Segoe UI", 12, System.Drawing.FontStyle.Bold),
                Size = new Size(240, 50),
                Location = new Point(centerX - 120, 210),
                FlatAppearance = { BorderSize = 0 }
            };
            btnStart.Click += btnStart_Click;
            AttachButtonAnimation(btnStart);
            Controls.Add(btnStart);

            int buttonY = 280;
            int buttonWidth = 100;
            int spacing = 15;
            int totalWidth = 3 * buttonWidth + 2 * spacing;
            int startX = centerX - totalWidth / 2;

            btnSettings = new Button
            {
                Text = "Настройки",
                FlatStyle = FlatStyle.Flat,
                BackColor = darkBlue,
                ForeColor = Color.White,
                Font = new System.Drawing.Font("Segoe UI", 10, System.Drawing.FontStyle.Regular),
                Size = new Size(buttonWidth, 35),
                Location = new Point(startX, buttonY),
                FlatAppearance = { BorderColor = gold, BorderSize = 1 }
            };
            btnSettings.Click += BtnSettings_Click;
            AttachButtonAnimation(btnSettings);
            Controls.Add(btnSettings);

            btnHistory = new Button
            {
                Text = "История",
                FlatStyle = FlatStyle.Flat,
                BackColor = darkBlue,
                ForeColor = Color.White,
                Font = new System.Drawing.Font("Segoe UI", 10, System.Drawing.FontStyle.Regular),
                Size = new Size(buttonWidth, 35),
                Location = new Point(startX + buttonWidth + spacing, buttonY),
                FlatAppearance = { BorderColor = gold, BorderSize = 1 }
            };
            btnHistory.Click += BtnHistory_Click;
            AttachButtonAnimation(btnHistory);
            Controls.Add(btnHistory);

            btnHelp = new Button
            {
                Text = "?",
                FlatStyle = FlatStyle.Flat,
                BackColor = darkBlue,
                ForeColor = Color.White,
                Font = new System.Drawing.Font("Segoe UI", 10, System.Drawing.FontStyle.Bold),
                Size = new Size(buttonWidth, 35),
                Location = new Point(startX + 2 * (buttonWidth + spacing), buttonY),
                FlatAppearance = { BorderColor = gold, BorderSize = 1 }
            };
            btnHelp.Click += (s, e) => ShowHelp();
            AttachButtonAnimation(btnHelp);
            Controls.Add(btnHelp);

            footerPanel = new Panel { Dock = DockStyle.Bottom, Height = 35, BackColor = darkBlue };
            Label lblFooter = new Label
            {
                Text = "Арбитражный суд Иркутской области | © 2026",
                ForeColor = Color.FromArgb(200, 200, 210),
                Font = new System.Drawing.Font("Segoe UI", 9, System.Drawing.FontStyle.Italic),
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent
            };
            footerPanel.Controls.Add(lblFooter);
            Controls.Add(footerPanel);
        }

        private System.Drawing.Image? LoadGerbImage()
        {
            try
            {
                string path = SysPath.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "gerb.png");
                if (File.Exists(path))
                    return System.Drawing.Image.FromFile(path);
            }
            catch { }
            return null;
        }

        private void AttachButtonAnimation(Button btn)
        {
            var originalColor = btn.BackColor;
            var originalLocation = btn.Location;

            btn.MouseEnter += (s, e) =>
            {
                if (btn.BackColor != Color.FromArgb(196, 167, 71))
                    btn.BackColor = ControlPaint.Light(originalColor, 0.2f);
                else
                    btn.BackColor = Color.FromArgb(216, 187, 91);
                btn.Location = new Point(btn.Location.X, btn.Location.Y - 2);
            };

            btn.MouseLeave += (s, e) =>
            {
                btn.BackColor = originalColor;
                btn.Location = originalLocation;
            };

            btn.MouseDown += (s, e) => btn.Location = new Point(btn.Location.X, btn.Location.Y + 2);
            btn.MouseUp += (s, e) => btn.Location = originalLocation;
        }

        private void ShowHelp()
        {
            MessageBox.Show(
                "Инструкция по работе с программой:\n\n" +
                "1. Автоматический режим: поместите PDF-файлы во входную папку (указывается в настройках).\n" +
                "   Программа сама начнёт обработку, объединяя все новые файлы в один документ.\n" +
                "   Если новый файл поступает во время предпросмотра, он добавляется к текущему документу.\n" +
                "2. Ручной режим: нажмите «Выбрать файлы вручную» и укажите нужные PDF.\n" +
                "3. Если выбрано несколько файлов, они будут объединены в один документ.\n" +
                "4. Программа определит пустые страницы и переместит их в колонку «Удалённые».\n" +
                "5. В окне предпросмотра можно перемещать страницы между колонками (→ и ←).\n" +
                "   Двойной клик -- полноэкранный просмотр.\n" +
                "6. Сохраните документ (заполнив все поля) или сохраните и выгрузите на сайт.\n" +
                "7. Для автозагрузки укажите логин/пароль в «Настройки».\n\n" +
                "Esc -- выход из полноэкранного режима.",
                "Справка",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void BtnSettings_Click(object? sender, EventArgs e)
        {
            using (var form = new Form())
            {
                form.Text = "Настройки";
                form.Size = new Size(480, 460);
                form.StartPosition = FormStartPosition.CenterParent;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.MaximizeBox = false;
                form.MinimizeBox = false;

                int y = 15;

                var lblInput = new Label { Text = "Папка для исходных PDF (входная):", AutoSize = true, Location = new Point(15, y) };
                var txtInput = new TextBox { Location = new Point(15, y + 25), Width = 330, Text = settings.DefaultSourceFolder ?? "" };
                var btnBrowseInput = new Button { Text = "Обзор", Location = new Point(355, y + 23), Size = new Size(70, 25) };
                btnBrowseInput.Click += (s, ev) => { using (var dlg = new FolderBrowserDialog()) if (dlg.ShowDialog() == DialogResult.OK) txtInput.Text = dlg.SelectedPath; };
                form.Controls.Add(lblInput);
                form.Controls.Add(txtInput);
                form.Controls.Add(btnBrowseInput);

                y += 60;

                var lblOutput = new Label { Text = "Папка для сохранения (выходная):", AutoSize = true, Location = new Point(15, y) };
                var txtOutput = new TextBox { Location = new Point(15, y + 25), Width = 330, Text = settings.TargetFolder ?? "" };
                var btnBrowseOutput = new Button { Text = "Обзор", Location = new Point(355, y + 23), Size = new Size(70, 25) };
                btnBrowseOutput.Click += (s, ev) => { using (var dlg = new FolderBrowserDialog()) if (dlg.ShowDialog() == DialogResult.OK) txtOutput.Text = dlg.SelectedPath; };
                form.Controls.Add(lblOutput);
                form.Controls.Add(txtOutput);
                form.Controls.Add(btnBrowseOutput);

                y += 60;

                var lblTypes = new Label { Text = "Типы документов:", AutoSize = true, Location = new Point(15, y) };
                var lbTypes = new ListBox
                {
                    Location = new Point(15, y + 25),
                    Size = new Size(330, 100),
                    SelectionMode = SelectionMode.One
                };
                foreach (var type in settings.DocumentTypes)
                    lbTypes.Items.Add(type);

                var txtNewType = new TextBox { Location = new Point(15, y + 140), Width = 200 };
                var btnAddType = new Button { Text = "Добавить", Location = new Point(225, y + 138), Size = new Size(70, 25) };
                var btnRemoveType = new Button { Text = "Удалить", Location = new Point(300, y + 138), Size = new Size(70, 25) };

                btnAddType.Click += (s, ev) =>
                {
                    string newType = txtNewType.Text.Trim().ToUpper();
                    if (string.IsNullOrWhiteSpace(newType))
                    {
                        MessageBox.Show("Введите тип документа.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    if (settings.DocumentTypes.Contains(newType))
                    {
                        MessageBox.Show("Такой тип уже существует.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    settings.DocumentTypes.Add(newType);
                    settings.Save();
                    lbTypes.Items.Add(newType);
                    txtNewType.Clear();
                };

                btnRemoveType.Click += (s, ev) =>
                {
                    if (lbTypes.SelectedItem == null)
                    {
                        MessageBox.Show("Выберите тип для удаления.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        return;
                    }
                    string type = lbTypes.SelectedItem.ToString();
                    var result = MessageBox.Show($"Удалить тип \"{type}\"?", "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
                    if (result == DialogResult.Yes)
                    {
                        settings.DocumentTypes.Remove(type);
                        settings.Save();
                        lbTypes.Items.Remove(type);
                    }
                };

                form.Controls.Add(lblTypes);
                form.Controls.Add(lbTypes);
                form.Controls.Add(txtNewType);
                form.Controls.Add(btnAddType);
                form.Controls.Add(btnRemoveType);

                y += 180;

                var btnOk = new Button { Text = "OK", Location = new Point(170, y), Size = new Size(80, 30), DialogResult = DialogResult.OK };
                var btnCancel = new Button { Text = "Отмена", Location = new Point(270, y), Size = new Size(80, 30), DialogResult = DialogResult.Cancel };
                form.Controls.Add(btnOk);
                form.Controls.Add(btnCancel);

                if (form.ShowDialog() == DialogResult.OK)
                {
                    settings.DefaultSourceFolder = txtInput.Text;
                    settings.TargetFolder = txtOutput.Text;
                    settings.Save();
                    namer.SetTargetFolder(settings.TargetFolder);

                    if (_monitor != null)
                    {
                        _monitor.Dispose();
                        _monitor = null;
                    }

                    if (!string.IsNullOrEmpty(settings.DefaultSourceFolder) && Directory.Exists(settings.DefaultSourceFolder))
                    {
                        _monitor = new FolderMonitor(this, settings.DefaultSourceFolder);
                        Logger.Instance.Info($"Мониторинг входной папки {settings.DefaultSourceFolder} перезапущен");
                    }
                }
            }
        }

        private void BtnHistory_Click(object? sender, EventArgs e)
        {
            using (var logViewer = new LogViewerForm())
            {
                logViewer.ShowDialog();
            }
        }

        private int GetPageCount(string pdfPath)
        {
            using (var reader = new PdfReader(pdfPath))
                return reader.NumberOfPages;
        }

        private void DeletePagesFromPdf(string inputPath, List<int> pagesToRemove)
        {
            string tempPath = SysPath.GetTempFileName();
            using (var reader = new PdfReader(inputPath))
            using (var fs = new FileStream(tempPath, FileMode.Create))
            {
                var document = new iTextSharp.text.Document();
                var writer = PdfWriter.GetInstance(document, fs);
                document.Open();
                var cb = writer.DirectContent;

                for (int i = 1; i <= reader.NumberOfPages; i++)
                {
                    if (pagesToRemove.Contains(i - 1)) continue;
                    document.NewPage();
                    var page = writer.GetImportedPage(reader, i);
                    cb.AddTemplate(page, 1f, 0, 0, 1f, 0, 0);
                }
                document.Close();
            }

            File.Delete(inputPath);
            File.Move(tempPath, inputPath);
        }

        private List<int> GetEmptyPages(string pdfPath)
        {
            var empty = new List<int>();
            using (var document = PdfiumViewer.PdfDocument.Load(pdfPath))
            {
                for (int i = 0; i < document.PageCount; i++)
                {
                    bool hasText = false;
                    try
                    {
                        using (var reader = new PdfReader(pdfPath))
                        {
                            string text = PdfTextExtractor.GetTextFromPage(reader, i + 1, new SimpleTextExtractionStrategy());
                            if (!string.IsNullOrWhiteSpace(text))
                                hasText = true;
                        }
                    }
                    catch { }

                    if (hasText)
                        continue;

                    using (var image = document.Render(i, 600, 600, 150, 150, true))
                    using (var bitmap = new Bitmap(image))
                    {
                        int whitePixels = 0;
                        int totalPixels = bitmap.Width * bitmap.Height;

                        for (int x = 0; x < bitmap.Width; x++)
                        {
                            for (int y = 0; y < bitmap.Height; y++)
                            {
                                Color c = bitmap.GetPixel(x, y);
                                if (c.R > 250 && c.G > 250 && c.B > 250)
                                    whitePixels++;
                            }
                        }

                        if (whitePixels > totalPixels * 0.98)
                            empty.Add(i);
                    }
                }
            }
            return empty;
        }

        private void CheckForSavedProgress()
        {
            progress = ProgressManager.LoadProgress();
            if (progress != null)
            {
                var res = MessageBox.Show($"Обнаружен незавершённый процесс от {progress.LastUpdate:HH:mm dd.MM.yyyy}\nШаг: {progress.CurrentStep}\nПродолжить?",
                    "Восстановление прогресса", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

                if (res == DialogResult.Yes)
                {
                    if (progress.IsSingleFile && !string.IsNullOrEmpty(progress.SingleFilePath))
                        currentPdfPath = progress.SingleFilePath;
                    else if (!string.IsNullOrEmpty(progress.TempPdfPath))
                        currentPdfPath = progress.TempPdfPath;
                    else
                    {
                        MessageBox.Show("Невозможно восстановить прогресс.", "Ошибка");
                        ProgressManager.ClearProgress();
                        return;
                    }

                    namer.SetTargetFolder(progress.TargetFolder);
                    ContinueFromStep(progress.CurrentStep);
                }
                else ProgressManager.ClearProgress();
            }
        }

        private async void ContinueFromStep(int step)
        {
            switch (step)
            {
                case 0: await StartProcessing(progress!.SourceFolder, isResume: false); break;
                case 1: await AfterMerge(progress!.SourceFolder, currentPdfPath!, isResume: true); break;
                case 2:
                    var emptyPagesRecalc = GetEmptyPages(currentPdfPath!);
                    var allPagesRecalc = Enumerable.Range(0, GetPageCount(currentPdfPath!)).ToList();
                    var keptPagesRecalc = allPagesRecalc.Except(emptyPagesRecalc).ToList();
                    await AfterAutoClean(currentPdfPath!, keptPagesRecalc, emptyPagesRecalc, isResume: true);
                    break;
                case 4: await AfterSaving(currentPdfPath!, progress!.CaseNumberInput!, isResume: true); break;
                default: await StartNewProcess(); break;
            }
        }

        private async Task StartNewProcess()
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "Выберите PDF-файлы";
                ofd.Filter = "PDF files (*.pdf)|*.pdf|All files (*.*)|*.*";
                ofd.Multiselect = true;
                ofd.RestoreDirectory = true;

                if (!string.IsNullOrEmpty(settings.DefaultSourceFolder) && Directory.Exists(settings.DefaultSourceFolder))
                    ofd.InitialDirectory = settings.DefaultSourceFolder;

                if (ofd.ShowDialog() != DialogResult.OK) return;

                var selected = ofd.FileNames.ToList();
                if (selected.Count == 0) return;

                lock (_fileLock)
                {
                    foreach (var f in selected)
                        if (!_pendingFiles.Contains(f))
                            _pendingFiles.Add(f);
                }

                await ProcessPendingFilesAsync();
            }
        }

        private async void btnStart_Click(object sender, EventArgs e)
        {
            lock (_fileLock)
            {
                if (_pendingFiles.Count > 0)
                {
                    _ = ProcessPendingFilesAsync();
                    return;
                }
            }

            await StartNewProcess();
        }

        private async Task StartProcessing(string folder, bool isResume)
        {
            try
            {
                if (!isResume)
                {
                    progress = new ProgressState { SourceFolder = folder, CurrentStep = 0, LastUpdate = DateTime.Now };
                    ProgressManager.SaveProgress(progress);
                }

                currentPdfPath = merger.Merge(folder, OnFileError);
                Logger.Instance.Info("Объединение PDF завершено");

                progress.CurrentStep = 1;
                progress.TempPdfPath = currentPdfPath;
                progress.LastUpdate = DateTime.Now;
                ProgressManager.SaveProgress(progress);

                await AfterMerge(folder, currentPdfPath, isResume);
            }
            catch (Exception ex) when (ex.Message.Contains("отменена пользователем"))
            {
                Logger.Instance.Info("Операция отменена.");
                MessageBox.Show("Операция отменена.", "Отмена");
                ProgressManager.ClearProgress();
            }
            catch (Exception ex)
            {
                Logger.Instance.Error($"Ошибка: {ex.Message}");
                MessageBox.Show($"Критическая ошибка: {ex.Message}", "Ошибка");
                ProgressManager.ClearProgress();
            }
        }

        private bool OnFileError(string fileName, int index)
        {
            var res = MessageBox.Show($"Ошибка в файле:\n{fileName}\nПропустить?", "Ошибка файла",
                MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
            if (res == DialogResult.Yes) return true;
            if (res == DialogResult.No) return false;
            throw new Exception("Операция отменена пользователем");
        }

        private async Task AfterMerge(string? folder, string pdfPath, bool isResume)
        {
            var allPages = Enumerable.Range(0, GetPageCount(pdfPath)).ToList();
            var emptyPages = GetEmptyPages(pdfPath);
            var keptPages = allPages.Except(emptyPages).ToList();

            if (progress != null)
            {
                progress.CurrentStep = 2;
                ProgressManager.SaveProgress(progress);
            }

            await AfterAutoClean(pdfPath, keptPages, emptyPages, isResume);
        }

        private async Task AfterAutoClean(string pdfPath, List<int> keptPages, List<int> emptyPages, bool isResume)
        {
            List<int> finalKept = null;
            bool uploadNow = false;

            while (true)
            {
                var preview = new PreviewForm(pdfPath, keptPages, emptyPages, analyzer);
                _activePreview = preview;
                preview.FormClosed += (s, e) => { _activePreview = null; };

                var result = preview.ShowDialog();
                if (result == DialogResult.Cancel)
                {
                    ProgressManager.ClearProgress();
                    _activePreview = null;
                    return;
                }

                uploadNow = (result == DialogResult.Yes);
                finalKept = preview.GetKeptPages();

                if (finalKept != null && finalKept.Count > 0)
                    break;

                MessageBox.Show("Вы удалили все страницы. Невозможно сохранить пустой документ. Оставьте хотя бы одну страницу.",
                    "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }

            _activePreview = null;

            if (finalKept == null || finalKept.Count == 0)
            {
                MessageBox.Show("Ошибка: не удалось получить список страниц.", "Ошибка",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                ProgressManager.ClearProgress();
                return;
            }

            var toRemove = Enumerable.Range(0, GetPageCount(pdfPath)).Except(finalKept).ToList();
            if (toRemove.Count > 0)
                DeletePagesFromPdf(pdfPath, toRemove);

            bool namingCompleted = false;
            string fileName = null;
            string caseNumberStr = null;
            string yearStr = null;
            string docType = null;
            string person = null;

            while (!namingCompleted)
            {
                using (var nameForm = new FileNameForm(settings))
                {
                    if (nameForm.ShowDialog() != DialogResult.OK)
                    {
                        ProgressManager.ClearProgress();
                        return;
                    }

                    caseNumberStr = nameForm.GetCaseNumber();
                    yearStr = nameForm.GetYear();
                    docType = nameForm.GetDocType();
                    person = nameForm.GetPerson();

                    try
                    {
                        if (!int.TryParse(caseNumberStr, out int num) || num < 1 || num > 999999)
                        {
                            MessageBox.Show("Номер дела должен быть числом от 1 до 999999.", "Ошибка",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            continue;
                        }

                        if (!int.TryParse(yearStr, out int year) || year < 2000 || year > 2100)
                        {
                            MessageBox.Show("Введите корректный год (2000--2100).", "Ошибка",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            continue;
                        }

                        if (string.IsNullOrWhiteSpace(docType))
                        {
                            MessageBox.Show("Введите тип документа.", "Ошибка",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            continue;
                        }

                        if (string.IsNullOrWhiteSpace(person))
                        {
                            MessageBox.Show("Введите наименование лица.", "Ошибка",
                                MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            continue;
                        }

                        string date = DateTime.Now.ToString("dd.MM.yyyy");
                        fileName = $"А19-{caseNumberStr}-{yearStr}-{docType}-{person}-{date}.pdf";

                        if (!settings.DocumentTypes.Contains(docType))
                        {
                            settings.DocumentTypes.Add(docType);
                            settings.Save();
                        }

                        namingCompleted = true;
                    }
                    catch (Exception ex)
                    {
                        Logger.Instance.Error($"Ошибка при формировании имени файла: {ex.Message}");
                        MessageBox.Show($"Ошибка при формировании имени файла: {ex.Message}", "Ошибка",
                            MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                }
            }

            if (string.IsNullOrEmpty(fileName) || string.IsNullOrEmpty(caseNumberStr))
            {
                ProgressManager.ClearProgress();
                return;
            }

            int caseNumber = int.Parse(caseNumberStr);
            int currentYear = int.Parse(yearStr);

            string baseDir = settings.TargetFolder ?? SysPath.GetDirectoryName(pdfPath) ??
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

            string caseFolderName = $"А19-{caseNumber}-{currentYear}";
            string caseFolder = SysPath.Combine(baseDir, caseFolderName);
            Directory.CreateDirectory(caseFolder);

            string dateFolderName = DateTime.Now.ToString("dd.MM.yyyy");
            string dateFolder = SysPath.Combine(caseFolder, dateFolderName);
            Directory.CreateDirectory(dateFolder);

            string fullPath = SysPath.Combine(dateFolder, fileName);
            fullPath = namer.GetUniqueFilePath(fullPath);
            File.Copy(pdfPath, fullPath, overwrite: true);

            finalPdfPath = fullPath;
            Logger.Instance.Info($"Файл сохранён: {finalPdfPath}");

            string message =
                $"Файл успешно сохранён:\n{finalPdfPath}\n\n" +
                $"Для загрузки документа в КАД:\n" +
                $"1. Откройте КАД (нажмите 'Да' для перехода)\n" +
                $"2. Найдите дело А19-{caseNumber}/{currentYear}\n" +
                $"3. В карточке дела найдите документ\n" +
                $"4. Нажмите «Редактировать»\n" +
                $"5. Загрузите файл и сохраните.\n\n" +
                $"Нажмите 'Да', чтобы открыть КАД.\n" +
                $"Нажмите 'Нет', чтобы продолжить.";

            var resultDialog = MessageBox.Show(message, "Загрузка в КАД",
                MessageBoxButtons.YesNo, MessageBoxIcon.Information);

            if (resultDialog == DialogResult.Yes)
            {
                try
                {
                    System.Diagnostics.Process.Start("https://kad.arbitr.ru");
                }
                catch (Exception ex)
                {
                    Logger.Instance.Warning($"Не удалось открыть браузер: {ex.Message}");
                    MessageBox.Show("Не удалось открыть браузер. Откройте КАД вручную.",
                        "Предупреждение", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            if (currentPdfPath != null && File.Exists(currentPdfPath))
                File.Delete(currentPdfPath);

            ProgressManager.ClearProgress();
        }

        private async Task AfterSaving(string pdfPath, string caseNumberInput, bool isResume)
        {
            if (isResume)
            {
                bool namingCompleted = false;
                string fileName = null;
                string caseNumberStr = null;
                string yearStr = null;

                while (!namingCompleted)
                {
                    using (var nameForm = new FileNameForm(settings))
                    {
                        if (nameForm.ShowDialog() != DialogResult.OK)
                        {
                            ProgressManager.ClearProgress();
                            return;
                        }

                        caseNumberStr = nameForm.GetCaseNumber();
                        yearStr = nameForm.GetYear();

                        try
                        {
                            if (!int.TryParse(caseNumberStr, out int num) || num < 1 || num > 999999)
                            {
                                MessageBox.Show("Номер дела должен быть числом от 1 до 999999.", "Ошибка",
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                continue;
                            }

                            if (!int.TryParse(yearStr, out int year) || year < 2000 || year > 2100)
                            {
                                MessageBox.Show("Введите корректный год (2000--2100).", "Ошибка",
                                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                continue;
                            }

                            fileName = nameForm.GetFileName();
                            namingCompleted = true;
                        }
                        catch (Exception ex)
                        {
                            Logger.Instance.Error($"Ошибка при формировании имени файла: {ex.Message}");
                            MessageBox.Show($"Ошибка при формировании имени файла: {ex.Message}", "Ошибка",
                                MessageBoxButtons.OK, MessageBoxIcon.Error);
                        }
                    }
                }

                if (string.IsNullOrEmpty(fileName) || string.IsNullOrEmpty(caseNumberStr))
                {
                    ProgressManager.ClearProgress();
                    return;
                }

                int caseNumber = int.Parse(caseNumberStr);
                int currentYear = int.Parse(yearStr);

                string baseDir = settings.TargetFolder ?? SysPath.GetDirectoryName(pdfPath) ??
                    Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

                string caseFolderName = $"А19-{caseNumber}-{currentYear}";
                string caseFolder = SysPath.Combine(baseDir, caseFolderName);
                Directory.CreateDirectory(caseFolder);

                string dateFolderName = DateTime.Now.ToString("dd.MM.yyyy");
                string dateFolder = SysPath.Combine(caseFolder, dateFolderName);
                Directory.CreateDirectory(dateFolder);

                string fullPath = SysPath.Combine(dateFolder, fileName);
                fullPath = namer.GetUniqueFilePath(fullPath);
                File.Copy(pdfPath, fullPath, overwrite: true);

                finalPdfPath = fullPath;
                Logger.Instance.Info($"Файл сохранён при восстановлении: {finalPdfPath}");

                MessageBox.Show($"Файл сохранён:\n{finalPdfPath}", "Успех",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);

                ProgressManager.ClearProgress();
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _monitor?.Dispose();
            _activePreview?.Close();
            Logger.Instance.Info("Мониторинг входной папки остановлен");
            base.OnFormClosing(e);
        }
    }
}