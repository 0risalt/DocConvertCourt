#pragma warning disable CS8618

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace DocConvertCourt
{
    public partial class FileNameForm : Form
    {
        public string FullFileName { get; private set; }
        public string CaseNumber { get; private set; }
        public string Year { get; private set; }
        public string DocType { get; private set; }
        public string Person { get; private set; }

        private readonly SettingsManager _settings;

        public FileNameForm(SettingsManager settings, string defaultYear = "")
        {
            _settings = settings;
            InitializeComponent();

            if (string.IsNullOrEmpty(defaultYear))
                txtYear.Text = DateTime.Now.Year.ToString();
            else
                txtYear.Text = defaultYear;

            // Загружаем список типов документов из настроек
            cmbType.Items.Clear();
            foreach (var type in _settings.DocumentTypes)
                cmbType.Items.Add(type);
            cmbType.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            cmbType.AutoCompleteSource = AutoCompleteSource.ListItems;

            // Подсказки для поля "Лицо"
            txtPerson.AutoCompleteMode = AutoCompleteMode.Suggest;
            txtPerson.AutoCompleteSource = AutoCompleteSource.RecentlyUsedList;
        }

        private void InitializeComponent()
        {
            this.Text = "Настройка имени файла";
            this.Size = new Size(450, 320);
            this.StartPosition = FormStartPosition.CenterParent;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;

            var lblNumber = new Label { Text = "Номер дела (1–999999):", Location = new Point(15, 15), AutoSize = true };
            txtNumber = new TextBox { Location = new Point(15, 40), Width = 120 };

            var lblYear = new Label { Text = "Год:", Location = new Point(160, 15), AutoSize = true };
            txtYear = new TextBox { Location = new Point(160, 40), Width = 80 };

            var lblType = new Label { Text = "Тип документа:", Location = new Point(15, 75), AutoSize = true };
            cmbType = new ComboBox { Location = new Point(15, 100), Width = 250, DropDownStyle = ComboBoxStyle.DropDown };

            var lblPerson = new Label { Text = "Наименование лица:", Location = new Point(15, 135), AutoSize = true };
            txtPerson = new TextBox { Location = new Point(15, 160), Width = 250 };

            var btnOk = new Button { Text = "OK", Location = new Point(170, 210), Size = new Size(80, 30), DialogResult = DialogResult.OK };
            var btnCancel = new Button { Text = "Отмена", Location = new Point(270, 210), Size = new Size(80, 30), DialogResult = DialogResult.Cancel };

            btnOk.Click += (s, e) => ValidateAndSave();

            this.Controls.Add(lblNumber);
            this.Controls.Add(txtNumber);
            this.Controls.Add(lblYear);
            this.Controls.Add(txtYear);
            this.Controls.Add(lblType);
            this.Controls.Add(cmbType);
            this.Controls.Add(lblPerson);
            this.Controls.Add(txtPerson);
            this.Controls.Add(btnOk);
            this.Controls.Add(btnCancel);

            this.AcceptButton = btnOk;
            this.CancelButton = btnCancel;
        }

        private TextBox txtNumber;
        private TextBox txtYear;
        private ComboBox cmbType;
        private TextBox txtPerson;

        private void ValidateAndSave()
        {
            // Проверка номера
            if (!int.TryParse(txtNumber.Text, out int num) || num < 1 || num > 999999)
            {
                MessageBox.Show("Номер дела должен быть числом от 1 до 999999.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtNumber.Focus();
                return;
            }

            // Проверка года
            if (!int.TryParse(txtYear.Text, out int year) || year < 2000 || year > 2100)
            {
                MessageBox.Show("Введите корректный год (2000–2100).", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtYear.Focus();
                return;
            }

            // Проверка типа документа
            string docType = cmbType.Text.Trim().ToUpper();
            if (string.IsNullOrWhiteSpace(docType))
            {
                MessageBox.Show("Введите тип документа.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cmbType.Focus();
                return;
            }

            // Проверка лица
            string person = txtPerson.Text.Trim();
            if (string.IsNullOrWhiteSpace(person))
            {
                MessageBox.Show("Введите наименование лица.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPerson.Focus();
                return;
            }

            // Сохраняем новый тип документа, если его нет в списке
            if (!_settings.DocumentTypes.Contains(docType))
            {
                _settings.DocumentTypes.Add(docType);
                _settings.Save();
            }

            // Сохраняем значения
            CaseNumber = txtNumber.Text;
            Year = txtYear.Text;
            DocType = docType;
            Person = person.Trim(); //  удаляем лишние пробелы по краям, внутренние оставляем

            // Формируем имя файла (дата автоматическая)
            string date = DateTime.Now.ToString("dd.MM.yyyy");
            FullFileName = $"А19-{CaseNumber}-{Year}-{DocType}-{Person}-{date}.pdf";

            DialogResult = DialogResult.OK;
            Close();
        }

        public string GetFileName() => FullFileName;
        public string GetCaseNumber() => CaseNumber;
        public string GetYear() => Year;
        public string GetDocType() => DocType;
        public string GetPerson() => Person;
    }
}