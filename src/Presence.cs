using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using Microsoft.Win32;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

sealed class Presence : ApplicationContext
{
    const string AppId = "1580675948213444803";
    const string CodexIcon = "https://raw.githubusercontent.com/backnotprop/orchestrator/main/assets/providers/codex-icon-dark.png";
    const string OpenCodeIcon = "https://opencode.ai/favicon-96x96.png";
    static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static readonly string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodingPresence");
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string RunName = "CodingPresence";
    static readonly string LanguageFile = Path.Combine(Data, "language");
    static readonly string Disabled = Path.Combine(Data, "disabled");
    static readonly string State = Path.Combine(Data, "status.txt");
    static readonly int Pid = Process.GetCurrentProcess().Id;
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
    static readonly Dictionary<string, string> CodexModels = new Dictionary<string, string> {
        {"gpt-6.2-sol", "Sol 6.2"}, {"gpt-6.2-astra", "Astra 6.2"}, {"gpt-6.1-terra", "Terra 6.1"},
        {"gpt-6.1-sol", "Sol 6.1"}, {"gpt-6-astra", "Astra 6"}, {"gpt-6-sol", "Sol 6"},
        {"gpt-6-luna", "Luna 6"}, {"gpt-5.6-luna", "Luna 5.6"}
    };
    static readonly Dictionary<string, string> OpenModels = new Dictionary<string, string> {
        {"qwen-local/qwen4-local", "Qwen4"}, {"qwen-local/qwen35-9b-local", "Qwen3.5 9B"},
        {"opencode/deepseek-v4.1-flash-free", "DeepSeek V4.1 Flash"}
    };

