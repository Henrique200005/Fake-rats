using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;

// O som vai EMBUTIDO no exe (recurso "VerityAudio.Sound.mp3"), por isso quem
// recebe o programa nao precisa do ficheiro mp3. Na primeira utilizacao o som
// e' extraido para a pasta temporaria (o MCI precisa de um ficheiro em disco)
// e apagado quando o prank para.
namespace VerityAudio.Audio
{
    internal static class SoundSource
    {
        private const string ResourceName = "VerityAudio.Sound.mp3";
        private static string _tempFile;

        public static string Prepare(out string error)
        {
            error = null;
            CleanStaleFiles();

            // Nome por processo: um --play-test nunca pisa o som que o prank
            // em execucao esta a usar.
            string path = TempPath();
            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                using (Stream stream = Assembly.GetExecutingAssembly()
                    .GetManifestResourceStream(ResourceName))
                {
                    if (stream != null)
                    {
                        using (FileStream file = File.Create(path))
                        {
                            stream.CopyTo(file);
                        }
                        _tempFile = path;
                        return path;
                    }
                }
                error = "som embutido nao encontrado";
            }
            catch (Exception ex)
            {
                error = ex.Message;
            }

            // Reserva (desenvolvimento): um mp3 ao lado do exe.
            string external = FindExternal();
            if (external != null)
            {
                return external;
            }
            return null;
        }

        public static void Cleanup()
        {
            // Apaga apenas o ficheiro que ESTE processo extraiu. (Uma segunda
            // instancia em modo --list/--parar nunca pode apagar o som que o
            // prank em execucao esta a usar.)
            string path = _tempFile;
            _tempFile = null;
            if (path == null)
            {
                return;
            }
            DeleteFileAndFolder(path);
        }

        // Limpeza para a recuperacao: nao ha instancia a correr, por isso
        // podemos apagar os ficheiros temporarios mesmo que tenham sido
        // deixados por um crash.
        public static void CleanupLeftovers()
        {
            _tempFile = null;
            try
            {
                string folder = Path.Combine(Path.GetTempPath(), "VerityAudio");
                if (!Directory.Exists(folder))
                {
                    return;
                }
                foreach (string file in Directory.GetFiles(folder, "*.mp3"))
                {
                    try
                    {
                        File.Delete(file);
                    }
                    catch (Exception)
                    {
                    }
                }
                if (Directory.GetFileSystemEntries(folder).Length == 0)
                {
                    Directory.Delete(folder);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void DeleteFileAndFolder(string path)
        {
            bool deleted = false;
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                deleted = !File.Exists(path);
            }
            catch (Exception)
            {
            }

            if (!deleted)
            {
                // O MCI pode manter o ficheiro aberto ate' o processo terminar.
                // Deixa um cmd a apaga-lo 1 segundo depois de sairmos.
                ScheduleDelete(path);
                return;
            }

            try
            {
                string folder = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder) &&
                    Directory.GetFileSystemEntries(folder).Length == 0)
                {
                    Directory.Delete(folder);
                }
            }
            catch (Exception)
            {
            }
        }

        private static void ScheduleDelete(string path)
        {
            try
            {
                string folder = Path.GetDirectoryName(path);
                string command = "/c ping -n 2 127.0.0.1 >nul & del /f /q \"" + path + "\"";
                if (!string.IsNullOrEmpty(folder))
                {
                    command += " & rmdir \"" + folder + "\"";
                }
                var info = new ProcessStartInfo("cmd.exe", command);
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(info);
            }
            catch (Exception)
            {
            }
        }

        // Apaga restos de processos anteriores (ex.: depois de um crash). Nunca
        // toca no ficheiro de um processo que ainda esteja vivo.
        private static void CleanStaleFiles()
        {
            try
            {
                string folder = Path.Combine(Path.GetTempPath(), "VerityAudio");
                if (!Directory.Exists(folder))
                {
                    return;
                }
                int self = Process.GetCurrentProcess().Id;
                foreach (string file in Directory.GetFiles(folder, "verity_*.mp3"))
                {
                    string name = Path.GetFileNameWithoutExtension(file);
                    string pidText = name.Substring("verity_".Length);
                    int pid;
                    if (!int.TryParse(pidText, out pid) || pid == self)
                    {
                        continue;
                    }
                    bool alive = false;
                    try
                    {
                        Process.GetProcessById(pid).Dispose();
                        alive = true;
                    }
                    catch (ArgumentException)
                    {
                        alive = false;
                    }
                    if (alive)
                    {
                        continue;
                    }
                    try
                    {
                        File.Delete(file);
                    }
                    catch (Exception)
                    {
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static string TempPath()
        {
            int pid = Process.GetCurrentProcess().Id;
            return Path.Combine(Path.GetTempPath(), "VerityAudio", "verity_" + pid + ".mp3");
        }

        private static string FindExternal()
        {
            try
            {
                string dir = AppDomain.CurrentDomain.BaseDirectory;
                for (int level = 0; level < 3 && !string.IsNullOrEmpty(dir); level++)
                {
                    string[] files = Directory.GetFiles(dir, "*.mp3");
                    if (files.Length > 0)
                    {
                        return files[0];
                    }
                    dir = Path.GetDirectoryName(dir);
                }
            }
            catch (Exception)
            {
            }
            return null;
        }
    }
}
