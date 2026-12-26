using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PalServerLauncher
{
    public class LauncherSettings
    {
        private static string ConfigPath
        {
            get
            {
                string baseDir = AppDomain.CurrentDomain.BaseDirectory;
                return Path.Combine(baseDir, "PalServerLauncher.cfg");
            }
        }

        public string ServerDirectory { get; set; }

        public LauncherSettings()
        {
            ServerDirectory = string.Empty;
        }

        public static LauncherSettings Load()
        {
            LauncherSettings settings = new LauncherSettings();
            try
            {
                if (File.Exists(ConfigPath))
                {
                    string[] lines = File.ReadAllLines(ConfigPath, Encoding.UTF8);
                    foreach (string rawLine in lines)
                    {
                        string line = rawLine.Trim();
                        if (line.Length == 0 || line.StartsWith("#"))
                        {
                            continue;
                        }
                        int eq = line.IndexOf('=');
                        if (eq > 0)
                        {
                            string key = line.Substring(0, eq).Trim();
                            string val = line.Substring(eq + 1).Trim();
                            if (string.Equals(key, "ServerDirectory", StringComparison.OrdinalIgnoreCase))
                            {
                                settings.ServerDirectory = val;
                            }
                        }
                    }
                }
            }
            catch
            {
                // Ignore corrupt or unreadable config
            }
            return settings;
        }

        public void Save()
        {
            try
            {
                string content = "ServerDirectory=" + (ServerDirectory ?? string.Empty) + Environment.NewLine;
                File.WriteAllText(ConfigPath, content, Encoding.UTF8);
            }
            catch
            {
                // Non-fatal if directory is read-only
            }
        }
    }

    public class PalServerPaths
    {
        public string RootDirectory { get; private set; }
        public string ExecutablePath { get; private set; }
        public string WorkingDirectory { get; private set; }
        public string Arguments { get; private set; }
        public string IniPath { get; private set; }
        public string LogFilePath { get; private set; }
        public bool IsDirectShippingBinary { get; private set; }
        public bool IsValid { get; private set; }
        public string ErrorMessage { get; private set; }

        private const string ShippingCmdExe = "PalServer-Win64-Shipping-Cmd.exe";
        private const string ShippingExe = "PalServer-Win64-Shipping.exe";
        private const string WrapperExe = "PalServer.exe";
        private const string DirectArgs = "Pal -useperfthreads -NoAsyncLoadingThread -UseMultithreadForDS -stdout -FullStdOutLogOutput";
        private const string WrapperArgs = "-useperfthreads -NoAsyncLoadingThread -UseMultithreadForDS -stdout -FullStdOutLogOutput";

        public static PalServerPaths Resolve(string inputPath)
        {
            PalServerPaths result = new PalServerPaths();
            if (string.IsNullOrWhiteSpace(inputPath))
            {
                result.ErrorMessage = "Please select your Palworld Dedicated Server folder.";
                return result;
            }

            string path = inputPath.Trim().Trim('"');

            // If user provided a direct path to an executable file, use its folder
            if (File.Exists(path) && path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                string fileName = Path.GetFileName(path);
                string dir = Path.GetDirectoryName(path);
                if (string.Equals(fileName, ShippingCmdExe, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(fileName, ShippingExe, StringComparison.OrdinalIgnoreCase))
                {
                    string rootGuess = TryGetRootFromWin64(dir);
                    result.RootDirectory = rootGuess;
                    result.ExecutablePath = path;
                    result.WorkingDirectory = rootGuess;
                    result.Arguments = DirectArgs;
                    result.IsDirectShippingBinary = true;
                    result.IniPath = Path.Combine(rootGuess, @"Pal\Saved\Config\WindowsServer\PalWorldSettings.ini");
                    result.LogFilePath = Path.Combine(rootGuess, @"Pal\Saved\Logs\Pal.log");
                    result.IsValid = true;
                    return result;
                }
                path = dir;
            }

            if (!Directory.Exists(path))
            {
                result.ErrorMessage = "Folder does not exist: " + path;
                return result;
            }

            // Case 1: Standard PalServer root folder containing Pal\Binaries\Win64\PalServer-Win64-Shipping-Cmd.exe
            string directCmd = Path.Combine(path, @"Pal\Binaries\Win64\" + ShippingCmdExe);
            if (File.Exists(directCmd))
            {
                result.RootDirectory = path;
                result.ExecutablePath = directCmd;
                result.WorkingDirectory = path;
                result.Arguments = DirectArgs;
                result.IsDirectShippingBinary = true;
                result.IniPath = Path.Combine(path, @"Pal\Saved\Config\WindowsServer\PalWorldSettings.ini");
                result.LogFilePath = Path.Combine(path, @"Pal\Saved\Logs\Pal.log");
                result.IsValid = true;
                return result;
            }

            // Case 2: Standard PalServer root folder containing Pal\Binaries\Win64\PalServer-Win64-Shipping.exe
            string directGui = Path.Combine(path, @"Pal\Binaries\Win64\" + ShippingExe);
            if (File.Exists(directGui))
            {
                result.RootDirectory = path;
                result.ExecutablePath = directGui;
                result.WorkingDirectory = path;
                result.Arguments = DirectArgs;
                result.IsDirectShippingBinary = true;
                result.IniPath = Path.Combine(path, @"Pal\Saved\Config\WindowsServer\PalWorldSettings.ini");
                result.LogFilePath = Path.Combine(path, @"Pal\Saved\Logs\Pal.log");
                result.IsValid = true;
                return result;
            }

            // Case 3: User pointed directly to Pal\Binaries\Win64
            string localCmd = Path.Combine(path, ShippingCmdExe);
            if (File.Exists(localCmd))
            {
                string rootGuess = TryGetRootFromWin64(path);
                result.RootDirectory = rootGuess;
                result.ExecutablePath = localCmd;
                result.WorkingDirectory = rootGuess;
                result.Arguments = DirectArgs;
                result.IsDirectShippingBinary = true;
                result.IniPath = Path.Combine(rootGuess, @"Pal\Saved\Config\WindowsServer\PalWorldSettings.ini");
                result.LogFilePath = Path.Combine(rootGuess, @"Pal\Saved\Logs\Pal.log");
                result.IsValid = true;
                return result;
            }

            // Case 4: Fallback to root PalServer.exe wrapper
            string wrapper = Path.Combine(path, WrapperExe);
            if (File.Exists(wrapper))
            {
                result.RootDirectory = path;
                result.ExecutablePath = wrapper;
                result.WorkingDirectory = path;
                result.Arguments = WrapperArgs;
                result.IsDirectShippingBinary = false;
                result.IniPath = Path.Combine(path, @"Pal\Saved\Config\WindowsServer\PalWorldSettings.ini");
                result.LogFilePath = Path.Combine(path, @"Pal\Saved\Logs\Pal.log");
                result.IsValid = true;
                return result;
            }

            result.ErrorMessage = "Could not find PalServer-Win64-Shipping-Cmd.exe or PalServer.exe in:\n" + path;
            return result;
        }

        private static string TryGetRootFromWin64(string win64Dir)
        {
            try
            {
                DirectoryInfo di = new DirectoryInfo(win64Dir);
                if (string.Equals(di.Name, "Win64", StringComparison.OrdinalIgnoreCase) &&
                    di.Parent != null &&
                    string.Equals(di.Parent.Name, "Binaries", StringComparison.OrdinalIgnoreCase) &&
                    di.Parent.Parent != null &&
                    string.Equals(di.Parent.Parent.Name, "Pal", StringComparison.OrdinalIgnoreCase) &&
                    di.Parent.Parent.Parent != null)
                {
                    return di.Parent.Parent.Parent.FullName;
                }
            }
            catch
            {
            }
            return win64Dir;
        }
    }

    public class PalWorldIniSettings
    {
        public bool FileFound { get; private set; }
        public string ServerName { get; private set; }
        public int ServerPort { get; private set; }
        public string AdminPassword { get; private set; }
        public bool RestApiEnabled { get; private set; }
        public int RestApiPort { get; private set; }
        public bool RconEnabled { get; private set; }
        public int RconPort { get; private set; }

        public PalWorldIniSettings()
        {
            ServerName = string.Empty;
            ServerPort = 8211;
            AdminPassword = string.Empty;
            RestApiEnabled = false;
            RestApiPort = 8212;
            RconEnabled = false;
            RconPort = 25575;
        }

        public bool CanUseRestApi
        {
            get { return RestApiEnabled && !string.IsNullOrEmpty(AdminPassword) && RestApiPort > 0 && RestApiPort <= 65535; }
        }

        public bool CanUseRcon
        {
            get { return RconEnabled && !string.IsNullOrEmpty(AdminPassword) && RconPort > 0 && RconPort <= 65535; }
        }

        public string GetApiSummary()
        {
            if (CanUseRestApi)
            {
                return string.Format("Save API: REST (:{0})", RestApiPort);
            }
            if (CanUseRcon)
            {
                return string.Format("Save API: RCON (:{0})", RconPort);
            }
            return "Save API: None (Ctrl+C)";
        }

        public static PalWorldIniSettings LoadFromFile(string iniPath)
        {
            PalWorldIniSettings settings = new PalWorldIniSettings();
            if (string.IsNullOrEmpty(iniPath) || !File.Exists(iniPath))
            {
                return settings;
            }

            try
            {
                string raw = File.ReadAllText(iniPath, Encoding.UTF8);
                settings.FileFound = true;

                int optIndex = IndexOfOptionSettings(raw);
                if (optIndex < 0)
                {
                    return settings;
                }

                int openParen = raw.IndexOf('(', optIndex);
                int closeParen = FindMatchingCloseParen(raw, openParen);
                if (openParen < 0 || closeParen < 0)
                {
                    return settings;
                }

                string optionBlock = raw.Substring(openParen + 1, closeParen - openParen - 1);
                if (string.IsNullOrEmpty(optionBlock))
                {
                    return settings;
                }

                Dictionary<string, string> kv = ParseOptionPairs(optionBlock);
                string val;
                int parsedInt;

                if (kv.TryGetValue("ServerName", out val))
                {
                    settings.ServerName = val;
                }
                if (kv.TryGetValue("PublicPort", out val) && int.TryParse(val, out parsedInt))
                {
                    settings.ServerPort = parsedInt;
                }
                if (kv.TryGetValue("AdminPassword", out val))
                {
                    settings.AdminPassword = val;
                }
                if (kv.TryGetValue("RESTAPIEnabled", out val))
                {
                    settings.RestApiEnabled = string.Equals(val, "True", StringComparison.OrdinalIgnoreCase);
                }
                if (kv.TryGetValue("RESTAPIPort", out val) && int.TryParse(val, out parsedInt))
                {
                    settings.RestApiPort = parsedInt;
                }
                if (kv.TryGetValue("RCONEnabled", out val))
                {
                    settings.RconEnabled = string.Equals(val, "True", StringComparison.OrdinalIgnoreCase);
                }
                if (kv.TryGetValue("RCONPort", out val) && int.TryParse(val, out parsedInt))
                {
                    settings.RconPort = parsedInt;
                }
            }
            catch
            {
                // Keep defaults if ini cannot be parsed
            }

            return settings;
        }

        public static bool LoadAllOptions(string iniPath, out Dictionary<string, string> values, out string error)
        {
            values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            error = null;

            if (string.IsNullOrEmpty(iniPath) || !File.Exists(iniPath))
            {
                error = "PalWorldSettings.ini was not found.";
                return false;
            }

            try
            {
                string raw = File.ReadAllText(iniPath, Encoding.UTF8);
                int optIndex = IndexOfOptionSettings(raw);
                if (optIndex < 0)
                {
                    return true;
                }

                int openParen = raw.IndexOf('(', optIndex);
                int closeParen = FindMatchingCloseParen(raw, openParen);
                if (openParen < 0 || closeParen < 0)
                {
                    error = "Could not parse OptionSettings=(...) in PalWorldSettings.ini.";
                    return false;
                }

                string inner = raw.Substring(openParen + 1, closeParen - openParen - 1);
                values = ParseOptionPairs(inner);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool SaveRestApiSettings(string iniPath, string adminPassword, bool restApiEnabled, int restApiPort, out string error)
        {
            error = null;
            if (restApiPort < 1 || restApiPort > 65535)
            {
                error = "REST API port must be between 1 and 65535.";
                return false;
            }

            Dictionary<string, string> updates = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            updates["AdminPassword"] = FormatQuotedValue(adminPassword ?? string.Empty);
            updates["RESTAPIEnabled"] = restApiEnabled ? "True" : "False";
            updates["RESTAPIPort"] = restApiPort.ToString();

            return SaveOptionUpdates(iniPath, updates, out error);
        }

        public static bool SaveOptionUpdates(string iniPath, Dictionary<string, string> formattedUpdates, out string error)
        {
            error = null;
            if (string.IsNullOrEmpty(iniPath) || !File.Exists(iniPath))
            {
                error = "PalWorldSettings.ini was not found.";
                return false;
            }

            if (formattedUpdates == null || formattedUpdates.Count == 0)
            {
                return true;
            }

            try
            {
                string raw = File.ReadAllText(iniPath, Encoding.UTF8);
                string newline = raw.Contains("\r\n") ? "\r\n" : "\n";

                int optIndex = IndexOfOptionSettings(raw);
                string updated;
                if (optIndex >= 0)
                {
                    int openParen = raw.IndexOf('(', optIndex);
                    int closeParen = FindMatchingCloseParen(raw, openParen);
                    if (openParen < 0 || closeParen < 0)
                    {
                        error = "Could not parse OptionSettings=(...) in PalWorldSettings.ini.";
                        return false;
                    }

                    string inner = raw.Substring(openParen + 1, closeParen - openParen - 1);
                    string newInner = ReplaceOrAppendOptionValues(inner, formattedUpdates);
                    updated = raw.Substring(0, openParen + 1) + newInner + raw.Substring(closeParen);
                }
                else
                {
                    StringBuilder optSb = new StringBuilder();
                    optSb.Append("OptionSettings=(");
                    bool first = true;
                    foreach (KeyValuePair<string, string> pair in formattedUpdates)
                    {
                        if (!first)
                        {
                            optSb.Append(",");
                        }
                        optSb.Append(pair.Key);
                        optSb.Append("=");
                        optSb.Append(pair.Value);
                        first = false;
                    }
                    optSb.Append(")");

                    if (raw.IndexOf("[/Script/Pal.PalGameWorldSettings]", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        updated = raw.TrimEnd('\r', '\n') + newline + optSb.ToString() + newline;
                    }
                    else
                    {
                        string prefix = raw.Length > 0 ? raw.TrimEnd('\r', '\n') + newline + newline : string.Empty;
                        updated = prefix + "[/Script/Pal.PalGameWorldSettings]" + newline + optSb.ToString() + newline;
                    }
                }

                // Write UTF-8 without BOM (Unreal Engine INI standard)
                File.WriteAllText(iniPath, updated, new UTF8Encoding(false));
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static string FormatQuotedValue(string value)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append('"');
            foreach (char c in value)
            {
                if (c == '\\' || c == '"')
                {
                    sb.Append('\\');
                }
                sb.Append(c);
            }
            sb.Append('"');
            return sb.ToString();
        }

        private static int IndexOfOptionSettings(string text)
        {
            int pos = 0;
            while (pos < text.Length)
            {
                int lineEnd = text.IndexOf('\n', pos);
                if (lineEnd < 0)
                {
                    lineEnd = text.Length;
                }
                int scan = pos;
                while (scan < lineEnd && (text[scan] == ' ' || text[scan] == '\t'))
                {
                    scan++;
                }
                const string marker = "OptionSettings=(";
                if (lineEnd - scan >= marker.Length &&
                    string.Compare(text, scan, marker, 0, marker.Length, StringComparison.OrdinalIgnoreCase) == 0)
                {
                    return scan;
                }
                pos = lineEnd + 1;
            }
            return -1;
        }

        private static int FindMatchingCloseParen(string text, int openParenIndex)
        {
            if (openParenIndex < 0)
            {
                return -1;
            }
            bool inQuotes = false;
            int depth = 0;
            for (int i = openParenIndex; i < text.Length; i++)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '\\' && i + 1 < text.Length && (text[i + 1] == '"' || text[i + 1] == '\\'))
                    {
                        i++;
                    }
                    else if (c == '"')
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    if (c == '"')
                    {
                        inQuotes = true;
                    }
                    else if (c == '(')
                    {
                        depth++;
                    }
                    else if (c == ')')
                    {
                        depth--;
                        if (depth == 0)
                        {
                            return i;
                        }
                    }
                }
            }
            return -1;
        }

        private static string ReplaceOrAppendOptionValues(string inner, Dictionary<string, string> updates)
        {
            HashSet<string> applied = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            StringBuilder result = new StringBuilder();
            int i = 0;
            int len = inner.Length;

            while (i < len)
            {
                // Preserve whitespace and commas verbatim
                int sepStart = i;
                while (i < len && (inner[i] == ' ' || inner[i] == '\t' || inner[i] == ','))
                {
                    i++;
                }
                if (i > sepStart)
                {
                    result.Append(inner, sepStart, i - sepStart);
                }
                if (i >= len)
                {
                    break;
                }

                int keyStart = i;
                int eq = inner.IndexOf('=', i);
                if (eq < 0)
                {
                    result.Append(inner, keyStart, len - keyStart);
                    break;
                }

                string key = inner.Substring(keyStart, eq - keyStart).Trim();
                int valStart = eq + 1;
                int j = valStart;

                while (j < len && (inner[j] == ' ' || inner[j] == '\t'))
                {
                    j++;
                }

                int valEnd;
                if (j < len && inner[j] == '"')
                {
                    j++;
                    while (j < len)
                    {
                        if (inner[j] == '\\' && j + 1 < len && (inner[j + 1] == '"' || inner[j + 1] == '\\'))
                        {
                            j += 2;
                        }
                        else if (inner[j] == '"')
                        {
                            j++;
                            break;
                        }
                        else
                        {
                            j++;
                        }
                    }
                    valEnd = j;
                    while (valEnd < len && inner[valEnd] != ',')
                    {
                        valEnd++;
                    }
                }
                else if (j < len && inner[j] == '(')
                {
                    int closeIdx = FindMatchingCloseParen(inner, j);
                    valEnd = closeIdx >= 0 ? closeIdx + 1 : len;
                    while (valEnd < len && inner[valEnd] != ',')
                    {
                        valEnd++;
                    }
                }
                else
                {
                    int comma = inner.IndexOf(',', j);
                    valEnd = comma < 0 ? len : comma;
                }

                string replacement;
                if (updates.TryGetValue(key, out replacement))
                {
                    result.Append(inner, keyStart, eq - keyStart + 1);
                    result.Append(replacement);
                    applied.Add(key);
                }
                else
                {
                    result.Append(inner, keyStart, valEnd - keyStart);
                }

                i = valEnd;
            }

            // Append any keys that weren't already present
            foreach (KeyValuePair<string, string> pair in updates)
            {
                if (!applied.Contains(pair.Key))
                {
                    string current = result.ToString().TrimEnd();
                    if (current.Length > 0 && !current.EndsWith(","))
                    {
                        result.Append(",");
                    }
                    result.Append(pair.Key);
                    result.Append("=");
                    result.Append(pair.Value);
                }
            }

            return result.ToString();
        }

        private static Dictionary<string, string> ParseOptionPairs(string text)
        {
            Dictionary<string, string> dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int i = 0;
            int len = text.Length;

            while (i < len)
            {
                while (i < len && (text[i] == ' ' || text[i] == '\t' || text[i] == ','))
                {
                    i++;
                }
                if (i >= len)
                {
                    break;
                }

                int eq = text.IndexOf('=', i);
                if (eq < 0)
                {
                    break;
                }

                string key = text.Substring(i, eq - i).Trim();
                i = eq + 1;

                while (i < len && (text[i] == ' ' || text[i] == '\t'))
                {
                    i++;
                }

                StringBuilder valSb = new StringBuilder();
                if (i < len && text[i] == '"')
                {
                    i++;
                    while (i < len)
                    {
                        if (text[i] == '\\' && i + 1 < len && (text[i + 1] == '"' || text[i + 1] == '\\'))
                        {
                            valSb.Append(text[i + 1]);
                            i += 2;
                        }
                        else if (text[i] == '"')
                        {
                            i++;
                            break;
                        }
                        else
                        {
                            valSb.Append(text[i]);
                            i++;
                        }
                    }
                    while (i < len && text[i] != ',')
                    {
                        i++;
                    }
                }
                else if (i < len && text[i] == '(')
                {
                    int closeIdx = FindMatchingCloseParen(text, i);
                    if (closeIdx < 0)
                    {
                        valSb.Append(text.Substring(i).Trim());
                        i = len;
                    }
                    else
                    {
                        valSb.Append(text.Substring(i, closeIdx - i + 1).Trim());
                        i = closeIdx + 1;
                        while (i < len && text[i] != ',')
                        {
                            i++;
                        }
                    }
                }
                else
                {
                    int comma = text.IndexOf(',', i);
                    if (comma < 0)
                    {
                        valSb.Append(text.Substring(i).Trim());
                        i = len;
                    }
                    else
                    {
                        valSb.Append(text.Substring(i, comma - i).Trim());
                        i = comma + 1;
                    }
                }

                if (key.Length > 0)
                {
                    dict[key] = valSb.ToString();
                }
            }

            return dict;
        }
    }
}
