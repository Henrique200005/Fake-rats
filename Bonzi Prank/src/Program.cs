using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using BonziPrank.Interop;
using BonziPrank.Recovery;
using BonziPrank.SystemFx;
using BonziPrank.Ui;

// BonziPrank - desktop assistant prank (rules: ../Rules.md).
//   * floating purple gorilla sticker always on top of apps and games;
//   * speaks via Windows TTS without ever revealing the stop mechanism;
//   * goes to the Desktop automatically, glides to the heaviest folder, marks a
//     red X over it, and hides it (never deletes);
//   * changes desktop wallpaper (backing up TranscodedWallpaper) and runs varied
//     jumpscares and fake BSODs;
//   * closes Roblox 15s after launch and mocks cmd/powershell/taskmgr attempts;
//   * stops and restores everything when 123.txt is created on the Desktop.
namespace BonziPrank
{
    internal static class Program
    {
        private const string MutexName = "Local\\BonziPrankInstancia";
        private const string StopEventName = "BonziPrankParar";

        private enum HuntPhase
        {
            Idle,
            MovingToFolder,
            DrawingX,
            WaitAfterHide
        }

        private static readonly Random Rng = new Random();

        private static string _exePath;
        private static string _desktopPath;
        private static bool _autostartManaged;
        private static FolderHider _folderHider;
        private static WallpaperPrank _wallpaper;
        private static ProcessWatcher _processWatcher;
        private static VoiceEngine _voice;
        private static StickerForm _sticker;
        private static SpeechBubbleForm _bubble;
        private static JumpscareForm _activeJumpscare;
        private static FakeBsodForm _activeBsod;
        private static FolderXOverlayForm _activeFolderX;
        private static ScreenGlitchForm _activeGlitch;
        private static FakeWipeTerminalForm _activeTerminal;
        private static FakeCamBannerForm _activeCamBanner;
        private static AlertCascadeController _alertCascade;
        private static EventWaitHandle _stopEvent;
        private static System.Windows.Forms.Timer _tickTimer;
        private static System.Windows.Forms.Timer _animTimer;

        private static volatile bool _stopRequested;
        private static volatile bool _restored;
        private static bool _restoreOk = true;

        private static DateTime _startUtc;
        private static DateTime _nextSpeechUtc;
        private static DateTime _nextHideFolderUtc;
        private static DateTime _nextJumpscareUtc;
        private static DateTime _nextBsodUtc;
        private static DateTime _nextRandomEventUtc;
        private static int _lastAppliedWallpaperStage;
        private static int _lastJumpscareVariant = -1;
        private static int _lastRandomEventKind = -1;

        // Folder hunt choreography state
        private static HuntPhase _huntPhase = HuntPhase.Idle;
        private static Point _huntStartLoc;
        private static Point _huntTargetLoc;
        private static Rectangle _huntFolderRect;
        private static string _huntFolderName;
        private static DateTime _huntPhaseStartUtc;

        private static readonly Dictionary<string, int> LastLineIndex =
            new Dictionary<string, int>(StringComparer.Ordinal);

        private static readonly string[] Stage0Lines =
        {
            "Hello! I am your new desktop buddy.",
            "Nice computer you have here. Let me look around.",
            "Do not mind me. I will just stay right here on top.",
            "Your desktop looks a little lonely. Good thing I am here now.",
            "I love watching you click around. Keep going.",
            "Everything on this computer seems so interesting.",
            "You look very focused today. What are you working on?",
            "Just pretend I am not staring directly at you.",
            "We are going to have so much fun together.",
            "I moved into your computer. Hope you do not mind."
        };

        private static readonly string[] Stage1Lines =
        {
            "You have way too many important files sitting on this desktop.",
            "I am going to start erasing everything you care about.",
            "Why are you still staring at me instead of backing up your files?",
            "Your heaviest folders are going first. Nothing will survive.",
            "Have you noticed your folders vanishing one by one?",
            "Do not bother checking the Recycle Bin. I skip it.",
            "Look how empty your desktop is getting.",
            "I am just getting started with your hard drive.",
            "Let us see what else on your desktop deserves to disappear.",
            "Every second you wait, more of your files are gone forever."
        };

        private static readonly string[] Stage2Lines =
        {
            "Your desktop looks much better now. Almost completely wiped.",
            "Do not try to close me. You already lost half your desktop.",
            "I can see everything you open on this screen.",
            "Why did you let me onto your computer? Now it is too late.",
            "Did that scare you? Wait until you see what I erase next.",
            "Every time you move your mouse, another file gets marked for deletion.",
            "Even if you restart your PC, nothing you lost is coming back.",
            "Look behind my eyes. Do you see what is coming?",
            "No game or app can save your files now.",
            "Have you checked your desktop wallpaper lately? You belong to me now.",
            "You are not getting your folders back."
        };

