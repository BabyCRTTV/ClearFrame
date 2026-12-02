using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

[assembly: AssemblyTitle("ClearFrame")]
[assembly: AssemblyCompany("8BitTrade")]
[assembly: AssemblyProduct("ClearFrame")]
[assembly: AssemblyVersion("1.0.0.0")]
namespace ClearFrame
{
    internal static class App
    {
        [STAThread] static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainWindow());
        }
    }

    internal sealed class MainWindow : Form
    {
        readonly ListView queue = new ListView();
        readonly Label status = new Label(), hint = new Label();
        readonly Button add = new Button(), clear = new Button(), clean = new Button(), open = new Button();
        readonly ComboBox camera = new ComboBox();
        readonly Engine engine = new Engine(Path.Combine(Path.GetDirectoryName(typeof(MainWindow).Assembly.Location), "engine", "exiftool.exe"));
        readonly Color ink = Color.FromArgb(28, 42, 50), teal = Color.FromArgb(15, 101, 92);
        string lastFolder;
        bool busy;

        internal MainWindow()
        {
            Text = "ClearFrame";
            Font = new Font("Segoe UI", 10);
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            BackColor = Color.FromArgb(248, 249, 247);
            ForeColor = ink;
            AutoScaleMode = AutoScaleMode.Dpi;
            MinimumSize = new Size(620, 440);
            ClientSize = new Size(790, 490);
            StartPosition = FormStartPosition.CenterScreen;
            AllowDrop = true;

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22,16,22,16), RowCount = 7, ColumnCount = 1 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            for (int i = 0; i < 7; ++i)
                layout.RowStyles.Add(i == 3 ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
            Controls.Add(layout);
            var title = new Label { Text = "ClearFrame", AutoSize = true, Font = new Font(Font.FontFamily, 22, FontStyle.Bold), ForeColor = ink };
            layout.Controls.Add(title, 0, 0);
            hint.Text = "Drop photos to inspect their metadata. Save cleaned copies when you’re ready.";
            hint.AutoSize = true;
            hint.Margin = new Padding(3, 2, 3, 12);
            layout.Controls.Add(hint, 0, 1);

            var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
            Configure(add, "&Add photos…", false);
            Configure(clear, "Clear list", false);
            tools.Controls.Add(add);
            tools.Controls.Add(clear);
            layout.Controls.Add(tools, 0, 2);
            queue.Dock = DockStyle.Fill;
            queue.View = View.Details;
            queue.FullRowSelect = true;
            queue.ShowItemToolTips = true;
            queue.HideSelection = false;
            queue.Columns.Add("Photo", 250);
            queue.Columns.Add("Metadata / result", 400);
            queue.AccessibleName = "Photos and metadata results";
            queue.Resize += delegate { queue.Columns[0].Width = Math.Min(285, queue.ClientSize.Width * 2 / 5); queue.Columns[1].Width = Math.Max(100, queue.ClientSize.Width - queue.Columns[0].Width - 24); };
            layout.Controls.Add(queue, 0, 3);

            var settings = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, Margin = new Padding(0,8,0,6) };
            settings.Controls.Add(new Label { Text = "Camera EXIF", AutoSize = true, Margin = new Padding(3,8,8,0) });
            camera.AccessibleName = "Camera EXIF";
            camera.DropDownStyle = ComboBoxStyle.DropDownList;
            camera.Width = 282;
            camera.Items.AddRange(new object[] { "Remove private fields", "Keep camera details (including GPS)", "Add placeholder camera (JPEG only)" });
            camera.SelectedIndex = 0;
            settings.Controls.Add(camera);
            layout.Controls.Add(settings, 0, 4);

            var actions = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill };
            Configure(clean, "Save &clean copies…", true);
            Configure(open, "Open output folder", false);
            actions.Controls.Add(clean);
            actions.Controls.Add(open);
            layout.Controls.Add(actions, 0, 5);
            status.AutoSize = true;
            status.Margin = new Padding(3,6,3,2);
            status.Text = "JPEG, PNG, WebP, AVIF and HEIC";
            layout.Controls.Add(status, 0, 6);

            add.Click += async delegate
            {
                using (var dialog = new OpenFileDialog { Multiselect = true, Filter = "Supported photos|*.jpg;*.jpeg;*.jpe;*.png;*.webp;*.avif;*.heic;*.heif", Title = "Add photos" })
                    if (dialog.ShowDialog(this) == DialogResult.OK) await AddPhotos(dialog.FileNames);
            };
            DragEnter += delegate(object sender, DragEventArgs e) { e.Effect = !busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; };
            DragDrop += async delegate(object sender, DragEventArgs e) { if (!busy) await AddPhotos((string[])e.Data.GetData(DataFormats.FileDrop)); };
            clean.Click += async delegate
            {
                using (var dialog = new FolderBrowserDialog { Description = "Choose a folder for cleaned copies.", SelectedPath = lastFolder ?? Path.GetDirectoryName(queue.Items[0].Name) })
                    if (dialog.ShowDialog(this) == DialogResult.OK) await SavePhotos(dialog.SelectedPath);
            };
            clear.Click += delegate { queue.Items.Clear(); status.Text = "JPEG, PNG, WebP, AVIF and HEIC"; SetBusy(false); };
            open.Click += delegate
            {
                try { Process.Start(new ProcessStartInfo(lastFolder) { UseShellExecute = true }); }
                catch (Exception ex) { status.Text = ex.Message; }
            };
            queue.DoubleClick += delegate
            {
                if (queue.SelectedItems.Count > 0) MessageBox.Show(this,queue.SelectedItems[0].ToolTipText,"Photo details",MessageBoxButtons.OK,MessageBoxIcon.Information);
            };
            FormClosing += delegate(object sender, FormClosingEventArgs e) { if (busy) { e.Cancel = true; status.Text = "Finishing the current batch…"; } };
            SetBusy(false);
        }

        void Configure(Button button, string text, bool primary)
        {
            button.AutoSize = true;
            button.Text = text;
            button.FlatStyle = FlatStyle.Flat;
            button.Padding = new Padding(9,3,9,3);
            button.BackColor = primary ? teal : Color.White;
            button.ForeColor = primary ? Color.White : ink;
            button.FlatAppearance.BorderColor = primary ? teal : Color.FromArgb(188,199,197);
            button.Margin = new Padding(3,2,6,4);
        }
        void SetBusy(bool value)
        {
            busy = value;
            add.Enabled = camera.Enabled = !value;
            clear.Enabled = !value && queue.Items.Count > 0;
            clean.Enabled = !value && queue.Items.Cast<ListViewItem>().Any(i => i.Tag is Metadata);
            open.Enabled = !value && lastFolder != null;
        }
        async Task AddPhotos(string[] paths)
        {
            SetBusy(true);
            try
            {
                foreach (string file in paths)
                {
                    if (queue.Items.ContainsKey(file)) continue;
                    var row = queue.Items.Add(file, Path.GetFileName(file), -1);
                    row.SubItems.Add("Inspecting…");
                    try
                    {
                        Metadata m = await Task.Run(() => engine.Inspect(file));
                        row.Tag = m;
                        row.SubItems[1].Text = m.Summary;
                        row.ToolTipText = file + Environment.NewLine + m.Summary + Environment.NewLine +
                            string.Join(Environment.NewLine, m.Fields.Where(p => p.Key.StartsWith("XMP:") || p.Key.StartsWith("EXIF:") || p.Key.StartsWith("IPTC:") || p.Key.StartsWith("JUMBF:")).Take(60).Select(p => p.Key + "  " + p.Value));
                    }
                    catch (Exception ex) { ShowError(row, ex); }
                }
                status.Text = queue.Items.Count + " in list • Double-click a photo for details";
            }
            finally { SetBusy(false); }
        }
        async Task SavePhotos(string folder)
        {
            SetBusy(true);
            int saved = 0, errors = 0;
            var rows = queue.Items.Cast<ListViewItem>().Where(i => i.Tag is Metadata).ToList();
            var mode = (CameraMode)camera.SelectedIndex;
            try
            {
                foreach (var row in rows)
                {
                    status.Text = "Cleaning " + (saved + errors + 1) + " of " + rows.Count + "…";
                    try
                    {
                        string output = await Task.Run(() => engine.Clean(row.Name, folder, mode));
                        row.SubItems[1].Text = "Verified • " + Path.GetFileName(output);
                        row.ToolTipText = output + Environment.NewLine + "Image data SHA-256 verified.";
                        row.ForeColor = teal;
                        lastFolder = folder;
                        saved++;
                    }
                    catch (Exception ex) { ShowError(row, ex); errors++; }
                }
                status.Text = saved + " saved and verified" + (errors > 0 ? " • " + errors + " failed (double-click for details)" : "");
            }
            finally { SetBusy(false); }
        }
        static void ShowError(ListViewItem row, Exception ex)
        {
            row.ForeColor = Color.Maroon;
            row.SubItems[1].Text = "Skipped • " + ex.Message;
            row.ToolTipText = row.Name + Environment.NewLine + ex.Message;
        }
    }
}