    readonly NotifyIcon icon;
    readonly ToolStripMenuItem toggle, startup, quit, language, english, russian;
    bool useRussian;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 5000 };
    readonly EventWaitHandle toggleEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CodingPresence.Toggle");
    readonly EventWaitHandle quitEvent = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CodingPresence.Quit");
    readonly Rpc rpc = new Rpc();
    bool enabled = !File.Exists(Disabled), updating, quitting;
    string published;
    DateTime refreshed;
    long startedAt;

    [STAThread]
    static void Main(string[] args)
    {
        if (args.Length == 1 && (args[0] == "--toggle" || args[0] == "--quit")) {
            try {
                using (var evt = EventWaitHandle.OpenExisting(args[0] == "--toggle" ? @"Local\CodingPresence.Toggle" : @"Local\CodingPresence.Quit"))
                    evt.Set();
            } catch (WaitHandleCannotBeOpenedException) {}
            return;
        }
        bool first;
        using (var mutex = new Mutex(true, @"Local\CodingPresence.Instance", out first)) {
            if (!first) return;
            Directory.CreateDirectory(Data);
            Application.EnableVisualStyles();
            Application.Run(new Presence());
        }
    }

    Presence()
    {
        var menu = new ContextMenuStrip();
        toggle = new ToolStripMenuItem();
        toggle.Click += (s, e) => Toggle();
        startup = new ToolStripMenuItem();
        startup.Click += (s, e) => SetStartup();
        language = new ToolStripMenuItem();
        english = new ToolStripMenuItem("English", null, (s, e) => SetLanguage("en"));
        russian = new ToolStripMenuItem("Русский", null, (s, e) => SetLanguage("ru"));
        language.DropDownItems.AddRange(new ToolStripItem[] { english, russian });
        quit = new ToolStripMenuItem("", null, (s, e) => Quit());
        menu.Items.AddRange(new ToolStripItem[] { toggle, startup, language, new ToolStripSeparator(), quit });
        menu.Opening += (s, e) => Label();
        string savedLanguage = File.Exists(LanguageFile) ? File.ReadAllText(LanguageFile).Trim() : CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        useRussian = savedLanguage == "ru";
        icon = new NotifyIcon { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application, ContextMenuStrip = menu, Visible = true };
        icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Toggle(); };
        timer.Tick += (s, e) => {
            if (quitEvent.WaitOne(0)) Quit();
            if (toggleEvent.WaitOne(0)) Toggle();
            Update();
        };
        Label();
        timer.Start();
        Update();
    }

    void Label()
    {
        toggle.Text = enabled ? Text("Turn off Discord Presence", "Отключить статус Discord")
                              : Text("Turn on Discord Presence", "Включить статус Discord");
        icon.Text = "Coding Presence · " + (enabled ? Text("On", "Вкл.") : Text("Off", "Выкл."));
        startup.Text = Text("Start with Windows", "Запускать вместе с Windows");
        startup.Checked = StartsWithWindows();
        language.Text = Text("Language", "Язык");
        english.Checked = !useRussian;
        russian.Checked = useRussian;
        quit.Text = Text("Quit", "Выход");
    }

    string Text(string englishText, string russianText)
    {
        return useRussian ? russianText : englishText;
    }

    void SetLanguage(string code)
    {
        try {
            File.WriteAllText(LanguageFile, code);
            useRussian = code == "ru";
            Label();
        } catch (IOException) {}
        catch (UnauthorizedAccessException) {}
    }

    static bool StartsWithWindows()
    {
        using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            return key != null && key.GetValue(RunName) != null;
    }

    void SetStartup()
    {
        try {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey)) {
                if (key.GetValue(RunName) != null) key.DeleteValue(RunName, false);
                else key.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
            }
            Label();
        } catch (UnauthorizedAccessException) {}
        catch (System.Security.SecurityException) {}
    }

    void Toggle()
    {
        if (quitting) return;
        try {
            if (enabled) File.WriteAllText(Disabled, "");
            else File.Delete(Disabled);
            enabled = !enabled;
            Label();
            Update();
        } catch (IOException) {}
        catch (UnauthorizedAccessException) {}
    }

    void Quit()
    {
        quitting = true;
        Update();
    }

    async void Update()
    {
        if (updating) return;
        updating = true;
        bool active = enabled && !quitting;
        try {
            await Task.Run(() => {
                var payload = active ? CurrentActivity(ref startedAt) : null;
                if (payload == null) startedAt = 0;
                var key = payload == null ? null : Json.Serialize(payload);
                if (key == published && refreshed != default(DateTime) && (key == null || (rpc.Connected && DateTime.UtcNow - refreshed < TimeSpan.FromMinutes(1)))) return;
                if (payload == null) {
                    if (rpc.Connected) rpc.Set(null);
                    rpc.Close();
                    published = null;
                    refreshed = DateTime.UtcNow;
                    File.WriteAllText(State, "Cleared");
                } else {
                    var ack = rpc.Set(payload);
                    published = ack ? key : null;
                    refreshed = DateTime.UtcNow;
                    File.WriteAllText(State, ack ? key : "Discord unavailable");
                }
            });
        } catch (IOException) {}
        catch (UnauthorizedAccessException) {}
        finally { updating = false; }
        if (active != (enabled && !quitting) || (quitting && published != null)) { Update(); return; }
        if (quitting) {
            timer.Stop();
            icon.Visible = false;
            icon.Dispose();
            rpc.Close();
            toggleEvent.Dispose();
            quitEvent.Dispose();
            ExitThread();
        }
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder path, ref int size);

    static long AppStart(string processName, string pathMarker)
    {
        long earliest = long.MaxValue;
        foreach (var process in Process.GetProcessesByName(processName)) {
            using (process) {
                try {
                    var path = new StringBuilder(1024);
                    int length = path.Capacity;
                    if (!QueryFullProcessImageName(process.Handle, 0, path, ref length) ||
                        path.ToString().IndexOf(pathMarker, StringComparison.OrdinalIgnoreCase) < 0) continue;
                    var start = new DateTimeOffset(process.StartTime).ToUnixTimeSeconds();
                    earliest = Math.Min(earliest, start);
                } catch (System.ComponentModel.Win32Exception) {}
                catch (InvalidOperationException) {}
            }
        }
        return earliest == long.MaxValue ? 0 : earliest;
    }

    static object CurrentActivity(ref long startedAt)
    {
        var codex = AppStart("ChatGPT", "\\WindowsApps\\OpenAI.Codex_");
        var openCode = AppStart("OpenCode", "\\Programs\\ai.opencode.desktop\\");
        string codexModel = null, openModel = null;
        if (codex != 0) {
            var root = Path.Combine(Home, ".codex");
            var history = new Uri(Path.Combine(root, "thread_history_1.sqlite")).AbsoluteUri + "?mode=ro";
            var sql = "select distinct t.model from threads t join hist.thread_turns x on t.id=x.thread_id " +
                "where t.archived=0 and t.attached_thread_parent_id is null and x.status='inProgress' and x.completed_at is null and x.started_at>=" + codex + " limit 2";
            codexModel = ModelLabel(CodexModels, Database.One(Path.Combine(root, "state_5.sqlite"),
                "attach database '" + history.Replace("'", "''") + "' as hist", sql));
        }
        if (openCode != 0) {
            var sql = "select distinct model from session_v2 where parent_id is null and time_archived is null " +
                "and time_busy>coalesce(time_idle,0) and time_busy>=" + (openCode * 1000) + " and model is not null limit 2";
            var model = Database.One(Path.Combine(Home, ".local", "share", "opencode", "opencode.db"), null, sql);
            if (model != null) {
                try {
                    var fields = Json.Deserialize<Dictionary<string, string>>(model);
                    if (fields.ContainsKey("providerID") && fields.ContainsKey("id"))
                        openModel = ModelLabel(OpenModels, fields["providerID"] + "/" + fields["id"]);
                } catch (ArgumentException) {}
                catch (InvalidOperationException) {}
            }
        }
        if (codex == 0 && openCode == 0) return null;
        if (startedAt == 0) startedAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return Activity(codex != 0, openCode != 0, codexModel, openModel, startedAt);
    }

    static string ModelLabel(Dictionary<string, string> names, string key)
    {
        string label;
        return key != null && names.TryGetValue(key, out label) ? label : null;
    }

    internal static object Activity(bool codex, bool openCode, string codexModel, string openModel, long startedAt)
    {
        if (!codex && !openCode) return null;
        bool openCodePrimary = openCode && (!codex || (openModel != null && codexModel == null));
        var assets = new Dictionary<string, string> { { "large_image", openCodePrimary ? OpenCodeIcon : CodexIcon } };
        if (codex && openCode) assets["small_image"] = openCodePrimary ? CodexIcon : OpenCodeIcon;
        var activity = new Dictionary<string, object> {
            { "name", codex && openCode ? (openCodePrimary ? "OpenCode & Codex" : "Codex & OpenCode") : codex ? "Codex" : "OpenCode" },
            { "type", 0 }, { "assets", assets }, { "timestamps", new { start = startedAt } }
        };
        if (!codex) codexModel = null;
        if (!openCode) openModel = null;
        var models = codexModel == null ? openModel : openModel == null ? codexModel : codexModel + " + " + openModel;
        if (models != null) activity["details"] = "Collaborating with: " + models;
        return activity;
    }

    internal sealed class Rpc
    {
        NamedPipeClientStream pipe;
        internal bool Connected { get { return pipe != null && pipe.IsConnected; } }

        internal bool Set(object activity)
        {
            try {
                if (!Connected) {
                    Close();
                    for (int index = 0; index < 10; index++) {
                        var candidate = new NamedPipeClientStream(".", "discord-ipc-" + index, PipeDirection.InOut, PipeOptions.Asynchronous);
                        try { candidate.Connect(45); pipe = candidate; break; }
                        catch (TimeoutException) { candidate.Dispose(); }
                        catch (IOException) { candidate.Dispose(); }
                    }
                    if (!Connected) return false;
                    Send(0, new { v = 1, client_id = AppId });
                    if (!Matches("evt", "READY")) { Close(); return false; }
                }
                string nonce = Guid.NewGuid().ToString("N");
                Send(1, new { cmd = "SET_ACTIVITY", args = new { pid = Pid, activity }, nonce });
                if (Matches("nonce", nonce)) return true;
            } catch (IOException) {}
            catch (TimeoutException) {}
            catch (InvalidOperationException) {}
            catch (ArgumentException) {}
            catch (AggregateException) {}
            Close();
            return false;
        }

        internal void Close()
        {
            if (pipe != null) { pipe.Dispose(); pipe = null; }
        }

        void Send(int opcode, object data)
        {
            byte[] payload = Encoding.UTF8.GetBytes(Json.Serialize(data));
            byte[] frame = new byte[payload.Length + 8];
            Buffer.BlockCopy(BitConverter.GetBytes(opcode), 0, frame, 0, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(payload.Length), 0, frame, 4, 4);
            Buffer.BlockCopy(payload, 0, frame, 8, payload.Length);
            if (!pipe.WriteAsync(frame, 0, frame.Length).Wait(1500)) throw new TimeoutException();
        }

        bool Matches(string key, string value)
        {
            for (int index = 0; index < 3; index++) {
                byte[] header = Read(8);
                int length = BitConverter.ToInt32(header, 4);
                if (length < 0 || length > 65536) return false;
                byte[] payload = Read(length);
                int opcode = BitConverter.ToInt32(header, 0);
                if (opcode == 2) return false;
                if (opcode != 1) continue;
                var reply = Json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(payload));
                object field, evt;
                if (reply.TryGetValue("evt", out evt) && (string)evt == "ERROR") return false;
                if (reply.TryGetValue(key, out field) && (string)field == value) return true;
            }
            return false;
        }

        byte[] Read(int length)
        {
            var buffer = new byte[length];
            for (int offset = 0; offset < length;) {
                var read = pipe.ReadAsync(buffer, offset, length - offset);
                if (!read.Wait(1500)) throw new TimeoutException();
                if (read.Result == 0) throw new EndOfStreamException();
                offset += read.Result;
            }
            return buffer;
        }
    }
}

