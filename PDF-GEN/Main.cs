using MySql.Data.MySqlClient;
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using CrystalDecisions.CrystalReports.Engine;
using CrystalDecisions.Shared;
using System.Configuration;

namespace PDF_GEN
{
    public partial class Main : Form
    {

        private bool _lastLogWasError = false;
        private Config config = new Config();
        private readonly string logFile;
        private static System.Threading.Timer _timer;
        private DateTime _lastRunDate => config.LastGenerateDate;
        private TimeSpan LogsClearSchedule => config.LogClearTime;
        private TimeSpan GenerateAt => config.StartGenerateTime;


        public Main()
        {
            InitializeComponent();
            logFile = Path.Combine(config.SettingsPath, "App.log");
            //this.Text = $"{this.Text} - v{Application.ProductVersion}";
            this.Text = $"v{ConfigurationManager.AppSettings["AppVersion"]}";
        }


        private static string SanitizeString(string input, bool normalizeWhitespace = false)
        {
            if (string.IsNullOrWhiteSpace(input))
                return string.Empty;

            var buffer = new char[input.Length];
            int idx = 0;

            foreach (var ch in input)
            {
                if (char.IsControl(ch))
                    continue;

                if (Array.IndexOf(Path.GetInvalidFileNameChars(), ch) >= 0)
                    continue;

                buffer[idx++] = ch;
            }

            var cleaned = new string(buffer, 0, idx).Trim();

            if (normalizeWhitespace)
                cleaned = System.Text.RegularExpressions.Regex.Replace(cleaned, @"\s+", "_");

            return cleaned.Length > 0 ? cleaned : "UNKNOWN";
        }

        private static string BuildFileName(string merchantTid, string businessName)
        {
            if (string.IsNullOrWhiteSpace(merchantTid))
                throw new ArgumentException("merchantTid is required.", nameof(merchantTid));

            // sanitize both parts
            var safeTid = SanitizeString(merchantTid);
            var safeBusiness = SanitizeString(businessName, normalizeWhitespace: true);

            return $"SOA-{safeTid}-{safeBusiness}.pdf";
        }

        public void GenerateSoa()
        {
            var data = new List<SoaDetails>();

            try
            {
                using (var c = new MySqlConnection(config.Connection))
                using (var x = new MySqlCommand("spMiddleware", c))
                {
                    x.CommandType = CommandType.StoredProcedure;
                    x.Parameters.AddWithValue("@p_Action", "Report");
                    x.Parameters.AddWithValue("@p_Search", "Soa");
                    var p = x.Parameters.Add("@p_Value", MySqlDbType.JSON);
                    p.Value = DBNull.Value;
                    p.Direction = ParameterDirection.Input;

                    c.Open();

                    using (var r = x.ExecuteReader())
                    {
                        while (r.Read())
                        {
                            var o = new SoaDetails
                            {
                                MerchantTid = r["merchant_tid"]?.ToString() ?? "",
                                MerchantMid = r["merchant_mid"]?.ToString() ?? "",
                                BusinessName = r["businessname"]?.ToString() ?? "",
                                MonthlyTerminal = r["monthlyterminal"]?.ToString() ?? "",
                                Monthly = r["monthly"]?.ToString() ?? "",
                                CalculatedAmount = r["calculated_amount"]?.ToString() ?? "0",
                                ContactPerson = r["contactperson"]?.ToString() ?? "",
                                ContactPersonNo = r["contactpersonNo"]?.ToString() ?? "",
                                FullBusinessAddress = r["fullbusinessaddress"]?.ToString() ?? "",
                                BillingDue = r["billing_due"]?.ToString() ?? "",
                                RentalPeriodReference = r["rental_period_reference"]?.ToString() ?? ""
                            };
                            data.Add(o);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Database failed retrieval: " + ex.Message, true);
                return;
            }

            foreach (var item in data)
            {
                var fileName = BuildFileName(item.MerchantTid, item.BusinessName);
                var outputPath = Path.Combine(config.Get("OutputFolder"), fileName);

                using (var report = new ReportDocument())
                {
                    report.Load(config.ReportPath);

                    var reportObjects = report.ReportDefinition.ReportObjects;

                    ((TextObject)reportObjects["Tid"]).Text = item.MerchantTid;
                    ((TextObject)reportObjects["ATid"]).Text = item.MerchantTid;
                    ((TextObject)reportObjects["FTid"]).Text = item.MerchantTid;
                    ((TextObject)reportObjects["Mid"]).Text = item.MerchantMid;
                    ((TextObject)reportObjects["FMid"]).Text = item.MerchantMid;
                    ((TextObject)reportObjects["BusinessName"]).Text = item.BusinessName;
                    //((TextObject)reportObjects["MonthlyTerminal"]).Text = item.MonthlyTerminal;
                    //((TextObject)reportObjects["Monthly"]).Text = item.Monthly;
                    ((TextObject)reportObjects["Amount"]).Text = string.Format("{0:N0}", Convert.ToDecimal(item.CalculatedAmount ?? "0"));
                    ((TextObject)reportObjects["BAmount"]).Text = string.Format("{0:N0}", Convert.ToDecimal(item.CalculatedAmount ?? "0"));
                    ((TextObject)reportObjects["TAmount"]).Text = string.Format("{0:N0}", Convert.ToDecimal(item.CalculatedAmount ?? "0"));
                    ((TextObject)reportObjects["ContactPerson"]).Text = item.ContactPerson;
                    ((TextObject)reportObjects["ContactNo"]).Text = item.ContactPersonNo;
                    ((TextObject)reportObjects["Address"]).Text = item.FullBusinessAddress;
                    ((TextObject)reportObjects["DueDate"]).Text = Convert.ToDateTime(item.BillingDue).ToString("dd MMM yyyy");
                    ((TextObject)reportObjects["Period"]).Text = item.RentalPeriodReference;
                    ((TextObject)reportObjects["StatementDate"]).Text = DateTime.Now.ToString("dd MMM yyyy");
                    report.ExportToDisk(ExportFormatType.PortableDocFormat, outputPath);
                }

                Log($"Generated: {fileName}");
            }
        }

        private void Log(string message, bool isError = false)
        {
            string timestamp = DateTime.Now.ToString("MM-dd-yyyy HH:mm:ss");
            string prefix = isError ? "[ERROR] " : "[INFO] ";
            string fullMessage = $"{prefix}{message} ─ {timestamp}";

            const int maxLineLength = 88;
            var lines = new List<string>();

            string remaining = fullMessage;
            while (remaining.Length > maxLineLength)
            {
                int breakIndex = remaining.LastIndexOf(' ', maxLineLength);
                if (breakIndex <= 0) breakIndex = maxLineLength;

                lines.Add(remaining.Substring(0, breakIndex).Trim());
                remaining = "    " + remaining.Substring(breakIndex).Trim();
            }
            lines.Add(remaining.Trim());

            _lastLogWasError = isError;

            Action addLog = () =>
            {
                foreach (string line in lines)
                {
                    int index = lbLogs.Items.Add(line);
                    lbLogs.Tag = isError;
                }
                lbLogs.Items.Add("");
                lbLogs.TopIndex = lbLogs.Items.Count - 1;
            };

            if (lbLogs.InvokeRequired)
                lbLogs.Invoke(addLog);
            else
                addLog();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(logFile));
                File.AppendAllText(logFile, fullMessage + Environment.NewLine + Environment.NewLine);
            }
            catch { }
        }

        private void btnStart_Click(object sender, EventArgs e)
        {
            switch (btnStart.Text)
            {
                case "Start":
                    btnStart.Text = "Stop";
                    Log($"Soa:  generation will be every: {DateTime.Today.Add(GenerateAt):hh:mm tt}");
                    Log($"Logs: clearing will be every: {DateTime.Today.Add(LogsClearSchedule):hh:mm tt}");
                    StartGenerate();
                    StartClearLogsSchedule(LogsClearSchedule);
                    break;

                case "Stop":
                    btnStart.Text = "Start";
                    StopGenerate();
                    StopClearLogsSchedule();
                    break;
            }
        }

        private void tmGenerate_Tick(object sender, EventArgs e)
        {
            DateTime phTime = TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
                     DateTime.UtcNow,
                     "Singapore Standard Time"
                 );

            if (phTime.TimeOfDay >= GenerateAt &&
                phTime.TimeOfDay < GenerateAt.Add(TimeSpan.FromMinutes(5)) &&
                phTime.Date > _lastRunDate)
            {
                GenerateSoa();
                Log("Soa Generation Completed.");
                UpdateLastGenerateDate();
            }
           
        }

