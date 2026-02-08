using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Forms.DataVisualization.Charting;

namespace uart_skope
{
    //using System;
    //using System.Globalization;
    //using System.IO.Ports;
    //using System.Linq;
    //using System.Windows.Forms;
    //using System.Windows.Forms.DataVisualization.Charting;

    public partial class Form1 : Form
    {
        SerialPort sp;
        const int N = 200;
        // "Oszilloskop"-Index: alle 4 Kanäle werden pro UART-Zeile gleichzeitig aktualisiert
        int scopeIndex = 0;

        // Fester Y-Bereich (wie beim Oszilloskop). Passe das bei Bedarf an.
        // Beispiel: -10..+10 (Spannung in Volt). Wenn du z.B. ADC 0..4095 hast, ändere das auf 0..4095.
        const double Y_MIN = -10;
        const double Y_MAX = +10;
        public Form1()
        {
            InitializeComponent();

            // Charts beim Start initialisieren (Achsen + kariertes Raster sofort sichtbar)
            Setup(chart1); Setup(chart2); Setup(chart3); Setup(chart4);

            comboBoxPorts.DropDown += (s, e) => RefreshPorts();
            RefreshPorts();

            buttonConnect.Click += (s, e) => ToggleConnect();
        }

        void RefreshPorts()
        {
            var ports = SerialPort.GetPortNames().OrderBy(x => x).ToArray();
            var current = comboBoxPorts.SelectedItem?.ToString();

            comboBoxPorts.Items.Clear();
            comboBoxPorts.Items.AddRange(ports);

            if (ports.Length == 0) return;
            comboBoxPorts.SelectedItem = ports.Contains(current) ? current : ports[0];
        }

        void ToggleConnect()
        {
            if (sp != null && sp.IsOpen)
            {
                sp.Close();
                sp.Dispose();
                sp = null;
                buttonConnect.Text = "Connect";
                return;
            }

            var port = comboBoxPorts.SelectedItem?.ToString();
            if (string.IsNullOrEmpty(port))
            {
                MessageBox.Show("Kein COM-Port gefunden.");
                return;
            }

            sp = new SerialPort(port, 115200) { NewLine = "\n" };
            sp.DataReceived += Sp_DataReceived;

            try
            {
                sp.Open();
                buttonConnect.Text = "Disconnect";
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "UART Error");
                sp.Dispose();
                sp = null;
            }
        }

        void Sp_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                var p = sp.ReadLine().Trim().Split(';'); // "1.0;2.0;3.0;4.0\n"
                if (p.Length < 4) return;

                double v1 = double.Parse(p[0], CultureInfo.InvariantCulture);
                double v2 = double.Parse(p[1], CultureInfo.InvariantCulture);
                double v3 = double.Parse(p[2], CultureInfo.InvariantCulture);
                double v4 = double.Parse(p[3], CultureInfo.InvariantCulture);

                BeginInvoke(new Action(() =>
                {
                    // Oszilloskop-Style: fester Bereich, kein Wachsen, Werte werden in ein Ringbuffer-Fenster geschrieben
                    AddScopePoint(chart1, v1);
                    AddScopePoint(chart2, v2);
                    AddScopePoint(chart3, v3);
                    AddScopePoint(chart4, v4);

                    scopeIndex++;
                    if (scopeIndex >= N) scopeIndex = 0;

                }));
            }
            catch { }
        }

        void Setup(Chart c)
        {
            c.Series.Clear();
            c.ChartAreas.Clear();

            var a = new ChartArea("A");

            // Achsen sofort sichtbar (auch ohne Daten)
            a.AxisX.Enabled = AxisEnabled.True;
            a.AxisY.Enabled = AxisEnabled.True;

            // Feste Achsen wie beim Oszilloskop
            a.AxisX.Minimum = 0;
            a.AxisX.Maximum = N - 1;
            a.AxisY.Minimum = Y_MIN;
            a.AxisY.Maximum = Y_MAX;

            // Kariertes Raster
            a.AxisX.MajorGrid.Enabled = true;
            a.AxisY.MajorGrid.Enabled = true;
            a.AxisX.MinorGrid.Enabled = true;
            a.AxisY.MinorGrid.Enabled = true;

            // Raster-Intervalle (nach Geschmack anpassen)
            a.AxisX.MajorGrid.Interval = 20;
            a.AxisX.MinorGrid.Interval = 5;
            a.AxisY.MajorGrid.Interval = (Y_MAX - Y_MIN) / 10.0;
            a.AxisY.MinorGrid.Interval = (Y_MAX - Y_MIN) / 50.0;

            // X-Achse ist "Sample"-Index; Labels optional ausblenden (wir lassen sie an)
            // a.AxisX.LabelStyle.Enabled = false;

            c.ChartAreas.Add(a);

            var s = new Series("s")
            {
                ChartType = SeriesChartType.FastLine,
                BorderWidth = 2,
                IsXValueIndexed = true
            };
            c.Series.Add(s);

            // Wichtig: Punkte vorab füllen -> Achsen + Grid sind sofort da
            s.Points.Clear();
            for (int x = 0; x < N; x++)
                s.Points.AddXY(x, 0);
        }

        void AddScopePoint(Chart c, double y)
        {
            var s = c.Series[0];
            if (s.Points.Count < N) return; // sollte nicht passieren

            // Ringbuffer: wir überschreiben den aktuellen Punkt
            s.Points[scopeIndex].YValues[0] = y;

            // Optional: sofort neu zeichnen
            c.Invalidate();
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            try { if (sp != null && sp.IsOpen) sp.Close(); } catch { }
            base.OnFormClosing(e);
        }
    }


}
