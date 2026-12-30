using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using Microsoft.Win32;
using BonziPrank.Interop;

// Saves original Windows wallpaper & style (including backing up Windows'
// TranscodedWallpaper file before it gets overwritten by SystemParametersInfo)
// and restores the exact original wallpaper on exit/recovery.
namespace BonziPrank.SystemFx
{
    internal sealed class WallpaperPrank
    {
        private const string DesktopKey = @"Control Panel\Desktop";

        public string OriginalPath { get; private set; }
        public string OriginalStyle { get; private set; }
        public string OriginalTile { get; private set; }
        public string BackupPath { get; private set; }
        public string TempWallpaperPath { get; private set; }
        public bool Changed { get; private set; }

        public WallpaperPrank()
        {
            TempWallpaperPath = Path.Combine(Path.GetTempPath(), "BonziPrank_bg.png");
        }

        public void CaptureOriginal(
            string savedPath, string savedStyle, string savedTile, string savedBackup, string savedChanged)
        {
            if (savedChanged == "1")
            {
                OriginalPath = savedPath ?? "";
                OriginalStyle = string.IsNullOrEmpty(savedStyle) ? "10" : savedStyle;
                OriginalTile = string.IsNullOrEmpty(savedTile) ? "0" : savedTile;
                BackupPath = savedBackup ?? "";
                Changed = true;
                return;
            }

            var sb = new StringBuilder(1024);
            string current = "";
            if (Native.SystemParametersInfo(Native.SPI_GETDESKWALLPAPER, (uint)sb.Capacity, sb, 0))
            {
                current = sb.ToString().TrimEnd('\0');
            }

            string style = "10";
            string tile = "0";
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(DesktopKey, false))
                {
                    if (key != null)
                    {
                        if (string.IsNullOrEmpty(current))
                        {
                            object wp = key.GetValue("WallPaper", "");
                            current = wp != null ? wp.ToString() : "";
                        }
                        object st = key.GetValue("WallpaperStyle", "10");
                        object tl = key.GetValue("TileWallpaper", "0");
                        if (st != null) style = st.ToString();
                        if (tl != null) tile = tl.ToString();
                    }
                }
            }
            catch (Exception)
            {
            }

