#pragma warning disable CS8618

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace DocConvertCourt
{
    public partial class LogViewerForm : Form
    {
        private List<LogEntry> allEntries;
        private List<LogEntry> filteredEntries;
        private DataGridView dgvLogs;
        private ComboBox cmbFilter;
        private TextBox txtSearch;
        private DateTimePicker dtpFrom;
        private DateTimePicker dtpTo;
        private Button btnSearch;
        private Button btnRefresh;
        private string logPath;

        public LogViewerForm()
        {
            InitializeComponent();
            logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DocConvert.log");
            LoadLogs();
        }

        private void InitializeComponent()
        {
            this.Text = "История событий DocConvert‑Court";
            this.Size = new Size(900, 550);
            this.MinimumSize = new Size(700, 450);
            this.StartPosition = FormStartPosition.CenterParent;

            dgvLogs = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                RowHeadersVisible = false,
                BackgroundColor = Color.White,
                AlternatingRowsDefaultCellStyle = { BackColor = Color.FromArgb(240, 240, 245) }
            };
            dgvLogs.Columns.Add("Level", "Уровень");
            dgvLogs.Columns.Add("Time", "Время");
            dgvLogs.Columns.Add("Message", "Сообщение");
            dgvLogs.Columns["Level"].Width = 80;
            dgvLogs.Columns["Time"].Width = 150;

            var panel = new Panel { Dock = DockStyle.Top, Height = 85, Padding = new Padding(10) };

            // Фильтр по уровню
            var lblFilter = new Label { Text = "Уровень:", Location = new Point(10, 10), AutoSize = true };
            cmbFilter = new ComboBox { Location = new Point(80, 7), Width = 100, DropDownStyle = ComboBoxStyle.DropDownList };
            cmbFilter.Items.AddRange(new object[] { "Все", "INFO", "ERROR", "WARN" });
            cmbFilter.SelectedIndex = 0;
            cmbFilter.SelectedIndexChanged += (s, e) => ApplyFilter();

            // Фильтр по дате
            var lblFrom = new Label { Text = "С:", Location = new Point(200, 10), AutoSize = true };
            dtpFrom = new DateTimePicker
            {
                Location = new Point(230, 7),
                Width = 130,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Now.AddDays(-7)
            };
            dtpFrom.ValueChanged += (s, e) => ApplyFilter();

            var lblTo = new Label { Text = "По:", Location = new Point(380, 10), AutoSize = true };
            dtpTo = new DateTimePicker
            {
                Location = new Point(410, 7),
                Width = 130,
                Format = DateTimePickerFormat.Short,
                Value = DateTime.Now
            };
            dtpTo.ValueChanged += (s, e) => ApplyFilter();

            // Поиск по тексту
            var lblSearch = new Label { Text = "Поиск:", Location = new Point(10, 45), AutoSize = true };
            txtSearch = new TextBox { Location = new Point(60, 42), Width = 300 };
            btnSearch = new Button { Text = "Найти", Location = new Point(370, 40), Size = new Size(80, 27) };
            btnSearch.Click += (s, e) => ApplyFilter();

            btnRefresh = new Button { Text = "Обновить", Location = new Point(460, 40), Size = new Size(100, 27) };
            btnRefresh.Click += (s, e) => LoadLogs();

            panel.Controls.Add(lblFilter);
            panel.Controls.Add(cmbFilter);
            panel.Controls.Add(lblFrom);
            panel.Controls.Add(dtpFrom);
            panel.Controls.Add(lblTo);
            panel.Controls.Add(dtpTo);
            panel.Controls.Add(lblSearch);
            panel.Controls.Add(txtSearch);
            panel.Controls.Add(btnSearch);
            panel.Controls.Add(btnRefresh);

            this.Controls.Add(dgvLogs);
            this.Controls.Add(panel);
        }

        private void LoadLogs()
        {
            allEntries = new List<LogEntry>();
            if (File.Exists(logPath))
            {
                var lines = File.ReadAllLines(logPath);
                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    int idx1 = line.IndexOf('[');
                    int idx2 = line.IndexOf(']');
                    if (idx1 == -1 || idx2 == -1) continue;
                    string timeStr = line.Substring(0, idx1).Trim();
                    string level = line.Substring(idx1 + 1, idx2 - idx1 - 1);
                    string message = line.Substring(idx2 + 1).Trim();
                    allEntries.Add(new LogEntry { Time = timeStr, Level = level, Message = message });
                }
            }
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string levelFilter = cmbFilter.SelectedItem?.ToString() ?? "Все";
            string searchText = txtSearch.Text.Trim().ToLower();
            DateTime from = dtpFrom.Value.Date;
            DateTime to = dtpTo.Value.Date.AddDays(1).AddTicks(-1);

            filteredEntries = allEntries.Where(e =>
            {
                bool levelMatch = levelFilter == "Все" || e.Level == levelFilter;
                bool searchMatch = string.IsNullOrEmpty(searchText) ||
                                   e.Message.ToLower().Contains(searchText) ||
                                   e.Time.Contains(searchText);
                bool dateMatch = false;
                try
                {
                    if (DateTime.TryParse(e.Time, out var date))
                        dateMatch = date >= from && date <= to;
                }
                catch { dateMatch = true; }
                return levelMatch && searchMatch && dateMatch;
            }).ToList();

            dgvLogs.Rows.Clear();
            foreach (var entry in filteredEntries)
            {
                int rowIndex = dgvLogs.Rows.Add(entry.Level, entry.Time, entry.Message);
                if (entry.Level == "ERROR")
                    dgvLogs.Rows[rowIndex].DefaultCellStyle.ForeColor = Color.Red;
                else if (entry.Level == "WARN")
                    dgvLogs.Rows[rowIndex].DefaultCellStyle.ForeColor = Color.DarkOrange;
                else
                    dgvLogs.Rows[rowIndex].DefaultCellStyle.ForeColor = Color.Black;
            }
        }

        private class LogEntry
        {
            public string Time { get; set; }
            public string Level { get; set; }
            public string Message { get; set; }
        }
    }
}