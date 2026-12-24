using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Nox
{
    internal sealed class Turn
    {
        public string Question { get; set; }
        public string Answer { get; set; }
        public bool Exclude { get; set; }
        public string Note { get; set; }
        public string WorkspaceId { get; set; }
        public bool InWorkspace(string id) {return (WorkspaceId??"")== (id??"");}
    }

    internal sealed class Agent
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Role { get; set; }
        public string Prompt { get; set; }
        public int Color { get; set; }
        public List<Turn> Log { get; set; }
        [ScriptIgnore] public string Draft = "";
        [ScriptIgnore] public string State = "";
        [ScriptIgnore] public bool Unread;
        readonly Dictionary<string,string> workspaceDrafts=new Dictionary<string,string>();
        public Agent() { Id=Guid.NewGuid().ToString("N"); Log = new List<Turn>(); }
        public string GetDraft(string workspace)
        {
            if(String.IsNullOrEmpty(workspace))return Draft;
            string result;
            return workspaceDrafts.TryGetValue(workspace,out result)?result:"";
        }
        public void SetDraft(string workspace,string text)
        {
            if(String.IsNullOrEmpty(workspace))Draft=text;
            else if(String.IsNullOrEmpty(text))workspaceDrafts.Remove(workspace);
            else workspaceDrafts[workspace]=text;
        }
    }

    internal sealed class Preferences
    {
        public Organizer Organizer { get; set; }
        public List<Agent> Team { get; set; }
        public int Selected { get; set; }
        public bool HideForGames { get; set; }
        public bool Remember { get; set; }
        public string Project { get; set; }
        public bool LowPower { get; set; }
        public Preferences()
        {
            Organizer=new Organizer();
            Team = new List<Agent> {
                new Agent { Name="Nox", Role="Everyday assistant", Color=0,
                    Prompt="Help with questions, planning and everyday tasks. Give practical advice in a friendly voice." },
                new Agent { Name="Byte", Role="Coding partner", Color=1,
                    Prompt="Help me understand and write code. Explain simply. Give short working examples and call out assumptions." },
                new Agent { Name="Echo", Role="Gaming coach", Color=2,
                    Prompt="Help with games, strategy and practice. Ask for the game name if needed. Give concise, actionable training tips. Avoid inventing game details." }
            };
            HideForGames = true;
        }
    }

    internal sealed class Storage
    {
        readonly string directory;
        readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 33554432 };
        string FileName { get { return Path.Combine(directory, "profiles.dat"); } }
        public Storage(string directory) { this.directory = directory; }

        public Preferences Read()
        {
            if (!File.Exists(FileName)) return new Preferences();
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(FileName), null, DataProtectionScope.CurrentUser);
            var p = json.Deserialize<Preferences>(Encoding.UTF8.GetString(bytes));
            if (p == null || p.Team == null || p.Team.Count < 1 || p.Team.Count > 12) throw new InvalidDataException();
            p.Selected = Math.Max(0, Math.Min(p.Selected, p.Team.Count - 1));
            if(p.Organizer==null)p.Organizer=new Organizer();
            foreach (Agent a in p.Team)
            {
                if (a.Log == null || !p.Remember) a.Log = new List<Turn>();
                if (a.Color < 0 || a.Color > 4) a.Color = 0;
            }
            return p;
        }

        public void Save(Preferences p)
        {
            Directory.CreateDirectory(directory);
            // Only keep complete turns. Never store a partially generated answer.
            var data = new Preferences {
                Selected = p.Selected, Remember = p.Remember, Project = p.Project, Organizer=p.Organizer,
                LowPower = p.LowPower, HideForGames = p.HideForGames,
                Team = p.Team.Select(a => new Agent {
                    Id = a.Id, Name = a.Name, Role = a.Role, Prompt = a.Prompt, Color = a.Color,
                    Log = p.Remember ? a.Log.Where(t => !String.IsNullOrWhiteSpace(t.Answer) && t.Note != "Generating").ToList() : new List<Turn>()
                }).ToList()
            };
            byte[] bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(json.Serialize(data)), null, DataProtectionScope.CurrentUser);
            string temp = FileName + ".tmp";
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(FileName)) File.Replace(temp, FileName, null);
            else File.Move(temp, FileName);
        }
    }

    // Each reply gets a short-lived local worker. It reads its prompt over a named
    // pipe, so the chat never appears in the command line or a temporary file.
    internal sealed class LocalAI
    {
        readonly string path;
        const string Model = "qwen2.5-1.5b-instruct-q4_k_m.gguf";
        public LocalAI(string path) { this.path = path; }
        public bool Ready
        {
            get
            {
                var model = new FileInfo(Path.Combine(path, Model));
                return model.Exists && model.Length == 1117320736L && File.Exists(Path.Combine(path, "llama-completion.exe"));
            }
        }

        static string Message(string role, string content)
        {
            string text = (content ?? "").Replace("<|", "< |").Replace("\0", "").Replace("\r\n","\n");
            return "<|im_start|>" + role + "\n" + text.Trim() + "<|im_end|>\n";
        }

        public static string Format(Agent a, string question, string workspaceInstructions=null,string workspaceId=null)
        {
            string intro = Message("system", "You are " + a.Name + ", a local AI assistant. " + a.Prompt +
                (String.IsNullOrWhiteSpace(workspaceInstructions)?"":" Workspace instructions: "+workspaceInstructions.Trim()) +
                " Answer in the user's language. Use clear, concise plain text. You cannot access apps, files or the internet or perform actions. " +
                "Today is " + DateTime.Now.ToString("dddd, dd MMMM yyyy", CultureInfo.InvariantCulture) + ".");
            string last = Message("user", question) + "<|im_start|>assistant\n";
            string history = "";
            // Restrict both the number and the byte size of previous turns. The
            // current question always wins when there is little space left.
            foreach (Turn turn in a.Log.AsEnumerable().Reverse()
                .Where(t=>t.InWorkspace(workspaceId) && !t.Exclude && t.Note!="Generating" && !String.IsNullOrEmpty(t.Answer)).Take(6))
            {
                string next = Message("user",turn.Question) + Message("assistant",turn.Answer);
                if (Encoding.UTF8.GetByteCount(intro + next + history + last) > 7150) break;
                history = next + history;
            }
            return intro + history + last;
        }

        public static string Clean(string s)
        {
            const string end = "[end of text]";
            s = s.Trim();
            for (int i = end.Length; i > 0; i--)
                if (s.EndsWith(end.Substring(0,i), StringComparison.Ordinal) && (i > 3 || s.EndsWith(" " + end.Substring(0,i))))
                    return s.Substring(0, s.Length - i).TrimEnd();
            return s;
        }

        public string Run(string prompt, bool lowPower, Action<string> update, CancellationToken token, out bool limited)
        {
            limited = false;
            if (!Ready) throw new FileNotFoundException("Keep the Engine folder next to NoxDock.exe.");
            string pipeName = "Nox-" + Guid.NewGuid().ToString("N");
            int threads = Math.Max(1, Math.Min(Environment.ProcessorCount / 2, lowPower ? 2 : 6));
            byte[] bytes = Encoding.UTF8.GetBytes(prompt);
            if (bytes.Length > 7400) throw new ArgumentException("Shorten the message or agent instructions and try again.");
            using (var server = new NamedPipeServerStream(pipeName, PipeDirection.Out, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 1024, 16384))
            using (var worker = new Process())
            {
                token.ThrowIfCancellationRequested();
                worker.StartInfo = new ProcessStartInfo {
                    FileName = Path.Combine(path, "llama-completion.exe"), WorkingDirectory = path,
                    UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true,
                    RedirectStandardError = true, RedirectStandardInput = true,
                    StandardOutputEncoding = new UTF8Encoding(false), StandardErrorEncoding = new UTF8Encoding(false),
                    Arguments = "-m " + Model + " --offline -t " + threads + " -tb " + threads +
                       @" --fit off --no-warmup --no-conversation --no-display-prompt --no-escape --simple-io --color off --no-perf -c 8192 -n 512 --temp 0.55 --top-p 0.9 --repeat-penalty 1.06 -f \\.\pipe\" + pipeName
                };
                var connect = Task.Factory.FromAsync(server.BeginWaitForConnection, server.EndWaitForConnection, null);
                worker.Start();
                Action stop = delegate { try { if (!worker.HasExited) worker.Kill(); } catch (InvalidOperationException) {} catch (System.ComponentModel.Win32Exception) {} };
                using (token.Register(stop))
                try
                {
                    try { worker.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (Exception) { }
                    worker.StandardInput.Close();
                    var errors = worker.StandardError.ReadToEndAsync();
                    int tries = 0;
                    while (!connect.Wait(100))
                    {
                        token.ThrowIfCancellationRequested();
                        if (worker.HasExited || ++tries >= 130) throw new IOException("The offline engine could not start. Check the Engine folder.");
                    }
                    server.Write(bytes, 0, bytes.Length);
                    server.Dispose();
                    var answer = new StringBuilder();
                    var buffer = new char[128];
                    int count;
                    var clock = Stopwatch.StartNew();
                    while ((count = worker.StandardOutput.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        token.ThrowIfCancellationRequested();
                        answer.Append(buffer, 0, count);
                        if (clock.ElapsedMilliseconds >= 65)
                        {
                            update(Clean(answer.ToString()));
                            clock.Restart();
                        }
                    }
                    worker.WaitForExit();
                    token.ThrowIfCancellationRequested();
                    string result = Clean(answer.ToString());
                    if (worker.ExitCode != 0 || String.IsNullOrEmpty(result))
                        throw new IOException(errors.Result.IndexOf("context size", StringComparison.OrdinalIgnoreCase) >= 0 ?
                            "This conversation is too long. Try a shorter question." : "The local model could not finish. Check memory and retry.");
                    limited = !answer.ToString().Contains("[end of text]");
                    return result;
                }
                finally { stop(); }
            }
        }
    }
}
