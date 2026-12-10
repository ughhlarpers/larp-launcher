using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// The same executable is also copied to 1.3.0/larp.exe. As a child, it records
// the environment it actually received and exits without opening a game.
static class ResolutionTests {
    static readonly string[] Keys = { "LARP_RESOLUTION", "LARP_NATIVE_OUTPUT", "LARP_NATIVE_SIZE" };
    static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;
    const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;

    static IEnumerable<Control> Descendants(Control parent) {
        foreach (Control child in parent.Controls) {
            yield return child;
            foreach (var item in Descendants(child)) yield return item;
        }
    }

    static void WaitFor(Func<bool> ready, string message) {
        var clock = Stopwatch.StartNew();
        while (!ready() && clock.ElapsedMilliseconds < 7000) {
            Application.DoEvents();
            Thread.Sleep(10);
        }
        if (!ready()) throw new Exception(message);
    }

    static ComboBox EditorResolution(Form form) {
        return Descendants(form).OfType<ComboBox>().SingleOrDefault(box =>
            box.Visible && box.Items.Contains("recommended") && box.Items.Contains("1280x720"));
    }

    static void Exercise(string scenario) {
        // Limit network attempts to this offline fixture process.
        WebRequest.DefaultWebProxy = new WebProxy("http://127.0.0.1:1");
        Environment.SetEnvironmentVariable("LARP_NATIVE_OUTPUT", "2560x1440");
        Environment.SetEnvironmentVariable("LARP_NATIVE_SIZE", "3440x1440");
        var launcher = Assembly.LoadFrom(Path.Combine(Root, "LarpLauncher.exe")).GetType("Launcher", true);
        string result = Path.Combine(Root, "child-environment.txt");
        if (File.Exists(result)) File.Delete(result);
        using (var form = (Form)Activator.CreateInstance(launcher, true)) {
            form.ShowInTaskbar = false;
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(-24000, -24000);
            form.Show();
            var picker = Descendants(form).OfType<ComboBox>().Single(c => c.Name == "homePreset");
            var play = Descendants(form).OfType<Button>().Single(b => b.Name == "primaryLaunch");
            var defaults = (ComboBox)launcher.GetField("resolution", Instance).GetValue(form);
            WaitFor(() => play.Enabled && play.Text == "Play", "Home did not offer Play");

            string[] expected = { "1280x720", "", "" };
            switch (scenario) {
                case "game-setting":
                    defaults.SelectedItem = "Game setting";
                    expected = new[] { "2560x1440", "3840x2160", "3440x1440" };
                    break;
                case "defaults":
                    defaults.SelectedItem = "1280x720";
                    break;
                case "preset":
                    defaults.SelectedItem = "2560x1440";
                    picker.SelectedIndex = 1;
                    var edit = Descendants(form).OfType<Button>().Single(b => b.Name == "editHomePreset");
                    edit.PerformClick();
                    WaitFor(() => EditorResolution(form) != null, "The preset editor did not appear");
                    EditorResolution(form).SelectedItem = "1280x720";
                    Descendants(form).OfType<Button>().Single(b => b.Visible && b.Text == "save").PerformClick();
                    WaitFor(() => play.Visible, "The preset editor did not close");
                    if (picker.SelectedIndex != 1) throw new Exception("Saving switched away from the selected preset");
                    break;
                case "replay":
                    if (picker.Text != "Last played") throw new Exception("Expected to replay the saved 720p preset");
                    break;
                case "recommended":
                    picker.SelectedIndex = 2;
                    expected = new[] { "", "2560x1440", "3440x1440" };
                    break;
                default:
                    throw new ArgumentException("Unknown test case: " + scenario);
            }

            play.PerformClick();
            WaitFor(() => File.Exists(result), "Home did not start the test runtime");
            var actual = File.ReadAllLines(result);
            if (!actual.SequenceEqual(expected)) {
                throw new Exception(scenario + ": expected [" + String.Join(", ", expected) +
                    "], received [" + String.Join(", ", actual) + "] in " + String.Join(", ", Keys));
            }
            Console.WriteLine("PASS " + scenario + " child received [" + String.Join(", ", actual) + "]");
            form.Close();
        }
    }

    [STAThread] static int Main(string[] args) {
        try {
            if (args.Length > 0 && args[0] == "run") {
                string parent = Directory.GetParent(Path.GetDirectoryName(Application.ExecutablePath)).FullName;
                if (!File.Exists(Path.Combine(parent, "resolution-qa.marker"))) return 2;
                string output = Path.Combine(parent, "child-environment.txt");
                File.WriteAllLines(output + ".tmp", Keys.Select(key => Environment.GetEnvironmentVariable(key) ?? ""));
                File.Move(output + ".tmp", output);
            } else {
                if (args.Length != 1 || !File.Exists(Path.Combine(Root, "resolution-qa.marker"))) return 2;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Exercise(args[0]);
            }
            return 0;
        } catch (Exception ex) {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }
}
