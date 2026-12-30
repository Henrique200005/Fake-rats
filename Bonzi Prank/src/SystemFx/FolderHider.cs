using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Microsoft.Win32;
using BonziPrank.Interop;

// Temporarily hides Desktop folders from heaviest to lightest (by size) using
// FileAttributes.Hidden — NEVER deletes or modifies folder contents.
// Also temporarily sets Explorer "Show hidden files/folders" off so hidden
// folders actually disappear even if the user had hidden items visible, and
// restores both folder attributes and Explorer settings on exit/recovery.
namespace BonziPrank.SystemFx
{
    internal sealed class FolderHider
    {
        private const string ExplorerAdvancedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string Absent = "ABSENT";

        private sealed class FolderEntry
        {
            public string Path;
            public long SizeBytes;
            public FileAttributes OriginalAttributes;
        }

        private readonly List<FolderEntry> _queue = new List<FolderEntry>();
        private readonly List<FolderEntry> _hidden = new List<FolderEntry>();
        private int _nextIndex;
        private string _originalHiddenReg = Absent;
        private string _originalSuperHiddenReg = Absent;
        private bool _explorerSettingChanged;

        public int HiddenCount
        {
            get { return _hidden.Count; }
        }

        public int TotalCandidates
        {
            get { return _queue.Count; }
        }

