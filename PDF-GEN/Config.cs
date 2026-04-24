using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace PDF_GEN
{
    public partial class Config : Form
    {
        public string offlibrary = @"C:\Program Files\LibreOffice\program\soffice.exe";
        public string SettingsPath = @"C:\CASTLESTECH_PDFGEN\SETTINGS";
        public string ReportPath = @"C:\CASTLESTECH_PDFGEN\SETTINGS\Soa.rpt";
        private Dictionary<string, string> _settings;
        private readonly string _fullPath;

        public Config()
        {
            InitializeComponent();
            _fullPath = Path.Combine(SettingsPath, "Settings.ini");
            Load();
            LoadConfig();
        }

        public string Get(string key, string defaultValue = "") 
            => _settings.TryGetValue(key, out string value) ? value : defaultValue;

        public void Set(string key, string value) => _settings[key] = value;

        public string Connection => $"server={Get("Server")};user id={Get("UserId")};password={Get("Password")};database={Get("Database")};";

        public TimeSpan LogClearTime
        {
            get
            {
                string raw = Get("LogClearTime");
                return TimeSpan.TryParse(raw, out TimeSpan t)
                    ? t
                    : TimeSpan.Zero;
            }
            set
            {
                Set("LogClearTime", value.ToString(@"hh\:mm"));
            }
        }

        public TimeSpan StartGenerateTime
        {
            get
            {
                string raw = Get("GenerateSchedule");
                return TimeSpan.TryParse(raw, out TimeSpan t)
                    ? t
                    : TimeSpan.Zero;
            }
            set
            {
                Set("GenerateSchedule", value.ToString(@"hh\:mm"));
            }
        }

        public DateTime LastGenerateDate
        {
            get
            {
                string raw = Get("LastRunDate");
                return DateTime.TryParse(raw, out DateTime date)
                    ? date
                    : DateTime.Today;
            }
            set
            {
                Set("LastRunDate", value.ToString("yyyy-MM-dd"));
            }
        }

        private void Load()
        {
            _settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (string line in File.ReadAllLines(_fullPath, Encoding.UTF8))
            {
                string trimmed = line.Trim();
                if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith(";") || trimmed.StartsWith("#"))
                    continue;

                int eqIndex = trimmed.IndexOf('=');
                if (eqIndex > 0)
                {
                    string key = trimmed.Substring(0, eqIndex).Trim();
                    string value = trimmed.Substring(eqIndex + 1).Trim();
                    _settings[key] = value;
                }
            }
        }

        private void LoadConfig()
        {
            try
            {
                txtServer.Text = Get("Server");
                txtUser.Text = Get("UserId");
                txtPassword.Text = Get("Password");
                txtDatabase.Text = Get("Database");
                txtOutputPath.Text = Get("OutputFolder");
                dtpClearLogsSchedule.Value = DateTime.Today.Add(LogClearTime);
                dtpGenerate.Value = DateTime.Today.Add(StartGenerateTime);
                dtpLastRunDate.Value = LastGenerateDate;
                //txtDocumentPath.Text = Get("DocumentFolder");
                //txtTemplatePath.Text = Get("TemplateFolder");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Cannot load config file!\n\n" + ex.Message, "Error",
                              MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }

        }

        public void Save()
        {
            var lines = new List<string>
            {
            "; =============================================",
            "; MSP PDF Generator - Configuration File",
            $" Last saved: {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
            "; Location: C:\\CASTLESTECH_PDFGEN\\SETTINGS\\Settings.ini",
            "; =============================================",
            ""
            };

            foreach (var kvp in _settings)
                lines.Add($"{kvp.Key}={kvp.Value}");

            File.WriteAllLines(_fullPath, lines, Encoding.UTF8);
        }

        private void btnSave_Click(object sender, EventArgs e)
        {
            try
            {
                Set("Server", txtServer.Text.Trim());
                Set("UserId", txtUser.Text.Trim());
                Set("Password", txtPassword.Text);
                Set("Database", txtDatabase.Text.Trim());
                Set("OutputFolder", txtOutputPath.Text.Trim());
                LogClearTime = dtpClearLogsSchedule.Value.TimeOfDay;
                StartGenerateTime = dtpGenerate.Value.TimeOfDay;
                Set("LastRunDate", dtpLastRunDate.Text.Trim());
                //Set("DocumentFolder", txtDocumentPath.Text.Trim());
                //Set("TemplateFolder", txtTemplatePath.Text.Trim());
                Save();

                MessageBox.Show("Settings saved successfully!\n\nRestart the app to apply changes.",
                              "Success", MessageBoxButtons.OK, MessageBoxIcon.Information);

                DialogResult = DialogResult.OK;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to save config!\n\n" + ex.Message, "Error",
                              MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
