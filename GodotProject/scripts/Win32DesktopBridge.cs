using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Godot;

namespace FeitianDesktop
{
    public class RealDesktopIcon
    {
        public int ListViewIndex;
        public string Label;
        public string FilePath;
        public Vector2 OriginalPos; // Relative to target monitor top-left
        public ImageTexture IconTexture;
        public bool IsKnockedDown;
        public bool MovedOffscreen;
    }

    /// <summary>
    /// Windows 桌面桥接核心（Win32 P/Invoke + Shell COM）：
    /// 1) 控制透明覆盖层严格处于桌面壁纸与普通应用窗口之间（HWND_BOTTOM + WS_EX_NOACTIVATE + WS_EX_TOOLWINDOW）；
    /// 2) 延迟启用 OS 级点击穿透（WS_EX_LAYERED | WS_EX_TRANSPARENT + LWA_ALPHA=255）；
    /// 3) 通过 IShellFolder / IShellItemImageFactory / hbmMask 读取真实桌面图标并支持原子持久化崩溃恢复账本；
    /// 4) 通过 IDesktopWallpaper COM 接口控制多显示器壁纸与缩放模式；
    /// 5) 通过命名互斥锁保障单实例安全运行，并过滤 DWMWA_CLOAKED 隐形窗口。
    /// </summary>
    public class Win32DesktopBridge
    {
        private const uint PROCESS_VM_OPERATION = 0x0008;
        private const uint PROCESS_VM_READ = 0x0010;
        private const uint PROCESS_VM_WRITE = 0x0020;
        private const uint MEM_COMMIT = 0x1000;
        private const uint MEM_RELEASE = 0x8000;
        private const uint PAGE_READWRITE = 0x04;

        private const uint LVM_FIRST = 0x1000;
        private const uint LVM_GETITEMCOUNT = LVM_FIRST + 4;
        private const uint LVM_SETITEMPOSITION = LVM_FIRST + 15;
        private const uint LVM_GETITEMPOSITION = LVM_FIRST + 16;
        private const uint LVM_SETITEMPOSITION32 = LVM_FIRST + 49;
        private const uint LVM_GETITEMTEXTW = LVM_FIRST + 115;

        private const int GWL_STYLE = -16;
        private const long LVS_AUTOARRANGE = 0x0100L;
        private const int SM_XVIRTUALSCREEN = 76;
        private const int SM_YVIRTUALSCREEN = 77;
        private const int SM_CXVIRTUALSCREEN = 78;
        private const int SM_CYVIRTUALSCREEN = 79;

        private const uint SHGFI_ICON = 0x000000100;
        private const uint SHGFI_LARGEICON = 0x000000000;

        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TRANSPARENT = 0x00000020L;
        private const long WS_EX_TOOLWINDOW = 0x00000080L;
        private const long WS_EX_APPWINDOW = 0x00040000L;
        private const long WS_EX_LAYERED = 0x00080000L;
        private const long WS_EX_NOACTIVATE = 0x08000000L;
        private const long WS_EX_TOPMOST = 0x00000008L;

        private const uint LWA_ALPHA = 0x00000002;
        private const int SW_HIDE = 0;
        private const int SW_SHOWNOACTIVATE = 4;
        private const int SW_SHOW = 5;

        private static readonly IntPtr HWND_TOPMOST = new(-1);
        private static readonly IntPtr HWND_BOTTOM = new(1);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const uint SWP_NOOWNERZORDER = 0x0200;
        private const uint SWP_NOSENDCHANGING = 0x0400;
        private const uint GW_HWNDNEXT = 2;
        private const uint SMTO_ABORTIFHUNG = 0x0002;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public uint cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct APPBARDATA
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uCallbackMessage;
            public uint uEdge;
            public RECT rc;
            public IntPtr lParam;
        }

        [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IDesktopWallpaper
        {
            void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorID, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
            [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorID);
            [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint monitorIndex);
            uint GetMonitorDevicePathCount();
            void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorID, out RECT displayRect);
            void SetBackgroundColor(uint color);
            uint GetBackgroundColor();
            void SetPosition(int position);
            int GetPosition();
        }

