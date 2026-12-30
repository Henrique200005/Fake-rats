using System;
using System.Diagnostics;
using Microsoft.Win32;

// Arranque automatico com o Windows.
// Como o programa exige admin, uma simples chave Run mostraria o pedido de UAC
// no logon. Por isso criamos uma Tarefa Agendada "no logon" com privilegios
// maximos: arranca elevada e sem janela. Se a tarefa falhar (ex.: sem admin),
// usamos a chave Run como reserva. Tudo e' removido quando o prank para.
namespace VerityAudio.SystemFx
{
    internal static class AutostartManager
    {
        private const string TaskName = "VerityAudio";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "VerityAudio";

        /// <returns>true se criou a tarefa elevada; false se usou a chave Run.</returns>
        public static bool Enable(string exePath)
        {
            Disable();

            string arguments = "/Create /TN \"" + TaskName + "\" /TR \"\\\"" + exePath +
                "\\\"\" /SC ONLOGON /RL HIGHEST /F";
            if (RunSchtasks(arguments) == 0)
            {
                return true;
            }

            // Reserva: chave Run (no logon o Windows pede UAC por causa do admin).
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath))
                {
                    key.SetValue(RunValueName, "\"" + exePath + "\"", RegistryValueKind.String);
                }
            }
            catch (Exception)
            {
            }
            return false;
        }

        public static void Disable()
        {
            RunSchtasks("/Delete /TN \"" + TaskName + "\" /F");
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key != null)
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static int RunSchtasks(string arguments)
        {
            try
            {
                var info = new ProcessStartInfo("schtasks.exe", arguments);
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                using (Process process = Process.Start(info))
                {
                    process.WaitForExit(15000);
                    return process.HasExited ? process.ExitCode : -1;
                }
            }
            catch (Exception)
            {
                return -1;
            }
        }
    }
}