static class Database
{
    const string Sqlite = "winsqlite3.dll";
    [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] path, out IntPtr db, int flags, IntPtr vfs);
    [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr cb, IntPtr arg, IntPtr error);
    [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int len, out IntPtr stmt, IntPtr tail);
    [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text(IntPtr stmt, int col);
    [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);

    static byte[] Bytes(string value) { return Encoding.UTF8.GetBytes(value + "\0"); }
    internal static string One(string file, string attach, string sql)
    {
        IntPtr db, stmt = IntPtr.Zero;
        int opened = sqlite3_open_v2(Bytes(new Uri(file).AbsoluteUri + "?mode=ro"), out db, 0x41, IntPtr.Zero);
        try {
            if (opened != 0) return null;
            if (attach != null && sqlite3_exec(db, Bytes(attach), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) != 0) return null;
            if (sqlite3_prepare_v2(db, Bytes(sql), -1, out stmt, IntPtr.Zero) != 0 || sqlite3_step(stmt) != 100) return null;
            var value = Marshal.PtrToStringAnsi(sqlite3_column_text(stmt, 0));
            return sqlite3_step(stmt) == 101 ? value : null;
        } finally {
            if (stmt != IntPtr.Zero) sqlite3_finalize(stmt);
            if (db != IntPtr.Zero) sqlite3_close(db);
        }
    }
}
