using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace QuotaOrb
{
    public class WindowLimit
    {
        public double? usedPercent { get; set; }
        public int? windowDurationMins { get; set; }
        public long? resetsAt { get; set; }
        public int Remaining {
            get { return (int)Math.Floor(100 - Math.Min(100, Math.Max(0, usedPercent.Value))); }
        }
        public DateTime? Reset {
            get {
                if (!resetsAt.HasValue || resetsAt <= 0) return null;
                return DateTimeOffset.FromUnixTimeSeconds(resetsAt.Value).LocalDateTime;
            }
        }
        public bool Expired { get { return Reset.HasValue && Reset.Value <= DateTime.Now; } }
        public string Label {
            get {
                int m = windowDurationMins ?? 0;
                if (m == 10080) return "周额度";
                if (m <= 0) return "额度";
                if (m % 1440 == 0) return (m / 1440) + " 天额度";
                if (m % 60 == 0) return (m / 60) + " 小时额度";
                return m + " 分钟额度";
            }
        }
        public string TimeLeft(bool compact)
        {
            if (!Reset.HasValue) return compact ? "时间未知" : "未提供重置时间";
            TimeSpan d = Reset.Value - DateTime.Now;
            if (d.TotalSeconds <= 0) return compact ? "待确认" : "已到重置时间，等待确认";
            if (d.TotalDays >= 1) return d.Days + "天" + d.Hours + (compact ? "时" : "小时") + (compact ? "" : d.Minutes + "分");
            if (d.TotalHours >= 1) return d.Hours + (compact ? "时" : "小时") + d.Minutes + "分";
            return d.Minutes + "分" + d.Seconds.ToString("00") + "秒";
        }
    }

    public class Snapshot
    {
        public WindowLimit primary { get; set; }
        public WindowLimit secondary { get; set; }
        public WindowLimit[] Windows() {
            return new[] { primary, secondary }.Where(w => w != null && w.usedPercent.HasValue).ToArray();
        }
    }
    public class ReplyData { public Snapshot rateLimits { get; set; } }
    public class Response {
        public object id { get; set; }
        public ReplyData result { get; set; }
        public object error { get; set; }
    }

    public static class QuotaClient
    {
        static string FindCli()
        {
            string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"OpenAI\Codex\bin");
            if (Directory.Exists(root)) {
                var installed = Directory.GetDirectories(root)
                    .Select(d => new FileInfo(Path.Combine(d, "codex.exe")))
                    .Where(f => f.Exists).OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault();
                if (installed != null) return installed.FullName;
            }
            foreach (string path in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')) {
                string dir = path.Trim().Trim('"');
                if (!Path.IsPathRooted(dir)) continue;
                string file = Path.Combine(dir, "codex.exe");
                if (File.Exists(file)) return file;
            }
            throw new FileNotFoundException();
        }

        // Only initialize the protocol and request limits. Never start a thread or a turn.
        static WindowLimit[] Request(Process p)
        {
            var json = new JavaScriptSerializer();
            p.StandardInput.WriteLine(json.Serialize(new {
                id = 1, method = "initialize", @params = new {
                    clientInfo = new { name = "quota_orb", title = "Quota Orb", version = "1.0.0" }
                }
            }));
            string line;
            while ((line = p.StandardOutput.ReadLine()) != null) {
                Response msg = json.Deserialize<Response>(line);
                if (msg == null || msg.id == null) continue;
                if (msg.error != null) throw new InvalidOperationException();
                if (msg.id.ToString() == "1") {
                    p.StandardInput.WriteLine(@"{""method"":""initialized"",""params"":{}}");
                    p.StandardInput.WriteLine(@"{""method"":""account/rateLimits/read"",""id"":2,""params"":{}}");
                } else if (msg.id.ToString() == "2") {
                    if (msg.result == null || msg.result.rateLimits == null) return new WindowLimit[0];
                    WindowLimit[] limits = msg.result.rateLimits.Windows();
                    foreach (var w in limits) { var check = w.Reset; }
                    return limits;
                }
            }
            throw new EndOfStreamException();
        }

        public static async Task<WindowLimit[]> Read()
        {
            using (var p = new Process()) {
                p.StartInfo = new ProcessStartInfo(FindCli(), "app-server --stdio") {
                    WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    CreateNoWindow = true, UseShellExecute = false,
                    RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8
                };
                p.Start();
                p.BeginErrorReadLine();
                try {
                    var read = Task.Run(() => Request(p));
                    if (await Task.WhenAny(read, Task.Delay(20000)) != read) {
                        if (!p.HasExited) p.Kill();
                        try { await read; } catch { }
                        throw new TimeoutException();
                    }
                    return await read;
                } finally {
                    try {
                        p.StandardInput.Close();
                        if (!p.WaitForExit(1500)) p.Kill();
                    } catch (InvalidOperationException) { }
                }
            }
        }
    }
}