        public void LoadDesktopFolders(IDictionary<string, string> existingState)
        {
            _queue.Clear();
            _hidden.Clear();
            _nextIndex = 0;

            string savedChanged;
            if (existingState != null &&
                existingState.TryGetValue("explorer_hidden_changed", out savedChanged) &&
                savedChanged == "1")
            {
                _explorerSettingChanged = true;
                if (!existingState.TryGetValue("explorer_hidden_orig", out _originalHiddenReg))
                {
                    _originalHiddenReg = "1";
                }
                if (!existingState.TryGetValue("explorer_superhidden_orig", out _originalSuperHiddenReg))
                {
                    _originalSuperHiddenReg = Absent;
                }
            }
            else
            {
                _explorerSettingChanged = false;
                _originalHiddenReg = ReadAdvancedValue("Hidden");
                _originalSuperHiddenReg = ReadAdvancedValue("ShowSuperHidden");
            }

            var alreadyTracked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (existingState != null)
            {
                foreach (KeyValuePair<string, string> pair in existingState)
                {
                    if (!pair.Key.StartsWith("folder_", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    FolderEntry restoredEntry = ParseEntry(pair.Value);
                    if (restoredEntry != null)
                    {
                        _hidden.Add(restoredEntry);
                        alreadyTracked.Add(restoredEntry.Path);
                    }
                }
            }

            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            if (string.IsNullOrEmpty(desktop) || !Directory.Exists(desktop))
            {
                return;
            }

            string[] dirs;
            try
            {
                dirs = Directory.GetDirectories(desktop);
            }
            catch (Exception)
            {
                return;
            }

            for (int i = 0; i < dirs.Length; i++)
            {
                string dir = dirs[i];
                if (alreadyTracked.Contains(dir))
                {
                    continue;
                }
                try
                {
                    var info = new DirectoryInfo(dir);
                    FileAttributes attrs = info.Attributes;
                    if ((attrs & FileAttributes.Hidden) != 0 ||
                        (attrs & FileAttributes.System) != 0 ||
                        (attrs & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }

                    long size = EstimateDirectorySize(dir);
                    _queue.Add(new FolderEntry
                    {
                        Path = dir,
                        SizeBytes = size,
                        OriginalAttributes = attrs
                    });
                }
                catch (Exception)
                {
                }
            }

            _queue.Sort(delegate(FolderEntry a, FolderEntry b)
            {
                return b.SizeBytes.CompareTo(a.SizeBytes);
            });
        }

        public bool PeekNextHeaviest(out string folderPath, out string folderName, out long sizeBytes)
        {
            folderPath = null;
            folderName = null;
            sizeBytes = 0;

            while (_nextIndex < _queue.Count)
            {
                FolderEntry entry = _queue[_nextIndex];
                if (!Directory.Exists(entry.Path))
                {
                    _nextIndex++;
                    continue;
                }
                folderPath = entry.Path;
                folderName = Path.GetFileName(entry.Path);
                sizeBytes = entry.SizeBytes;
                return true;
            }
            return false;
        }

        public bool HideNextHeaviest(Action persistState, out string folderName, out long sizeBytes)
        {
            folderName = null;
            sizeBytes = 0;

            while (_nextIndex < _queue.Count)
            {
                FolderEntry entry = _queue[_nextIndex++];
                try
                {
                    if (!Directory.Exists(entry.Path))
                    {
                        continue;
                    }

                    FileAttributes current = File.GetAttributes(entry.Path);
                    entry.OriginalAttributes = current;
                    _hidden.Add(entry);

                    bool needHideSetting = !_explorerSettingChanged;
                    _explorerSettingChanged = true;
                    if (persistState != null)
                    {
                        persistState();
                    }

                    if (needHideSetting)
                    {
                        SetExplorerShowHidden(false);
                    }

                    File.SetAttributes(entry.Path, current | FileAttributes.Hidden);
                    folderName = Path.GetFileName(entry.Path);
                    sizeBytes = entry.SizeBytes;

                    NotifyShellPath(entry.Path, true);
                    return true;
                }
                catch (Exception)
                {
                }
            }

            return false;
        }

        public void ExportState(IDictionary<string, string> state)
        {
            if (state == null)
            {
                return;
            }
            state["explorer_hidden_changed"] = _explorerSettingChanged ? "1" : "0";
            state["explorer_hidden_orig"] = _originalHiddenReg ?? Absent;
            state["explorer_superhidden_orig"] = _originalSuperHiddenReg ?? Absent;

            for (int i = 0; i < _hidden.Count; i++)
            {
                FolderEntry entry = _hidden[i];
                state["folder_" + i] = ((int)entry.OriginalAttributes).ToString(CultureInfo.InvariantCulture) + "|" + entry.Path;
            }
        }

        public bool RestoreAll()
        {
            bool ok = true;
            for (int i = 0; i < _hidden.Count; i++)
            {
                if (!RestoreEntry(_hidden[i]))
                {
                    ok = false;
                }
            }
            _hidden.Clear();

            if (_explorerSettingChanged)
            {
                if (!RestoreExplorerSettings(_originalHiddenReg, _originalSuperHiddenReg))
                {
                    ok = false;
                }
                _explorerSettingChanged = false;
            }

            NotifyDesktopRefresh();
            return ok;
        }

        public static bool RestoreFromState(IDictionary<string, string> state)
        {
            if (state == null)
            {
                return true;
            }
            bool ok = true;
            foreach (KeyValuePair<string, string> pair in state)
            {
                if (!pair.Key.StartsWith("folder_", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                FolderEntry entry = ParseEntry(pair.Value);
                if (entry != null && !RestoreEntry(entry))
                {
                    ok = false;
                }
            }

            string changed;
            if (state.TryGetValue("explorer_hidden_changed", out changed) && changed == "1")
            {
                string origHidden, origSuper;
                state.TryGetValue("explorer_hidden_orig", out origHidden);
                state.TryGetValue("explorer_superhidden_orig", out origSuper);
                if (!RestoreExplorerSettings(origHidden, origSuper))
                {
                    ok = false;
                }
            }

            NotifyDesktopRefresh();
            return ok;
        }

        private static bool RestoreEntry(FolderEntry entry)
        {
            try
            {
                if (!Directory.Exists(entry.Path))
                {
                    return true;
                }
                FileAttributes target = entry.OriginalAttributes & ~FileAttributes.Hidden;
                if (target == 0)
                {
                    target = FileAttributes.Directory;
                }
                File.SetAttributes(entry.Path, target);
                NotifyShellPath(entry.Path, false);
                return (File.GetAttributes(entry.Path) & FileAttributes.Hidden) == 0;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string ReadAdvancedValue(string valueName)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(ExplorerAdvancedKey, false))
                {
                    if (key == null) return Absent;
                    object val = key.GetValue(valueName, null);
                    return val == null ? Absent : Convert.ToString(val, CultureInfo.InvariantCulture);
                }
            }
            catch (Exception)
            {
                return Absent;
            }
        }

        private static void SetExplorerShowHidden(bool showHidden)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(ExplorerAdvancedKey))
                {
                    if (key != null)
                    {
                        key.SetValue("Hidden", showHidden ? 1 : 2, RegistryValueKind.DWord);
                        if (!showHidden)
                        {
                            key.SetValue("ShowSuperHidden", 0, RegistryValueKind.DWord);
                        }
                    }
                }
            }
            catch (Exception)
            {
            }

            UpdateShellShowAllFlag(showHidden);
            BroadcastShellState();
        }

        private static bool RestoreExplorerSettings(string origHidden, string origSuperHidden)
        {
            bool ok = true;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(ExplorerAdvancedKey))
                {
                    if (key != null)
                    {
                        RestoreDwordOrDelete(key, "Hidden", origHidden);
                        RestoreDwordOrDelete(key, "ShowSuperHidden", origSuperHidden);
                    }
                }
            }
            catch (Exception)
            {
                ok = false;
            }

