using System;
using System.IO;
using System.Text;
using Godot;

namespace FeitianDesktop
{
    /// <summary>
    /// 轻量级有界轮转文件日志器（写入 user://logs/app.log，最多保留 3 份 × 1 MB）。
    /// 用于记录启动显卡/系统环境、Win32 异常、恢复账本操作以及全局未捕获异常。
    /// </summary>
    public static class AppLogger
    {
        private static readonly object SyncRoot = new();
        private const long MaxBytesPerFile = 1024L * 1024L;
        private const int MaxBackups = 2;
        private static string _logDir;
        private static bool _hooksInstalled;

        public static string GetLogDir()
        {
            if (string.IsNullOrEmpty(_logDir))
                _logDir = ProjectSettings.GlobalizePath("user://logs");
            try { Directory.CreateDirectory(_logDir); } catch { }
            return _logDir;
        }

        public static void InstallGlobalExceptionHooks()
        {
            if (_hooksInstalled) return;
            _hooksInstalled = true;
            // Eagerly resolve user://logs on main thread so background unhandled exceptions never touch Godot APIs off-thread!
            lock (SyncRoot) { _ = GetLogDir(); }
            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                Error($"[UnhandledException] {e.ExceptionObject}");
            };
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                Error($"[UnobservedTaskException] {e.Exception}");
                e.SetObserved();
            };
        }

        public static void Info(string message) => WriteEntry("INFO", message, GetLogDir());
        public static void Warn(string message) => WriteEntry("WARN", message, GetLogDir());
        public static void Error(string message) => WriteEntry("ERROR", message, GetLogDir());

        /// <summary>
        /// Testable core rotating writer (works both inside Godot and in standalone xUnit tests).
        /// </summary>
        public static void WriteEntry(string level, string message, string targetDir, long maxBytes = MaxBytesPerFile)
        {
            if (string.IsNullOrWhiteSpace(targetDir)) return;
            lock (SyncRoot)
            {
                try
                {
                    Directory.CreateDirectory(targetDir);
                    string logPath = Path.Combine(targetDir, "app.log");
                    if (File.Exists(logPath) && new FileInfo(logPath).Length >= maxBytes)
                        RotateLogs(logPath);

                    string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}] [{level}] {message}{System.Environment.NewLine}";
                    File.AppendAllText(logPath, line, Encoding.UTF8);
                }
                catch { }
            }
        }

        private static void RotateLogs(string basePath)
        {
            try
            {
                string oldest = $"{basePath}.{MaxBackups}";
                if (File.Exists(oldest)) File.Delete(oldest);
                for (int i = MaxBackups - 1; i >= 1; i--)
                {
                    string src = $"{basePath}.{i}";
                    string dst = $"{basePath}.{i + 1}";
                    if (File.Exists(src)) File.Move(src, dst, overwrite: true);
                }
                if (File.Exists(basePath)) File.Move(basePath, $"{basePath}.1", overwrite: true);
            }
            catch { }
        }
    }
}
