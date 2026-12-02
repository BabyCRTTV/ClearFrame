using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

// Start the installed assembly on an STA thread and inspect the real form in its message loop.
// A Windows service session can create windows without exposing a MainWindowTitle to PowerShell.
class UiSmoke
{
    [STAThread] static int Main(string[] args)
    {
        bool verified = false;
        try
        {
            var app = Assembly.LoadFrom(Path.GetFullPath(args[0]));
            using (var timer = new Timer { Interval = 300 })
            {
                timer.Tick += delegate
                {
                    var form = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.Text == "ClearFrame");
                    if (form == null || !form.IsHandleCreated || !form.Visible) return;
                    foreach (var panel in form.Controls.OfType<TableLayoutPanel>())
                        verified = panel.Controls.OfType<ListView>().Any() &&
                            panel.Controls.OfType<FlowLayoutPanel>().SelectMany(p => p.Controls.OfType<Button>()).Any(b => b.Text.Contains("photos"));
                    timer.Stop();
                    form.Close();
                };
                timer.Start();
                app.EntryPoint.Invoke(null, null);
            }
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        return verified ? 0 : 1;
    }
}
