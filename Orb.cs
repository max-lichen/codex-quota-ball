using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace QuotaOrb
{
    public partial class Orb
    {
        const double Size = 104, ExpandedWidth = 418;
        const string Black = "#171717", Gray = "#666666";
        int paperAmount=-1;
        readonly string settings;
        readonly Func<Task<WindowLimit[]>> readQuota;
        readonly Window win;
        readonly Grid ball;
        readonly Border card;
        readonly TextBlock percent, lastSync, warning;
        readonly Button refresh;
        readonly ItemsControl rows;
        readonly DispatcherTimer timer = new DispatcherTimer(DispatcherPriority.Normal) { Interval = TimeSpan.FromSeconds(1) };
        Forms.NotifyIcon tray;
        WindowLimit[] limits = new WindowLimit[0];
        DateTime nextSync, lastAttempt, synced;
        string error;
        string drawn;
        bool busy, expanded;
        double x, y;

        T Get<T>(string name) where T : class { return (T)win.FindName(name); }
        static Brush Paint(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }
        static Brush StrokeWash() {
            var brush = new LinearGradientBrush(Colors.Black,Color.FromRgb(105,105,105),0);
            brush.Freeze();
            return brush;
        }
        static string ResetText(WindowLimit w) {
            return w.Reset.HasValue ? w.Reset.Value.ToString("M 月 d 日  HH:mm:ss") + " 重置" : "重置时间未知";
        }
        Orb(bool persist = true, Func<Task<WindowLimit[]>> reader = null) {
            readQuota = reader ?? QuotaClient.Read;
            if (persist) settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CodexQuotaOrb", "position.txt");
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Orb.xaml"))
                win = (Window)XamlReader.Load(s);
            ball = Get<Grid>("Ball");
            Get<Image>("Mountains").Source=Ink.Art(false,0);
            card = Get<Border>("Card");
            percent = Get<TextBlock>("Percent");
            lastSync = Get<TextBlock>("LastSync");
            warning = Get<TextBlock>("Warning");
            rows = Get<ItemsControl>("Rows");
            refresh = Get<Button>("Refresh");
            refresh.Click += delegate { Sync(); };
            Get<Button>("CloseCard").Click += delegate { Fold(); };
            win.Deactivated += delegate { if (expanded) Fold(); };
            win.PreviewKeyDown += (s,e) => {
                if (e.Key!=Key.Escape) return;
                if (charging) Dissipate(Now);
                else StopMotion();
                Fold();
            };
            WireMotion();
            ball.MouseRightButtonUp += delegate {
                StopMotion();
                Fold();
                if (tray != null) tray.ContextMenuStrip.Show(Forms.Cursor.Position);
            };
            win.Closed += delegate {
                timer.Stop();
                StopMotion();
                if (overlay != null) overlay.Close();
                if (tray != null) { tray.Visible = false; tray.ContextMenuStrip.Dispose(); tray.Dispose(); }
            };
            timer.Tick += delegate {
                bool resetDue = limits.Any(w => w.Expired && w.Reset.Value > lastAttempt);
                if (!busy && (DateTime.Now >= nextSync || resetDue)) Sync();
                else if (win.IsVisible) Draw(false);
            };
        }

        void Draw(bool force = true) {
            if (!force) {
                string key = String.Join("|", limits.Select(a => a.TimeLeft(!expanded)));
                if (key == drawn) return;
                drawn = key;
            } else drawn = null;
            var w = limits.OrderBy(a => a.Remaining).FirstOrDefault();
            bool valid = w != null && !w.Expired;
            int amount=valid ? w.Remaining : 0;
            if (amount!=paperAmount) {
                Get<Image>("Paper").Source=Ink.Art(true,amount);
                var figures=Get<Image>("Figures");
                figures.Width=amount==100?74:88;
                figures.Source=Ink.Lettering(amount);
                paperAmount=amount;
            }
            Get<Image>("Figures").Visibility=valid?Visibility.Visible:Visibility.Collapsed;
            percent.Opacity=valid?0:1;
            percent.Text = valid ? w.Remaining + "%" : busy ? "···" : "—";
            ball.ToolTip = (w == null ? "Codex 额度" : w.Label + " · " + ResetText(w)) +
                (error == null ? "" : "\n" + error) + "\n单击查看详情  ·  慢拖定位  ·  快甩反弹\n长按可蓄力，快甩出现箭头时松手发射";
            if (tray != null) {
                string label = w == null ? "额度" : error != null ? "上次剩余" : w.Label;
                string shortTime = error != null ? "同步失败" : w != null ? w.TimeLeft(true) : busy ? "同步中" : "暂无额度";
                string tip = "Codex " + label + " " + percent.Text + " · " + shortTime;
                if (tray.Text != tip) tray.Text = tip;
            }
            if (!expanded) return;
            Get<System.Windows.Shapes.Ellipse>("Status").Fill = Paint(error != null || busy ? Gray : Black);
            rows.ItemsSource = limits.Select(a => new {
                Label = a.Label, Value = a.Expired ? "待确认" : "剩余 " + a.Remaining + "%",
                Caption = a.Expired ? "待确认" : "剩余", Numerals = a.Expired ? null : Ink.Lettering(a.Remaining),
                Bar = a.Expired ? 0 : 2.66 * a.Remaining, Gradient = StrokeWash(),
                Reset = ResetText(a), Countdown = !a.Reset.HasValue ? "以 Codex 显示为准" :
                    a.Expired ? a.TimeLeft(false) : "还有 " + a.TimeLeft(false)
            }).ToList();
            warning.Text = error == null ? (limits.Length == 0 && !busy ? "当前账号未返回可用的额度信息。" : "") :
                (limits.Length > 0 ? "当前显示上次同步结果。" : "") + error;
            warning.Visibility = warning.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            lastSync.Text = synced == default(DateTime) ? "等待首次同步" :
                "上次同步  " + synced.ToString(synced.Date == DateTime.Today ? "HH:mm:ss" : "M/d HH:mm");
            refresh.IsEnabled = !busy;
            refresh.Content = busy ? "同步中…" : "立即刷新";
        }

        async void Sync() {
            if (busy) return;
            busy = true;
            lastAttempt = DateTime.Now;
            nextSync = lastAttempt.AddMinutes(1);
            Draw();
            try {
                limits = await Task.Run(readQuota);
                synced = DateTime.Now;
                error = null;
            } catch (FileNotFoundException) { error = "未找到 Codex，请检查安装。"; }
              catch (TimeoutException) { error = "查询超时，稍后自动重试。"; }
              catch (Exception) { error = "同步失败，请检查网络和 Codex 登录状态。"; }
            busy = false;
            Draw();
            if (expanded) Layout();
        }

        Matrix FromDevice() { return PresentationSource.FromVisual(win).CompositionTarget.TransformFromDevice; }
        Point MousePosition() {
            var m = Forms.Cursor.Position;
            return FromDevice().Transform(new Point(m.X,m.Y));
        }
        Rect WorkArea() {
            Matrix m = FromDevice();
            var r = Forms.Screen.FromPoint(new System.Drawing.Point((int)((x+52)/m.M11), (int)((y+52)/m.M22))).WorkingArea;
            return new Rect(m.Transform(new Point(r.Left,r.Top)), m.Transform(new Point(r.Right,r.Bottom)));
        }
        void Layout() {
            Rect r = WorkArea();
            x = Math.Max(r.Left, Math.Min(x,r.Right-Size));
            y = Math.Max(r.Top, Math.Min(y,r.Bottom-Size));
            card.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            double left = x, top = y, height = Size;
            if (expanded) {
                Draw();
                card.Measure(new Size(304,double.PositiveInfinity));
                height = card.DesiredSize.Height + 20;
                top = Math.Max(r.Top, Math.Min(y + (Size-height)/2, r.Bottom-height));
                bool toLeft = x - r.Left >= ExpandedWidth - Size;
                if (toLeft) left -= ExpandedWidth - Size;
                Canvas.SetLeft(card, toLeft ? 10 : Size);
            }
            Canvas.SetLeft(ball,x-left);
            Canvas.SetTop(ball,y-top);
            win.Width = expanded ? ExpandedWidth : Size;
            win.Height = height;
            win.Left = left;
            win.Top = top;
        }
        void Fold() { expanded = false; Layout(); }
        void Save() {
            if (settings==null) return;
            try {
                Directory.CreateDirectory(Path.GetDirectoryName(settings));
                File.WriteAllLines(settings, new[]{ Math.Round(x).ToString(), Math.Round(y).ToString(),
                    gravityMode.ToString() }, System.Text.Encoding.UTF8);
            } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        void DefaultPosition() {
            x = SystemParameters.WorkArea.Right - Size - 18;
            y = SystemParameters.WorkArea.Top + (SystemParameters.WorkArea.Height-Size)*0.63;
        }
        void Start() {
            DefaultPosition();
            if (File.Exists(settings)) {
                try {
                    string[] lines = File.ReadAllLines(settings, System.Text.Encoding.UTF8);
                    int a,b;
                    if (lines.Length >= 2 && int.TryParse(lines[0],out a) && int.TryParse(lines[1],out b)) { x=a; y=b; }
                    GravityMode mode;
                    if (lines.Length>=3 && Enum.TryParse(lines[2],out mode) && Enum.IsDefined(typeof(GravityMode),mode))
                        gravityMode=mode;
                } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            var menu = new Forms.ContextMenuStrip();
            menu.Items.Add("显示 / 隐藏悬浮球", null, delegate { Toggle(); });
            menu.Items.Add("立即刷新", null, delegate { Sync(); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            AddGravityMenu(menu);
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("恢复默认位置", null, delegate { StopMotion(); DefaultPosition(); win.Show(); Fold(); Save(); });
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("退出", null, delegate { win.Close(); });
            tray = new Forms.NotifyIcon {
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location),
                Text = "Codex 额度", ContextMenuStrip = menu, Visible = true
            };
            tray.MouseClick += (s,e) => { if (e.Button == Forms.MouseButtons.Left) Toggle(); };
            win.Left = x; win.Top = y;
            win.ShowActivated = false;
            win.Show();
            Layout();
            win.Dispatcher.BeginInvoke((Action)Sync);
            timer.Start();
            Microsoft.Win32.SystemEvents.DisplaySettingsChanged += delegate {
                win.Dispatcher.BeginInvoke((Action)delegate { StopMotion(); Layout(); });
            };
        }
        void AddGravityMenu(Forms.ContextMenuStrip menu) {
            var drop=menu.Items.Add("自由落下",null,delegate {
                StopMotion();
                win.Show();
                Fold();
                origin=Center;
                BeginMotion(Now);
                FreeFall(Now);
            });
            drop.Enabled=gravityMode!=GravityMode.Off;
            var gravity=new Forms.ToolStripMenuItem("重力效果");
            string[] labels={"仅甩出时生效","松手也下落","关闭重力"};
            foreach (GravityMode mode in Enum.GetValues(typeof(GravityMode))) {
                var option=new Forms.ToolStripMenuItem(labels[(int)mode]) {
                    Tag=mode, Checked=mode==gravityMode
                };
                option.Click+=delegate {
                    gravityMode=(GravityMode)option.Tag;
                    foreach (Forms.ToolStripMenuItem item in gravity.DropDownItems)
                        item.Checked=item==option;
                    drop.Enabled=gravityMode!=GravityMode.Off;
                    Save();
                };
                gravity.DropDownItems.Add(option);
            }
            menu.Items.Add(gravity);
        }
        void Toggle() {
            if (win.IsVisible) { StopMotion(); Fold(); win.Hide(); }
            else { win.Show(); Layout(); Draw(); }
        }

        [STAThread]
        public static int Main(string[] args) {
            if (args.Length > 0 && args[0] == "--test") return Test();
            using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CodexQuotaOrb_Show")) {
                bool first;
                using (var mutex = new Mutex(true, @"Local\CodexQuotaOrb_App", out first)) {
                    if (!first) { signal.Set(); return 0; }
                    var app = new Application();
                    var orb = new Orb();
                    orb.Start();
                    var handle = ThreadPool.RegisterWaitForSingleObject(signal, delegate {
                        app.Dispatcher.BeginInvoke((Action)delegate { orb.StopMotion(); orb.win.Show(); orb.Layout(); orb.win.Activate(); });
                    },null,Timeout.Infinite,false);
                    app.Run();
                    handle.Unregister(null);
                }
            }
            return 0;
        }
    }
}
