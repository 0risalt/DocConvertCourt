#pragma warning disable CS8618

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using PdfiumViewer;
using iTextSharp.text.pdf;
using iTextSharp.text.pdf.parser;

using SysPath = System.IO.Path;

namespace DocConvertCourt
{
    public partial class PreviewForm : Form
    {
        private List<Bitmap> thumbnails;
        private List<int> keptPages;
        private List<int> deletedPages;
        private FlowLayoutPanel flowKept;
        private FlowLayoutPanel flowDeleted;
        private Button btnMoveToDeleted;
        private Button btnMoveToKept;
        private Button btnSave;
        private Button btnBack;
        public string CurrentPdfPath { get; private set; }
        public bool UploadRequested { get; private set; }

        private readonly PageAnalyzer _analyzer;

        public PreviewForm(string initialPdfPath, List<int> initialKeptPages, List<int> initialDeletedPages, PageAnalyzer analyzer)
        {
            _analyzer = analyzer;
            string tempFile = SysPath.Combine(SysPath.GetTempPath(), Guid.NewGuid() + ".pdf");
            File.Copy(initialPdfPath, tempFile, true);
            CurrentPdfPath = tempFile;

            thumbnails = new List<Bitmap>();
            using (var document = PdfiumViewer.PdfDocument.Load(CurrentPdfPath))
            {
                for (int i = 0; i < document.PageCount; i++)
                {
                    using (var image = document.Render(i, 200, 260, 150, 150, true))
                    {
                        thumbnails.Add(new Bitmap(image));
                    }
                }
            }

            keptPages = new List<int>(initialKeptPages);
            deletedPages = new List<int>(initialDeletedPages);
            keptPages.Sort();
            deletedPages.Sort();

            InitializeComponent();
            RefreshDisplays();
        }

        public List<int> GetKeptPages() => keptPages;

        public void AppendPages(string newPdfPath)
        {
            if (!File.Exists(newPdfPath)) return;

            string mergedPath = SysPath.Combine(SysPath.GetTempPath(), Guid.NewGuid() + ".pdf");
            using (var fs = new FileStream(mergedPath, FileMode.Create))
            {
                var document = new iTextSharp.text.Document();
                var copy = new PdfCopy(document, fs);
                document.Open();

                using (var reader = new PdfReader(CurrentPdfPath))
                {
                    for (int i = 1; i <= reader.NumberOfPages; i++)
                        copy.AddPage(copy.GetImportedPage(reader, i));
                }

                using (var reader = new PdfReader(newPdfPath))
                {
                    for (int i = 1; i <= reader.NumberOfPages; i++)
                        copy.AddPage(copy.GetImportedPage(reader, i));
                }

                document.Close();
            }

            string oldPath = CurrentPdfPath;
            CurrentPdfPath = mergedPath;

            int oldCount = thumbnails.Count;
            using (var document = PdfiumViewer.PdfDocument.Load(CurrentPdfPath))
            {
                for (int i = oldCount; i < document.PageCount; i++)
                {
                    using (var image = document.Render(i, 200, 260, 150, 150, true))
                    {
                        thumbnails.Add(new Bitmap(image));
                    }
                }
            }

            int newPageCount = thumbnails.Count;
            for (int i = oldCount; i < newPageCount; i++)
                keptPages.Add(i);

            AnalyzeNewPages(oldCount);

            RefreshDisplays();
            try { File.Delete(oldPath); } catch { }

            Logger.Instance.Info($"Добавлены страницы из {SysPath.GetFileName(newPdfPath)}. Всего страниц: {thumbnails.Count}");
        }

        private void AnalyzeNewPages(int startIndex)
        {
            if (_analyzer == null) return;

            var emptyIndices = new List<int>();
            for (int i = startIndex; i < thumbnails.Count; i++)
            {
                bool isEmpty = false;
                try
                {
                    using (var reader = new PdfReader(CurrentPdfPath))
                    {
                        string text = PdfTextExtractor.GetTextFromPage(reader, i + 1, new SimpleTextExtractionStrategy());
                        if (string.IsNullOrWhiteSpace(text))
                            isEmpty = true;
                    }
                }
                catch { /* игнорируем ошибки извлечения текста */ }

                if (isEmpty)
                    emptyIndices.Add(i);
            }

            if (emptyIndices.Count > 0)
            {
                foreach (int idx in emptyIndices)
                {
                    keptPages.Remove(idx);
                    deletedPages.Add(idx);
                }
                keptPages.Sort();
                deletedPages.Sort();
                Logger.Instance.Info($"Автоматически перемещено {emptyIndices.Count} пустых страниц в удалённые");
            }
        }

