using Microsoft.Win32;

namespace GimboUpdater.App.Services;

/// <summary>Mit Windows starten: Eintrag unter HKCU\…\Run (keine Administratorrechte nötig), startet still im Infobereich.</summary>
public static class Autostart
{
    private const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "Gimbo Updater";

    private static string Exe => Environment.ProcessPath ?? "";

    public static bool IsOn
    {
        get
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(Key);
                return k?.GetValue(Name) is string s && s.Contains(Exe, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }

    public static void Set(bool on)
    {
        try
        {
            using var k = Registry.CurrentUser.CreateSubKey(Key);
            if (on && Exe.Length > 0) k.SetValue(Name, $"\"{Exe}\" --tray");
            else k.DeleteValue(Name, false);
        }
        catch
        {
            // ohne Autostart weiter
        }
    }
}
