using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

// Ficheiro de estado (estado.ini) guardado ao lado do exe.
// Permite recuperar tudo mesmo depois de um crash: valor original do
// Gestor de Tarefas e a lista de sessoes que abafamos.
namespace VerityAudio.Recovery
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
                    string key = line.Substring(0, sep);
                    if (string.Equals(key, "muted", StringComparison.OrdinalIgnoreCase))
                    {
                        continue; // lines repetidas - ver LoadMuted
                    }
                    data[key] = line.Substring(sep + 1);
                }
            }
            return data;
        }

        public static List<string> LoadMuted()
        {
            var keys = new List<string>();
            lock (Sync)
            {
                if (!File.Exists(FilePath))
                {
                    return keys;
                }
                foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("muted=", StringComparison.OrdinalIgnoreCase))
                    {
                        string value = line.Substring(6);
                        if (value.Length > 0)
                        {
                            keys.Add(value);
                        }
                    }
                }
            }
            return keys;
        }

        public static void Save(Dictionary<string, string> data, IList<string> mutedKeys)
        {
            lock (Sync)
            {
                var builder = new StringBuilder();
                builder.AppendLine("# estado do VerityAudio - usado para recuperar apos um crash");
                if (data != null)
                {
                    foreach (KeyValuePair<string, string> pair in data)
                    {
                        builder.Append(pair.Key).Append('=').Append(pair.Value).AppendLine();
                    }
                }
                if (mutedKeys != null)
                {
                    for (int i = 0; i < mutedKeys.Count; i++)
                    {
                        builder.Append("muted=").Append(mutedKeys[i]).AppendLine();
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
