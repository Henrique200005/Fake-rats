using System;
using Microsoft.Win32;

// Manages user-scoped autostart (HKCU\...\Run\BonziPrank) while the prank is active.
// Removed automatically when stopped via 123.txt on the Desktop or via Recuperar.bat.
namespace BonziPrank.SystemFx
{
    internal static class AutostartManager
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "BonziPrank";

        public static bool Enable(string exePath)
        {
            if (string.IsNullOrEmpty(exePath))
            {
                return false;
            }
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    if (key == null)
                    {
                        return false;
                    }
                    key.SetValue(ValueName, "\"" + exePath + "\"", RegistryValueKind.String);
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool Disable()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key != null)
                    {
                        key.DeleteValue(ValueName, false);
                    }
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
