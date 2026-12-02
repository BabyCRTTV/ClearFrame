using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

// Exercise the installed assembly on its UI thread. Service sessions do not always
// expose their window titles to an external process.
class UiSmoke
{
    [STAThread] static int Main(string[] args)
    {
        bool verified = false;
        try
        {
            var app = Assembly.LoadFrom(Path.GetFullPath(args[0]));
            EventHandler inspectWindow = null;
            inspectWindow = async delegate
            {
                var form = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.Text == "ClearFrame");
                if (form == null || !form.IsHandleCreated || !form.Visible) return;
                Application.Idle -= inspectWindow;
                try
                {
                    var panel = form.Controls.OfType<TableLayoutPanel>().Single();
                    var queue = panel.Controls.OfType<ListView>().Single();
                    var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    var add = form.GetType().GetMethod("AddPhotos", flags);
                    var save = form.GetType().GetMethod("SavePhotos", flags);
                    await (Task)add.Invoke(form, new object[] { new[] { Path.GetFullPath(args[1]) } });
                    if (queue.Items.Count != 1 || !queue.Items[0].SubItems[1].Text.Contains("XMP"))
                        throw new Exception("The photo list did not show the inspected metadata.");
                    await (Task)save.Invoke(form, new object[] { Path.GetFullPath(args[2]) });
                    verified = queue.Items[0].SubItems[1].Text.StartsWith("Verified");
                    if (!verified) Console.Error.WriteLine(queue.Items[0].ToolTipText);
                }
                catch (Exception ex) { Console.Error.WriteLine(ex); }
                finally { form.Close(); }
            };
            Application.Idle += inspectWindow;
            app.EntryPoint.Invoke(null, null);
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        return verified ? 0 : 1;
    }
}