        [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
        private class DesktopWallpaperClass { }

        private const int DWPOS_CENTER = 0;
        private const int DWPOS_STRETCH = 2;
        private const int DWPOS_FIT = 3;
        private const int DWPOS_FILL = 4;
        private const int DWPOS_SPAN = 5;

        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const uint ABM_GETSTATE = 0x00000004;
        private const uint ABM_GETTASKBARPOS = 0x00000005;
        private const uint ABS_AUTOHIDE = 0x0000001;
        private const uint ABE_BOTTOM = 3;

        [ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellFolder
        {
            [PreserveSig] int ParseDisplayName(IntPtr hwnd, IntPtr pbc, [MarshalAs(UnmanagedType.LPWStr)] string pszDisplayName, ref uint pchEaten, out IntPtr ppidl, ref uint pdwAttributes);
            [PreserveSig] int EnumObjects(IntPtr hwnd, uint grfFlags, out IEnumIDList ppenumIDList);
            [PreserveSig] int BindToObject(IntPtr pidl, IntPtr pbc, ref Guid riid, out IntPtr ppv);
            [PreserveSig] int BindToStorage(IntPtr pidl, IntPtr pbc, ref Guid riid, out IntPtr ppv);
            [PreserveSig] int CompareIDs(IntPtr lParam, IntPtr pidl1, IntPtr pidl2);
            [PreserveSig] int CreateViewObject(IntPtr hwndOwner, ref Guid riid, out IntPtr ppv);
            [PreserveSig] int GetAttributesOf(uint cidl, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, ref uint rgfInOut);
            [PreserveSig] int GetUIObjectOf(IntPtr hwndOwner, uint cidl, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, ref Guid riid, IntPtr rgfReserved, out IntPtr ppv);
            [PreserveSig] int GetDisplayNameOf(IntPtr pidl, uint uFlags, out STRRET pName);
            [PreserveSig] int SetNameOf(IntPtr hwnd, IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string pszName, uint uFlags, out IntPtr ppidlOut);
        }

        [ComImport, Guid("000214F2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IEnumIDList
        {
            [PreserveSig] int Next(uint celt, out IntPtr rgelt, out uint pceltFetched);
            [PreserveSig] int Skip(uint celt);
            [PreserveSig] int Reset();
            [PreserveSig] int Clone(out IEnumIDList ppenum);
        }

        [ComImport, Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItemImageFactory
        {
            [PreserveSig] int GetImage(SIZE size, uint flags, out IntPtr phbm);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SIZE { public int cx, cy; }

        public class IconRecoveryEntry
        {
            public string Label { get; set; }
            public string FilePath { get; set; }
            public int ScreenX { get; set; }
            public int ScreenY { get; set; }
        }

        public class IconRecoveryLedgerFile
        {
            public const int CurrentSchemaVersion = 1;
            public int SchemaVersion { get; set; } = CurrentSchemaVersion;
            public List<IconRecoveryEntry> Entries { get; set; } = new();
        }

        // On x64 Windows, sizeof(STRRET) is 8 (uType + padding) + 260 (cStr[MAX_PATH]) = 268, padded to 272 bytes.
        [StructLayout(LayoutKind.Explicit, Size = 272)]
        private struct STRRET
        {
            [FieldOffset(0)] public uint uType;
            [FieldOffset(8)] public IntPtr pOleStr;
            [FieldOffset(8)] public uint uOffset;
        }

        private const uint SHCONTF_FOLDERS = 0x0020;
        private const uint SHCONTF_NONFOLDERS = 0x0040;
        private const uint SHGDN_NORMAL = 0x0000;
        private const uint SHGDN_FORPARSING = 0x8000;
        private const uint SIIGBF_RESIZETOFIT = 0x00000000;
        private const uint SIIGBF_BIGGERSIZEOK = 0x00000001;
        private const uint SIIGBF_ICONONLY = 0x00000004;
        private const uint SHGFI_PIDL = 0x000000008;

        [DllImport("shell32.dll")] private static extern int SHGetDesktopFolder(out IShellFolder ppshf);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHCreateItemFromParsingName(string pszPath, IntPtr pbc, ref Guid riid, out IShellItemImageFactory ppv);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern int SHParseDisplayName(string pszName, IntPtr pbc, out IntPtr ppidl, uint sfgaoIn, out uint psfgaoOut);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SHGetFileInfo(IntPtr pidl, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] private static extern int StrRetToBuf(ref STRRET pstr, IntPtr pidl, StringBuilder pszBuf, uint cchBuf);
        [DllImport("ole32.dll")] private static extern void CoTaskMemFree(IntPtr pv);

        [StructLayout(LayoutKind.Sequential)]
        private struct LVITEM64
        {
            public uint mask;
            public int iItem, iSubItem;
            public uint state, stateMask;
            public IntPtr pszText;
            public int cchTextMax, iImage;
            public IntPtr lParam;
            public int iIndent, iGroupId;
            public uint cColumns;
            public IntPtr puColumns, piColFmt;
            public int iGroup;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct ICONINFO { public bool fIcon; public int xHotspot, yHotspot; public IntPtr hbmMask, hbmColor; }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public ushort bmPlanes, bmBitsPixel; public IntPtr bmBits; }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth, biHeight;
            public ushort biPlanes, biBitCount;
            public uint biCompression, biSizeImage;
            public int biXPelsPerMeter, biYPelsPerMeter;
            public uint biClrUsed, biClrImportant;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);
        [DllImport("user32.dll")] private static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);
        [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr hIcon);
        [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);
        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT lpPoint);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);
        [DllImport("user32.dll")] private static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);
        private const int DWMWA_CLOAKED = 14;
        private const int SW_RESTORE = 9;
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);
        [DllImport("shell32.dll")] private static extern UIntPtr SHAppBarMessage(uint dwMessage, ref APPBARDATA pData);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, string pvParam, uint fWinIni);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr hWnd, uint crKey, byte bAlpha, uint dwFlags);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        [DllImport("user32.dll")] private static extern bool InvalidateRect(IntPtr hWnd, ref RECT lpRect, bool bErase);
        [DllImport("user32.dll")] private static extern bool UpdateWindow(IntPtr hWnd);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();

        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr VirtualAllocEx(IntPtr hProcess, IntPtr lpAddress, uint dwSize, uint flAllocationType, uint flProtect);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool VirtualFreeEx(IntPtr hProcess, IntPtr lpAddress, uint dwSize, uint dwFreeType);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, uint nSize, out IntPtr lpNumberOfBytesRead);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, uint nSize, out IntPtr lpNumberOfBytesWritten);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbFileInfo, uint uFlags);
        [DllImport("gdi32.dll")] private static extern int GetObject(IntPtr hgdiobj, int cbBuffer, out BITMAP lpvObject);
        [DllImport("gdi32.dll")] private static extern int GetDIBits(IntPtr hdc, IntPtr hbmp, uint uStartScan, uint cScanLines, byte[] lpvBits, ref BITMAPINFOHEADER lpbi, uint uUsage);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);

        private readonly object _listViewLock = new();
        private IntPtr _listViewHwnd = IntPtr.Zero;
        private IntPtr _overlayHwnd = IntPtr.Zero;
        private System.Threading.Mutex _singleInstanceMutex;
        private int _mutexOwnerThreadId = -1;
        private readonly uint _selfPid = GetCurrentProcessId();
        private bool _isClickThrough = true;
        private readonly Dictionary<string, RealDesktopIcon> _movedIcons = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, IconRecoveryEntry> _recoveryLedger = new(StringComparer.OrdinalIgnoreCase);
        private string _ledgerFilePath;

        /// <summary>
        /// Enforces single-instance execution via a per-user Win32 named Mutex so two instances
        /// can NEVER race on desktop_icon_ledger.json, app_config.json, or SysListView32!
        /// </summary>
        public bool TryAcquireSingleInstanceMutex()
        {
            try
            {
                var m = new System.Threading.Mutex(true, @"Local\FeitianDesktopFairy_SingleInstance", out bool createdNew);
                if (!createdNew)
                {
                    m.Dispose();
                    return false;
                }
                _singleInstanceMutex = m;
                _mutexOwnerThreadId = System.Environment.CurrentManagedThreadId;
                return true;
            }
            catch (Exception ex)
            {
                AppLogger.Warn($"TryAcquireSingleInstanceMutex failed: {ex.Message}");
                return true;
            }
        }

        public void ReleaseSingleInstanceMutex()
        {
            var m = System.Threading.Interlocked.Exchange(ref _singleInstanceMutex, null);
            if (m != null)
            {
                if (System.Environment.CurrentManagedThreadId == _mutexOwnerThreadId)
                {
                    try { m.ReleaseMutex(); } catch { }
                }
                try { m.Dispose(); } catch { }
                _mutexOwnerThreadId = -1;
            }
        }

        public void ResetMovedIconsAndRecoverOnExplorerRestart()
        {
            _movedIcons.Clear();
            RecoverStrandedIconsFromLedger();
        }

        public static void BringExistingConsoleToFront()
        {
            try
            {
                IntPtr existing = FindWindow(null, "敦煌飞天桌面精灵 — 控制台");
                if (existing != IntPtr.Zero)
                {
                    ShowWindow(existing, SW_RESTORE);
                    SetForegroundWindow(existing);
                }
            }
            catch { }
        }

        public bool IsListViewAlive()
        {
            lock (_listViewLock)
                return _listViewHwnd != IntPtr.Zero && IsWindow(_listViewHwnd);
        }

        public (long hwnd, uint pid) GetTaskbarIdentity()
        {
            IntPtr h = FindWindow("Shell_TrayWnd", null);
            if (h == IntPtr.Zero) return (0, 0);
            GetWindowThreadProcessId(h, out uint pid);
            return (h.ToInt64(), pid);
        }

        public static bool DetectTaskbarRestart(ref long trackedHwnd, ref uint trackedPid, long currentHwnd, uint currentPid)
        {
            if (currentHwnd == 0) return false;
            if (trackedHwnd == 0)
            {
                trackedHwnd = currentHwnd;
                trackedPid = currentPid;
                return false;
            }
            if (trackedHwnd != currentHwnd || (trackedPid != 0 && currentPid != 0 && trackedPid != currentPid))
            {
                trackedHwnd = currentHwnd;
                trackedPid = currentPid;
                return true;
            }
            return false;
        }

        public static bool IsOutsideVirtualDesktop(int scrX, int scrY, int vx, int vy, int vw, int vh, int margin = 100)
        {
            return scrX < vx - margin || scrX > vx + vw + margin ||
                   scrY < vy - margin || scrY > vy + vh + margin;
        }

        public static string MakeLedgerKey(string label, string filePath, int fallbackIndex = 0)
        {
            if (!string.IsNullOrWhiteSpace(filePath))
                return $"{label?.Trim() ?? ""}|{filePath.Trim()}";
            return !string.IsNullOrWhiteSpace(label) ? label.Trim() : $"Icon_{fallbackIndex}";
        }

        public static (int x, int y) ClampToVirtualWorkArea(int x, int y, int vx, int vy, int vw, int vh)
        {
            int minX = vx + 16;
            int minY = vy + 16;
            int maxX = Math.Max(minX, vx + Math.Max(320, vw) - 80);
            int maxY = Math.Max(minY, vy + Math.Max(240, vh) - 100);
            return (Math.Clamp(x, minX, maxX), Math.Clamp(y, minY, maxY));
        }

        public static List<IconRecoveryEntry> ParseRecoveryLedgerJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new List<IconRecoveryEntry>();
            string trimmed = json.TrimStart();
            // Backward compatibility: v0 stored a raw JSON array; v1 wraps in IconRecoveryLedgerFile with SchemaVersion
            if (trimmed.StartsWith("[", StringComparison.Ordinal))
                return JsonSerializer.Deserialize<List<IconRecoveryEntry>>(trimmed) ?? new List<IconRecoveryEntry>();
            var wrapped = JsonSerializer.Deserialize<IconRecoveryLedgerFile>(trimmed);
            return wrapped?.Entries ?? new List<IconRecoveryEntry>();
        }

        private static void SafeReleaseCom(object comObj)
        {
            if (comObj != null && OperatingSystem.IsWindows())
            {
                try { Marshal.ReleaseComObject(comObj); } catch { }
            }
        }

        private string GetLedgerFilePath()
        {
            if (string.IsNullOrEmpty(_ledgerFilePath))
                _ledgerFilePath = ProjectSettings.GlobalizePath("user://desktop_icon_ledger.json");
            return _ledgerFilePath;
        }

        private void SaveRecoveryLedgerAtomic()
        {
            try
            {
                string path = GetLedgerFilePath();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                if (_recoveryLedger.Count == 0)
                {
                    if (File.Exists(path)) File.Delete(path);
                    return;
                }
                string tmp = path + ".tmp";
                var payload = new IconRecoveryLedgerFile
                {
                    SchemaVersion = IconRecoveryLedgerFile.CurrentSchemaVersion,
                    Entries = new List<IconRecoveryEntry>(_recoveryLedger.Values)
                };
                string json = JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
                using (var fs = new FileStream(tmp, FileMode.Create, System.IO.FileAccess.Write, FileShare.None))
                using (var sw = new StreamWriter(fs, new UTF8Encoding(false)))
                {
                    sw.Write(json);
                    sw.Flush();
                    fs.Flush(flushToDisk: true);
                }
                File.Move(tmp, path, overwrite: true);
            }
            catch (Exception ex)
            {
                AppLogger.Error($"SaveRecoveryLedgerAtomic failed: {ex.Message}");
            }
        }

        /// <summary>
        /// Restores any real desktop icons left offscreen by a prior crash, taskkill, or sudden reboot.
        /// Matches by composite Label/FilePath across ALL SysListView32 items and clamps coordinates into active virtual desktop bounds!
        /// </summary>
        public int RecoverStrandedIconsFromLedger()
        {
            string path = GetLedgerFilePath();
            if (!File.Exists(path)) return 0;

            List<IconRecoveryEntry> entries;
            try
            {
                entries = ParseRecoveryLedgerJson(File.ReadAllText(path, Encoding.UTF8));
            }
            catch (Exception ex)
            {
                AppLogger.Warn($"Corrupt recovery ledger backed up to .bak: {ex.Message}");
                try { File.Copy(path, path + ".bak", overwrite: true); } catch { }
                try { File.Delete(path); } catch { }
                return 0;
            }
            if (entries == null || entries.Count == 0)
            {
                try { File.Delete(path); } catch { }
                return 0;
            }

            IntPtr lv = FindDesktopListView();
            if (lv == IntPtr.Zero) return 0;
            lock (_listViewLock) _listViewHwnd = lv;

            int vx = GetSystemMetrics(SM_XVIRTUALSCREEN);
            int vy = GetSystemMetrics(SM_YVIRTUALSCREEN);
            int vw = Math.Max(800, GetSystemMetrics(SM_CXVIRTUALSCREEN));
            int vh = Math.Max(600, GetSystemMetrics(SM_CYVIRTUALSCREEN));

            var labelToIndices = BuildLiveLabelIndexMap(lv);
            var remaining = new Dictionary<string, IconRecoveryEntry>(StringComparer.OrdinalIgnoreCase);
            var usedIndices = new HashSet<int>();
            int recovered = 0;
            foreach (var e in entries)
            {
                if (string.IsNullOrEmpty(e.Label)) continue;
                bool ok = false;
                if (labelToIndices.TryGetValue(e.Label, out var candidates))
                {
                    int chosen = -1;
                    foreach (int idx in candidates)
                    {
                        if (!usedIndices.Contains(idx)) { chosen = idx; break; }
                    }
                    if (chosen >= 0)
                    {
                        var (cx, cy) = ClampToVirtualWorkArea(e.ScreenX, e.ScreenY, vx, vy, vw, vh);
                        POINT clientPt = ScreenToClientSafe(cx, cy);
                        if (SetDesktopIconPosition(chosen, clientPt.X, clientPt.Y, use32: true))
                        {
                            usedIndices.Add(chosen);
                            recovered++;
                            ok = true;
                        }
                    }
                }
                if (!ok)
                    remaining[MakeLedgerKey(e.Label, e.FilePath)] = e;
            }
            _recoveryLedger.Clear();
            foreach (var kv in remaining) _recoveryLedger[kv.Key] = kv.Value;
            SaveRecoveryLedgerAtomic();
            if (recovered > 0) AppLogger.Info($"Recovered {recovered}/{entries.Count} stranded desktop icon(s) from ledger.");
            return recovered;
        }

        private Dictionary<string, List<int>> BuildLiveLabelIndexMap(IntPtr lvHwnd)
        {
            var map = new Dictionary<string, List<int>>(StringComparer.OrdinalIgnoreCase);
            if (lvHwnd == IntPtr.Zero) return map;
            if (!SafeSendMessage(lvHwnd, LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero, out IntPtr countPtr)) return map;
            int count = (int)countPtr;
            if (count <= 0) return map;

            GetWindowThreadProcessId(lvHwnd, out uint pid);
            IntPtr hProc = OpenProcess(PROCESS_VM_OPERATION | PROCESS_VM_READ | PROCESS_VM_WRITE, false, pid);
            if (hProc == IntPtr.Zero) return map;

            IntPtr lvMem = IntPtr.Zero;
            IntPtr txtMem = IntPtr.Zero;
            try
            {
                lvMem = VirtualAllocEx(hProc, IntPtr.Zero, 128, MEM_COMMIT, PAGE_READWRITE);
                txtMem = VirtualAllocEx(hProc, IntPtr.Zero, 520, MEM_COMMIT, PAGE_READWRITE);
                if (lvMem == IntPtr.Zero || txtMem == IntPtr.Zero) return map;

                int lvSize = Marshal.SizeOf<LVITEM64>();
                byte[] lvBuf = new byte[lvSize];
                byte[] txtBuf = new byte[520];
                for (int i = 0; i < Math.Min(count, 600); i++)
                {
                    var lvi = new LVITEM64 { iItem = i, iSubItem = 0, pszText = txtMem, cchTextMax = 256 };
                    IntPtr ptr = Marshal.AllocHGlobal(lvSize);
                    Marshal.StructureToPtr(lvi, ptr, false);
                    Marshal.Copy(ptr, lvBuf, 0, lvSize);
                    Marshal.FreeHGlobal(ptr);

                    WriteProcessMemory(hProc, lvMem, lvBuf, (uint)lvSize, out _);
                    int chars = SafeSendMessage(lvHwnd, LVM_GETITEMTEXTW, (IntPtr)i, lvMem, out IntPtr charsPtr) ? (int)charsPtr : 0;
                    if (chars > 0)
                    {
                        ReadProcessMemory(hProc, txtMem, txtBuf, (uint)(Math.Min(chars, 255) * 2), out _);
                        string lbl = Encoding.Unicode.GetString(txtBuf, 0, Math.Min(chars, 255) * 2).TrimEnd('\0');
                        if (!string.IsNullOrEmpty(lbl))
                        {
                            if (!map.TryGetValue(lbl, out var list)) { list = new List<int>(); map[lbl] = list; }
                            list.Add(i);
                        }
                    }
                }
            }
            finally
            {
                if (lvMem != IntPtr.Zero) VirtualFreeEx(hProc, lvMem, 0, MEM_RELEASE);
                if (txtMem != IntPtr.Zero) VirtualFreeEx(hProc, txtMem, 0, MEM_RELEASE);
                CloseHandle(hProc);
            }
            return map;
        }

        public string LastDesktopError { get; private set; } = "";
        public bool IsDesktopAutoArrangeEnabled()
        {
            if (_listViewHwnd == IntPtr.Zero) _listViewHwnd = FindDesktopListView();
            if (_listViewHwnd == IntPtr.Zero) return false;
            long style = GetWindowLongPtr(_listViewHwnd, GWL_STYLE).ToInt64();
            return (style & LVS_AUTOARRANGE) != 0;
        }

        private POINT ClientToScreenSafe(int cx, int cy)
        {
            var pt = new POINT { X = cx, Y = cy };
            if (_listViewHwnd != IntPtr.Zero) ClientToScreen(_listViewHwnd, ref pt);
            return pt;
        }

        private POINT ScreenToClientSafe(int sx, int sy)
        {
            var pt = new POINT { X = sx, Y = sy };
            if (_listViewHwnd != IntPtr.Zero) ScreenToClient(_listViewHwnd, ref pt);
            return pt;
        }

        private static bool SafeSendMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, out IntPtr result, uint timeoutMs = 800)
        {
            return SendMessageTimeout(hWnd, msg, wParam, lParam, SMTO_ABORTIFHUNG, timeoutMs, out result) != IntPtr.Zero;
        }

        /// <summary>
        /// Phase 1 (during _Ready): Removes Taskbar button and places window behind normal apps
        /// WITHOUT setting WS_EX_LAYERED while hidden (setting WS_EX_LAYERED during SW_HIDE before the first
        /// OpenGL frame causes Windows DWM to leave the layered redirection surface blank!).
        /// </summary>
        public void ApplyDesktopLayerZOrder(long nativeWindowId)
        {
            _overlayHwnd = new IntPtr(nativeWindowId);
            if (_overlayHwnd == IntPtr.Zero) return;

            ShowWindow(_overlayHwnd, SW_HIDE);
            long exStyle = GetWindowLongPtr(_overlayHwnd, GWL_EXSTYLE).ToInt64();
            exStyle &= ~(WS_EX_TOPMOST | WS_EX_APPWINDOW | WS_EX_LAYERED | WS_EX_TRANSPARENT);
            exStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            SetWindowLongPtr(_overlayHwnd, GWL_EXSTYLE, new IntPtr(exStyle));
            ShowWindow(_overlayHwnd, SW_SHOWNOACTIVATE);

            _isClickThrough = false;
            KeepBehindNormalApps(force: true);
        }

        /// <summary>
        /// Phase 2 (called after the first OpenGL frames have presented while the window is visible):
        /// Applies WS_EX_LAYERED | WS_EX_TRANSPARENT + SetLayeredWindowAttributes(LWA_ALPHA=255)
        /// so DWM composites per-pixel OpenGL transparency crisply while passing all desktop clicks through!
        /// </summary>
        public void FinalizeLayeredClickThrough()
        {
            if (_overlayHwnd == IntPtr.Zero) return;
            long exStyle = GetWindowLongPtr(_overlayHwnd, GWL_EXSTYLE).ToInt64();
            exStyle &= ~(WS_EX_TOPMOST | WS_EX_APPWINDOW);
            exStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED | WS_EX_TRANSPARENT;
            SetWindowLongPtr(_overlayHwnd, GWL_EXSTYLE, new IntPtr(exStyle));
            SetLayeredWindowAttributes(_overlayHwnd, 0, 255, LWA_ALPHA);
            _isClickThrough = true;
            KeepBehindNormalApps(force: true);
        }

        /// <summary>
        /// Removes any secondary window (such as the Console Window) from the Windows Taskbar
        /// so only the bottom-right System Tray icon represents the app.
        /// </summary>
        public static void HideWindowFromTaskbar(long nativeWindowId, bool activateAfter = false)
        {
            IntPtr hwnd = new(nativeWindowId);
            if (hwnd == IntPtr.Zero) return;
            long exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            // Already a tool window with no taskbar button — avoid redundant SW_HIDE/SW_SHOW that causes WM_KILLFOCUS!
            if ((exStyle & WS_EX_TOOLWINDOW) != 0 && (exStyle & WS_EX_APPWINDOW) == 0)
                return;
            ShowWindow(hwnd, SW_HIDE);
            exStyle &= ~WS_EX_APPWINDOW;
            exStyle |= WS_EX_TOOLWINDOW;
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(exStyle));
            ShowWindow(hwnd, activateAfter ? SW_SHOW : SW_SHOWNOACTIVATE);
        }

        /// <summary>
        /// Ensures a secondary popup/menu window has no taskbar button (WS_EX_TOOLWINDOW),
        /// never inherits WS_EX_NOACTIVATE/WS_EX_TRANSPARENT, stays topmost above the Windows Taskbar,
        /// and cleanly claims foreground focus when invoked from a System Tray click.
        /// </summary>
        public static void BringPopupWindowToForeground(long nativeWindowId)
        {
            IntPtr hwnd = new(nativeWindowId);
            if (hwnd == IntPtr.Zero) return;
            long exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            long desired = (exStyle & ~(WS_EX_APPWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT)) | WS_EX_TOOLWINDOW;
            if (desired != exStyle)
                SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(desired));
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
            ShowWindow(hwnd, SW_SHOW);
            SetForegroundWindow(hwnd);
        }
        /// so empty desktop clicks pass straight through to Windows Explorer icons,
        /// while hovering/dragging a fallen icon captures mouse clicks seamlessly.
        /// </summary>
        public void SetClickThrough(bool clickThrough)
        {
            if (_overlayHwnd == IntPtr.Zero || _isClickThrough == clickThrough) return;
            long exStyle = GetWindowLongPtr(_overlayHwnd, GWL_EXSTYLE).ToInt64();
            exStyle |= WS_EX_LAYERED;
            if (clickThrough) exStyle |= WS_EX_TRANSPARENT;
            else exStyle &= ~WS_EX_TRANSPARENT;
            SetWindowLongPtr(_overlayHwnd, GWL_EXSTYLE, new IntPtr(exStyle));
            SetLayeredWindowAttributes(_overlayHwnd, 0, 255, LWA_ALPHA);
            _isClickThrough = clickThrough;
        }

        public void EnsureLayeredAttributesIntact()
        {
            if (_overlayHwnd == IntPtr.Zero) return;
            long ex = GetWindowLongPtr(_overlayHwnd, GWL_EXSTYLE).ToInt64();
            bool needFix = (ex & WS_EX_LAYERED) == 0 || (_isClickThrough && (ex & WS_EX_TRANSPARENT) == 0);
            if (needFix)
            {
                ex |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED;
                if (_isClickThrough) ex |= WS_EX_TRANSPARENT;
                SetWindowLongPtr(_overlayHwnd, GWL_EXSTYLE, new IntPtr(ex));
                SetLayeredWindowAttributes(_overlayHwnd, 0, 255, LWA_ALPHA);
            }
        }

        public Vector2 GetGlobalCursorPos()
        {
            return GetCursorPos(out POINT pt) ? new Vector2(pt.X, pt.Y) : Vector2.Zero;
        }

        public void KeepBehindNormalApps(bool force = false)
        {
            if (_overlayHwnd == IntPtr.Zero) return;
            if (!force && !HasNormalAppBelowOverlay()) return;
            SetWindowPos(_overlayHwnd, HWND_BOTTOM, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER | SWP_NOSENDCHANGING);
        }

        /// <summary>
        /// Checks whether any visible normal user window is currently below our overlay.
        /// Avoiding redundant SetWindowPos(HWND_BOTTOM) calls prevents Windows DWM / NVIDIA flicker.
        /// </summary>
        private bool HasNormalAppBelowOverlay()
        {
            IntPtr cur = GetWindow(_overlayHwnd, GW_HWNDNEXT);
            var cls = new StringBuilder(64);
            int guard = 0;
            while (cur != IntPtr.Zero && guard++ < 64)
            {
                if (IsWindowVisible(cur) && !IsIconic(cur))
                {
                    if (DwmGetWindowAttribute(cur, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                    {
                        cur = GetWindow(cur, GW_HWNDNEXT);
                        continue;
                    }
                    GetWindowThreadProcessId(cur, out uint pid);
                    if (pid != _selfPid)
                    {
                        cls.Clear();
                        GetClassName(cur, cls, cls.Capacity);
                        string name = cls.ToString();
                        if (name != "Progman" && name != "WorkerW" && name != "Shell_TrayWnd" &&
                            name != "Shell_SecondaryTrayWnd" && name != "EdgeUiInputTopWndClass")
                        {
                            long ex = GetWindowLongPtr(cur, GWL_EXSTYLE).ToInt64();
                            if ((ex & WS_EX_TOOLWINDOW) == 0)
                                return true;
                        }
                    }
                }
                cur = GetWindow(cur, GW_HWNDNEXT);
            }
            return false;
        }

        /// <summary>
        /// Returns true if a normal user application (maximized/fullscreen) covers >= 85% of the target monitor,
        /// allowing the fairy to enter low-power sleep mode while the user is working or gaming.
        /// Never treats our own windows (overlay, console, dialogs) or Windows desktop shell as occlusion.
        /// </summary>
        public bool IsTargetMonitorOccluded(Rect2I monitorRect, long consoleHwndId = 0)
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == _overlayHwnd || (consoleHwndId != 0 && fg == new IntPtr(consoleHwndId)))
                return false;
            if (!IsWindowVisible(fg) || IsIconic(fg)) return false;

            // Ignore invisible DWM-cloaked UWP / virtual-desktop windows so they never falsely trigger sleep!
            if (DwmGetWindowAttribute(fg, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0)
                return false;

            GetWindowThreadProcessId(fg, out uint fgPid);
            if (fgPid == _selfPid) return false;

            var cls = new StringBuilder(64);
            GetClassName(fg, cls, cls.Capacity);
            string className = cls.ToString();
            if (className == "Progman" || className == "WorkerW" || className == "Shell_TrayWnd" || className == "Shell_SecondaryTrayWnd")
                return false;

            if (!GetWindowRect(fg, out RECT r)) return false;
            int interL = Math.Max(monitorRect.Position.X, r.Left);
            int interT = Math.Max(monitorRect.Position.Y, r.Top);
            int interR = Math.Min(monitorRect.End.X, r.Right);
            int interB = Math.Min(monitorRect.End.Y, r.Bottom);
            if (interR <= interL || interB <= interT) return false;

            double interArea = (double)(interR - interL) * (interB - interT);
            double monArea = (double)monitorRect.Size.X * monitorRect.Size.Y;
            return monArea > 0 && (interArea / monArea) >= 0.85;
        }

        /// <summary>
        /// 精确探测目标显示器底部是否存在可见任务栏，综合 Win32 rcWork、AppBar 与高 DPI 缩放系数，
        /// 返回局部坐标系下确保掉落图标 100% 不被底部状态栏遮挡的安全落地 Y 上限。
        /// </summary>
        public (float safeMaxY, bool hasBottomTaskbar, int bottomBarPx) GetSafeUnobstructedFloor(Rect2I fullMonitorRect, Rect2I windowRect, float dpiScale = 1.0f)
        {
            int bottomBarPx = 0;
            bool hasBottomBar = false;
            float scale = Math.Clamp(dpiScale, 1.0f, 3.0f);

            // 1. Check Win32 MonitorInfo rcMonitor vs rcWork on this exact monitor
            var centerPt = new POINT { X = fullMonitorRect.Position.X + fullMonitorRect.Size.X / 2, Y = fullMonitorRect.Position.Y + fullMonitorRect.Size.Y / 2 };
            IntPtr hMon = MonitorFromPoint(centerPt, MONITOR_DEFAULTTONEAREST);
            if (hMon != IntPtr.Zero)
            {
                var mi = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(hMon, ref mi))
                {
                    int diffBottom = mi.rcMonitor.Bottom - mi.rcWork.Bottom;
                    if (diffBottom > 4)
                    {
                        bottomBarPx = Math.Max(bottomBarPx, diffBottom);
                        hasBottomBar = true;
                    }
                }
            }

            // 2. Also cross-check Windows AppBar taskbar state & actual Shell_TrayWnd rect
            var abd = new APPBARDATA { cbSize = (uint)Marshal.SizeOf<APPBARDATA>() };
            uint state = (uint)SHAppBarMessage(ABM_GETSTATE, ref abd);
            bool autoHide = (state & ABS_AUTOHIDE) != 0;
            if (!autoHide && SHAppBarMessage(ABM_GETTASKBARPOS, ref abd) != UIntPtr.Zero && abd.uEdge == ABE_BOTTOM)
            {
                int barOverlapX = Math.Min(fullMonitorRect.End.X, abd.rc.Right) - Math.Max(fullMonitorRect.Position.X, abd.rc.Left);
                if (barOverlapX > 100)
                {
                    int barH = Math.Max(0, fullMonitorRect.End.Y - abd.rc.Top);
                    if (barH > 4 && barH < 320)
                    {
                        bottomBarPx = Math.Max(bottomBarPx, barH);
                        hasBottomBar = true;
                    }
                }
            }

            // 3. Also compare Godot usable windowRect vs fullMonitorRect (covers per-monitor DPI scaling on 13~16" laptops!)
            int usableDiff = fullMonitorRect.End.Y - windowRect.End.Y;
            if (usableDiff > 4)
            {
                bottomBarPx = Math.Max(bottomBarPx, usableDiff);
                hasBottomBar = true;
            }

            // Convert unobstructed bottom edge into local window coordinates and apply DPI-aware icon clearance
            int unobstructedScreenBottom = fullMonitorRect.End.Y - bottomBarPx;
            float localBottom = Math.Min(windowRect.Size.Y, unobstructedScreenBottom - windowRect.Position.Y);
            // A 48x48 rotated icon has ~34px half-diagonal; reserve generous DPI-aware clearance above the taskbar!
            float extraClearance = hasBottomBar ? MathF.Max(64f, 44f * scale + 24f) : MathF.Max(48f, 38f * scale + 12f);
            float safeMaxY = Math.Clamp(localBottom - extraClearance, 120f, Math.Max(120f, windowRect.Size.Y - extraClearance));
            return (safeMaxY, hasBottomBar, bottomBarPx);
        }

        /// <summary>
        /// 使用 Windows 原生 IDesktopWallpaper COM 接口应用壁纸：
        /// - 单屏笔记本自动避免误用 DWPOS_SPAN 跨屏拉伸；
        /// - 在 SetWallpaper 前后均调用 SetPosition，确保 Windows 10/11 正确按所选模式适配屏幕边界不溢出；
        /// - 异常时自动回退至全局设置或 SystemParametersInfoW。
        /// </summary>
        public int ApplyMultiMonitorWallpaper(
            WallpaperMultiScreenMode multiMode,
            WallpaperFitMode fitMode,
            Func<int, string> getImagePathForSlot)
        {
            IDesktopWallpaper dwp = null;
            try
            {
                dwp = (IDesktopWallpaper)new DesktopWallpaperClass();
                uint total = dwp.GetMonitorDevicePathCount();
                var activeMonitors = new List<(string id, RECT rect, bool isPrimary)>();
                for (uint i = 0; i < total; i++)
                {
                    string id = dwp.GetMonitorDevicePathAt(i);
                    if (string.IsNullOrEmpty(id)) continue;
                    try
                    {
                        dwp.GetMonitorRECT(id, out RECT r);
                        if (r.Right - r.Left <= 0 || r.Bottom - r.Top <= 0) continue;
                        bool isPrimary = (r.Left == 0 && r.Top == 0);
                        activeMonitors.Add((id, r, isPrimary));
                    }
                    catch { /* disconnected monitor slot */ }
                }

                // Single-screen laptops must NEVER apply DWPOS_SPAN (causes severe edge overflow!)
                bool effectiveSpan = (multiMode == WallpaperMultiScreenMode.SpanAcross || fitMode == WallpaperFitMode.Span) && activeMonitors.Count > 1;
                int pos = effectiveSpan
                    ? DWPOS_SPAN
                    : fitMode switch
                    {
                        WallpaperFitMode.Cover => DWPOS_FILL,
                        WallpaperFitMode.Contain => DWPOS_FIT,
                        WallpaperFitMode.Stretch => DWPOS_STRETCH,
                        WallpaperFitMode.Center => DWPOS_CENTER,
                        WallpaperFitMode.Span => DWPOS_FIT, // Safe fallback on single monitor
                        _ => DWPOS_FIT
                    };

                // Clean dark background for letterbox areas in Contain (适应) mode (avoid redundant shell repaint if unchanged)
                try { if (dwp.GetBackgroundColor() != 0x00141212) dwp.SetBackgroundColor(0x00141212); } catch { }
                try { if (dwp.GetPosition() != pos) dwp.SetPosition(pos); } catch { dwp.SetPosition(pos); }

                if (activeMonitors.Count == 0)
                {
                    string fallbackPath = NormalizeFullPath(getImagePathForSlot(0));
                    if (!string.IsNullOrEmpty(fallbackPath))
                    {
                        dwp.SetWallpaper(null, fallbackPath);
                        if (dwp.GetPosition() != pos) dwp.SetPosition(pos);
                    }
                    return 1;
                }

                if (effectiveSpan)
                {
                    string spanPath = NormalizeFullPath(getImagePathForSlot(0));
                    if (!string.IsNullOrEmpty(spanPath))
                    {
                        dwp.SetWallpaper(null, spanPath);
                        if (dwp.GetPosition() != DWPOS_SPAN) dwp.SetPosition(DWPOS_SPAN);
                    }
                    return activeMonitors.Count;
                }

                if (multiMode == WallpaperMultiScreenMode.PrimaryOnly || activeMonitors.Count == 1)
                {
                    var prim = activeMonitors.Find(m => m.isPrimary);
                    string targetId = string.IsNullOrEmpty(prim.id) ? activeMonitors[0].id : prim.id;
                    string primPath = NormalizeFullPath(getImagePathForSlot(0));
                    if (!string.IsNullOrEmpty(primPath))
                    {
                        try { dwp.SetWallpaper(targetId, primPath); }
                        catch { dwp.SetWallpaper(null, primPath); }
                        if (dwp.GetPosition() != pos) dwp.SetPosition(pos);
                    }
                    return 1;
                }

                if (multiMode == WallpaperMultiScreenMode.SyncAll)
                {
                    string sharedPath = NormalizeFullPath(getImagePathForSlot(0));
                    if (!string.IsNullOrEmpty(sharedPath))
                    {
                        foreach (var m in activeMonitors)
                            dwp.SetWallpaper(m.id, sharedPath);
                        if (dwp.GetPosition() != pos) dwp.SetPosition(pos);
                    }
                    return activeMonitors.Count;
                }

                // Independent (每屏独立): assign a distinct wallpaper to EVERY connected monitor!
                for (int slot = 0; slot < activeMonitors.Count; slot++)
                {
                    string slotPath = NormalizeFullPath(getImagePathForSlot(slot));
                    if (!string.IsNullOrEmpty(slotPath))
                        dwp.SetWallpaper(activeMonitors[slot].id, slotPath);
                }
                if (dwp.GetPosition() != pos) dwp.SetPosition(pos);
                return activeMonitors.Count;
            }
            catch (Exception ex)
            {
                AppLogger.Warn($"IDesktopWallpaper error: {ex.Message}");
                string p = NormalizeFullPath(getImagePathForSlot(0));
                if (!string.IsNullOrEmpty(p))
                {
                    const uint SPI_SETDESKWALLPAPER = 0x0014;
                    try { SystemParametersInfoW(SPI_SETDESKWALLPAPER, 0, p, 0x03); } catch { }
                }
                return 1;
            }
            finally
            {
                SafeReleaseCom(dwp);
            }
        }

        private static string NormalizeFullPath(string p)
        {
            if (string.IsNullOrWhiteSpace(p) || !File.Exists(p)) return "";
            try { return Path.GetFullPath(p); }
            catch { return p; }
        }

        private IntPtr FindDesktopListView()
        {
            IntPtr progman = FindWindow("Progman", null);
            IntPtr defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView == IntPtr.Zero)
            {
                EnumWindows((hwnd, _) =>
                {
                    IntPtr found = FindWindowEx(hwnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (found != IntPtr.Zero) { defView = found; return false; }
                    return true;
                }, IntPtr.Zero);
            }
            return defView != IntPtr.Zero ? FindWindowEx(defView, IntPtr.Zero, "SysListView32", "FolderView") : IntPtr.Zero;
        }

        public List<RealDesktopIcon> ReadRealDesktopIcons(Rect2I targetMonitorRect)
        {
            LastDesktopError = "";
            var result = new List<RealDesktopIcon>();
            IntPtr lvHwnd = FindDesktopListView();
            lock (_listViewLock) _listViewHwnd = lvHwnd;
            if (lvHwnd == IntPtr.Zero)
            {
                LastDesktopError = "未检测到 Windows 原生桌面图标层（可能被第三方桌面整理/美化软件接管），仙女已保持纯悬停展示";
                AppLogger.Warn("ReadRealDesktopIcons: FindDesktopListView returned Zero.");
                return result;
            }

            if (!SafeSendMessage(lvHwnd, LVM_GETITEMCOUNT, IntPtr.Zero, IntPtr.Zero, out IntPtr countPtr))
            {
                LastDesktopError = "无法通信桌面图标进程（Explorer 无响应或被安全软件拦截），仙女已保持纯悬停展示";
                AppLogger.Warn("ReadRealDesktopIcons: LVM_GETITEMCOUNT failed or timed out.");
                return result;
            }
            int count = (int)countPtr;
            if (count <= 0)
            {
                LastDesktopError = "当前桌面未发现原生图标（或已隐藏桌面图标 / 被第三方桌面整理工具接管）";
                AppLogger.Info("ReadRealDesktopIcons: LVM_GETITEMCOUNT returned 0.");
                return result;
            }

            GetWindowThreadProcessId(lvHwnd, out uint pid);
            IntPtr hProc = OpenProcess(PROCESS_VM_OPERATION | PROCESS_VM_READ | PROCESS_VM_WRITE, false, pid);
            if (hProc == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                LastDesktopError = $"被安全软件拦截或权限不足无法读取桌面图标（Win32 错误码 {err}），请将本程序加入安全软件白名单或右键“以管理员身份运行”";
                AppLogger.Warn($"ReadRealDesktopIcons: OpenProcess(explorer pid={pid}) denied, Win32Error={err}.");
                return result;
            }

            IntPtr ptMem = IntPtr.Zero;
            IntPtr lvMem = IntPtr.Zero;
            IntPtr txtMem = IntPtr.Zero;
            var desktopFiles = CollectDesktopFileMap();

            try
            {
                ptMem = VirtualAllocEx(hProc, IntPtr.Zero, 16, MEM_COMMIT, PAGE_READWRITE);
                lvMem = VirtualAllocEx(hProc, IntPtr.Zero, 128, MEM_COMMIT, PAGE_READWRITE);
                txtMem = VirtualAllocEx(hProc, IntPtr.Zero, 520, MEM_COMMIT, PAGE_READWRITE);
                if (ptMem == IntPtr.Zero || lvMem == IntPtr.Zero || txtMem == IntPtr.Zero)
                {
                    int err = Marshal.GetLastWin32Error();
                    LastDesktopError = $"桌面进程内存访问被拦截（Win32 错误码 {err}），请将本程序加入安全软件白名单";
                    AppLogger.Warn($"ReadRealDesktopIcons: VirtualAllocEx failed, Win32Error={err}.");
                    return result;
                }

                byte[] ptBuf = new byte[8];
                byte[] txtBuf = new byte[520];
                int lvSize = Marshal.SizeOf<LVITEM64>();
                byte[] lvBuf = new byte[lvSize];

                for (int i = 0; i < Math.Min(count, 400); i++)
                {
                    if (!SafeSendMessage(lvHwnd, LVM_GETITEMPOSITION, (IntPtr)i, ptMem, out _)) continue;
                    ReadProcessMemory(hProc, ptMem, ptBuf, 8, out _);
                    int cx = BitConverter.ToInt32(ptBuf, 0);
                    int cy = BitConverter.ToInt32(ptBuf, 4);
                    var scrPt = new POINT { X = cx, Y = cy };
                    ClientToScreen(lvHwnd, ref scrPt);
                    int x = scrPt.X;
                    int y = scrPt.Y;
                    if (x < targetMonitorRect.Position.X || x >= targetMonitorRect.End.X ||
                        y < targetMonitorRect.Position.Y || y >= targetMonitorRect.End.Y)
                        continue;

                    var lvi = new LVITEM64 { iItem = i, iSubItem = 0, pszText = txtMem, cchTextMax = 256 };
                    IntPtr ptr = Marshal.AllocHGlobal(lvSize);
                    Marshal.StructureToPtr(lvi, ptr, false);
                    Marshal.Copy(ptr, lvBuf, 0, lvSize);
                    Marshal.FreeHGlobal(ptr);

                    WriteProcessMemory(hProc, lvMem, lvBuf, (uint)lvSize, out _);
                    int chars = SafeSendMessage(lvHwnd, LVM_GETITEMTEXTW, (IntPtr)i, lvMem, out IntPtr charsPtr) ? (int)charsPtr : 0;
                    string label = $"Icon_{i}";
                    if (chars > 0)
                    {
                        ReadProcessMemory(hProc, txtMem, txtBuf, (uint)(Math.Min(chars, 255) * 2), out _);
                        label = Encoding.Unicode.GetString(txtBuf, 0, Math.Min(chars, 255) * 2).TrimEnd('\0');
                    }

                    string key = label.Trim().ToLowerInvariant();
                    if (!desktopFiles.TryGetValue(key, out string fullPath))
                    {
                        string noExtKey = Path.GetFileNameWithoutExtension(key);
                        if (!string.IsNullOrEmpty(noExtKey))
                            desktopFiles.TryGetValue(noExtKey, out fullPath);
                    }

                    result.Add(new RealDesktopIcon
                    {
                        ListViewIndex = i,
                        Label = label,
                        FilePath = fullPath,
                        OriginalPos = new Vector2(x - targetMonitorRect.Position.X, y - targetMonitorRect.Position.Y),
                        IconTexture = null
                    });
                }
            }
            finally
            {
                if (ptMem != IntPtr.Zero) VirtualFreeEx(hProc, ptMem, 0, MEM_RELEASE);
                if (lvMem != IntPtr.Zero) VirtualFreeEx(hProc, lvMem, 0, MEM_RELEASE);
                if (txtMem != IntPtr.Zero) VirtualFreeEx(hProc, txtMem, 0, MEM_RELEASE);
                CloseHandle(hProc);
            }

            if (result.Count == 0 && count > 0)
            {
                LastDesktopError = "当前所选屏幕上没有检测到桌面图标（图标可能位于另一块显示器，可在控制台切换显示屏幕）";
                AppLogger.Info($"ReadRealDesktopIcons: {count} total desktop items exist, but 0 fell inside targetMonitorRect={targetMonitorRect}.");
            }
            return result;
        }

        /// <summary>
        /// Lazily extracts the real Windows HICON bitmap for a single icon right when it is knocked down.
        /// </summary>
        public void EnsureIconTexture(RealDesktopIcon icon)
        {
            if (icon == null || icon.IconTexture != null) return;
            if (!string.IsNullOrEmpty(icon.FilePath))
            {
                try { icon.IconTexture = ExtractIconTexture(icon.FilePath); }
                catch { icon.IconTexture = null; }
            }
            icon.IconTexture ??= BuildPlaceholderIconTexture(Math.Max(0, icon.ListViewIndex));
        }

        /// <summary>
        /// Moves the real Windows desktop icon completely off-screen, repaints ONLY its original slot,
        /// and reads back its position to GUARANTEE the original slot is truly empty (zero duplicate icons!).
        /// Tries large POSITIVE off-screen coordinates first (compatible with Win11 & Align-to-Grid which may clamp negative coords),
        /// then negative off-screen coordinates + LVM_SETITEMPOSITION fallback.
        /// Sets LastDesktopError with the exact human-readable cause if blocked by Windows Auto-Arrange or permissions.
        /// </summary>
        public bool HideRealIconAndVerifyEmpty(RealDesktopIcon icon, Rect2I monitorRect)
        {
            LastDesktopError = "";
            if (icon == null || icon.MovedOffscreen) return true;
            if (_listViewHwnd == IntPtr.Zero || icon.ListViewIndex < 0) return true;

            if (IsDesktopAutoArrangeEnabled())
            {
                LastDesktopError = "检测到桌面已勾选“自动排列图标”！请在桌面空白处右键 → 查看 → 取消勾选“自动排列图标”后立即生效";
                GD.Print($"[Win32DesktopBridge] {LastDesktopError}");
                return false;
            }

            int vx = GetSystemMetrics(SM_XVIRTUALSCREEN);
            int vy = GetSystemMetrics(SM_YVIRTUALSCREEN);
            int vw = Math.Max(3840, GetSystemMetrics(SM_CXVIRTUALSCREEN));
            int vh = Math.Max(2160, GetSystemMetrics(SM_CYVIRTUALSCREEN));

            // Candidate offscreen screen positions: positive far corner first (Win11-safe!), then negative far corner
            POINT posTarget = ScreenToClientSafe(vx + vw + 2400, vy + vh + 2400);
            POINT negTarget = ScreenToClientSafe(vx - 4000, vy - 4000);
            var attempts = new (int x, int y, bool use32)[]
            {
                (posTarget.X, posTarget.Y, true),
                (negTarget.X, negTarget.Y, true),
                (posTarget.X, posTarget.Y, false)
            };

            int origScrX = (int)icon.OriginalPos.X + monitorRect.Position.X;
            int origScrY = (int)icon.OriginalPos.Y + monitorRect.Position.Y;

            // Persist recovery entry BEFORE moving the real icon offscreen so even a hard crash / taskkill can restore it!
            string ledgerKey = MakeLedgerKey(icon.Label, icon.FilePath, icon.ListViewIndex);
            _recoveryLedger[ledgerKey] = new IconRecoveryEntry
            {
                Label = icon.Label,
                FilePath = icon.FilePath,
                ScreenX = origScrX,
                ScreenY = origScrY
            };
            SaveRecoveryLedgerAtomic();

            bool movedOffscreen = false;
            bool writeEverSucceeded = false;

            foreach (var (tx, ty, use32) in attempts)
            {
                if (!SetDesktopIconPosition(icon.ListViewIndex, tx, ty, use32))
                    continue;
                writeEverSucceeded = true;

                if (TryGetDesktopIconPosition(icon.ListViewIndex, out int actualCx, out int actualCy))
                {
                    POINT actualScr = ClientToScreenSafe(actualCx, actualCy);
                    // Verify the icon truly moved outside the ENTIRE virtual desktop (not onto a secondary monitor!)
                    if (IsOutsideVirtualDesktop(actualScr.X, actualScr.Y, vx, vy, vw, vh))
                    {
                        movedOffscreen = true;
                        break;
                    }
                }
            }

            if (!movedOffscreen)
            {
                // CRITICAL: If Windows clamped any offscreen attempt onto a secondary monitor (e.g. Align-to-Grid),
                // roll the icon immediately back to its original slot so it is NEVER stranded on another screen!
                if (writeEverSucceeded)
                {
                    POINT rollbackClient = ScreenToClientSafe(origScrX, origScrY);
                    if (!SetDesktopIconPosition(icon.ListViewIndex, rollbackClient.X, rollbackClient.Y, use32: true))
                        SetDesktopIconPosition(icon.ListViewIndex, rollbackClient.X, rollbackClient.Y, use32: false);
                    var rollbackDirty = new RECT
                    {
                        Left = Math.Max(0, rollbackClient.X - 40),
                        Top = Math.Max(0, rollbackClient.Y - 40),
                        Right = rollbackClient.X + 130,
                        Bottom = rollbackClient.Y + 140
                    };
                    InvalidateRect(_listViewHwnd, ref rollbackDirty, true);
                    UpdateWindow(_listViewHwnd);
                }

                _recoveryLedger.Remove(ledgerKey);
                SaveRecoveryLedgerAtomic();
                LastDesktopError = !writeEverSucceeded
                    ? "无法访问桌面图标进程（可能被安全软件拦截或需要右键“以管理员身份运行”）"
                    : "桌面图标无法移出原位：请右键桌面空白处 → 查看 → 取消勾选“自动排列图标”及“将图标与网格对齐”后重试";
                GD.Print($"[Win32DesktopBridge] Hide failed for '{icon.Label}': {LastDesktopError}");
                return false;
            }

            // Repaint ONLY the small original icon slot cleanly
            POINT origClient = ScreenToClientSafe(origScrX, origScrY);
            var dirty = new RECT
            {
                Left = Math.Max(0, origClient.X - 40),
                Top = Math.Max(0, origClient.Y - 40),
                Right = origClient.X + 130,
                Bottom = origClient.Y + 140
            };
            InvalidateRect(_listViewHwnd, ref dirty, true);
            UpdateWindow(_listViewHwnd);

            icon.MovedOffscreen = true;
            _movedIcons[ledgerKey] = icon;
            return true;
        }

        public void RestoreRealIcon(RealDesktopIcon icon, Vector2I monOffset)
        {
            if (icon == null || !icon.MovedOffscreen || _listViewHwnd == IntPtr.Zero || icon.ListViewIndex < 0) return;

            int targetIdx = icon.ListViewIndex;
            // Re-verify live index by label in case files were added/deleted on the desktop while hidden!
            if (!string.IsNullOrEmpty(icon.Label))
            {
                var liveMap = BuildLiveLabelIndexMap(_listViewHwnd);
                if (liveMap.TryGetValue(icon.Label, out var indices) && indices.Count > 0)
                    targetIdx = indices.Contains(icon.ListViewIndex) ? icon.ListViewIndex : indices[0];
            }

            POINT origClient = ScreenToClientSafe((int)icon.OriginalPos.X + monOffset.X, (int)icon.OriginalPos.Y + monOffset.Y);
            SetDesktopIconPosition(targetIdx, origClient.X, origClient.Y, use32: true);
            var dirty = new RECT
            {
                Left = Math.Max(0, origClient.X - 40),
                Top = Math.Max(0, origClient.Y - 40),
                Right = origClient.X + 130,
                Bottom = origClient.Y + 140
            };
            InvalidateRect(_listViewHwnd, ref dirty, true);
            UpdateWindow(_listViewHwnd);
            icon.MovedOffscreen = false;
            string ledgerKey = MakeLedgerKey(icon.Label, icon.FilePath, icon.ListViewIndex);
            _movedIcons.Remove(ledgerKey);
            if (_recoveryLedger.Remove(ledgerKey))
                SaveRecoveryLedgerAtomic();
        }

        /// <summary>
        /// 在仙女每次准备扫落某个桌面图标前，实时重新校对该图标在 SysListView32 中的最新索引与最新坐标；
        /// 即使用户在软件运行期间拖拽调整了桌面快捷键布局、增删或排序图标，也能精准命中新位置并准确放回新位置。
        /// </summary>
        public bool RefreshSingleIconLivePosition(RealDesktopIcon icon, Rect2I targetMonitorRect)
        {
            if (icon == null || _listViewHwnd == IntPtr.Zero || icon.ListViewIndex < 0) return false;
            if (!IsListViewAlive()) return false;

            int liveIdx = icon.ListViewIndex;
            if (!string.IsNullOrEmpty(icon.Label))
            {
                var liveMap = BuildLiveLabelIndexMap(_listViewHwnd);
                if (!liveMap.TryGetValue(icon.Label, out var indices) || indices.Count == 0)
                    return false; // Icon was deleted or renamed on desktop
                if (!indices.Contains(liveIdx))
                    liveIdx = indices[0];
            }

            if (!TryGetDesktopIconPosition(liveIdx, out int cx, out int cy))
                return false;

            POINT scr = ClientToScreenSafe(cx, cy);
            if (scr.X < targetMonitorRect.Position.X || scr.X >= targetMonitorRect.End.X ||
                scr.Y < targetMonitorRect.Position.Y || scr.Y >= targetMonitorRect.End.Y)
                return false; // Icon moved to another monitor or offscreen

            icon.ListViewIndex = liveIdx;
            icon.OriginalPos = new Vector2(scr.X - targetMonitorRect.Position.X, scr.Y - targetMonitorRect.Position.Y);
            return true;
        }

        private bool TryGetDesktopIconPosition(int index, out int x, out int y)
        {
            x = y = 0;
            GetWindowThreadProcessId(_listViewHwnd, out uint pid);
            IntPtr hProc = OpenProcess(PROCESS_VM_OPERATION | PROCESS_VM_READ, false, pid);
            if (hProc == IntPtr.Zero) return false;
            IntPtr ptMem = VirtualAllocEx(hProc, IntPtr.Zero, 8, MEM_COMMIT, PAGE_READWRITE);
            if (ptMem == IntPtr.Zero)
            {
                CloseHandle(hProc);
                return false;
            }
            try
            {
                if (!SafeSendMessage(_listViewHwnd, LVM_GETITEMPOSITION, (IntPtr)index, ptMem, out _)) return false;
                byte[] buf = new byte[8];
                if (!ReadProcessMemory(hProc, ptMem, buf, 8, out _)) return false;
                x = BitConverter.ToInt32(buf, 0);
                y = BitConverter.ToInt32(buf, 4);
                return true;
            }
            finally
            {
                VirtualFreeEx(hProc, ptMem, 0, MEM_RELEASE);
                CloseHandle(hProc);
            }
        }

        public void RestoreAllRealIcons(Vector2I monOffset)
        {
            foreach (var kv in new List<RealDesktopIcon>(_movedIcons.Values))
                RestoreRealIcon(kv, monOffset);
        }

        private bool SetDesktopIconPosition(int index, int x, int y, bool use32 = true)
        {
            if (!use32)
            {
                if (x < short.MinValue || x > short.MaxValue || y < short.MinValue || y > short.MaxValue)
                    return false;
                ulong packed = ((ulong)(ushort)y << 16) | (ushort)x;
                return SafeSendMessage(_listViewHwnd, LVM_SETITEMPOSITION, (IntPtr)index, new IntPtr((long)packed), out _);
            }

            GetWindowThreadProcessId(_listViewHwnd, out uint pid);
            IntPtr hProc = OpenProcess(PROCESS_VM_OPERATION | PROCESS_VM_WRITE, false, pid);
            if (hProc == IntPtr.Zero) return false;
            IntPtr ptMem = VirtualAllocEx(hProc, IntPtr.Zero, 8, MEM_COMMIT, PAGE_READWRITE);
            if (ptMem == IntPtr.Zero)
            {
                CloseHandle(hProc);
                return false;
            }
            try
            {
                byte[] buf = new byte[8];
                BitConverter.GetBytes(x).CopyTo(buf, 0);
                BitConverter.GetBytes(y).CopyTo(buf, 4);
                WriteProcessMemory(hProc, ptMem, buf, 8, out _);
                return SafeSendMessage(_listViewHwnd, LVM_SETITEMPOSITION32, (IntPtr)index, ptMem, out _);
            }
            finally
            {
                VirtualFreeEx(hProc, ptMem, 0, MEM_RELEASE);
                CloseHandle(hProc);
            }
        }

        private static Dictionary<string, string> CollectDesktopFileMap()
        {
            var map = new Dictionary<string, string>();

            // 1. Enumerate the REAL Windows Desktop Shell namespace (IShellFolder)
            //    This covers virtual system icons (此电脑/回收站/控制面板/网络/用户文件夹),
            //    desktop.ini localized names, OneDrive Desktop, Public Desktop, and UWP shortcuts!
            IShellFolder desktopFolder = null;
            IEnumIDList enumList = null;
            try
            {
                if (SHGetDesktopFolder(out desktopFolder) == 0 && desktopFolder != null)
                {
                    if (desktopFolder.EnumObjects(IntPtr.Zero, SHCONTF_FOLDERS | SHCONTF_NONFOLDERS, out enumList) == 0 && enumList != null)
                    {
                        var sbDisp = new StringBuilder(520);
                        var sbParse = new StringBuilder(1024);
                        int guard = 0;
                        while (guard++ < 1500 && enumList.Next(1, out IntPtr pidl, out uint fetched) == 0 && fetched == 1)
                        {
                            try
                            {
                                string disp = "";
                                string parse = "";
                                if (desktopFolder.GetDisplayNameOf(pidl, SHGDN_NORMAL, out STRRET srDisp) == 0)
                                {
                                    sbDisp.Clear();
                                    if (StrRetToBuf(ref srDisp, pidl, sbDisp, (uint)sbDisp.Capacity) == 0)
                                        disp = sbDisp.ToString().Trim();
                                }
                                if (desktopFolder.GetDisplayNameOf(pidl, SHGDN_FORPARSING, out STRRET srParse) == 0)
                                {
                                    sbParse.Clear();
                                    if (StrRetToBuf(ref srParse, pidl, sbParse, (uint)sbParse.Capacity) == 0)
                                        parse = sbParse.ToString().Trim();
                                }

                                if (!string.IsNullOrEmpty(disp) && !string.IsNullOrEmpty(parse))
                                {
                                    string key = disp.ToLowerInvariant();
                                    if (!map.ContainsKey(key)) map[key] = parse;
                                    string noExt = Path.GetFileNameWithoutExtension(disp).ToLowerInvariant();
                                    if (!string.IsNullOrEmpty(noExt) && !map.ContainsKey(noExt)) map[noExt] = parse;
                                }
                            }
                            finally
                            {
                                if (pidl != IntPtr.Zero) CoTaskMemFree(pidl);
                            }
                        }
                    }
                }
            }
            catch { }
            finally
            {
                SafeReleaseCom(enumList);
                SafeReleaseCom(desktopFolder);
            }

            // 2. Also merge direct filesystem entries from User Desktop + Common Desktop
            foreach (var dir in new[]
            {
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.DesktopDirectory),
                System.Environment.GetFolderPath(System.Environment.SpecialFolder.CommonDesktopDirectory)
            })
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;
                try
                {
                    foreach (var entry in Directory.EnumerateFileSystemEntries(dir))
                    {
                        string name = Path.GetFileName(entry).ToLowerInvariant();
                        string noExt = Path.GetFileNameWithoutExtension(entry).ToLowerInvariant();
                        if (!map.ContainsKey(name)) map[name] = entry;
                        if (!map.ContainsKey(noExt)) map[noExt] = entry;
                    }
                }
                catch { }
            }
            return map;
        }

        private static ImageTexture ExtractIconTexture(string parsingOrFilePath)
        {
            if (string.IsNullOrWhiteSpace(parsingOrFilePath)) return null;

            // Primary: IShellItemImageFactory (64x64 HD 32-bit ARGB — handles virtual icons, UWP, shortcuts, folders & files!)
            var tex = TryExtractViaShellImageFactory(parsingOrFilePath, 64);
            if (tex != null) return tex;

            // Secondary: SHGetFileInfo via PIDL or file path with full hbmMask alpha reconstruction (handles legacy 16/24-bit icons!)
            return TryExtractViaSHGetFileInfo(parsingOrFilePath);
        }

        private static ImageTexture TryExtractViaShellImageFactory(string parsingPath, int sizePx)
        {
            IShellItemImageFactory factory = null;
            try
            {
                Guid iid = typeof(IShellItemImageFactory).GUID;
                if (SHCreateItemFromParsingName(parsingPath, IntPtr.Zero, ref iid, out factory) != 0 || factory == null)
                    return null;

                int hr = factory.GetImage(new SIZE { cx = sizePx, cy = sizePx }, SIIGBF_ICONONLY | SIIGBF_BIGGERSIZEOK, out IntPtr hBmp);
                if (hr != 0 || hBmp == IntPtr.Zero)
                    hr = factory.GetImage(new SIZE { cx = sizePx, cy = sizePx }, SIIGBF_RESIZETOFIT | SIIGBF_BIGGERSIZEOK, out hBmp);
                if (hr != 0 || hBmp == IntPtr.Zero) return null;

                try
                {
                    return HBitmapToImageTexture(hBmp, hMask: IntPtr.Zero, unpremultiply: true);
                }
                finally
                {
                    DeleteObject(hBmp);
                }
            }
            catch
            {
                return null;
            }
            finally
            {
                SafeReleaseCom(factory);
            }
        }

        private static ImageTexture TryExtractViaSHGetFileInfo(string parsingPath)
        {
            var shfi = new SHFILEINFO();
            IntPtr pidl = IntPtr.Zero;
            IntPtr res = IntPtr.Zero;
            try
            {
                if (SHParseDisplayName(parsingPath, IntPtr.Zero, out pidl, 0, out _) == 0 && pidl != IntPtr.Zero)
                    res = SHGetFileInfo(pidl, 0, ref shfi, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_PIDL | SHGFI_ICON | SHGFI_LARGEICON);
                if (res == IntPtr.Zero || shfi.hIcon == IntPtr.Zero)
                    res = SHGetFileInfo(parsingPath, 0, ref shfi, (uint)Marshal.SizeOf<SHFILEINFO>(), SHGFI_ICON | SHGFI_LARGEICON);
                if (res == IntPtr.Zero || shfi.hIcon == IntPtr.Zero) return null;

                try
                {
                    if (!GetIconInfo(shfi.hIcon, out ICONINFO ii)) return null;
                    try
                    {
                        if (ii.hbmColor != IntPtr.Zero)
                            return HBitmapToImageTexture(ii.hbmColor, ii.hbmMask, unpremultiply: false);
                        if (ii.hbmMask != IntPtr.Zero)
                            return HBitmapToImageTexture(ii.hbmMask, IntPtr.Zero, unpremultiply: false);
                        return null;
                    }
                    finally
                    {
                        if (ii.hbmColor != IntPtr.Zero) DeleteObject(ii.hbmColor);
                        if (ii.hbmMask != IntPtr.Zero) DeleteObject(ii.hbmMask);
                    }
                }
                finally
                {
                    DestroyIcon(shfi.hIcon);
                }
            }
            finally
            {
                if (pidl != IntPtr.Zero) CoTaskMemFree(pidl);
            }
        }

        private static ImageTexture HBitmapToImageTexture(IntPtr hColorBmp, IntPtr hMask, bool unpremultiply)
        {
            if (hColorBmp == IntPtr.Zero || GetObject(hColorBmp, Marshal.SizeOf<BITMAP>(), out BITMAP bm) == 0)
                return null;
            int w = bm.bmWidth, h = bm.bmHeight;
            if (w <= 0 || h <= 0 || w > 512 || h > 512) return null;

            var bih = new BITMAPINFOHEADER
            {
                biSize = (uint)Marshal.SizeOf<BITMAPINFOHEADER>(),
                biWidth = w,
                biHeight = -h,
                biPlanes = 1,
                biBitCount = 32
            };
            byte[] bgra = new byte[w * h * 4];
            IntPtr hdc = GetDC(IntPtr.Zero);
            if (hdc == IntPtr.Zero) return null;
            try
            {
                if (GetDIBits(hdc, hColorBmp, 0, (uint)h, bgra, ref bih, 0) == 0) return null;

                bool hasAnyAlpha = false;
                for (int i = 3; i < bgra.Length; i += 4)
                {
                    if (bgra[i] != 0) { hasAnyAlpha = true; break; }
                }

                // Reconstruct transparency from hbmMask for legacy 16/24-bit icons that lack an alpha channel!
                if (!hasAnyAlpha && hMask != IntPtr.Zero)
                {
                    byte[] maskBgra = new byte[w * h * 4];
                    var maskBih = bih;
                    if (GetDIBits(hdc, hMask, 0, (uint)h, maskBgra, ref maskBih, 0) != 0)
                    {
                        for (int i = 0; i < bgra.Length; i += 4)
                        {
                            // In Win32 ICONINFO hbmMask, 0 (black) = opaque foreground, 255 (white) = transparent!
                            bool transparent = maskBgra[i] > 127 && maskBgra[i + 1] > 127 && maskBgra[i + 2] > 127;
                            bgra[i + 3] = transparent ? (byte)0 : (byte)255;
                        }
                        hasAnyAlpha = true;
                    }
                }

                // If still no alpha channel (rare 24-bit bitmap from Shell), treat non-zero pixels as opaque
                if (!hasAnyAlpha)
                {
                    for (int i = 0; i < bgra.Length; i += 4)
                        bgra[i + 3] = (bgra[i] > 2 || bgra[i + 1] > 2 || bgra[i + 2] > 2) ? (byte)255 : (byte)0;
                }
            }
            finally
            {
                ReleaseDC(IntPtr.Zero, hdc);
            }

            byte[] rgba = new byte[w * h * 4];
            int visiblePixels = 0;
            for (int i = 0; i < bgra.Length; i += 4)
            {
                byte b = bgra[i], g = bgra[i + 1], r = bgra[i + 2], a = bgra[i + 3];
                if (a > 0) visiblePixels++;
                if (unpremultiply && a > 0 && a < 255)
                {
                    float inv = 255f / a;
                    r = (byte)Math.Min(255, (int)(r * inv));
                    g = (byte)Math.Min(255, (int)(g * inv));
                    b = (byte)Math.Min(255, (int)(b * inv));
                }
                rgba[i] = r;
                rgba[i + 1] = g;
                rgba[i + 2] = b;
                rgba[i + 3] = a;
            }
            if (visiblePixels == 0) return null;

            return ImageTexture.CreateFromImage(Image.CreateFromData(w, h, false, Image.Format.Rgba8, rgba));
        }

        private static ImageTexture BuildPlaceholderIconTexture(int seed)
        {
            // Soft rounded-square glass app glyph fallback (never an ugly harsh raw color block!)
            const int s = 48;
            var img = Image.CreateEmpty(s, s, false, Image.Format.Rgba8);
            Color baseCol = Color.FromHsv((seed * 0.17f) % 1.0f, 0.38f, 0.86f, 1f);
            Color hiCol = baseCol.Lightened(0.22f);
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    float dx = MathF.Max(0f, MathF.Abs(x - 23.5f) - 13f);
                    float dy = MathF.Max(0f, MathF.Abs(y - 23.5f) - 13f);
                    float dist = MathF.Sqrt(dx * dx + dy * dy);
                    if (dist > 8.5f) { img.SetPixel(x, y, new Color(0, 0, 0, 0)); continue; }
                    float aa = Math.Clamp(8.5f - dist, 0f, 1f);
                    Color c = baseCol.Lerp(hiCol, 1f - y / (float)s);
                    // Crisp inner white document/app emblem
                    if (x >= 16 && x <= 31 && y >= 15 && y <= 32)
                        c = c.Lerp(Colors.White, 0.78f);
                    c.A = aa;
                    img.SetPixel(x, y, c);
                }
            }
            return ImageTexture.CreateFromImage(img);
        }
    }
}