            bool shouldShow = origHidden == "1";
            UpdateShellShowAllFlag(shouldShow);
            BroadcastShellState();
            return ok;
        }

        private static void RestoreDwordOrDelete(RegistryKey key, string valueName, string original)
        {
            int parsed;
            if (string.IsNullOrEmpty(original) || original == Absent ||
                !int.TryParse(original, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed))
            {
                key.DeleteValue(valueName, false);
            }
            else
            {
                key.SetValue(valueName, parsed, RegistryValueKind.DWord);
            }
        }

        private static void UpdateShellShowAllFlag(bool showAll)
        {
            try
            {
                var ss = new Native.SHELLSTATE();
                Native.SHGetSetSettings(ref ss, Native.SSF_SHOWALLOBJECTS, false);
                if (showAll)
                {
                    ss.bitvector1 |= 1u;
                }
                else
                {
                    ss.bitvector1 &= ~1u;
                }
                Native.SHGetSetSettings(ref ss, Native.SSF_SHOWALLOBJECTS, true);
            }
            catch (Exception)
            {
            }
        }

        private static void BroadcastShellState()
        {
            try
            {
                UIntPtr result;
                Native.SendMessageTimeout(
                    Native.HWND_BROADCAST,
                    Native.WM_SETTINGCHANGE,
                    IntPtr.Zero,
                    "ShellState",
                    Native.SMTO_ABORTIFHUNG,
                    800,
                    out result);
                Native.SHChangeNotify(Native.SHCNE_ASSOCCHANGED, Native.SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero);
            }
            catch (Exception)
            {
            }
        }

        private static void NotifyShellPath(string folderPath, bool isDirUpdateToo)
        {
            try
            {
                Native.SHChangeNotify(
                    Native.SHCNE_UPDATEITEM,
                    Native.SHCNF_PATHW | Native.SHCNF_FLUSH,
                    folderPath,
                    IntPtr.Zero);
                if (isDirUpdateToo)
                {
                    NotifyDesktopRefresh();
                }
            }
            catch (Exception)
            {
            }
        }

        private static void NotifyDesktopRefresh()
        {
            try
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                if (!string.IsNullOrEmpty(desktop))
                {
                    Native.SHChangeNotify(
                        Native.SHCNE_UPDATEDIR,
                        Native.SHCNF_PATHW | Native.SHCNF_FLUSH,
                        desktop,
                        IntPtr.Zero);
                }
            }
            catch (Exception)
            {
            }
        }

        private static FolderEntry ParseEntry(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return null;
            }
            int sep = raw.IndexOf('|');
            if (sep <= 0 || sep >= raw.Length - 1)
            {
                return null;
            }
            int attrInt;
            if (!int.TryParse(raw.Substring(0, sep), NumberStyles.Integer, CultureInfo.InvariantCulture, out attrInt))
            {
                return null;
            }
            return new FolderEntry
            {
                Path = raw.Substring(sep + 1),
                OriginalAttributes = (FileAttributes)attrInt
            };
        }

        // Capped traversal so large directories never cause excessive disk/CPU load.
        private static long EstimateDirectorySize(string rootPath)
        {
            long total = 0;
            int filesScanned = 0;
            const int maxFiles = 1500;
            const int maxDepth = 4;

            var stack = new Stack<KeyValuePair<string, int>>();
            stack.Push(new KeyValuePair<string, int>(rootPath, 0));

            while (stack.Count > 0 && filesScanned < maxFiles)
            {
                KeyValuePair<string, int> item = stack.Pop();
                string dir = item.Key;
                int depth = item.Value;

                try
                {
                    string[] files = Directory.GetFiles(dir);
                    for (int i = 0; i < files.Length && filesScanned < maxFiles; i++)
                    {
                        filesScanned++;
                        try
                        {
                            total += new FileInfo(files[i]).Length;
                        }
                        catch (Exception)
                        {
                        }
                    }

                    if (depth < maxDepth)
                    {
                        string[] subDirs = Directory.GetDirectories(dir);
                        for (int i = 0; i < subDirs.Length; i++)
                        {
                            try
                            {
                                FileAttributes a = File.GetAttributes(subDirs[i]);
                                if ((a & FileAttributes.ReparsePoint) == 0)
                                {
                                    stack.Push(new KeyValuePair<string, int>(subDirs[i], depth + 1));
                                }
                            }
                            catch (Exception)
                            {
                            }
                        }
                    }
                }
                catch (Exception)
                {
                }
            }

            return total;
        }
    }
}
