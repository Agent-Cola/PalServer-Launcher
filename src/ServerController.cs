using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace PalServerLauncher
{
    public enum LogLevel
    {
        Output,
        Warning,
        Error,
        Launcher,
        Success
    }

    public enum ServerState
    {
        Stopped,
        Starting,
        Running,
        Stopping
    }

    public class ServerController : IDisposable
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(uint dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeConsole();

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GenerateConsoleCtrlEvent(uint dwCtrlEvent, uint dwProcessGroupId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetConsoleCtrlHandler(IntPtr handlerRoutine, bool add);

        private const uint CTRL_C_EVENT = 0;

        private static readonly Regex AnsiRegex = new Regex(@"\x1B\[[0-9;]*[A-Za-z]", RegexOptions.Compiled);

        private readonly object _sync = new object();
        private Process _process;
        private PalServerPaths _activePaths;
        private PalWorldIniSettings _activeIni;
        private ServerState _state = ServerState.Stopped;
        private DateTime _startedAtUtc;
        private volatile bool _receivedStdout;
        private volatile bool _stopRequested;
        private volatile bool _loggedSteamShutdownNote;
        private Thread _logTailThread;
        private volatile bool _stopLogTail;

        public event Action<string, LogLevel> LogReceived;
        public event Action<ServerState, int> StateChanged;
        public event Action<string> ForceKillPromptNeeded;

        public ServerState State
        {
            get
            {
                lock (_sync)
                {
                    return _state;
                }
            }
        }

        public bool IsRunning
        {
            get
            {
                ServerState s = State;
                return s == ServerState.Starting || s == ServerState.Running || s == ServerState.Stopping;
            }
        }

        public int ProcessId
        {
            get
            {
                lock (_sync)
                {
                    if (_process != null)
                    {
                        try
                        {
                            return _process.Id;
                        }
                        catch
                        {
                        }
                    }
                    return 0;
                }
            }
        }

        public TimeSpan Uptime
        {
            get
            {
                lock (_sync)
                {
                    if (_state == ServerState.Stopped)
                    {
                        return TimeSpan.Zero;
                    }
                    TimeSpan diff = DateTime.UtcNow - _startedAtUtc;
                    return diff < TimeSpan.Zero ? TimeSpan.Zero : diff;
                }
            }
        }

        public PalWorldIniSettings ActiveIni
        {
            get
            {
                lock (_sync)
                {
                    return _activeIni;
                }
            }
        }

        public bool Start(PalServerPaths paths, out string error)
        {
            error = null;
            if (paths == null || !paths.IsValid)
            {
                error = paths != null ? paths.ErrorMessage : "Invalid server path.";
                return false;
            }

            lock (_sync)
            {
                if (_state != ServerState.Stopped)
                {
                    error = "Server is already running.";
                    return false;
                }
                _activePaths = paths;
                _activeIni = PalWorldIniSettings.LoadFromFile(paths.IniPath);
                _stopRequested = false;
                _loggedSteamShutdownNote = false;
                _receivedStdout = false;
                _startedAtUtc = DateTime.UtcNow;
                _state = ServerState.Starting;
            }

            RaiseStateChanged(ServerState.Starting, 0);

            Log(string.Format("[Launcher] Executable : {0}", paths.ExecutablePath), LogLevel.Launcher);
            Log(string.Format("[Launcher] Working Dir: {0}", paths.WorkingDirectory), LogLevel.Launcher);
            Log(string.Format("[Launcher] Arguments  : {0}", paths.Arguments), LogLevel.Launcher);
            Log(string.Format("[Launcher] Config     : {0}", _activeIni.GetApiSummary()), LogLevel.Launcher);

            if (!_activeIni.CanUseRestApi && !_activeIni.CanUseRcon)
            {
                Log("[Launcher] Tip: Enable RESTAPIEnabled=True and set AdminPassword in PalWorldSettings.ini for guaranteed Save before Stop.", LogLevel.Warning);
            }

            long initialLogOffset = GetExistingLogSize(paths.LogFilePath);

            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = paths.ExecutablePath;
                psi.Arguments = paths.Arguments;
                psi.WorkingDirectory = paths.WorkingDirectory;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = Encoding.UTF8;
                psi.StandardErrorEncoding = Encoding.UTF8;

                Process proc = new Process();
                proc.StartInfo = psi;
                proc.EnableRaisingEvents = true;

                proc.OutputDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data != null)
                    {
                        _receivedStdout = true;
                        HandleServerLine(e.Data, false);
                    }
                };

                proc.ErrorDataReceived += delegate(object sender, DataReceivedEventArgs e)
                {
                    if (e.Data != null)
                    {
                        _receivedStdout = true;
                        HandleServerLine(e.Data, true);
                    }
                };

                proc.Exited += delegate(object sender, EventArgs e)
                {
                    OnProcessExited(proc);
                };

                if (!proc.Start())
                {
                    SetState(ServerState.Stopped, 0);
                    error = "Failed to start server process.";
                    return false;
                }

                lock (_sync)
                {
                    _process = proc;
                    _state = ServerState.Running;
                }

                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                int pid = proc.Id;
                Log(string.Format("[Launcher] Server process started (PID {0}). Console popup suppressed.", pid), LogLevel.Success);
                RaiseStateChanged(ServerState.Running, pid);

                // Start fallback Pal.log monitor in case a wrapper binary is used or stdout produces no lines
                StartLogTailMonitor(paths.LogFilePath, initialLogOffset, !paths.IsDirectShippingBinary);
                return true;
            }
            catch (Exception ex)
            {
                lock (_sync)
                {
                    _process = null;
                    _state = ServerState.Stopped;
                }
                Log("[Launcher] Failed to start server: " + ex.Message, LogLevel.Error);
                RaiseStateChanged(ServerState.Stopped, 0);
                error = ex.Message;
                return false;
            }
        }

        public void SaveAndStop()
        {
            Process proc;
            PalServerPaths paths;
            PalWorldIniSettings ini;

            lock (_sync)
            {
                if (_state != ServerState.Running && _state != ServerState.Starting)
                {
                    return;
                }
                _state = ServerState.Stopping;
                _stopRequested = true;
                proc = _process;
                paths = _activePaths;
                ini = paths != null ? PalWorldIniSettings.LoadFromFile(paths.IniPath) : _activeIni;
                _activeIni = ini;
            }

            int pid = 0;
            try
            {
                if (proc != null) pid = proc.Id;
            }
            catch
            {
            }

            RaiseStateChanged(ServerState.Stopping, pid);
            Log("[Launcher] Save & Stop initiated...", LogLevel.Launcher);

            ThreadPool.QueueUserWorkItem(delegate
            {
                RunGracefulStop(proc, paths, ini);
            });
        }

        public void ForceKill()
        {
            Process proc;
            lock (_sync)
            {
                proc = _process;
            }

            if (proc == null)
            {
                return;
            }

            try
            {
                if (!proc.HasExited)
                {
                    Log("[Launcher] Force terminating server process...", LogLevel.Warning);
                    KillProcessTree(proc.Id);
                    try
                    {
                        if (!proc.HasExited)
                        {
                            proc.Kill();
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch (Exception ex)
            {
                Log("[Launcher] Error force stopping process: " + ex.Message, LogLevel.Error);
            }
        }

        private void RunGracefulStop(Process proc, PalServerPaths paths, PalWorldIniSettings ini)
        {
            if (proc == null)
            {
                return;
            }

            try
            {
                if (proc.HasExited)
                {
                    return;
                }
            }
            catch
            {
                return;
            }

            bool shutdownSent = false;

            // Tier 1: Official REST API
            if (ini != null && ini.CanUseRestApi)
            {
                Log(string.Format("[Launcher] Sending REST API save (http://127.0.0.1:{0}/v1/api/save)...", ini.RestApiPort), LogLevel.Launcher);
                string err;
                if (SendRestPost(ini.RestApiPort, ini.AdminPassword, "/v1/api/save", null, out err))
                {
                    Log("[Launcher] World saved via REST API.", LogLevel.Success);
                    Thread.Sleep(3000);
                }
                else
                {
                    Log("[Launcher] REST API save failed: " + err, LogLevel.Warning);
                }

                string body = "{\"waittime\":3,\"message\":\"Server stopping...\"}";
                Log("[Launcher] Sending REST API shutdown...", LogLevel.Launcher);
                if (SendRestPost(ini.RestApiPort, ini.AdminPassword, "/v1/api/shutdown", body, out err))
                {
                    Log("[Launcher] Graceful shutdown requested via REST API. Waiting for exit...", LogLevel.Success);
                    shutdownSent = true;
                }
                else
                {
                    Log("[Launcher] REST API shutdown failed: " + err, LogLevel.Warning);
                }
            }

            // Tier 2: Legacy RCON fallback
            if (!shutdownSent && ini != null && ini.CanUseRcon)
            {
                Log(string.Format("[Launcher] Attempting RCON Save & Shutdown on 127.0.0.1:{0}...", ini.RconPort), LogLevel.Launcher);
                string rconResp;
                string rconErr;
                if (SendRconCommand(ini.RconPort, ini.AdminPassword, "Save", out rconResp, out rconErr))
                {
                    Log("[Launcher] World saved via RCON: " + rconResp, LogLevel.Success);
                    Thread.Sleep(3000);
                    if (SendRconCommand(ini.RconPort, ini.AdminPassword, "Shutdown 3 Server_stopping", out rconResp, out rconErr))
                    {
                        Log("[Launcher] Graceful shutdown requested via RCON. Waiting for exit...", LogLevel.Success);
                        shutdownSent = true;
                    }
                    else
                    {
                        Log("[Launcher] RCON shutdown failed: " + rconErr, LogLevel.Warning);
                    }
                }
                else
                {
                    Log("[Launcher] RCON save failed: " + rconErr, LogLevel.Warning);
                }
            }

            // Tier 3: Windows Ctrl+C console signal fallback
            if (!shutdownSent)
            {
                Log("[Launcher] Note: No REST API/RCON available to send an explicit Save before stopping.", LogLevel.Warning);
                Log("[Launcher] Enable RESTAPIEnabled=True and set AdminPassword in PalWorldSettings.ini for clean Save & Stop.", LogLevel.Warning);
                Log("[Launcher] Sending Ctrl+C signal to server console...", LogLevel.Launcher);
                bool ctrlSent = SendCtrlCToProcess((uint)proc.Id);
                if (ctrlSent)
                {
                    Log("[Launcher] Ctrl+C sent. Waiting for server to exit cleanly...", LogLevel.Launcher);
                }
                else
                {
                    Log("[Launcher] Could not attach to server console for Ctrl+C.", LogLevel.Warning);
                }
            }

            // Wait up to 45 seconds for clean exit
            bool exited = false;
            try
            {
                exited = proc.WaitForExit(45000);
            }
            catch
            {
                exited = true;
            }

            if (!exited)
            {
                Log("[Launcher] Server did not exit within 45 seconds.", LogLevel.Warning);
                Action<string> promptHandler = ForceKillPromptNeeded;
                if (promptHandler != null)
                {
                    promptHandler("The server has not finished shutting down after 45 seconds.\n\nDo you want to force close it? (Force closing may lose unsaved progress.)");
                }
            }
        }

        private void OnProcessExited(Process proc)
        {
            _stopLogTail = true;
            int exitCode = -1;
            try
            {
                exitCode = proc.ExitCode;
            }
            catch
            {
            }

            TimeSpan uptime;
            bool wasRequested;
            lock (_sync)
            {
                if (_process != proc)
                {
                    return;
                }
                uptime = DateTime.UtcNow - _startedAtUtc;
                wasRequested = _stopRequested;
                _process = null;
                _state = ServerState.Stopped;
            }

            try
            {
                proc.Dispose();
            }
            catch
            {
            }

            if (uptime < TimeSpan.Zero)
            {
                uptime = TimeSpan.Zero;
            }

            string uptimeStr = string.Format("{0:00}:{1:00}:{2:00}", (int)uptime.TotalHours, uptime.Minutes, uptime.Seconds);
            LogLevel level = (exitCode == 0 || wasRequested) ? LogLevel.Success : LogLevel.Warning;
            Log(string.Format("[Launcher] Server stopped (exit code {0}, uptime {1}).", exitCode, uptimeStr), level);
            RaiseStateChanged(ServerState.Stopped, 0);
        }

        private void StartLogTailMonitor(string logPath, long initialOffset, bool immediate)
        {
            _stopLogTail = false;
            if (string.IsNullOrEmpty(logPath))
            {
                return;
            }

            _logTailThread = new Thread(delegate()
            {
                try
                {
                    // If launching shipping binary directly, wait briefly to see if stdout works
                    int waitMs = immediate ? 1000 : 4000;
                    int elapsed = 0;
                    while (!_stopLogTail && elapsed < waitMs)
                    {
                        Thread.Sleep(250);
                        elapsed += 250;
                        if (!immediate && _receivedStdout)
                        {
                            return;
                        }
                    }

                    if (_stopLogTail || (!immediate && _receivedStdout))
                    {
                        return;
                    }

                    if (!File.Exists(logPath))
                    {
                        // Wait up to 15s for Pal.log to appear
                        int fileWait = 0;
                        while (!_stopLogTail && !File.Exists(logPath) && fileWait < 15000)
                        {
                            if (!immediate && _receivedStdout)
                            {
                                return;
                            }
                            Thread.Sleep(500);
                            fileWait += 500;
                        }
                    }

                    if (_stopLogTail || !File.Exists(logPath) || (!immediate && _receivedStdout))
                    {
                        return;
                    }

                    Log("[Launcher] Streaming server output from Pal.log...", LogLevel.Launcher);

                    long position = 0;
                    FileInfo fi = new FileInfo(logPath);
                    if (fi.Length > initialOffset && initialOffset >= 0)
                    {
                        position = initialOffset;
                    }

                    while (!_stopLogTail)
                    {
                        if (!immediate && _receivedStdout)
                        {
                            return;
                        }

                        if (File.Exists(logPath))
                        {
                            using (FileStream fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                            {
                                if (fs.Length < position)
                                {
                                    // Log file was rotated/truncated
                                    position = 0;
                                }
                                if (fs.Length > position)
                                {
                                    fs.Seek(position, SeekOrigin.Begin);
                                    using (StreamReader sr = new StreamReader(fs, Encoding.UTF8, true))
                                    {
                                        string line;
                                        while ((line = sr.ReadLine()) != null)
                                        {
                                            HandleServerLine(line, false);
                                        }
                                        position = fs.Position;
                                    }
                                }
                            }
                        }

                        Thread.Sleep(350);
                    }
                }
                catch
                {
                    // Non-fatal background log monitor failure
                }
            });
            _logTailThread.IsBackground = true;
            _logTailThread.Start();
        }

        private static long GetExistingLogSize(string logPath)
        {
            try
            {
                if (!string.IsNullOrEmpty(logPath) && File.Exists(logPath))
                {
                    return new FileInfo(logPath).Length;
                }
            }
            catch
            {
            }
            return 0;
        }

        private void HandleServerLine(string rawLine, bool isStderr)
        {
            string line = AnsiRegex.Replace(rawLine, string.Empty);
            string decoded = DecodePackedUtf16Runs(line);

            string[] parts;
            if (!object.ReferenceEquals(decoded, line))
            {
                string normalized = decoded.Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n');
                parts = normalized.Split('\n');
            }
            else
            {
                parts = new string[] { line };
            }

            foreach (string part in parts)
            {
                // Steamworks (tier0_s64.dll) frequently emits duplicate "Illegal termination of worker thread"
                // assertions during Windows process teardown even after a clean save & shutdown.
                if (_stopRequested && IsSteamworksShutdownAssertion(part))
                {
                    if (!_loggedSteamShutdownNote)
                    {
                        _loggedSteamShutdownNote = true;
                        Log("[Launcher] Note: Harmless Steamworks worker-thread assertion during shutdown suppressed.", LogLevel.Launcher);
                    }
                    continue;
                }

                LogLevel level = isStderr ? LogLevel.Error : ClassifyLine(part);
                Log(part, level);
            }
        }

        // Palworld dedicated server occasionally writes an ASCII string (e.g., "Game version ...")
        // as UTF-16LE code units into the UTF-8 console stream, producing garbled CJK characters
        // and swallowing the trailing newline. Detect and decode those runs without touching real CJK text.
        internal static string DecodePackedUtf16Runs(string input)
        {
            if (string.IsNullOrEmpty(input) || input.Length < 6)
            {
                return input;
            }

            StringBuilder sb = null;
            int i = 0;
            int len = input.Length;

            while (i < len)
            {
                if (IsAsciiPackedUtf16Char(input[i]))
                {
                    int start = i;
                    while (i < len && IsAsciiPackedUtf16Char(input[i]))
                    {
                        i++;
                    }

                    int runLen = i - start;
                    if (runLen >= 6 && LooksLikeDecodedAsciiRun(input, start, runLen))
                    {
                        if (sb == null)
                        {
                            sb = new StringBuilder(len + runLen);
                            if (start > 0)
                            {
                                sb.Append(input, 0, start);
                            }
                        }

                        for (int k = start; k < i; k++)
                        {
                            int code = (int)input[k];
                            sb.Append((char)(code & 0xFF));
                            sb.Append((char)((code >> 8) & 0xFF));
                        }
                    }
                    else if (sb != null)
                    {
                        sb.Append(input, start, runLen);
                    }
                }
                else
                {
                    if (sb != null)
                    {
                        sb.Append(input[i]);
                    }
                    i++;
                }
            }

            return sb != null ? sb.ToString() : input;
        }

        private static bool IsAsciiPackedUtf16Char(char ch)
        {
            int code = (int)ch;
            if (code < 0x0100)
            {
                return false;
            }
            int low = code & 0xFF;
            int high = (code >> 8) & 0xFF;
            return IsPrintableOrWhitespaceAscii(low) && IsPrintableOrWhitespaceAscii(high);
        }

        private static bool IsPrintableOrWhitespaceAscii(int b)
        {
            return (b >= 0x20 && b <= 0x7E) || b == 0x0A || b == 0x0D || b == 0x09;
        }

        private static bool LooksLikeDecodedAsciiRun(string text, int start, int runLen)
        {
            int totalBytes = runLen * 2;
            int alphaNumSpace = 0;

            for (int k = start; k < start + runLen; k++)
            {
                int code = (int)text[k];
                int low = code & 0xFF;
                int high = (code >> 8) & 0xFF;

                if (IsAlphaNumOrSpace(low)) alphaNumSpace++;
                if (IsAlphaNumOrSpace(high)) alphaNumSpace++;
            }

            return alphaNumSpace * 4 >= totalBytes * 3; // >= 75% alphanumeric or space
        }

        private static bool IsAlphaNumOrSpace(int b)
        {
            return b == 0x20 ||
                   (b >= '0' && b <= '9') ||
                   (b >= 'A' && b <= 'Z') ||
                   (b >= 'a' && b <= 'z');
        }

        private static bool IsSteamworksShutdownAssertion(string line)
        {
            if (string.IsNullOrEmpty(line))
            {
                return false;
            }
            return line.IndexOf("threadtools.cpp", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   line.IndexOf("Illegal termination of worker thread", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static LogLevel ClassifyLine(string line)
        {
            if (line.IndexOf("Error:", StringComparison.OrdinalIgnoreCase) >= 0 ||
                line.IndexOf("Fatal", StringComparison.OrdinalIgnoreCase) >= 0 ||
                line.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return LogLevel.Error;
            }
            if (line.IndexOf("Warning:", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return LogLevel.Warning;
            }
            return LogLevel.Output;
        }

        private static bool SendRestPost(int port, string adminPassword, string path, string jsonBody, out string error)
        {
            error = null;
            try
            {
                string url = string.Format("http://127.0.0.1:{0}{1}", port, path);
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "POST";
                req.Timeout = 10000;
                req.ReadWriteTimeout = 10000;

                string authRaw = "admin:" + adminPassword;
                string authB64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(authRaw));
                req.Headers["Authorization"] = "Basic " + authB64;

                if (!string.IsNullOrEmpty(jsonBody))
                {
                    byte[] payload = Encoding.UTF8.GetBytes(jsonBody);
                    req.ContentType = "application/json";
                    req.ContentLength = payload.Length;
                    using (Stream stream = req.GetRequestStream())
                    {
                        stream.Write(payload, 0, payload.Length);
                    }
                }
                else
                {
                    req.ContentLength = 0;
                }

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    int status = (int)resp.StatusCode;
                    return status >= 200 && status < 300;
                }
            }
            catch (WebException wex)
            {
                error = wex.Message;
                return false;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool SendRconCommand(int port, string password, string command, out string response, out string error)
        {
            response = string.Empty;
            error = null;
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect("127.0.0.1", port, null, null);
                    if (!ar.AsyncWaitHandle.WaitOne(5000))
                    {
                        error = "Connection timed out.";
                        return false;
                    }
                    client.EndConnect(ar);
                    client.ReceiveTimeout = 8000;
                    client.SendTimeout = 8000;

                    using (NetworkStream stream = client.GetStream())
                    {
                        // Type 3 = SERVERDATA_AUTH
                        WriteRconPacket(stream, 1, 3, password);
                        int authRespId;
                        int authRespType;
                        string authRespBody;
                        if (!ReadRconPacket(stream, out authRespId, out authRespType, out authRespBody))
                        {
                            error = "Invalid authentication response.";
                            return false;
                        }
                        if (authRespId == -1)
                        {
                            error = "Authentication rejected (check AdminPassword).";
                            return false;
                        }

                        // Type 2 = SERVERDATA_EXECCOMMAND
                        WriteRconPacket(stream, 2, 2, command);
                        int cmdRespId;
                        int cmdRespType;
                        if (ReadRconPacket(stream, out cmdRespId, out cmdRespType, out response))
                        {
                            return true;
                        }
                        error = "No response received for command.";
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static void WriteRconPacket(NetworkStream stream, int id, int type, string body)
        {
            byte[] bodyBytes = Encoding.UTF8.GetBytes(body ?? string.Empty);
            int packetSize = 4 + 4 + bodyBytes.Length + 2;
            byte[] buffer = new byte[4 + packetSize];

            BitConverter.GetBytes(packetSize).CopyTo(buffer, 0);
            BitConverter.GetBytes(id).CopyTo(buffer, 4);
            BitConverter.GetBytes(type).CopyTo(buffer, 8);
            bodyBytes.CopyTo(buffer, 12);
            // Trailing two null bytes are already zero-initialized

            stream.Write(buffer, 0, buffer.Length);
            stream.Flush();
        }

        private static bool ReadRconPacket(NetworkStream stream, out int id, out int type, out string body)
        {
            id = -1;
            type = -1;
            body = string.Empty;

            byte[] lenBuf = ReadExact(stream, 4);
            if (lenBuf == null)
            {
                return false;
            }

            int packetSize = BitConverter.ToInt32(lenBuf, 0);
            if (packetSize < 10 || packetSize > 65536)
            {
                return false;
            }

            byte[] payload = ReadExact(stream, packetSize);
            if (payload == null)
            {
                return false;
            }

            id = BitConverter.ToInt32(payload, 0);
            type = BitConverter.ToInt32(payload, 4);
            int bodyLen = packetSize - 10;
            if (bodyLen > 0)
            {
                body = Encoding.UTF8.GetString(payload, 8, bodyLen).TrimEnd('\0');
            }
            return true;
        }

        private static byte[] ReadExact(NetworkStream stream, int count)
        {
            byte[] buffer = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buffer, offset, count - offset);
                if (read <= 0)
                {
                    return null;
                }
                offset += read;
            }
            return buffer;
        }

        private static bool SendCtrlCToProcess(uint pid)
        {
            bool attached = false;
            try
            {
                FreeConsole();
                attached = AttachConsole(pid);
                if (!attached)
                {
                    return false;
                }

                SetConsoleCtrlHandler(IntPtr.Zero, true);
                bool ok = GenerateConsoleCtrlEvent(CTRL_C_EVENT, 0);
                Thread.Sleep(200);
                return ok;
            }
            catch
            {
                return false;
            }
            finally
            {
                if (attached)
                {
                    try { FreeConsole(); } catch { }
                    try { SetConsoleCtrlHandler(IntPtr.Zero, false); } catch { }
                }
            }
        }

        private static void KillProcessTree(int pid)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "taskkill";
                psi.Arguments = string.Format("/T /F /PID {0}", pid);
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (Process tk = Process.Start(psi))
                {
                    if (tk != null)
                    {
                        tk.WaitForExit(5000);
                    }
                }
            }
            catch
            {
            }
        }

        private void SetState(ServerState state, int pid)
        {
            lock (_sync)
            {
                _state = state;
            }
            RaiseStateChanged(state, pid);
        }

        private void RaiseStateChanged(ServerState state, int pid)
        {
            Action<ServerState, int> handler = StateChanged;
            if (handler != null)
            {
                handler(state, pid);
            }
        }

        public void Log(string message, LogLevel level)
        {
            Action<string, LogLevel> handler = LogReceived;
            if (handler != null)
            {
                handler(message, level);
            }
        }

        public void Dispose()
        {
            _stopLogTail = true;
            lock (_sync)
            {
                if (_process != null)
                {
                    try
                    {
                        _process.Dispose();
                    }
                    catch
                    {
                    }
                    _process = null;
                }
            }
        }
    }
}
