using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Nikse.SubtitleEdit.Controls;
using Nikse.SubtitleEdit.Core.Common;
using Nikse.SubtitleEdit.Forms.Options;
using Nikse.SubtitleEdit.Logic;

class TestComboBoxAccessibility
{
    delegate void WinEvent(IntPtr hook, uint evt, IntPtr window, int obj, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, WinEvent callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    static int checks;
    static void Check(bool result, string name) { if (!result) throw new Exception(name); checks++; Console.WriteLine("PASS " + name); }

    [STAThread] static int Main()
    {
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
        var data = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "accessibility-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(data);
        foreach (var name in new[] { "DataDirectory", "DictionariesDirectory", "WaveformsDirectory", "AutoBackupDirectory", "SettingsFileName" })
            typeof(Configuration).GetField(name).SetValue(null, name == "SettingsFileName" ? Path.Combine(data, "Settings.xml") : data + Path.DirectorySeparatorChar);
        Configuration.Settings.WordLists.UseOnlineNames = false;
        Configuration.Settings.General.CheckForUpdates = false;
        File.WriteAllText(Path.Combine(data, "en_names.xml"), "<names />");
        File.WriteAllText(Path.Combine(data, "ru_names.xml"), "<names />");
        using (var form = new Form { ShowInTaskbar = false, StartPosition = FormStartPosition.Manual, Left = -3000 })
        using (var combo = new NikseComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "Language" })
        {
            form.Controls.Add(combo); combo.Items.Add("English"); combo.Items.Add("Русский"); combo.SelectedIndex = 0;
            form.Show(); combo.Focus(); Application.DoEvents();
            Check(combo.AccessibilityObject.Role == AccessibleRole.ComboBox, "MSAA reports combo role");
            Check(combo.AccessibilityObject.Name == "Language", "MSAA exposes label");
            Check(combo.AccessibilityObject.Value == "English", "MSAA exposes selected value");
            var events = 0;
            WinEvent callback = (hook, evt, window, obj, child, thread, time) => { if (window == combo.Handle && obj == -4 && child == 0) events++; };
            var eventHook = SetWinEventHook(0x800E, 0x800E, IntPtr.Zero, callback, (uint)Process.GetCurrentProcess().Id, 0, 0);
            Check(eventHook != IntPtr.Zero, "Windows value-event hook installed");
            try
            {
                combo.SelectedIndex = 1;
                var deadline = Stopwatch.StartNew();
                while (events == 0 && deadline.ElapsedMilliseconds < 2000) { Application.DoEvents(); Thread.Sleep(10); }
                Check(events > 0, "selection emits actual MSAA value-change event");
                Check(combo.AccessibilityObject.Value == "Русский", "updated value reaches assistive technology");
                combo.SelectedIndex = -1;
                Check(combo.AccessibilityObject.Value == "", "cleared selection exposes empty value");
            }
            finally { UnhookWinEvent(eventHook); GC.KeepAlive(callback); }
            combo.AccessibleRole = AccessibleRole.List;
            Check(combo.AccessibilityObject.Role == AccessibleRole.List, "explicit role remains supported");
        }
        using (var words = new WordLists())
        {
            var combo = (NikseComboBox)words.Controls.Find("comboBoxWordListLanguage", true)[0];
            Check(combo.AccessibleName == LanguageSettings.Current.Settings.Language.Replace("&", ""), "word-list language has localized accessible label");
            Check(combo.AccessibilityObject.Value == combo.Text && combo.Items.Count >= 2, "real word-list selection exposes current language");
        }
        Console.WriteLine("RESULT " + checks + " passed 0 failed");
        return 0;
    }
}
