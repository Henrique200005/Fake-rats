using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// Ficheiro de estado (estado.ini) guardado ao lado do exe.
// Permite recuperar tudo mesmo depois de um crash: valor original do
// Gestor de Tarefas e se os icones do desktop estavam visiveis.
namespace RansomPrank.Recovery
{
    internal static class StateStore
    {
        private static readonly object Sync = new object();

        public static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "estado.ini"); }
        }

        public static Dictionary<string, string> Load()
        {
            var data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            lock (Sync)
            {
                if (!File.Exists(FilePath))
                {
                    return data;
                }
                foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#"))
                    {
                        continue;
                    }
                    int sep = line.IndexOf('=');
                    if (sep <= 0)
                    {
                        continue;
                    }
                    data[line.Substring(0, sep)] = line.Substring(sep + 1);
                }
            }
            return data;
        }

        public static void Save(Dictionary<string, string> data)
        {
            lock (Sync)
            {
                var builder = new StringBuilder();
                builder.AppendLine("# estado do RansomPrank - usado para recuperar apos um crash");
                if (data != null)
                {
                    foreach (KeyValuePair<string, string> pair in data)
                    {
                        builder.Append(pair.Key).Append('=').Append(pair.Value).AppendLine();
                    }
                }
                File.WriteAllText(FilePath, builder.ToString(), new UTF8Encoding(false));
            }
        }

        public static void Delete()
        {
            lock (Sync)
            {
                if (File.Exists(FilePath))
                {
                    File.Delete(FilePath);
                }
            }
        }
    }
}