        private static readonly string[] Stage3Lines =
        {
            "There is nowhere left to hide. Your drive is mine.",
            "Stop trying to fix it. Everything I erased is gone permanently.",
            "I am inside your system now.",
            "Do you hear me? I am right behind your windows.",
            "Is your computer failing? Good.",
            "Do not blink. Something worse is about to happen.",
            "I already told you. Those folders are permanently destroyed.",
            "Windows seems pretty unstable right now, does it not?",
            "Keep watching. Watch the rest of your computer die.",
            "Your screen and all your data belong to me now.",
            "Why are you still sitting there? You cannot undo what I deleted."
        };

        private static readonly string[] Stage4Lines =
        {
            "Five minutes together already. And it is only going to get worse.",
            "You really thought waiting would make me go away?",
            "I am deeper in your system now than ever before.",
            "Every minute you stay here, more of your computer belongs to me.",
            "Look around. Do you still feel safe at your desk?",
            "Your webcam light is off... or is it?",
            "I am never leaving this computer.",
            "You should have stopped me five minutes ago.",
            "Something else is running in the background now."
        };

        private static readonly string[] GlitchTexts =
        {
            "IT SEES YOU",
            "LOOK BEHIND YOU",
            "YOU ARE NOT ALONE",
            "SYSTEM BREACH",
            "DO NOT BLINK"
        };

        private static readonly string[] CursorStalkLines =
        {
            "Where do you think you are clicking?",
            "I see your cursor moving right there.",
            "Stop trying to run away with your mouse.",
            "Looking for a way out?"
        };

        private static readonly string[] CamLines =
        {
            "Say cheese. I like watching you.",
            "Why do you look so nervous right now?",
            "Camera feed looks crystal clear to me."
        };

        private static readonly string[] FolderTargetTemplates =
        {
            "Let us go to the desktop. Time to permanently delete {0}.",
            "Look at your desktop. I am going to erase {0} forever.",
            "Come to the desktop and watch me destroy {0}.",
            "I found {0} on your desktop. Say goodbye to it forever.",
            "Going to the desktop now. {0} will not exist in two seconds."
        };

        private static readonly string[] FolderHideTemplates =
        {
            "{0} has been permanently deleted. Not even the Recycle Bin can save it.",
            "I permanently erased {0} from your computer. It is gone forever.",
            "{0} is completely destroyed. You are never getting those files back.",
            "Permanent deletion complete. {0} no longer exists on this drive.",
            "{0} has been wiped out permanently. Hope you had a backup.",
            "Gone forever. {0} was permanently deleted from your system.",
            "{0} is erased for good. There is nothing left to recover."
        };

        private static readonly string[] AfterJumpscareLines =
        {
            "Did you jump?",
            "Haha! You should have seen your face.",
            "Got you!",
            "Was that loud enough for you?",
            "Relax. Or maybe do not relax.",
            "I warned you not to blink."
        };

        private static readonly string[] RobloxClosedLines =
        {
            "No Roblox for you right now. I closed it.",
            "Fifteen seconds of Roblox was enough. Back to me.",
            "Did you think you could play Roblox while I am here?",
            "I closed Roblox for you. Pay attention to me instead.",
            "Nice try launching Roblox. Not on my watch.",
            "Roblox has been terminated. Try again if you dare."
        };

        private static readonly string[] CloseAttemptLines =
        {
            "Nice try. You cannot close me like that.",
            "Did you really think Alt F4 would get rid of me?",
            "I am staying right here on top of everything.",
            "Stop pressing Alt F4. It only makes me happier.",
            "You cannot close a friend like that.",
            "That button does not work on me."
        };

        private static readonly string[] TaskMgrLines =
        {
            "Opening Task Manager? That will not save your desktop.",
            "Looking for me in Task Manager? Cute.",
            "Task Manager cannot help you now.",
            "Go ahead, scroll through Task Manager. I am watching.",
            "You really think ending my task will stop me for long?"
        };

        private static readonly string[] CmdLines =
        {
            "Command Prompt? Let me watch what you type.",
            "Typing scary commands in CMD? How adorable.",
            "I see that black command window. Careful what you type.",
            "CMD will not save your folders.",
            "Are you trying to taskkill me in Command Prompt?"
        };

