using System;
using System.IO;

namespace WindBot
{
    public static class Logger
    {
        private static readonly object _syncRoot = new object();

        // Each server-mode bot is driven by its own worker thread, so its log context must not be shared.
        [ThreadStatic]
        private static Func<string> _contextProvider;

        private static string _logFilePath;
        [ThreadStatic]
        private static StreamWriter _matchWriter;
        [ThreadStatic]
        private static StreamWriter _duelWriter;
        [ThreadStatic]
        private static string _matchDirectory;
        [ThreadStatic]
        private static int _duelNumber;
        [ThreadStatic]
        private static long _matchCharacters;

        // Bound combined file output per client; preserve the live console.
        private const long MaxMatchCharacters = 8000000;

        private static StreamWriter OpenArenaLog(string path)
        {
            return new StreamWriter(new FileStream(path, FileMode.CreateNew, FileAccess.Write,
                FileShare.Read), new System.Text.UTF8Encoding(false)) { AutoFlush = true };
        }

        public static void BeginMatch(string directory, string description)
        {
            if (string.IsNullOrEmpty(directory))
                return;
            EndMatch();
            try
            {
                Directory.CreateDirectory(directory);
                _matchWriter = OpenArenaLog(Path.Combine(directory, "Match.log"));
                _matchDirectory = directory;
                _matchCharacters = 0;
                _duelNumber = 0;
                WriteLine("=== Arena match client: " + description + " ===");
            }
            catch (Exception error)
            {
                EndMatch();
                Console.Error.WriteLine("Unable to open Arena match log: " + error.Message);
            }
        }

        public static void BeginDuel()
        {
            if (_matchWriter == null)
                return;
            EndDuel();
            try
            {
                _duelNumber++;
                _duelWriter = OpenArenaLog(Path.Combine(_matchDirectory,
                    "Duel-" + _duelNumber.ToString("D4") + ".log"));
                WriteLine("=== Arena duel " + _duelNumber + " ===");
            }
            catch (Exception error)
            {
                EndMatch();
                Console.Error.WriteLine("Unable to open Arena duel log: " + error.Message);
            }
        }

        private static void CloseArenaLog(ref StreamWriter writer)
        {
            if (writer == null)
                return;
            try
            {
                writer.Dispose();
            }
            catch (Exception error)
            {
                Console.Error.WriteLine("Unable to close Arena log: " + error.Message);
            }
            finally
            {
                writer = null;
            }
        }

        public static void EndDuel()
        {
            CloseArenaLog(ref _duelWriter);
        }

        public static void EndMatch()
        {
            EndDuel();
            CloseArenaLog(ref _matchWriter);
            _matchDirectory = null;
        }

        private static void AppendArenaFiles(string text)
        {
            if (_matchWriter == null)
                return;
            try
            {
                long size = (text.Length + Environment.NewLine.Length) *
                    (_duelWriter == null ? 1L : 2L);
                if (_matchCharacters + size > MaxMatchCharacters)
                {
                    const string warning = "Arena log size limit reached; further file output stopped.";
                    _matchWriter.WriteLine(warning);
                    if (_duelWriter != null)
                        _duelWriter.WriteLine(warning);
                    EndMatch();
                    Console.Error.WriteLine(warning);
                    return;
                }
                _matchWriter.WriteLine(text);
                if (_duelWriter != null)
                    _duelWriter.WriteLine(text);
                _matchCharacters += size;
            }
            catch (Exception error)
            {
                EndMatch();
                Console.Error.WriteLine("Arena file logging disabled for this client: " + error.Message);
            }
        }

        public static void SetLogFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                return;

            lock (_syncRoot)
            {
                try
                {
                    string absolutePath = Path.GetFullPath(filePath);
                    string directory = Path.GetDirectoryName(absolutePath);
                    if (!string.IsNullOrEmpty(directory))
                        Directory.CreateDirectory(directory);
                    _logFilePath = absolutePath;
                    File.AppendAllText(_logFilePath, Environment.NewLine +
                        "=== WindBot session " +
                        DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " ===" +
                        Environment.NewLine);
                }
                catch (Exception error)
                {
                    _logFilePath = null;
                    Console.Error.WriteLine("Unable to open WindBot log file: " +
                        error.Message);
                }
            }
        }

        public static void SetContext(Func<string> contextProvider)
        {
            _contextProvider = contextProvider;
        }

        public static void ClearContext()
        {
            _contextProvider = null;
        }

        public static void WriteLine(string message)
        {
            lock (_syncRoot)
            {
                string line = "[" + DateTime.Now.ToString("yy-MM-dd HH:mm:ss") +
                    "] " + message;
                Console.WriteLine(line);
                AppendFile(line);
            }
        }

        public static void DebugWriteLine(string message, bool printStackTrace = false)
        {
#if !DEBUG
            if (_matchWriter == null)
                return;
#endif
            lock (_syncRoot)
            {
                string line = "[" + DateTime.Now.ToString("yy-MM-dd HH:mm:ss") +
                    "] " + message;
                Console.WriteLine(line);
                AppendFile(line);
                if (printStackTrace)
                {
                    string stackTrace = new System.Diagnostics.StackTrace(1, true).ToString();
                    Console.WriteLine(stackTrace);
                    AppendFile(stackTrace);
                }
            }
        }

        public static void WriteErrorLine(string message)
        {
            WriteErrorLine(message, null, new System.Diagnostics.StackTrace(1, true).ToString());
        }

        public static void WriteErrorLine(string message, Exception exception)
        {
            WriteErrorLine(message, exception, null);
        }

        private static void WriteErrorLine(string message, Exception exception, string callStack)
        {
            lock (_syncRoot)
            {
                string line = "[" + DateTime.Now.ToString("yy-MM-dd HH:mm:ss") +
                    "] " + message;
                Console.BackgroundColor = ConsoleColor.Red;
                Console.ForegroundColor = ConsoleColor.White;
                Console.Error.WriteLine(line);
                Console.ResetColor();
                AppendFile(line);

                string context = _contextProvider?.Invoke();
                if (!string.IsNullOrEmpty(context))
                {
                    Console.Error.WriteLine("Context: " + context);
                    AppendFile("Context: " + context);
                }
                if (exception != null)
                {
                    Console.Error.WriteLine(exception);
                    AppendFile(exception.ToString());
                }
                else if (!string.IsNullOrEmpty(callStack))
                {
                    Console.Error.WriteLine("Call stack:");
                    Console.Error.WriteLine(callStack);
                    AppendFile("Call stack:" + Environment.NewLine + callStack);
                }
            }
        }

        private static void AppendFile(string text)
        {
            AppendArenaFiles(text);
            if (string.IsNullOrEmpty(_logFilePath))
                return;
            try
            {
                File.AppendAllText(_logFilePath, text + Environment.NewLine);
            }
            catch (Exception error)
            {
                _logFilePath = null;
                Console.Error.WriteLine("WindBot file logging disabled: " + error.Message);
            }
        }
    }
}