        private void InitializeComponent()
        {
            this.Text = "Предпросмотр страниц";
            this.Size = new Size(1200, 700);
            this.StartPosition = FormStartPosition.CenterScreen;

            var splitContainer = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterWidth = 5
            };
            splitContainer.SplitterDistance = (this.ClientSize.Width - 60) / 2;
            this.Shown += (s, e) => splitContainer.SplitterDistance = (this.ClientSize.Width - 60) / 2;

            btnMoveToDeleted = new Button { Text = "→", Size = new Size(50, 30), Enabled = false, BackColor = Color.FromArgb(196, 167, 71), ForeColor = Color.White };
            btnMoveToKept = new Button { Text = "←", Size = new Size(50, 30), Enabled = false, BackColor = Color.FromArgb(196, 167, 71), ForeColor = Color.White };
            var flowButtons = new FlowLayoutPanel
            {
                Dock = DockStyle.Left,
                Width = 60,
                FlowDirection = FlowDirection.TopDown,
                Padding = new Padding(5)
            };
            flowButtons.Controls.Add(btnMoveToDeleted);
            flowButtons.Controls.Add(btnMoveToKept);

            var lblKept = new Label { Text = "Оставшиеся страницы", Dock = DockStyle.Top, Height = 30, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 10, FontStyle.Bold), BackColor = Color.FromArgb(26, 43, 76), ForeColor = Color.White };
            flowKept = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, Padding = new Padding(10, 10, 10, 10) };
            var panelKept = new Panel { Dock = DockStyle.Fill, Padding = new Padding(60, 0, 0, 0) };
            panelKept.Controls.Add(lblKept);
            panelKept.Controls.Add(flowKept);
            splitContainer.Panel1.Controls.Add(flowButtons);
            splitContainer.Panel1.Controls.Add(panelKept);

            var lblDeleted = new Label { Text = "Удалённые страницы", Dock = DockStyle.Top, Height = 30, TextAlign = ContentAlignment.MiddleCenter, Font = new Font("Segoe UI", 10, FontStyle.Bold), BackColor = Color.FromArgb(26, 43, 76), ForeColor = Color.White };
            flowDeleted = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, WrapContents = true, Padding = new Padding(10, 10, 10, 10) };
            var panelDeleted = new Panel { Dock = DockStyle.Fill };
            panelDeleted.Controls.Add(lblDeleted);
            panelDeleted.Controls.Add(flowDeleted);
            splitContainer.Panel2.Controls.Add(panelDeleted);

            btnBack = new Button { Text = "Назад", Size = new Size(120, 40), BackColor = Color.FromArgb(26, 43, 76), ForeColor = Color.White };
            btnSave = new Button
            {
                Text = "Сохранить",
                Size = new Size(120, 40),
                BackColor = Color.FromArgb(196, 167, 71),
                ForeColor = Color.White,
                Font = new System.Drawing.Font("Segoe UI", 10, System.Drawing.FontStyle.Bold)
            };
            btnSave.Click += (s, e) =>
            {
                this.DialogResult = DialogResult.OK;
                this.Close();
            };

            var flowActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 60,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(10)
            };
            flowActions.Controls.Add(btnSave);
            flowActions.Controls.Add(btnBack);

            btnMoveToDeleted.Click += (s, e) => MoveSelected(flowKept, keptPages, flowDeleted, deletedPages);
            btnMoveToKept.Click += (s, e) => MoveSelected(flowDeleted, deletedPages, flowKept, keptPages);
            btnBack.Click += (s, e) => { this.DialogResult = DialogResult.Cancel; this.Close(); };

            flowKept.MouseClick += (s, e) => UpdateButtonsState();
            flowDeleted.MouseClick += (s, e) => UpdateButtonsState();

            this.Controls.Add(splitContainer);
            this.Controls.Add(flowActions);
        }

        private void RefreshDisplays()
        {
            flowKept.Controls.Clear();
            flowDeleted.Controls.Clear();

            if (deletedPages.Count == 0)
            {
                var msgPanel = new Panel
                {
                    Width = flowDeleted.ClientSize.Width - 30,
                    Height = 150,
                    BackColor = Color.Transparent
                };
                var msgLabel = new Label
                {
                    Text = "Удалённые страницы отсутствуют",
                    ForeColor = Color.FromArgb(26, 43, 76),
                    Font = new Font("Segoe UI", 12, FontStyle.Bold),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Dock = DockStyle.Fill
                };
                msgPanel.Controls.Add(msgLabel);
                flowDeleted.Controls.Add(msgPanel);
            }

            foreach (int idx in keptPages)
                AddThumbnailToPanel(flowKept, idx);
            foreach (int idx in deletedPages)
                AddThumbnailToPanel(flowDeleted, idx);
        }

        private void AddThumbnailToPanel(FlowLayoutPanel panel, int pageIndex)
        {
            if (pageIndex >= thumbnails.Count)
            {
                Logger.Instance.Error($"Ошибка: pageIndex {pageIndex} вне диапазона thumbnails ({thumbnails.Count})");
                return;
            }
            var pb = new PictureBox
            {
                Image = thumbnails[pageIndex],
                SizeMode = PictureBoxSizeMode.Zoom,
                Width = 200,
                Height = 260,
                Tag = pageIndex,
                Cursor = Cursors.Hand
            };
            pb.Click += (s, e) =>
            {
                foreach (PictureBox item in panel.Controls.OfType<PictureBox>())
                    item.BorderStyle = BorderStyle.None;
                pb.BorderStyle = BorderStyle.FixedSingle;
                UpdateButtonsState();
            };
            pb.DoubleClick += (s, e) => ShowFullscreenPage(pageIndex);

            var label = new Label
            {
                Text = $"Стр. {pageIndex + 1}",
                TextAlign = ContentAlignment.MiddleCenter,
                Dock = DockStyle.Bottom,
                Height = 30,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                BackColor = Color.Transparent
            };
            var panelItem = new Panel { Width = 200, Height = 290 };
            panelItem.Controls.Add(pb);
            panelItem.Controls.Add(label);
            pb.Dock = DockStyle.Fill;
            panel.Controls.Add(panelItem);
        }

        private void ShowFullscreenPage(int pageIndex)
        {
            using (var document = PdfiumViewer.PdfDocument.Load(CurrentPdfPath))
            {
                int renderWidth = 2000;
                int renderHeight = 2800;
                using (var image = document.Render(pageIndex, renderWidth, renderHeight, 150, 150, true))
                {
                    var fullForm = new Form
                    {
                        WindowState = FormWindowState.Maximized,
                        FormBorderStyle = FormBorderStyle.None,
                        BackColor = Color.Black,
                        KeyPreview = true
                    };
                    var pb = new PictureBox
                    {
                        Image = new Bitmap(image),
                        Dock = DockStyle.Fill,
                        SizeMode = PictureBoxSizeMode.Zoom
                    };
                    fullForm.Controls.Add(pb);
                    fullForm.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) fullForm.Close(); };
                    var exitBtn = new Button { Text = "Выход", Size = new Size(80, 30), Location = new Point(20, 20), BackColor = Color.FromArgb(26, 43, 76), ForeColor = Color.White };
                    exitBtn.Click += (s, e) => fullForm.Close();
                    fullForm.Controls.Add(exitBtn);
                    exitBtn.BringToFront();
                    fullForm.ShowDialog();
                }
            }
        }

        private void UpdateButtonsState()
        {
            bool hasKeptSelected = flowKept.Controls
                .OfType<Panel>()
                .Select(p => p.Controls[0] as PictureBox)
                .Any(pb => pb != null && pb.BorderStyle == BorderStyle.FixedSingle);
            btnMoveToDeleted.Enabled = hasKeptSelected;

            bool hasDeletedSelected = flowDeleted.Controls
                .OfType<Panel>()
                .Select(p => p.Controls[0] as PictureBox)
                .Any(pb => pb != null && pb.BorderStyle == BorderStyle.FixedSingle);
            btnMoveToKept.Enabled = hasDeletedSelected;
        }

        private void MoveSelected(FlowLayoutPanel fromPanel, List<int> fromList, FlowLayoutPanel toPanel, List<int> toList)
        {
            var selected = fromPanel.Controls
                .OfType<Panel>()
                .Where(p => p.Controls[0] is PictureBox pb && pb.BorderStyle == BorderStyle.FixedSingle)
                .Select(p => (int)((PictureBox)p.Controls[0]).Tag)
                .ToList();

            if (selected.Count == 0) return;

            foreach (int idx in selected)
            {
                fromList.Remove(idx);
                toList.Add(idx);
            }
            fromList.Sort();
            toList.Sort();
            RefreshDisplays();
            UpdateButtonsState();
        }
    }
}