            OriginalPath = current ?? "";
            OriginalStyle = style;
            OriginalTile = tile;
            BackupPath = CreateWallpaperBackup(OriginalPath);
            Changed = false;
        }

        public bool ApplyStageWallpaper(Image sourceImage, int stage)
        {
            if (sourceImage == null)
            {
                return false;
            }
            if (string.IsNullOrEmpty(BackupPath) || !File.Exists(BackupPath))
            {
                if (!Changed && !string.IsNullOrEmpty(OriginalPath))
                {
                    BackupPath = CreateWallpaperBackup(OriginalPath);
                }
            }

            try
            {
                using (var bmp = new Bitmap(1920, 1080))
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    Color top = stage >= 3 ? Color.FromArgb(22, 2, 6) : Color.FromArgb(10, 4, 16);
                    Color bot = Color.FromArgb(2, 2, 4);
                    using (var bgBrush = new LinearGradientBrush(
                        new Rectangle(0, 0, bmp.Width, bmp.Height), top, bot, LinearGradientMode.Vertical))
                    {
                        g.FillRectangle(bgBrush, 0, 0, bmp.Width, bmp.Height);
                    }

                    using (var pen = new Pen(Color.FromArgb(25, 170, 20, 40), 2f))
                    {
                        for (int y = 0; y < bmp.Height; y += 8)
                        {
                            g.DrawLine(pen, 0, y, bmp.Width, y);
                        }
                    }

                    int imgSize = stage >= 3 ? 760 : 620;
                    int x = (bmp.Width - imgSize) / 2;
                    int yPos = (bmp.Height - imgSize) / 2 - 30;
                    g.DrawImage(sourceImage, x, yPos, imgSize, imgSize);

                    string caption = stage >= 3
                        ? "YOU CANNOT CLOSE ME   //   JUST GIVE UP"
                        : "I AM WATCHING YOUR DESKTOP";

                    using (var font = new Font("Consolas", 34f, FontStyle.Bold))
                    using (var brush = new SolidBrush(Color.FromArgb(220, 220, 28, 38)))
                    using (var fmt = new StringFormat { Alignment = StringAlignment.Center })
                    {
                        g.DrawString(caption, font, brush, bmp.Width / 2f, bmp.Height - 150f, fmt);
                    }

                    bmp.Save(TempWallpaperPath, ImageFormat.Png);
                }

                SetDesktopStyle("10", "0");
                Changed = Native.SystemParametersInfo(
                    Native.SPI_SETDESKWALLPAPER,
                    0,
                    TempWallpaperPath,
                    Native.SPIF_UPDATEINIFILE | Native.SPIF_SENDCHANGE);
                return Changed;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public bool Restore()
        {
            if (!Changed)
            {
                DeleteFileQuiet(TempWallpaperPath);
                DeleteFileQuiet(BackupPath);
                return true;
            }

            bool ok = RestoreDirect(OriginalPath, OriginalStyle, OriginalTile, BackupPath, TempWallpaperPath);
            if (ok)
            {
                Changed = false;
                BackupPath = "";
            }
            return ok;
        }

        public static bool RestoreDirect(
            string originalPath, string style, string tile, string backupPath, string tempPath)
        {
            bool ok = true;
            try
            {
                SetDesktopStyle(
                    string.IsNullOrEmpty(style) ? "10" : style,
                    string.IsNullOrEmpty(tile) ? "0" : tile);

                string targetToApply = originalPath ?? "";
                bool isTranscoded = !string.IsNullOrEmpty(originalPath) &&
                    originalPath.IndexOf("TranscodedWallpaper", StringComparison.OrdinalIgnoreCase) >= 0;

                if (!string.IsNullOrEmpty(backupPath) && File.Exists(backupPath))
                {
                    if (isTranscoded || string.IsNullOrEmpty(originalPath) || !File.Exists(originalPath))
                    {
                        // TranscodedWallpaper is overwritten by Windows when changing wallpaper;
                        // apply the backed-up original image copy directly.
                        targetToApply = backupPath;
                    }
                }

                ok = Native.SystemParametersInfo(
                    Native.SPI_SETDESKWALLPAPER,
                    0,
                    targetToApply,
                    Native.SPIF_UPDATEINIFILE | Native.SPIF_SENDCHANGE);
            }
            catch (Exception)
            {
                ok = false;
            }

            DeleteFileQuiet(tempPath);
            DeleteFileQuiet(backupPath);
            return ok;
        }

        private static string CreateWallpaperBackup(string sourcePath)
        {
            if (string.IsNullOrEmpty(sourcePath) || !File.Exists(sourcePath))
            {
                return "";
            }
            try
            {
                byte[] header = new byte[8];
                int read;
                using (FileStream fs = File.OpenRead(sourcePath))
                {
                    read = fs.Read(header, 0, header.Length);
                }

                string ext = DetectImageExtension(header, read, Path.GetExtension(sourcePath));
                string dest = Path.Combine(Path.GetTempPath(), "BonziPrank_orig_wp" + ext);
                File.Copy(sourcePath, dest, true);
                return dest;
            }
            catch (Exception)
            {
                return "";
            }
        }

        private static string DetectImageExtension(byte[] header, int len, string fallbackExt)
        {
            if (len >= 4 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47)
            {
                return ".png";
            }
            if (len >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            {
                return ".jpg";
            }
            if (len >= 2 && header[0] == 0x42 && header[1] == 0x4D)
            {
                return ".bmp";
            }
            return string.IsNullOrEmpty(fallbackExt) ? ".jpg" : fallbackExt;
        }

        private static void SetDesktopStyle(string style, string tile)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(DesktopKey))
                {
                    if (key != null)
                    {
                        key.SetValue("WallpaperStyle", style, RegistryValueKind.String);
                        key.SetValue("TileWallpaper", tile, RegistryValueKind.String);
                    }
                }
            }
            catch (Exception)
            {
            }
        }

        private static void DeleteFileQuiet(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