        private void StopGenerate()
        {
            if (tmGenerate != null)
                tmGenerate.Stop();

            Log("Application Stopped");
        }

        private void StartGenerate()
        {
            if (tmGenerate != null)
                tmGenerate.Start();

            Log("Application Started");

            if (_lastRunDate == DateTime.Today)
            {
                Log("Soa Generation Completed for Today.");             
            }
            else
            {
                Log($"Last generation Date: {_lastRunDate}");
            }

        }


        private void UpdateLastGenerateDate()
        {
            config.Set("LastRunDate", DateTime.Now.ToString("MM-dd-yyyy HH:mm:ss").Trim());
            config.Save();
            Log($"Last generated Date: {_lastRunDate}");
        }

        public void StartClearLogsSchedule(TimeSpan logClearTime)
        {
            DateTime now = DateTime.Now;

            DateTime target = now.Date.Add(logClearTime);

            if (target <= now)
                target = target.AddDays(1);

            TimeSpan initialDelay = target - now;
            TimeSpan interval = TimeSpan.FromDays(1);

            _timer = new System.Threading.Timer(
                ClearLog,
                null,
                initialDelay,
                interval
            );
        }

        public void StopClearLogsSchedule()
        {
            Log($"Stop Clearing Logs");
            _timer?.Dispose();
            _timer = null;
        }

        private void ClearLog(object state)
        {
            Log($"Start Clearing Logs");

            if (File.Exists(logFile))
            {
                File.WriteAllText(logFile, string.Empty);
            }
        }

        private void lbLogs_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;

            string s = lbLogs.Items[e.Index].ToString();
            bool isError = s.StartsWith("[ERROR]");

            e.DrawBackground();
            e.Graphics.DrawString(
                s,
                e.Font,
                new SolidBrush(isError ? Color.Red : Color.Navy),
                e.Bounds.X + 2,
                e.Bounds.Y);
            e.DrawFocusRectangle();
        }

        private void btnSettings_Click(object sender, EventArgs e)
        {
            new Config().ShowDialog();
        }

        private void btnClear_Click(object sender, EventArgs e)
        {
            lbLogs.Items.Clear();
            Log("Logs cleared");
        }

    }
}
