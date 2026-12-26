using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Redes.Core
{
    /// <summary>
    /// Central logger. Every message goes to the Unity console and, when enabled, to a
    /// per-instance log file so two running builds can be audited side by side.
    ///
    /// Command line switches (all optional):
    ///   -redeslog &lt;path&gt;   write the log file to this path
    ///   -peer &lt;name&gt;       tag every line with this peer name (A, B, ...)
    /// Without -redeslog the file is written to Application.persistentDataPath/Logs.
    /// </summary>
    public static class RedesLog
    {
        public const string BOOT   = "[REDES][BOOT]";
        public const string NET    = "[REDES][NET]";
        public const string LOBBY  = "[REDES][LOBBY]";
        public const string MATCH  = "[REDES][MATCH]";
        public const string PLAYER = "[REDES][PLAYER]";
        public const string COMBAT = "[REDES][COMBAT]";
        public const string AMMO   = "[REDES][AMMO]";
        public const string VFX    = "[REDES][VFX]";
        public const string SYNC   = "[REDES][SYNC]";
        public const string TEST   = "[REDES][TEST]";

        private static readonly object FileGate = new object();
        private static StreamWriter _file;
        private static string _peer = "-";
#if UNITY_WEBGL && !UNITY_EDITOR
        private static bool Verbose;   // ?verbose=1 manda todo el registro a la consola del navegador
#endif

        public static string Peer => _peer;
        public static string FilePath { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Configure()
        {
            _peer = ReadArgument("-peer") ?? "-";
#if UNITY_WEBGL && !UNITY_EDITOR
            // En el navegador no hay archivo de log, y los trazos de pila cuestan milisegundos por linea.
            Application.SetStackTraceLogType(LogType.Log, StackTraceLogType.None);
            Application.SetStackTraceLogType(LogType.Warning, StackTraceLogType.None);
            Verbose = HasArgument("-verbose");
            if (!HasArgument("-autoplay") && !Verbose) Debug.unityLogger.filterLogType = LogType.Warning;
            return;
#else
            string path = ReadArgument("-redeslog") ?? DefaultPath();
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                _file = new StreamWriter(path, false, new UTF8Encoding(false)) { AutoFlush = true };
                FilePath = path;
                Application.logMessageReceivedThreaded -= MirrorUnityLog;
                Application.logMessageReceivedThreaded += MirrorUnityLog;
                Application.quitting -= Close;
                Application.quitting += Close;
                Write("INFO", BOOT, $"log started peer={_peer} file={path} unity={Application.unityVersion} platform={Application.platform}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"{BOOT} could not open log file '{path}': {ex.Message}");
            }
#endif
        }

        public static void Info(string flag, string message)
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            // Cada linea cruza a la consola del navegador (milisegundos en la tablet): solo lo que lee la prueba.
            if (!Verbose && flag != TEST && flag != SYNC) return;
#endif
            Debug.Log($"{flag} {message}");
        }

        public static void Warn(string flag, string message)
        {
            Debug.LogWarning($"{flag} {message}");
        }

        public static void Error(string flag, string message)
        {
            Debug.LogError($"{flag} {message}");
        }

        public static void Trace(string flag, string className, string methodName, string playerContext, string content, string type = "Info")
        {
            string context = string.IsNullOrEmpty(playerContext) ? "System" : $"Player:{playerContext}";
            string line = $"[{className}::{methodName}] ({context}) -> {content}";
            if (type == "Warn") Warn(flag, line);
            else if (type == "Error") Error(flag, line);
            else Info(flag, line);
        }

        private static void MirrorUnityLog(string condition, string stackTrace, LogType type)
        {
            string level = type == LogType.Log ? "INFO" : type == LogType.Warning ? "WARN" : "ERROR";
            Write(level, null, type == LogType.Error || type == LogType.Exception ? condition + "\n" + stackTrace : condition);
        }

        private static void Write(string level, string flag, string message)
        {
            if (_file == null) return;
            string line = $"{DateTime.Now:HH:mm:ss.fff} [{_peer}] [{level}] {(flag == null ? string.Empty : flag + " ")}{message}";
            lock (FileGate)
            {
                try { _file.WriteLine(line); }
                catch (ObjectDisposedException) { }
            }
        }

        private static void Close()
        {
            lock (FileGate)
            {
                _file?.Dispose();
                _file = null;
            }
        }

        private static string DefaultPath()
        {
            return Path.Combine(Application.persistentDataPath, "Logs", $"redes_{System.Diagnostics.Process.GetCurrentProcess().Id}.log");
        }

        /// <summary>Command line, or the page query string in WebGL (?autoplay=host equals -autoplay host).</summary>
        private static string[] Arguments()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            var list = new System.Collections.Generic.List<string>();
            string url = Application.absoluteURL ?? string.Empty;
            int q = url.IndexOf('?');
            if (q >= 0)
                foreach (string pair in url.Substring(q + 1).Split('&'))
                {
                    int eq = pair.IndexOf('=');
                    list.Add("-" + (eq < 0 ? pair : pair.Substring(0, eq)));
                    if (eq >= 0) list.Add(Uri.UnescapeDataString(pair.Substring(eq + 1)));
                }
            return list.ToArray();
#else
            return Environment.GetCommandLineArgs();
#endif
        }

        public static string ReadArgument(string name)
        {
            string[] args = Arguments();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase)) return args[i + 1];
            }
            return null;
        }

        public static bool HasArgument(string name)
        {
            foreach (string arg in Arguments())
            {
                if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}
