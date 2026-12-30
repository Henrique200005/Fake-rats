using System;
using System.Globalization;
using Microsoft.Win32;

// Desativa/activa o Gestor de Tarefas de forma TEMPORARIA e reversivel.
// Usa HKCU (so afecta o utilizador actual) e guarda sempre o valor original
// para o repor exactamente como estava.
namespace RansomPrank.SystemFx
{
    internal static class TaskManagerGuard
    {
        private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Policies\System";
        private const string ValueName = "DisableTaskMgr";
        public const string Absent = "AUSENTE";

        public static string ReadCurrent()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(KeyPath, false))
                {
                    if (key == null)
                    {
                        return Absent;
                    }
                    object value = key.GetValue(ValueName, null);
                    if (value == null)
                    {
                        return Absent;
                    }
                    return Convert.ToString(value, CultureInfo.InvariantCulture);
                }
            }
            catch (Exception)
            {
                return Absent;
            }
        }

        /// So funciona com elevacao; devolve false se nao houver permissao
        /// (nesse caso quem garante o bloqueio e' o TaskManagerBlocker).
        public static bool TryDisable()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    key.SetValue(ValueName, 1, RegistryValueKind.DWord);
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool TryRestore(string original)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(KeyPath))
                {
                    int number;
                    if (string.IsNullOrEmpty(original) || original == Absent ||
                        !int.TryParse(original, NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                    {
                        key.DeleteValue(ValueName, false);
                    }
                    else
                    {
                        key.SetValue(ValueName, number, RegistryValueKind.DWord);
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