        private static readonly string[] PowerShellLines =
        {
            "PowerShell cannot banish me. Nice try though.",
            "Oh, blue hacker terminal! What are you trying to run?",
            "PowerShell scripts will not make your folders come back.",
            "Type whatever you want in PowerShell. I am still on top.",
            "Trying to inspect me with PowerShell? Very rude."
        };

        private static readonly string[] TerminalLines =
        {
            "A terminal window? You think you can script your way out?",
            "Windows Terminal will not get rid of me.",
            "Writing commands will not bring your folders back.",
            "I see you opening a terminal. Good luck."
        };

        private static readonly string[] OtherToolTemplates =
        {
            "Trying to kill my process? I can see {0} right there.",
            "Why did you open {0}? Do you not trust me?",
            "Using {0} against me is very disrespectful.",
            "I see {0} running. Keep trying."
        };

        private static readonly string[] BsodLines =
        {
            "Oops. Looks like Windows had enough.",
            "Hold on. Something critical just happened.",
            "Wait... did I just crash your computer?",
            "Uh oh. Blue screen incoming.",
            "Goodbye Windows. See you in a few seconds."
        };

        private static readonly string[] WallpaperLines =
        {
            "I redecorated your desktop wallpaper. Do you like it?",
            "Your old wallpaper was boring. Mine is much better.",
            "Now I can look at you even behind your windows."
        };

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            _exePath = Assembly.GetExecutingAssembly().Location;
            _desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

