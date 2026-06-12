using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;

namespace VisualNovel.EditorTools.Mcp
{
    /// <summary>
    /// A tiny TCP bridge that lets an external MCP server drive the Unity Editor.
    /// One newline-delimited JSON request per connection:
    ///   {"id":"..","command":"create_gameobject","params":{...}}
    /// Reply:
    ///   {"id":"..","ok":true,"result":{...}}  |  {"id":"..","ok":false,"error":".."}
    ///
    /// Networking runs on a background thread; every command is marshaled to the main
    /// thread (EditorApplication.update) because Unity APIs are main-thread only.
    /// </summary>
    [InitializeOnLoad]
    public static class UnityMcpBridge
    {
        public const int DefaultPort = 5757;
        const string EnabledKey = "VN_MCP_Enabled";
        const string PortKey = "VN_MCP_Port";

        static TcpListener _listener;
        static Thread _thread;
        static volatile bool _running;

        static readonly ConcurrentQueue<Pending> _queue = new();

        // Ring buffer of recent console logs (filled from any thread).
        static readonly object _logLock = new();
        static readonly List<LogLine> _logs = new();
        const int MaxLogs = 200;

        public static bool IsRunning => _running;
        public static int Port
        {
            get => EditorPrefs.GetInt(PortKey, DefaultPort);
            set => EditorPrefs.SetInt(PortKey, value);
        }
        public static bool AutoStart
        {
            get => EditorPrefs.GetBool(EnabledKey, true);
            set => EditorPrefs.SetBool(EnabledKey, value);
        }

        static UnityMcpBridge()
        {
            // Defer until the editor is idle so domain reload finishes first.
            EditorApplication.delayCall += () => { if (AutoStart) Start(); };
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
        }

        // ----------------------------------------------------------------- lifecycle

        public static void Start()
        {
            if (_running) return;
            try
            {
                _listener = new TcpListener(IPAddress.Loopback, Port);
                _listener.Start();
                _running = true;

                EditorApplication.update += Pump;
                Application.logMessageReceivedThreaded += OnLog;

                _thread = new Thread(AcceptLoop) { IsBackground = true, Name = "UnityMcpBridge" };
                _thread.Start();
                Debug.Log($"[MCP] Unity bridge listening on 127.0.0.1:{Port}");
            }
            catch (Exception e)
            {
                _running = false;
                Debug.LogError($"[MCP] Failed to start bridge on port {Port}: {e.Message}");
            }
        }

        public static void Stop()
        {
            if (!_running && _listener == null) return;
            _running = false;
            try { _listener?.Stop(); } catch { /* ignore */ }
            _listener = null;
            EditorApplication.update -= Pump;
            Application.logMessageReceivedThreaded -= OnLog;
        }

        [MenuItem("Tools/Visual Novel/MCP/Start or Restart Bridge")]
        public static void RestartMenu() { Stop(); AutoStart = true; Start(); }

        [MenuItem("Tools/Visual Novel/MCP/Stop Bridge")]
        public static void StopMenu() { AutoStart = false; Stop(); Debug.Log("[MCP] Bridge stopped."); }

        [MenuItem("Tools/Visual Novel/MCP/Status")]
        public static void StatusMenu() =>
            Debug.Log($"[MCP] running={_running} port={Port} autostart={AutoStart}");

        // ----------------------------------------------------------------- networking

        static void AcceptLoop()
        {
            while (_running)
            {
                TcpClient client = null;
                try
                {
                    client = _listener.AcceptTcpClient();
                    HandleClient(client);
                }
                catch (SocketException) { break; }            // listener stopped
                catch (ObjectDisposedException) { break; }
                catch (Exception e) { Debug.LogWarning("[MCP] accept error: " + e.Message); }
                finally { try { client?.Close(); } catch { } }
            }
        }

        static void HandleClient(TcpClient client)
        {
            client.ReceiveTimeout = 60000;
            using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.UTF8);
            using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { AutoFlush = true };

            string line = reader.ReadLine();
            if (string.IsNullOrEmpty(line)) return;

            var pending = new Pending { Request = line };
            _queue.Enqueue(pending);

            if (!pending.Done.Wait(45000))
                pending.Response = "{\"ok\":false,\"error\":\"timeout on main thread\"}";

            writer.WriteLine(pending.Response);
        }

        // Runs on the main thread: execute queued commands against the Unity API.
        static void Pump()
        {
            while (_queue.TryDequeue(out var pending))
            {
                pending.Response = Process(pending.Request);
                pending.Done.Set();
            }
        }

        static string Process(string requestJson)
        {
            string id = null;
            try
            {
                var req = JObject.Parse(requestJson);
                id = (string)req["id"];
                string command = (string)req["command"];
                var prms = req["params"] as JObject ?? new JObject();

                JToken result = UnityMcpCommands.Execute(command, prms, GetLogs);
                return new JObject { ["id"] = id, ["ok"] = true, ["result"] = result }.ToString(Newtonsoft.Json.Formatting.None);
            }
            catch (Exception e)
            {
                return new JObject { ["id"] = id, ["ok"] = false, ["error"] = e.Message + "\n" + e.StackTrace }
                    .ToString(Newtonsoft.Json.Formatting.None);
            }
        }

        // ----------------------------------------------------------------- console capture

        static void OnLog(string message, string stackTrace, LogType type)
        {
            lock (_logLock)
            {
                _logs.Add(new LogLine { type = type.ToString(), message = message });
                if (_logs.Count > MaxLogs) _logs.RemoveRange(0, _logs.Count - MaxLogs);
            }
        }

        public static JArray GetLogs(int count, string typeFilter)
        {
            var arr = new JArray();
            lock (_logLock)
            {
                int start = Mathf.Max(0, _logs.Count - count);
                for (int i = start; i < _logs.Count; i++)
                {
                    var l = _logs[i];
                    if (!string.IsNullOrEmpty(typeFilter) && l.type != typeFilter) continue;
                    arr.Add(new JObject { ["type"] = l.type, ["message"] = l.message });
                }
            }
            return arr;
        }

        struct LogLine { public string type; public string message; }

        class Pending
        {
            public string Request;
            public string Response;
            public readonly ManualResetEventSlim Done = new(false);
        }
    }
}
