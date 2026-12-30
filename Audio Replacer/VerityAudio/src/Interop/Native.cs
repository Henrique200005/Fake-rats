using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

// Chamadas Win32 e MCI (multimedia) usadas pelo programa.
namespace VerityAudio.Interop
{
    internal static class Native
    {
        // ---- constantes ----
        public const uint WM_HOTKEY = 0x0312;
        public const uint WM_QUIT = 0x0012;
        public const uint WM_KEYDOWN = 0x0100;
        public const uint WM_SYSKEYDOWN = 0x0104;
        public const uint VK_INSERT = 0x2D;
        public const uint VK_CONTROL = 0x11;
        public const uint VK_SHIFT = 0x10;
        public const uint VK_ESCAPE = 0x1B;
        public const uint MOD_NOREPEAT = 0x4000;
        public const uint PM_NOREMOVE = 0x0000;
        public const int WH_KEYBOARD_LL = 13;
        public const int CLSCTX_ALL = 0x17;
        public const int HOTKEY_ID = 0x0715;

        // eRender / eMultimedia (mmdeviceapi.h)
        public const int E_RENDER = 0;
        public const int E_MULTIMEDIA = 1;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint min, uint max);

        [DllImport("user32.dll")]
        public static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint min, uint max, uint flags);

        [DllImport("user32.dll")]
        public static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        public static extern IntPtr DispatchMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        public static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        // Liga o processo a consola de quem o chamou (o exe e' "winexe", sem
        // janela propria; nos modos de consola escrevemos para essa consola).
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern bool AttachConsole(int processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share,
            IntPtr security, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr GetStdHandle(int which);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint GetFileType(IntPtr handle);

        // Depois do AttachConsole, o .NET ainda pensa que nao ha consola. Isto
        // volta a ligar a saida (stdout) a consola, para os modos --list,
        // --parar, --ajuda, etc. mostrarem texto a quem os corre.
        public static void AttachToParentConsole()
        {
            // Se a saida ja foi redireccionada para um ficheiro ou pipe, nao
            // mexer: o .NET escreve directamente para la.
            IntPtr std = GetStdHandle(-11);
            uint type = GetFileType(std);
            if (type == 1 || type == 3) // FILE_TYPE_DISK / FILE_TYPE_PIPE
            {
                try
                {
                    var redirected = new StreamWriter(Console.OpenStandardOutput(), Console.OutputEncoding);
                    redirected.AutoFlush = true;
                    Console.SetOut(redirected);
                }
                catch (Exception)
                {
                }
                return;
            }

            if (!AttachConsole(-1))
            {
                return; // sem consola nenhuma
            }
            try
            {
                SafeFileHandle handle = CreateFile(
                    "CONOUT$", 0x40000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
                Stream stream = handle.IsInvalid
                    ? Console.OpenStandardOutput()
                    : new FileStream(handle, FileAccess.Write);
                var writer = new StreamWriter(stream, Console.OutputEncoding);
                writer.AutoFlush = true;
                Console.SetOut(writer);
            }
            catch (Exception)
            {
            }
        }

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        public static extern int mciSendString(string command, StringBuilder returnValue, int returnLength, IntPtr callback);

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        public static extern int mciGetErrorString(int errorCode, StringBuilder errorText, int errorTextSize);
    }
}