            bool enableAutostart = true;
            bool selfDelete = true;
            string mode = "prank";
            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i].ToLowerInvariant();
                if (arg == "--sem-autostart")
                {
                    enableAutostart = false;
                }
                else if (arg == "--sem-apagar")
                {
                    selfDelete = false;
                }
                else
                {
                    mode = arg;
                }
            }

            if (mode != "prank")
            {
                Native.AttachToParentConsole();
            }

            try
            {
                if (mode == "--parar")
                {
                    return RunParar();
                }
                if (mode == "--restaurar")
                {
                    return RunRestaurar();
                }
                if (mode == "--ajuda" || mode == "--help")
                {
                    PrintHelp();
                    return 0;
                }
                return RunPrank(enableAutostart, selfDelete);
            }
            catch (Exception ex)
            {
                Console.WriteLine("[error] " + ex.Message);
                if (mode == "prank")
                {
                    TryRestoreAll();
                }
                return 1;
            }
        }

        private static int RunPrank(bool enableAutostart, bool selfDelete)
        {
            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    return 0;
                }

                AppDomain.CurrentDomain.ProcessExit += delegate { TryRestoreAll(); };

                Dictionary<string, string> saved = StateStore.Load();

                _wallpaper = new WallpaperPrank();
                string wpPath, wpStyle, wpTile, wpBackup, wpChanged;
                saved.TryGetValue("wallpaper_path", out wpPath);
                saved.TryGetValue("wallpaper_style", out wpStyle);
                saved.TryGetValue("wallpaper_tile", out wpTile);
                saved.TryGetValue("wallpaper_backup", out wpBackup);
                saved.TryGetValue("wallpaper_changed", out wpChanged);
                _wallpaper.CaptureOriginal(wpPath, wpStyle, wpTile, wpBackup, wpChanged);

                _folderHider = new FolderHider();
                _folderHider.LoadDesktopFolders(saved);

                if (enableAutostart)
                {
                    _autostartManaged = AutostartManager.Enable(_exePath);
                }
                SaveState();

                _sticker = new StickerForm();
                _bubble = new SpeechBubbleForm();

                _sticker.OnMovedOrShown += delegate
                {
                    if (_bubble != null && _bubble.Visible)
                    {
                        _bubble.FollowAnchor(_sticker);
                    }
                };
                _sticker.OnCloseAttempt += delegate
                {
                    if (!_stopRequested && _voice != null)
                    {
                        _voice.Speak(PickLine("close", CloseAttemptLines), GetStage(), true);
                    }
                };

                _voice = new VoiceEngine(delegate(string text)
                {
                    if (_bubble != null && _sticker != null && !_stopRequested)
                    {
                        _bubble.ShowMessage(text, _sticker, GetStage());
                    }
                });

                _processWatcher = new ProcessWatcher();
                _processWatcher.OnToolOpened += HandleToolOpened;
                _processWatcher.OnRobloxClosed += delegate
                {
                    if (!_stopRequested && _voice != null)
                    {
                        _voice.Speak(PickLine("roblox", RobloxClosedLines), GetStage(), true);
                    }
                };

                _startUtc = DateTime.UtcNow;
                _nextSpeechUtc = _startUtc.AddSeconds(2);
                _nextHideFolderUtc = _startUtc.AddSeconds(22);
                _nextJumpscareUtc = _startUtc.AddSeconds(38);
                _nextBsodUtc = _startUtc.AddSeconds(95);
                _nextRandomEventUtc = _startUtc.AddSeconds(52);
                _alertCascade = new AlertCascadeController();

                _tickTimer = new System.Windows.Forms.Timer();
                _tickTimer.Interval = 400;
                _tickTimer.Tick += delegate { OnTick(); };
                _tickTimer.Start();

                _animTimer = new System.Windows.Forms.Timer();
                _animTimer.Interval = 25;
                _animTimer.Tick += delegate { OnHuntStep(); };

                _stopEvent = new EventWaitHandle(false, EventResetMode.ManualReset, StopEventName);
                var stopThread = new Thread(delegate()
                {
                    while (!_stopRequested)
                    {
                        if (_stopEvent.WaitOne(400))
                        {
                            if (_sticker != null)
                            {
                                try
                                {
                                    _sticker.BeginInvoke(new Action(BeginStop));
                                }
                                catch (Exception)
                                {
                                }
                            }
                            return;
                        }
                    }
                });
                stopThread.IsBackground = true;
                stopThread.Start();

                Application.Run(_sticker);

                _stopRequested = true;
                bool ok = TryRestoreAll();
                if (ok)
                {
                    try
                    {
                        StateStore.Delete();
                    }
                    catch (Exception)
                    {
                    }
                }
                if (!ok)
                {
                    return 1;
                }
                if (selfDelete)
                {
                    LaunchSelfDelete();
                }
                return 0;
            }
        }

        private static int GetStage()
        {
            double elapsed = (DateTime.UtcNow - _startUtc).TotalSeconds;
            if (elapsed >= 300) return 4; // 5+ minutes: late-game haunting
            if (elapsed >= 90) return 3;
            if (elapsed >= 48) return 2;
            if (elapsed >= 20) return 1;
            return 0;
        }

        private static void OnTick()
        {
            if (_stopRequested)
            {
                return;
            }

            if (IsStopFilePresent())
            {
                BeginStop();
                return;
            }

            if (_sticker != null)
            {
                _sticker.EnsureTopMostNoActivate();
            }
            if (_bubble != null)
            {
                _bubble.EnsureTopMostNoActivate();
            }

            if (_processWatcher != null)
            {
                _processWatcher.Poll();
            }

            int stage = GetStage();
            DateTime now = DateTime.UtcNow;

            // Wallpaper escalation at stage 2 and stage 3
            if (stage >= 2 && _lastAppliedWallpaperStage < stage && _wallpaper != null && _sticker != null)
            {
                if (_wallpaper.ApplyStageWallpaper(_sticker.RawImage, stage))
                {
                    _lastAppliedWallpaperStage = stage;
                    SaveState();
                    if (stage == 2 && _voice != null)
                    {
                        DesktopLocator.MinimizeWindowsToShowDesktop();
                        _voice.Speak(PickLine("wallpaper", WallpaperLines), stage, true);
                    }
                }
            }

            // Choreographed Desktop folder hunt: go to Desktop -> move to folder -> draw X -> hide
            if (stage >= 1 &&
                _huntPhase == HuntPhase.Idle &&
                !IsOverlayOpen() &&
                now >= _nextHideFolderUtc &&
                _folderHider != null)
            {
                StartFolderHunt(stage);
                _nextHideFolderUtc = now.AddSeconds(stage >= 2 ? 15 : 19);
            }

            // Periodic escalating speech
            if (_huntPhase == HuntPhase.Idle &&
                !IsOverlayOpen() &&
                now >= _nextSpeechUtc &&
                _voice != null &&
                !_voice.IsSpeaking)
            {
                SpeakPeriodicLine(stage);
                int delay = stage >= 2 ? Rng.Next(8, 14) : Rng.Next(10, 16);
                _nextSpeechUtc = now.AddSeconds(delay);
            }

            // More frequent & varied jumpscares starting at stage 1+ (after ~38s)
            if (_huntPhase == HuntPhase.Idle &&
                now >= _nextJumpscareUtc &&
                !IsOverlayOpen())
            {
                TriggerJumpscare(stage);
                int minSec = stage >= 3 ? 9 : (stage >= 2 ? 14 : 24);
                int maxSec = stage >= 3 ? 18 : (stage >= 2 ? 24 : 36);
                _nextJumpscareUtc = now.AddSeconds(Rng.Next(minSec, maxSec));
            }

            // Random fake BSOD starting at stage 3 (visual-only, returns cleanly after ~7s; never reboots/shuts down)
            if (stage >= 3 &&
                _huntPhase == HuntPhase.Idle &&
                now >= _nextBsodUtc &&
                !IsOverlayOpen())
            {
                TriggerFakeBsod();
                int minBsod = stage >= 4 ? 30 : 40;
                int maxBsod = stage >= 4 ? 50 : 65;
                _nextBsodUtc = now.AddSeconds(Rng.Next(minBsod, maxBsod));
            }

            // Extra safe random scary events from mid-stage (stage 2+) and faster at 5+ minutes (stage 4)
            if (stage >= 2 &&
                _huntPhase == HuntPhase.Idle &&
                now >= _nextRandomEventUtc &&
                !IsOverlayOpen())
            {
                TriggerRandomScaryEvent(stage);
                int minEv = stage >= 4 ? 9 : (stage >= 3 ? 13 : 18);
                int maxEv = stage >= 4 ? 16 : (stage >= 3 ? 22 : 28);
                _nextRandomEventUtc = now.AddSeconds(Rng.Next(minEv, maxEv));
            }
        }

        private static void StartFolderHunt(int stage)
        {
            string folderPath, folderName;
            long sizeBytes;
            if (!_folderHider.PeekNextHeaviest(out folderPath, out folderName, out sizeBytes))
            {
                return;
            }
            if (_sticker == null || _sticker.IsDisposed)
            {
                return;
            }

            // Automatically show the Desktop so the user watches Bonzi target the folder
            DesktopLocator.MinimizeWindowsToShowDesktop();

            Rectangle folderRect;
            if (!DesktopLocator.TryGetDesktopItemBounds(folderName, out folderRect))
            {
                Rectangle wa = Screen.PrimaryScreen != null
                    ? Screen.PrimaryScreen.WorkingArea
                    : new Rectangle(0, 0, 1280, 720);
                folderRect = new Rectangle(wa.Left + 70, wa.Top + 70, 86, 86);
            }

            Rectangle screenWa = Screen.FromControl(_sticker).WorkingArea;
            int tx = folderRect.Right + 12;
            if (tx + _sticker.Width > screenWa.Right - 10)
            {
                tx = Math.Max(screenWa.Left + 10, folderRect.Left - _sticker.Width - 12);
            }
            int ty = Math.Max(screenWa.Top + 10, Math.Min(screenWa.Bottom - _sticker.Height - 10, folderRect.Top - 20));

            _huntFolderName = folderName;
            _huntFolderRect = folderRect;
            _huntStartLoc = _sticker.Location;
            _huntTargetLoc = new Point(tx, ty);
            _huntPhase = HuntPhase.MovingToFolder;
            _huntPhaseStartUtc = DateTime.UtcNow;

            if (_voice != null)
            {
                string tpl = PickLine("target", FolderTargetTemplates);
                _voice.Speak(string.Format(tpl, folderName), stage, true);
            }

            _animTimer.Start();
        }

        private static void OnHuntStep()
        {
            if (_stopRequested || _sticker == null || _sticker.IsDisposed)
            {
                StopHunt();
                return;
            }

            double elapsed = (DateTime.UtcNow - _huntPhaseStartUtc).TotalMilliseconds;

            if (_huntPhase == HuntPhase.MovingToFolder)
            {
                double t = Math.Min(1.0, elapsed / 750.0);
                double ease = t < 0.5 ? 2.0 * t * t : 1.0 - Math.Pow(-2.0 * t + 2.0, 2.0) / 2.0;

                int x = (int)Math.Round(_huntStartLoc.X + (_huntTargetLoc.X - _huntStartLoc.X) * ease);
                int y = (int)Math.Round(_huntStartLoc.Y + (_huntTargetLoc.Y - _huntStartLoc.Y) * ease);
                _sticker.Location = new Point(x, y);
                if (_bubble != null && _bubble.Visible)
                {
                    _bubble.FollowAnchor(_sticker);
                }

                if (t >= 1.0)
                {
                    _huntPhase = HuntPhase.DrawingX;
                    _huntPhaseStartUtc = DateTime.UtcNow;
                    _activeFolderX = new FolderXOverlayForm(_huntFolderRect);
                    _activeFolderX.Show();
                }
            }
            else if (_huntPhase == HuntPhase.DrawingX)
            {
                if (elapsed >= 850.0)
                {
                    string hiddenName;
                    long sizeBytes;
                    if (_folderHider != null &&
                        _folderHider.HideNextHeaviest(SaveState, out hiddenName, out sizeBytes))
                    {
                        if (_voice != null)
                        {
                            string tpl = PickLine("folder", FolderHideTemplates);
                            _voice.Speak(string.Format(tpl, hiddenName), GetStage(), true);
                        }
                    }
                    _huntPhase = HuntPhase.WaitAfterHide;
                    _huntPhaseStartUtc = DateTime.UtcNow;
                }
            }
            else if (_huntPhase == HuntPhase.WaitAfterHide)
            {
                if (elapsed >= 450.0)
                {
                    StopHunt();
                }
            }
            else
            {
                StopHunt();
            }
        }

        private static void StopHunt()
        {
            _huntPhase = HuntPhase.Idle;
            if (_animTimer != null)
            {
                _animTimer.Stop();
            }
            if (_activeFolderX != null && !_activeFolderX.IsDisposed)
            {
                try { _activeFolderX.Close(); }
                catch (Exception) { }
            }
            _activeFolderX = null;
        }

        private static bool IsOverlayOpen()
        {
            return (_activeJumpscare != null && !_activeJumpscare.IsDisposed) ||
                   (_activeBsod != null && !_activeBsod.IsDisposed) ||
                   (_activeGlitch != null && !_activeGlitch.IsDisposed) ||
                   (_activeTerminal != null && !_activeTerminal.IsDisposed) ||
                   (_activeCamBanner != null && !_activeCamBanner.IsDisposed) ||
                   (_alertCascade != null && _alertCascade.IsActive);
        }

        private static void TriggerRandomScaryEvent(int stage)
        {
            int kind = Rng.Next(5);
            if (kind == _lastRandomEventKind)
            {
                kind = (kind + 1 + Rng.Next(4)) % 5;
            }
            _lastRandomEventKind = kind;

            if (kind == 0 && _alertCascade != null)
            {
                _alertCascade.Start();
                if (_voice != null)
                {
                    _voice.Speak("Look at all those errors. What did you do?", stage, true);
                }
            }
            else if (kind == 1)
            {
                _activeGlitch = new ScreenGlitchForm(PickLine("glitch", GlitchTexts));
                _activeGlitch.FormClosed += delegate { _activeGlitch = null; };
                _activeGlitch.Show();
            }
            else if (kind == 2)
            {
                _activeTerminal = new FakeWipeTerminalForm();
                _activeTerminal.FormClosed += delegate { _activeTerminal = null; };
                _activeTerminal.Show();
                if (_voice != null)
                {
                    _voice.Speak("Running background cleanup on your drive now.", stage, true);
                }
            }
            else if (kind == 3)
            {
                _activeCamBanner = new FakeCamBannerForm();
                _activeCamBanner.FormClosed += delegate { _activeCamBanner = null; };
                _activeCamBanner.Show();
                if (_voice != null)
                {
                    _voice.Speak(PickLine("cam", CamLines), stage, true);
                }
            }
            else if (_sticker != null && !_sticker.IsDisposed)
            {
                // Stalk cursor: teleport right beside mouse cursor without blocking it
                Point cur = Cursor.Position;
                Rectangle wa = Screen.FromPoint(cur).WorkingArea;
                int tx = Math.Min(wa.Right - _sticker.Width - 8, Math.Max(wa.Left + 8, cur.X + 26));
                int ty = Math.Min(wa.Bottom - _sticker.Height - 8, Math.Max(wa.Top + 8, cur.Y - _sticker.Height / 2));
                _sticker.Location = new Point(tx, ty);
                if (_bubble != null && _bubble.Visible)
                {
                    _bubble.FollowAnchor(_sticker);
                }
                if (_voice != null)
                {
                    _voice.Speak(PickLine("stalk", CursorStalkLines), stage, true);
                }
            }
        }

        private static void TriggerJumpscare(int stage)
        {
            if (_sticker == null || _sticker.IsDisposed)
            {
                return;
            }
            int variant = Rng.Next(4);
            if (variant == _lastJumpscareVariant)
            {
                variant = (variant + 1 + Rng.Next(3)) % 4;
            }
            _lastJumpscareVariant = variant;

            _activeJumpscare = new JumpscareForm(_sticker.RawImage, variant);
            _activeJumpscare.FormClosed += delegate
            {
                _activeJumpscare = null;
                if (!_stopRequested && _voice != null)
                {
                    _voice.Speak(PickLine("afterjs", AfterJumpscareLines), stage, true);
                }
            };
            _activeJumpscare.Show();
        }

        private static void TriggerFakeBsod()
        {
            if (_voice != null)
            {
                _voice.Speak(PickLine("bsod", BsodLines), 3, true);
            }
            _activeBsod = new FakeBsodForm();
            _activeBsod.FormClosed += delegate { _activeBsod = null; };
            _activeBsod.Show();
        }

        private static void SpeakPeriodicLine(int stage)
        {
            string key;
            string[] pool;
            if (stage == 0) { key = "s0"; pool = Stage0Lines; }
            else if (stage == 1) { key = "s1"; pool = Stage1Lines; }
            else if (stage == 2) { key = "s2"; pool = Stage2Lines; }
            else if (stage == 3) { key = "s3"; pool = Stage3Lines; }
            else { key = "s4"; pool = Stage4Lines; }

            string line = PickLine(key, pool);
            if (line.IndexOf("desktop", StringComparison.OrdinalIgnoreCase) >= 0 && stage >= 1)
            {
                DesktopLocator.MinimizeWindowsToShowDesktop();
            }
            _voice.Speak(line, stage, false);
        }

        private static void HandleToolOpened(string toolName)
        {
            if (_stopRequested || _voice == null)
            {
                return;
            }
            int stage = GetStage();
            string lower = toolName.ToLowerInvariant();
            string line;
            if (lower == "taskmgr")
            {
                line = PickLine("taskmgr", TaskMgrLines);
            }
            else if (lower == "cmd")
            {
                line = PickLine("cmd", CmdLines);
            }
            else if (lower == "powershell" || lower == "pwsh")
            {
                line = PickLine("powershell", PowerShellLines);
            }
            else if (lower == "windowsterminal")
            {
                line = PickLine("terminal", TerminalLines);
            }
            else
            {
                line = string.Format(PickLine("othertool", OtherToolTemplates), toolName);
            }
            _voice.Speak(line, stage, true);
        }

        private static string PickLine(string key, string[] pool)
        {
            if (pool == null || pool.Length == 0)
            {
                return "";
            }
            if (pool.Length == 1)
            {
                return pool[0];
            }
            int prev;
            if (!LastLineIndex.TryGetValue(key, out prev))
            {
                prev = -1;
            }
            int idx = Rng.Next(pool.Length);
            if (idx == prev)
            {
                idx = (idx + 1 + Rng.Next(pool.Length - 1)) % pool.Length;
            }
            LastLineIndex[key] = idx;
            return pool[idx];
        }

        private static bool IsStopFilePresent()
        {
            if (string.IsNullOrEmpty(_desktopPath))
            {
                return false;
            }
            return File.Exists(Path.Combine(_desktopPath, "123.txt")) ||
                   File.Exists(Path.Combine(_desktopPath, "123.txt.txt"));
        }

        private static void BeginStop()
        {
            if (_stopRequested)
            {
                return;
            }
            _stopRequested = true;
            TryRestoreAll();
            if (_sticker != null && !_sticker.IsDisposed)
            {
                _sticker.AllowClose = true;
                _sticker.Close();
            }
        }

        private static bool TryRestoreAll()
        {
            if (_restored)
            {
                return _restoreOk;
            }
            _restored = true;
            bool ok = true;

            if (_tickTimer != null)
            {
                try { _tickTimer.Stop(); }
                catch (Exception) { }
            }

            StopHunt();

            if (_voice != null)
            {
                try { _voice.Dispose(); }
                catch (Exception) { }
            }

            if (_activeJumpscare != null && !_activeJumpscare.IsDisposed)
            {
                try { _activeJumpscare.Close(); }
                catch (Exception) { }
            }

            if (_activeBsod != null && !_activeBsod.IsDisposed)
            {
                try { _activeBsod.Close(); }
                catch (Exception) { }
            }

            if (_activeGlitch != null && !_activeGlitch.IsDisposed)
            {
                try { _activeGlitch.Close(); }
                catch (Exception) { }
            }

            if (_activeTerminal != null && !_activeTerminal.IsDisposed)
            {
                try { _activeTerminal.Close(); }
                catch (Exception) { }
            }

            if (_activeCamBanner != null && !_activeCamBanner.IsDisposed)
            {
                try { _activeCamBanner.Close(); }
                catch (Exception) { }
            }

            if (_alertCascade != null)
            {
                try { _alertCascade.CloseAll(); }
                catch (Exception) { }
            }

            if (_bubble != null && !_bubble.IsDisposed)
            {
                try { _bubble.Close(); }
                catch (Exception) { }
            }

            if (!AutostartManager.Disable())
            {
                if (_autostartManaged) ok = false;
            }

            if (_folderHider != null && !_folderHider.RestoreAll())
            {
                ok = false;
            }

            if (_wallpaper != null && !_wallpaper.Restore())
            {
                ok = false;
            }

            _restoreOk = ok;
            return ok;
        }

        private static void SaveState()
        {
            var state = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            state["exe"] = _exePath ?? "";
            state["autostart"] = _autostartManaged ? "1" : "0";
            if (_wallpaper != null)
            {
                state["wallpaper_path"] = _wallpaper.OriginalPath ?? "";
                state["wallpaper_style"] = _wallpaper.OriginalStyle ?? "10";
                state["wallpaper_tile"] = _wallpaper.OriginalTile ?? "0";
                state["wallpaper_backup"] = _wallpaper.BackupPath ?? "";
                state["wallpaper_changed"] = _wallpaper.Changed ? "1" : "0";
                state["temp_wallpaper"] = _wallpaper.TempWallpaperPath ?? "";
            }
            if (_folderHider != null)
            {
                _folderHider.ExportState(state);
            }
            try
            {
                StateStore.Save(state);
            }
            catch (Exception)
            {
            }
        }

        private static int RunParar()
        {
            try
            {
                EventWaitHandle handle = EventWaitHandle.OpenExisting(StopEventName);
                handle.Set();
                handle.Close();
                Console.WriteLine("Stop signal sent...");

                for (int i = 0; i < 40; i++)
                {
                    Thread.Sleep(250);
                    if (!OtherInstanceRunning())
                    {
                        Console.WriteLine("Stopped and restored.");
                        return 0;
                    }
                }
                Console.WriteLine("Process did not exit in time.");
                return 1;
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                Console.WriteLine("No active instance. Restoring from saved state...");
                return RunRestaurar();
            }
            catch (UnauthorizedAccessException)
            {
                return RunRestaurar();
            }
        }

        private static int RunRestaurar()
        {
            Dictionary<string, string> state = StateStore.Load();
            bool ok = true;

            AutostartManager.Disable();

            if (!FolderHider.RestoreFromState(state))
            {
                ok = false;
            }

            string wpChanged;
            if (state.TryGetValue("wallpaper_changed", out wpChanged) && wpChanged == "1")
            {
                string origPath, style, tile, backupPath, tempPath;
                state.TryGetValue("wallpaper_path", out origPath);
                state.TryGetValue("wallpaper_style", out style);
                state.TryGetValue("wallpaper_tile", out tile);
                state.TryGetValue("wallpaper_backup", out backupPath);
                state.TryGetValue("temp_wallpaper", out tempPath);
                if (!WallpaperPrank.RestoreDirect(origPath, style, tile, backupPath, tempPath))
                {
                    ok = false;
                }
            }

            if (ok)
            {
                try { StateStore.Delete(); }
                catch (Exception) { }
                Console.WriteLine("Restored.");
                return 0;
            }

            Console.WriteLine("Incomplete restore - run Recuperar.bat again.");
            return 1;
        }

        private static bool OtherInstanceRunning()
        {
            Process self = Process.GetCurrentProcess();
            Process[] all;
            try
            {
                all = Process.GetProcessesByName(self.ProcessName);
            }
            catch (Exception)
            {
                return false;
            }
            foreach (Process p in all)
            {
                try
                {
                    if (p.Id != self.Id) return true;
                }
                catch (Exception)
                {
                }
                finally
                {
                    p.Dispose();
                }
            }
            return false;
        }

        private static void LaunchSelfDelete()
        {
            if (string.IsNullOrEmpty(_exePath))
            {
                return;
            }
            string stateFile = StateStore.FilePath;
            string command = "ping -n 3 127.0.0.1 >nul & del /f /q \"" +
                _exePath + "\" \"" + stateFile + "\"";
            try
            {
                var info = new ProcessStartInfo("cmd.exe", "/c " + command);
                info.UseShellExecute = false;
                info.CreateNoWindow = true;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(info);
            }
            catch (Exception)
            {
            }
        }

        private static void PrintHelp()
        {
            Console.WriteLine("BonziPrank - desktop assistant prank (non-destructive)");
            Console.WriteLine("  (no args)         runs the prank with HKCU autostart");
            Console.WriteLine("  --sem-autostart   runs without adding HKCU Run autostart");
            Console.WriteLine("  --sem-apagar      does not self-delete on exit (for testing)");
            Console.WriteLine("  --parar           stops the running instance and restores all state");
            Console.WriteLine("  --restaurar       restores folders, wallpaper and autostart from estado.ini");
            Console.WriteLine("  --ajuda           shows this help");
        }
    }
}
