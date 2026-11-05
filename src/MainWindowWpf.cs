using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace PclTools
{
    // ======================================================================
    //  PCL 风格主题色（HSL，与 PCL 的 ModSecret.ThemeRefresh 一致）
    // ======================================================================
    internal static class PclTheme
    {
        public static int ThemeId = 0;
        public static int Hue = 210, Sat = 85, LightAdjust = 0;
        public static int D0 = -10, D1 = 0, D2 = 10;   // 标题栏渐变三段的色相偏移
        public static bool Zebra = false;              // 主题 12 滑稽彩：四段跳色
        public static bool Mono = false;               // 主题 5 玄素黑：饱和度不随主题色变

        /// <summary>所有"跟随主题色"的界面元素在刷新时回调这里重设颜色。</summary>
        public static readonly List<Action> Hooks = new List<Action>();

        public static void Track(Action a)
        {
            Hooks.Add(a);
            try { a(); } catch { }
        }

        public static void NotifyRefresh()
        {
            foreach (Action a in Hooks.ToArray())
            {
                try { a(); } catch { }
            }
        }

        public static void Load(string pclExe)
        {
            int[] v;
            try { v = Core.ReadThemeSettings(pclExe); }
            catch { v = new int[] { 0, 180, 80, 20, 90 }; }
            Apply(v);
        }

        /// <summary>按 PCL 的 ModSecret.ThemeRefresh 规则把主题 id 换算成 HSL。</summary>
        public static void Apply(int[] v)
        {
            int id = v[0];
            ThemeId = id;
            Zebra = false;
            Mono = false;
            switch (id)
            {
                case 10: Hue = 5; Sat = 70; LightAdjust = -5; break;
                case 9: Hue = 25; Sat = 75; LightAdjust = 5; break;
                case 4: Hue = 35; Sat = 30; LightAdjust = 0; break;
                case 8: Hue = 50; Sat = 65; LightAdjust = 10; break;
                case 3: Hue = 75; Sat = 50; LightAdjust = 0; break;
                case 2: Hue = 130; Sat = 40; LightAdjust = 0; break;
                case 42: Hue = 225; Sat = 60; LightAdjust = -15; break;
                case 1: Hue = 180; Sat = 50; LightAdjust = 0; break;
                case 0: Hue = 210; Sat = 85; LightAdjust = 0; break;
                case 5: Hue = 225; Sat = 10; LightAdjust = -20; Mono = true; break;
                case 11: Hue = 230; Sat = 60; LightAdjust = -5; break;
                case 7: Hue = 285; Sat = 50; LightAdjust = 0; break;
                case 13: Hue = 290; Sat = 50; LightAdjust = 0; break;
                case 6: Hue = 345; Sat = 70; LightAdjust = 15; break;
                case 12: Zebra = true; Hue = 210; Sat = 85; LightAdjust = 0; break;
                case 14:
                    Hue = v[1]; Sat = v[2]; LightAdjust = v[3] - 20;
                    break;
                default: Hue = 210; Sat = 85; LightAdjust = 0; break;
            }
            D0 = -10; D1 = 0; D2 = 10;
            if (id == 2) { D0 = 5; D1 = -5; D2 = 5; }
            else if (id == 13) { D0 = -30; D1 = 10; D2 = 50; }
            NotifyRefresh();
        }

        public static Color FromHsl(double h, double s, double l)
        {
            h = ((h % 360) + 360) % 360;
            s = Math.Max(0, Math.Min(100, s)) / 100.0;
            l = Math.Max(0, Math.Min(100, l)) / 100.0;
            double c = (1 - Math.Abs(2 * l - 1)) * s;
            double x = c * (1 - Math.Abs((h / 60.0) % 2 - 1));
            double m = l - c / 2;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; }
            else if (h < 120) { r = x; g = c; }
            else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; }
            else if (h < 300) { r = x; b = c; }
            else { r = c; b = x; }
            return Color.FromRgb(
                (byte)Math.Round(Math.Max(0, Math.Min(1, r + m)) * 255),
                (byte)Math.Round(Math.Max(0, Math.Min(1, g + m)) * 255),
                (byte)Math.Round(Math.Max(0, Math.Min(1, b + m)) * 255));
        }

        public static Color Main { get { return FromHsl(Hue, Sat, 45 + LightAdjust); } }
        public static Color MainHover { get { return FromHsl(Hue, Sat, 50 + LightAdjust); } }
        public static Color MainPress { get { return FromHsl(Hue, Sat, 40 + LightAdjust); } }
        public static Color Light { get { return FromHsl(Hue, Sat, 96); } }

        /// <summary>标题栏渐变，与 PCL 的 ThemeRefreshMain 对齐。</summary>
        public static LinearGradientBrush TitleGradient()
        {
            var g = new LinearGradientBrush();
            g.StartPoint = new Point(0, 0);
            g.EndPoint = new Point(1, 0);
            if (Zebra)
            {
                g.GradientStops.Add(new GradientStop(FromHsl(Hue - 21, 53, 48), 0.0));
                g.GradientStops.Add(new GradientStop(FromHsl(Hue - 7, 47, 54), 0.5));
                g.GradientStops.Add(new GradientStop(FromHsl(Hue + 7, 47, 54), 0.5));
                g.GradientStops.Add(new GradientStop(FromHsl(Hue + 21, 53, 48), 1.0));
            }
            else if (Mono)
            {
                g.GradientStops.Add(new GradientStop(FromHsl(Hue - 25, 15, 48), 0.0));
                g.GradientStops.Add(new GradientStop(FromHsl(Hue, 15, 54), 0.5));
                g.GradientStops.Add(new GradientStop(FromHsl(Hue + 25, 15, 48), 1.0));
            }
            else
            {
                g.GradientStops.Add(new GradientStop(FromHsl(Hue + D0, Sat, 48 + LightAdjust), 0.0));
                g.GradientStops.Add(new GradientStop(FromHsl(Hue + D1, Sat, 54 + LightAdjust), 0.5));
                g.GradientStops.Add(new GradientStop(FromHsl(Hue + D2, Sat, 48 + LightAdjust), 1.0));
            }
            g.Freeze();
            return g;
        }

        public static SolidColorBrush Brush(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }

    internal class PclRow
    {
        public string A { get; set; }
        public string B { get; set; }
        public string C { get; set; }
    }

    internal class ThemeRow
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }
        public string Desc { get; set; }
        public int ThemeId { get; set; }
    }

    // ======================================================================
    //  主窗口（PCL 风格：无边框圆角 + 渐变顶栏 + 页面切换动画）
    // ======================================================================
    internal class MainWindow : Window
    {
        private TextBox txtIdentify;
        private TextBox txtFeatures;
        private TextBox txtCode;
        private TextBox logBox;
        private CheckBox chkSetTheme;
        private TextBlock labPcl;
        private KeyData key;
        private string identify = "";
        private string pclExe;
        private bool busy;

        private Grid pageHost;
        private Grid[] pages;        private Border[] navs;
        private TextBlock[] navTexts;
        private int currentPage = -1;

        private TextBlock labPclPath;
        private TextBlock labPclVersion;
        private TextBlock labPatchState;
        private DataGrid lvPatches;
        private Button btnUnlock;
        private Button btnRestore;
        private Button btnRefreshPatch;
        private Button btnRestoreUpdate;
        private Button btnHideTheme42;

        private DataGrid lvThemes;
        private TextBlock labThemeNow;

        // 自定义主题颜色
        private Slider sldHue, sldSat, sldLight, sldDelta;
        private TextBlock labHue, labSat, labLight, labDelta;
        private bool suppressColorEvent;
        private DateTime lastColorWrite = DateTime.MinValue;

        // 外观设置页
        private ListBox lvBg;
        private TextBlock labBgInfo;
        private System.IO.FileSystemWatcher iniWatcher;

        // 今日人品页
        private TextBox txtJrrpIdentify;
        private TextBox txtJrrpTarget;
        private TextBox txtJrrpStart;
        private TextBox txtJrrpDate;
        private TextBox txtJrrpOut;
        private TextBox txtJrrpOut2;

        private static readonly Color TextDark = Color.FromRgb(28, 28, 28);
        private static readonly Color TextGray = Color.FromRgb(88, 88, 88);
        private static readonly Color BorderGray = Color.FromRgb(224, 224, 224);

        public MainWindow()
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Width = 900;
            Height = 730;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ResizeMode = ResizeMode.NoResize;
            FontFamily = new FontFamily("Microsoft YaHei UI");
            FontSize = 14;
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
            Title = "PCL Tools";

            pclExe = Core.FindPclExe();
            PclTheme.Load(pclExe);

            var root = new Border
            {
                CornerRadius = new CornerRadius(8),
                Background = PclTheme.Brush(Color.FromRgb(245, 245, 245)),
                Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 3, Opacity = 0.35, Direction = 270 }
            };
            Content = root;

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(48) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(132) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(24) });
            root.Child = grid;

            var title = BuildTitleBar();
            Grid.SetRow(title, 0);
            grid.Children.Add(title);

            pageHost = new Grid { Margin = new Thickness(16, 8, 16, 8) };
            Grid.SetRow(pageHost, 1);
            grid.Children.Add(pageHost);

            var logCard = BuildLogCard();
            Grid.SetRow(logCard, 2);
            grid.Children.Add(logCard);

            labPcl = new TextBlock { Foreground = PclTheme.Brush(TextGray), FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
            var bottomBar = new Grid { Margin = new Thickness(18, 0, 18, 0) };
            bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bottomBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(labPcl, 0);
            bottomBar.Children.Add(labPcl);

            var bottomLinks = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var labVer = new TextBlock { Text = "v" + UpdateKit.CurrentVersion, FontSize = 11, Foreground = PclTheme.Brush(TextGray), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 2, 0) };
            bottomLinks.Children.Add(labVer);
            bottomLinks.Children.Add(MakeLink("检查更新", delegate { CheckUpdate(); }));
            bottomLinks.Children.Add(MakeLink("官网", delegate { try { UpdateKit.OpenUrl(UpdateKit.Site); } catch (Exception ex) { Log(ex.Message); } }));
            Grid.SetColumn(bottomLinks, 1);
            bottomBar.Children.Add(bottomLinks);

            Grid.SetRow(bottomBar, 3);
            grid.Children.Add(bottomBar);

            PclTheme.Track(RefreshNavColors);
            BuildPages();

            Loaded += delegate
            {
                key = Core.LoadOrCreateKey();
                Identify();
                pclExe = Core.FindPclExe();
                PclTheme.Load(pclExe);
                UpdatePclInfo();
                RefreshThemeList();
                RefreshPatchState();
                JrrpInit();
                StartIniWatcher();
                Log("本机签名公钥：" + key.PubB64);
                Log("提示：PCL 官方土豆码由官方私钥签发，本工具使用自有密钥（详见 README）。");
            };
        }

        // ---------------- 顶栏 ----------------
        private UIElement BuildTitleBar()
        {
            var title = new Border { CornerRadius = new CornerRadius(8, 8, 0, 0) };
            PclTheme.Track(delegate { title.Background = PclTheme.TitleGradient(); });
            title.MouseLeftButtonDown += delegate { try { DragMove(); } catch { } };

            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            title.Child = g;

            var logo = new TextBlock
            {
                Text = "PCL Tools",
                Foreground = Brushes.White,
                FontSize = 19,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(18, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            g.Children.Add(logo);

            var navPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(30, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(navPanel, 1);
            string[] names = { "下载解锁", "主题列表", "土豆码", "今日人品", "外观设置" };
            navs = new Border[names.Length];
            navTexts = new TextBlock[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                int idx = i;
                var nb = new Border
                {
                    CornerRadius = new CornerRadius(15),
                    Height = 30,
                    Margin = new Thickness(3, 0, 3, 0),
                    Padding = new Thickness(15, 0, 15, 0),
                    Background = Brushes.Transparent,
                    Cursor = Cursors.Hand
                };
                var tb = new TextBlock { Text = names[i], Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
                nb.Child = tb;
                nb.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
                nb.MouseLeftButtonUp += delegate { SwitchPage(idx); };
                nb.MouseEnter += delegate { if (!nb.Tag.Equals("sel")) nb.Background = new SolidColorBrush(Color.FromArgb(36, 255, 255, 255)); };
                nb.MouseLeave += delegate { if (!nb.Tag.Equals("sel")) nb.Background = Brushes.Transparent; };
                navPanel.Children.Add(nb);
                navs[i] = nb;
                navTexts[i] = tb;
            }
            g.Children.Add(navPanel);

            var btnPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
            Grid.SetColumn(btnPanel, 2);
            btnPanel.Children.Add(MakeTitleButton(0));
            btnPanel.Children.Add(MakeTitleButton(1));
            g.Children.Add(btnPanel);

            return title;
        }

        private UIElement MakeTitleButton(int kind)
        {
            var b = new Border
            {
                Width = 40,
                Height = 40,
                Background = Brushes.Transparent,
                Cursor = Cursors.Hand,
                CornerRadius = new CornerRadius(4),
                Margin = new Thickness(2, 0, 0, 0)
            };
            var canvas = new Canvas { Width = 40, Height = 40 };
            if (kind == 0)
            {
                canvas.Children.Add(new System.Windows.Shapes.Line { X1 = 14, Y1 = 20, X2 = 26, Y2 = 20, Stroke = Brushes.White, StrokeThickness = 1.4 });
            }
            else
            {
                canvas.Children.Add(new System.Windows.Shapes.Line { X1 = 14, Y1 = 14, X2 = 26, Y2 = 26, Stroke = Brushes.White, StrokeThickness = 1.4 });
                canvas.Children.Add(new System.Windows.Shapes.Line { X1 = 26, Y1 = 14, X2 = 14, Y2 = 26, Stroke = Brushes.White, StrokeThickness = 1.4 });
            }
            b.Child = canvas;
            b.MouseEnter += delegate
            {
                b.Background = kind == 1
                    ? new SolidColorBrush(Color.FromRgb(0xE8, 0x11, 0x23))
                    : new SolidColorBrush(Color.FromArgb(46, 255, 255, 255));
            };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            if (kind == 0) b.MouseLeftButtonUp += delegate { WindowState = WindowState.Minimized; };
            else b.MouseLeftButtonUp += delegate { Close(); };
            return b;
        }

        private void RefreshNavColors()
        {
            for (int i = 0; i < navTexts.Length; i++)
            {
                bool sel = navs[i].Tag != null && navs[i].Tag.ToString() == "sel";
                navTexts[i].Foreground = sel ? PclTheme.Brush(PclTheme.Main) : Brushes.White;
            }
        }

        // ---------------- 页面切换（滑入 + 淡入，参考 PCL 的 AaX/AaOpacity） ----------------
        private void SwitchPage(int index)
        {
            if (index < 0 || index >= pages.Length || pages[index] == null) return;
            if (index == currentPage) return;
            if (currentPage >= 0) pages[currentPage].Visibility = Visibility.Collapsed;
            currentPage = index;
            for (int i = 0; i < navs.Length; i++)
            {
                bool sel = (i == index);
                navs[i].Tag = sel ? "sel" : "";
                navs[i].Background = sel ? new SolidColorBrush(Color.FromArgb(245, 255, 255, 255)) : Brushes.Transparent;
                navTexts[i].Foreground = sel ? PclTheme.Brush(PclTheme.Main) : Brushes.White;
                navTexts[i].FontWeight = sel ? FontWeights.Bold : FontWeights.Normal;
            }
            var page = pages[index];
            page.Visibility = Visibility.Visible;
            page.Opacity = 0;
            var tt = new TranslateTransform(26, 0);
            page.RenderTransform = tt;
            var animX = new DoubleAnimation(26, 0, TimeSpan.FromMilliseconds(170));
            animX.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
            var animO = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(170));
            tt.BeginAnimation(TranslateTransform.XProperty, animX);
            page.BeginAnimation(UIElement.OpacityProperty, animO);
        }

        // ---------------- 页面构建 ----------------
        private void BuildPages()
        {
            pages = new Grid[5];
            for (int i = 0; i < 5; i++)
            {
                pages[i] = new Grid { Visibility = Visibility.Collapsed };
                pageHost.Children.Add(pages[i]);
            }
            BuildDownloadPage(pages[0]);
            BuildThemePage(pages[1]);
            BuildPotatoPage(pages[2]);
            BuildJrrpPage(pages[3]);
            BuildAppearancePage(pages[4]);
            SwitchPage(0);
        }

        private UIElement BuildDownloadPage(Grid page)
        {
            var sp = new StackPanel();

            var g1 = new Grid();
            g1.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g1.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g1.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            labPclPath = new TextBlock { Text = "（未找到）", Foreground = PclTheme.Brush(TextDark), TextTrimming = TextTrimming.CharacterEllipsis };
            labPclVersion = new TextBlock { Foreground = PclTheme.Brush(TextGray), Margin = new Thickness(0, 5, 0, 0) };
            labPatchState = new TextBlock { Foreground = PclTheme.Brush(TextGray), Margin = new Thickness(0, 3, 0, 0) };
            g1.Children.Add(labPclPath);
            Grid.SetRow(labPclVersion, 1); g1.Children.Add(labPclVersion);
            Grid.SetRow(labPatchState, 2); g1.Children.Add(labPatchState);
            var btnBrowse = MakeButton("指定 PCL…", false, delegate { BrowsePcl(); });
            btnBrowse.HorizontalAlignment = HorizontalAlignment.Left;
            btnBrowse.Margin = new Thickness(0, 8, 0, 0);
            var row3 = new StackPanel { Orientation = Orientation.Horizontal };
            row3.Children.Add(btnBrowse);
            Grid.SetRow(row3, 3);
            g1.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g1.Children.Add(row3);
            sp.Children.Add(MakeCard("PCL 主程序", g1));

            lvPatches = MakeDataGrid(new[] { "功能", "说明", "状态" }, new[] { 160, 560, 90 }, new[] { "A", "B", "C" });
            lvPatches.Height = 188;
            sp.Children.Add(MakeCard("补丁状态（恢复 PCL 2.99 于 2026-10-20 关闭的下载 / 安装功能）", lvPatches));

            var bp = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
            btnUnlock = MakeButton("一键解锁全部下载功能", true, delegate { DoUnlock(); });
            btnRestore = MakeButton("还原原版 PCL", false, delegate { DoRestore(); });
            btnRefreshPatch = MakeButton("刷新状态", false, delegate { RefreshPatchState(); });
            btnRestoreUpdate = MakeButton("恢复自动更新", false, delegate { DoRestoreUpdate(); });
            bp.Children.Add(btnUnlock);
            bp.Children.Add(btnRestore);
            bp.Children.Add(btnRefreshPatch);
            bp.Children.Add(btnRestoreUpdate);
            sp.Children.Add(bp);


            sp.Children.Add(new TextBlock
            {
                Text = "说明：解锁会先备份原版 exe（backup\\Plain Craft Launcher 2.exe.bak），可随时还原；同时禁用 PCL 自更新，避免补丁版被官方版覆盖。请仅在个人设备上使用。",
                TextWrapping = TextWrapping.Wrap,
                Foreground = new SolidColorBrush(Color.FromRgb(150, 96, 30)),
                Margin = new Thickness(2, 10, 0, 0),
                FontSize = 12
            });

            page.Children.Add(WrapScroll(sp));
            return null;
        }

        private UIElement BuildThemePage(Grid page)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = "PCL 内置 15 个可选主题，以及隐藏的“星空蓝（Id 42）”。点下方「把星空蓝加入 PCL 设置列表」可在 PCL 设置 → 个性化中生成第 16 个按钮（排在自定义前），也可以直接在这里应用主题。",
                TextWrapping = TextWrapping.Wrap,
                Foreground = PclTheme.Brush(TextDark),
                Margin = new Thickness(2, 0, 0, 8)
            });

            lvThemes = MakeDataGrid(new[] { "Id", "主题", "类型", "说明" }, new[] { 50, 120, 100, 570 }, new[] { "Id", "Name", "Kind", "Desc" });
            lvThemes.Height = 268;
            sp.Children.Add(lvThemes);

            labThemeNow = new TextBlock { Foreground = PclTheme.Brush(TextGray), Margin = new Thickness(2, 6, 0, 8) };
            sp.Children.Add(labThemeNow);

            var bp = new WrapPanel();
            bp.Children.Add(MakeButton("应用选中主题", true, delegate { ApplySelectedTheme(); }));
            var btn42 = MakeButton("一键启用星空蓝（42）", true, delegate { ApplyTheme(42); });
            btn42.ToolTip = "生命、宇宙以及一切的终极答案...";
            bp.Children.Add(btn42);
            bp.Children.Add(MakeButton("解锁全部隐藏主题", false, delegate { UnlockAllThemes(); }));
            bp.Children.Add(MakeButton("揭示极客蓝答案", false, delegate { RevealPuzzle(); }));
            sp.Children.Add(bp);

            var bpLock = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
            bpLock.Children.Add(MakeButton("锁定选中主题", false, delegate { LockSelectedTheme(); }));
            bpLock.Children.Add(MakeButton("解锁选中主题", false, delegate { UnlockSelectedTheme(); }));
            bpLock.Children.Add(MakeButton("一键锁定所有主题", false, delegate { LockAllThemes(); }));
            sp.Children.Add(bpLock);

            sp.Children.Add(new TextBlock
            {
                Text = "锁定 = 把主题从 PCL 的解锁集合（UiLauncherThemeHide2）里移除，PCL 重启后该主题回到隐藏状态；"
                       + "只支持普通隐藏主题 5、6、7、9–13。秋仪金（8）看 Rank 等级、自定义（14）看已解锁数量、星空蓝（42）恒为解锁、0–4 是默认主题，都不在锁定范围。",
                TextWrapping = TextWrapping.Wrap,
                Foreground = PclTheme.Brush(TextGray),
                Margin = new Thickness(2, 6, 0, 0),
                FontSize = 12
            });

            var bp2 = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            var btnAdd42 = MakeButton("把星空蓝加入 PCL 设置列表（第 16 个按钮）", true, delegate { DoInjectThemeButton(); });
            btnAdd42.ToolTip = "生命、宇宙以及一切的终极答案...";
            var btnDel42 = MakeButton("从 PCL 设置列表删除星空蓝按钮", false, delegate { DoHideTheme42(); });
            btnDel42.ToolTip = "撤销第 16 个“星空蓝”按钮，恢复成 PCL 官方的 15 个主题按钮（需退出 PCL）";
            bp2.Children.Add(btnAdd42);
            bp2.Children.Add(btnDel42);
            sp.Children.Add(bp2);

            sp.Children.Add(new TextBlock
            {
                Text = "「加入」会在 PCL 主程序里生成第 16 个“星空蓝”单选按钮，「删除」则把它撤掉、恢复官方的 15 个（两步都需要先退出 PCL，可随时还原）。",
                TextWrapping = TextWrapping.Wrap,
                Foreground = PclTheme.Brush(TextGray),
                Margin = new Thickness(2, 6, 0, 0),
                FontSize = 12
            });

            sldHue = CreateSlider(0, 360, out labHue);
            sldSat = CreateSlider(0, 100, out labSat);
            sldLight = CreateSlider(0, 40, out labLight);
            sldDelta = CreateSlider(0, 180, out labDelta);
            sldHue.ValueChanged += delegate { OnCustomColorChanged(false); };
            sldSat.ValueChanged += delegate { OnCustomColorChanged(false); };
            sldLight.ValueChanged += delegate { OnCustomColorChanged(false); };
            sldDelta.ValueChanged += delegate { OnCustomColorChanged(false); };
            LoadCustomColorFromIni(false);

            // 自定义主题（14）颜色
            var cg = new Grid();
            cg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            cg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            int row = 0;
            Action<string, Slider, TextBlock> addRow = delegate(string label, Slider s, TextBlock v)
            {
                cg.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var tb = new TextBlock { Text = label, Width = 76, VerticalAlignment = VerticalAlignment.Center, Foreground = PclTheme.Brush(TextDark), Margin = new Thickness(0, 4, 8, 4) };
                Grid.SetRow(tb, row); Grid.SetColumn(tb, 0); cg.Children.Add(tb);
                Grid.SetRow(s, row); Grid.SetColumn(s, 1); cg.Children.Add(s);
                v.Width = 44; v.TextAlignment = TextAlignment.Right; v.VerticalAlignment = VerticalAlignment.Center;
                v.Foreground = PclTheme.Brush(TextGray); v.Margin = new Thickness(8, 0, 0, 0);
                Grid.SetRow(v, row); Grid.SetColumn(v, 2); cg.Children.Add(v);
                row++;
            };
            addRow("色相", sldHue, labHue);
            addRow("饱和度", sldSat, labSat);
            addRow("亮度", sldLight, labLight);
            addRow("色相偏移", sldDelta, labDelta);

            var cr = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            var btnApplyColor = MakeButton("写入自定义颜色", true, delegate { ApplyCustomColor(true); });
            btnApplyColor.ToolTip = "写入 PCL 的自定义主题设置；PCL 正在运行时会立刻套用";
            var btnSyncColor = MakeButton("从 PCL 读回", false, delegate { LoadCustomColorFromIni(true); });
            cr.Children.Add(btnApplyColor);
            cr.Children.Add(btnSyncColor);
            Grid.SetRow(cr, row); Grid.SetColumnSpan(cr, 3);
            cg.Children.Add(cr);

            sp.Children.Add(MakeCard("自定义主题（14）的颜色", cg));
            sp.Children.Add(new TextBlock
            {
                Text = "这四项就是 PCL「设置 → 个性化 → 自定义」里的那四个滑块。拖动即可预览本工具的颜色；点「写入自定义颜色」会存进 PCL，PCL 正在运行时还会通过界面自动化立刻套用。",
                TextWrapping = TextWrapping.Wrap,
                Foreground = PclTheme.Brush(TextGray),
                Margin = new Thickness(2, 8, 0, 0),
                FontSize = 12
            });

            page.Children.Add(WrapScroll(sp));
            return null;
        }

        private UIElement BuildPotatoPage(Grid page)
        {
            var sp = new StackPanel();

            // 1. 识别码
            var g1 = new Grid();
            g1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            txtIdentify = new TextBox { IsReadOnly = true, FontFamily = new FontFamily("Consolas"), FontSize = 15, Foreground = PclTheme.Brush(TextDark), BorderBrush = new SolidColorBrush(Color.FromRgb(190, 190, 190)), Width = 320, Height = 30, Padding = new Thickness(6, 2, 6, 2), VerticalContentAlignment = VerticalAlignment.Center, Text = "（未探测）" };
            var btnRe = MakeButton("重新探测", false, delegate { Identify(); });
            btnRe.Margin = new Thickness(10, 0, 0, 0);
            var btnCopy = MakeButton("复制", false, delegate { TryClipboard(txtIdentify.Text); });
            btnCopy.Margin = new Thickness(8, 0, 0, 0);
            g1.Children.Add(txtIdentify);
            Grid.SetColumn(btnRe, 1); g1.Children.Add(btnRe);
            Grid.SetColumn(btnCopy, 2); g1.Children.Add(btnCopy);
            sp.Children.Add(MakeCard("1. 本机识别码", g1));

            // 2. 土豆码
            var g2 = new Grid();
            g2.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g2.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g2.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g2.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var lf = new TextBlock { Text = "解锁特性（英文逗号分隔）", Foreground = PclTheme.Brush(TextDark) };
            g2.Children.Add(lf);
            var rowF = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 0) };
            txtFeatures = new TextBox { Text = "Rank23,Update,Theme9", Width = 430, Height = 30, FontFamily = new FontFamily("Consolas"), FontSize = 14, Foreground = PclTheme.Brush(TextDark), BorderBrush = new SolidColorBrush(Color.FromRgb(190, 190, 190)), Padding = new Thickness(6, 2, 6, 2), VerticalContentAlignment = VerticalAlignment.Center };
            var hint = new TextBlock { Text = "Theme8=秋仪金，Theme9=活跃橙", Foreground = PclTheme.Brush(TextGray), FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            rowF.Children.Add(txtFeatures);
            rowF.Children.Add(hint);
            Grid.SetRow(rowF, 1); g2.Children.Add(rowF);
            var rowB = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            rowB.Children.Add(MakeButton("计算并复制", true, delegate { Generate(); }));
            rowB.Children.Add(MakeButton("校验一个土豆码", false, delegate { VerifyDialog(); }));
            Grid.SetRow(rowB, 2); g2.Children.Add(rowB);
            txtCode = new TextBox { IsReadOnly = true, Height = 58, Margin = new Thickness(0, 8, 0, 0), FontFamily = new FontFamily("Consolas"), FontSize = 12, Foreground = PclTheme.Brush(TextDark), BorderBrush = new SolidColorBrush(Color.FromRgb(190, 190, 190)), Padding = new Thickness(6, 4, 6, 4), TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Background = new SolidColorBrush(Color.FromRgb(250, 250, 250)) };
            Grid.SetRow(txtCode, 3); g2.Children.Add(txtCode);
            sp.Children.Add(MakeCard("2. 计算土豆码", g2));

            // 3. 解锁活跃橙
            var g3 = new StackPanel();
            var rowU = new StackPanel { Orientation = Orientation.Horizontal };
            var btnUnlockTheme = MakeButton("① 直接解锁（免补丁，立即生效）", true, delegate { UnlockDirect(); });
            chkSetTheme = new CheckBox { Content = "同时把主题切换为活跃橙", IsChecked = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            rowU.Children.Add(btnUnlockTheme);
            rowU.Children.Add(chkSetTheme);
            g3.Children.Add(rowU);
            g3.Children.Add(new TextBlock { Text = "② 让上面算出的土豆码被本机 PCL 接受（替换内置验证公钥，官方码将失效，可一键还原）", Foreground = new SolidColorBrush(Color.FromRgb(150, 96, 30)), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 6) });
            var rowK = new StackPanel { Orientation = Orientation.Horizontal };
            rowK.Children.Add(MakeButton("② 安装本机公钥", false, delegate { InstallKey(); }));
            rowK.Children.Add(MakeButton("还原原版公钥", false, delegate { RestoreKey(); }));
            g3.Children.Add(rowK);
            g3.Children.Add(new TextBlock { Text = "提示：PCL 的土豆码是 ECDSA P-256 签名，官方码必须由官方私钥签发。本工具的两种路径都能让活跃橙真正可用，详见 README。安装本机公钥后，官方签发的新土豆码将不再被接受。", Foreground = PclTheme.Brush(TextGray), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), FontSize = 12 });
            sp.Children.Add(MakeCard("3. 解锁活跃橙（主题 9）", g3));

            page.Children.Add(WrapScroll(sp));
            return null;
        }

        // ---------------- 外观设置 ----------------
        private UIElement BuildAppearancePage(Grid page)
        {
            var sp = new StackPanel();

            sp.Children.Add(new TextBlock
            {
                Text = "PCL 的背景图来自 PCL\\Pictures 文件夹：它会在每次启动、或者你在「设置 → 个性化」里点随机背景按钮时，随机挑一张。把图片放进来就能用，这一页负责管理这个文件夹。",
                TextWrapping = TextWrapping.Wrap,
                Foreground = PclTheme.Brush(TextDark),
                Margin = new Thickness(2, 0, 0, 8)
            });

            var body = new Grid();
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            body.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            labBgInfo = new TextBlock { Foreground = PclTheme.Brush(TextGray), Margin = new Thickness(0, 0, 0, 6) };
            body.Children.Add(labBgInfo);

            lvBg = new ListBox { Height = 232, FontSize = 13 };
            lvBg.SelectionMode = SelectionMode.Single;
            Grid.SetRow(lvBg, 1);
            body.Children.Add(lvBg);

            var bp = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            var btnAdd = MakeButton("添加图片…", true, delegate { AddBackgroundImage(); });
            btnAdd.ToolTip = "复制到 PCL\\Pictures，重名自动加序号";
            var btnDel = MakeButton("删除选中", false, delegate { DeleteBackgroundImage(); });
            var btnOpen = MakeButton("打开文件夹", false, delegate { OpenBackgroundFolder(); });
            var btnApply = MakeButton("让 PCL 立刻换一张", false, delegate { RefreshPclBackground(); });
            btnApply.ToolTip = "PCL 正在运行时，通过界面自动化点一下它的随机背景按钮";
            bp.Children.Add(btnAdd);
            bp.Children.Add(btnDel);
            bp.Children.Add(btnOpen);
            bp.Children.Add(btnApply);
            Grid.SetRow(bp, 2);
            body.Children.Add(bp);

            sp.Children.Add(MakeCard("PCL 背景图", body));
            sp.Children.Add(new TextBlock
            {
                Text = "支持 png / jpg / jpeg / bmp / gif / webp；PCL 只认文件本身，不会管分辨率——建议 1920×1080 以上。删除后 PCL 下次启动就不会再挑到它。",
                TextWrapping = TextWrapping.Wrap,
                Foreground = PclTheme.Brush(TextGray),
                Margin = new Thickness(2, 10, 0, 0),
                FontSize = 12
            });
            page.Children.Add(WrapScroll(sp));
            RefreshBackgroundList();
            return null;
        }

        private void RefreshBackgroundList()
        {
            if (lvBg == null) return;
            string pcl = pclExe ?? Core.FindPclExe();
            if (pcl == null)
            {
                if (labBgInfo != null) labBgInfo.Text = "还没指定 PCL 主程序。";
                return;
            }
            string dir = Core.PicturesDir(pcl);
            string[] files = Core.ListBackgrounds(pcl);
            lvBg.Items.Clear();
            foreach (string f in files) lvBg.Items.Add(Path.GetFileName(f));
            if (labBgInfo != null)
                labBgInfo.Text = "文件夹：" + dir + "（" + files.Length + " 张图片）";
        }

        private void AddBackgroundImage()
        {
            string pcl = pclExe ?? Core.FindPclExe();
            if (pcl == null) { Log("还没找到 PCL 主程序。"); return; }
            var dlg = new Microsoft.Win32.OpenFileDialog();
            dlg.Title = "选择背景图片";
            dlg.Filter = "图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp|所有文件|*.*";
            dlg.Multiselect = true;
            if (dlg.ShowDialog(this) != true) return;
            int n = 0;
            foreach (string f in dlg.FileNames)
            {
                try { Core.AddBackground(pcl, f); n++; }
                catch (Exception ex) { Log("添加失败：" + Path.GetFileName(f) + " — " + ex.Message); }
            }
            RefreshBackgroundList();
            Log("已添加 " + n + " 张背景图到 PCL\\Pictures。");
        }

        private void DeleteBackgroundImage()
        {
            string pcl = pclExe ?? Core.FindPclExe();
            if (pcl == null || lvBg == null) return;
            string sel = lvBg.SelectedItem as string;
            if (sel == null) { Log("先在列表里选一张图片。"); return; }
            string path = Path.Combine(Core.PicturesDir(pcl), sel);
            try
            {
                File.Delete(path);
                RefreshBackgroundList();
                Log("已删除背景图：" + sel);
            }
            catch (Exception ex) { Log("删除失败：" + ex.Message); }
        }

        private void OpenBackgroundFolder()
        {
            string pcl = pclExe ?? Core.FindPclExe();
            if (pcl == null) return;
            string dir = Core.PicturesDir(pcl);
            try
            {
                Directory.CreateDirectory(dir);
                System.Diagnostics.Process.Start("explorer.exe", "\"" + dir + "\"");
            }
            catch (Exception ex) { Log("打开文件夹失败：" + ex.Message); }
        }

        private void RefreshPclBackground()
        {
            if (PclBridge.Running && PclBridge.RefreshBackground())
            {
                Log("已通知 PCL 换一张背景图。");
                return;
            }
            Log(PclBridge.Running
                ? "PCL 正在运行，但没能点到它的随机背景按钮；可以在 PCL「设置 → 个性化」里手动点一下。"
                : "PCL 没在运行。图片已经放进文件夹，下次启动 PCL 会随机用到。");
        }
        private UIElement BuildJrrpPage(Grid page)
        {
            var sp = new StackPanel();

            sp.Children.Add(new TextBlock
            {
                Text = "PCL 的「今日人品」由「日期 + 识别码」散列得到，取值 0–100。这里可以反向枚举：给定人品值，找出下一次出现该值的日期；也可以给定日期，算出当天的人品值。算法与 PCL 2.99 的 PageOtherTest.Jrrp() 逐行一致（人品 100 可解锁欧皇彩）。",
                TextWrapping = TextWrapping.Wrap,
                Foreground = PclTheme.Brush(TextDark),
                Margin = new Thickness(2, 0, 0, 8)
            });

            // 1. 计算用识别码
            var g1 = new Grid();
            g1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g1.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            txtJrrpIdentify = new TextBox
            {
                Width = 300,
                Height = 30,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 15,
                Foreground = PclTheme.Brush(TextDark),
                BorderBrush = new SolidColorBrush(Color.FromRgb(190, 190, 190)),
                Padding = new Thickness(6, 2, 6, 2),
                VerticalContentAlignment = VerticalAlignment.Center
            };
            var btnUseLocal = MakeButton("用本机识别码", false, delegate { UseLocalIdentifyForJrrp(); });
            btnUseLocal.Margin = new Thickness(10, 0, 0, 0);
            var btnCopyId = MakeButton("复制", false, delegate { TryClipboard(txtJrrpIdentify.Text); });
            btnCopyId.Margin = new Thickness(8, 0, 0, 0);
            g1.Children.Add(txtJrrpIdentify);
            Grid.SetColumn(btnUseLocal, 1); g1.Children.Add(btnUseLocal);
            Grid.SetColumn(btnCopyId, 2); g1.Children.Add(btnCopyId);
            sp.Children.Add(MakeCard("1. 计算用识别码（人品值与该识别码绑定，可填其它机器的）", g1));

            // 2. 指定人品值 → 找日期
            var g2 = new Grid();
            g2.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g2.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var rowFind = new StackPanel { Orientation = Orientation.Horizontal };
            rowFind.Children.Add(new TextBlock { Text = "目标人品值", Foreground = PclTheme.Brush(TextDark), VerticalAlignment = VerticalAlignment.Center });
            txtJrrpTarget = new TextBox
            {
                Text = "100",
                Width = 70,
                Height = 30,
                Margin = new Thickness(8, 0, 14, 0),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 14,
                TextAlignment = TextAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = new SolidColorBrush(Color.FromRgb(190, 190, 190))
            };
            rowFind.Children.Add(txtJrrpTarget);
            rowFind.Children.Add(new TextBlock { Text = "起始日期", Foreground = PclTheme.Brush(TextDark), VerticalAlignment = VerticalAlignment.Center });
            txtJrrpStart = new TextBox
            {
                Width = 130,
                Height = 30,
                Margin = new Thickness(8, 0, 14, 0),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 14,
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = new SolidColorBrush(Color.FromRgb(190, 190, 190))
            };
            rowFind.Children.Add(txtJrrpStart);
            rowFind.Children.Add(MakeButton("向后枚举", true, delegate { JrrpFind(); }));
            rowFind.Children.Add(MakeButton("今天", false, delegate { txtJrrpStart.Text = DateTime.Now.ToString("yyyy-MM-dd"); }));
            g2.Children.Add(rowFind);

            txtJrrpOut = new TextBox
            {
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                Height = 96,
                Margin = new Thickness(0, 8, 0, 0),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12.5,
                Foreground = PclTheme.Brush(TextDark),
                BorderBrush = new SolidColorBrush(Color.FromRgb(190, 190, 190)),
                Background = new SolidColorBrush(Color.FromRgb(250, 250, 250)),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            Grid.SetRow(txtJrrpOut, 1);
            g2.Children.Add(txtJrrpOut);
            sp.Children.Add(MakeCard("2. 指定人品值 → 枚举下一次出现的日期", g2));

            // 3. 指定日期 → 算人品值
            var g3 = new StackPanel();
            var rowCalc = new StackPanel { Orientation = Orientation.Horizontal };
            rowCalc.Children.Add(new TextBlock { Text = "日期", Foreground = PclTheme.Brush(TextDark), VerticalAlignment = VerticalAlignment.Center });
            txtJrrpDate = new TextBox
            {
                Width = 130,
                Height = 30,
                Margin = new Thickness(8, 0, 14, 0),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 14,
                VerticalContentAlignment = VerticalAlignment.Center,
                BorderBrush = new SolidColorBrush(Color.FromRgb(190, 190, 190))
            };
            rowCalc.Children.Add(txtJrrpDate);
            rowCalc.Children.Add(MakeButton("计算人品值", true, delegate { JrrpCalcOne(); }));
            rowCalc.Children.Add(MakeButton("今天", false, delegate { txtJrrpDate.Text = DateTime.Now.ToString("yyyy-MM-dd"); JrrpCalcOne(); }));
            g3.Children.Add(rowCalc);
            txtJrrpOut2 = new TextBox
            {
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                Height = 52,
                Margin = new Thickness(0, 8, 0, 0),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12.5,
                Foreground = PclTheme.Brush(TextDark),
                BorderBrush = new SolidColorBrush(Color.FromRgb(190, 190, 190)),
                Background = new SolidColorBrush(Color.FromRgb(250, 250, 250)),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };
            g3.Children.Add(txtJrrpOut2);
            sp.Children.Add(MakeCard("3. 指定日期 → 计算当天人品值", g3));

            sp.Children.Add(new TextBlock
            {
                Text = "说明：PCL 用「年内第几天 + 年」和「识别码 + 当月几号」两段散列相加后再压缩到 0–100，所以同一天不同识别码、同一识别码不同年份的结果都不同；枚举范围默认 10 年（3653 天），找不到会明确提示。",
                TextWrapping = TextWrapping.Wrap,
                Foreground = PclTheme.Brush(TextGray),
                Margin = new Thickness(2, 2, 0, 0),
                FontSize = 12
            });

            page.Children.Add(WrapScroll(sp));
            return null;
        }

        private static UIElement WrapScroll(UIElement content)        {
            return new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = content,
                Padding = new Thickness(0, 0, 6, 0)
            };
        }

        private UIElement BuildLogCard()
        {
            var border = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(16, 0, 16, 6),
                Padding = new Thickness(12, 8, 12, 8)
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = "运行日志", FontWeight = FontWeights.SemiBold, Foreground = PclTheme.Brush(TextDark), Margin = new Thickness(0, 0, 0, 6) });
            logBox = new TextBox
            {
                IsReadOnly = true,
                BorderThickness = new Thickness(0),
                Background = new SolidColorBrush(Color.FromRgb(252, 252, 252)),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11.5,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Height = 78
            };
            sp.Children.Add(logBox);
            border.Child = sp;
            return border;
        }

        // ---------------- 控件辅助 ----------------
        private static Border MakeCard(string title, UIElement content)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = title,
                FontWeight = FontWeights.SemiBold,
                Foreground = PclTheme.Brush(TextDark),
                Margin = new Thickness(0, 0, 0, 8)
            });
            sp.Children.Add(content);
            return new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(14, 10, 14, 12),
                Margin = new Thickness(0, 0, 0, 10),
                Child = sp,
                Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 1, Opacity = 0.06 }
            };
        }

        private static DataGrid MakeDataGrid(string[] headers, int[] widths, string[] props)
        {
            var dg = new DataGrid
            {
                AutoGenerateColumns = false,
                IsReadOnly = true,
                CanUserAddRows = false,
                CanUserResizeRows = false,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                RowHeight = 25,
                FontSize = 12,
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(BorderGray),
                Background = Brushes.White,
                HorizontalGridLinesBrush = new SolidColorBrush(Color.FromRgb(240, 240, 240)),
                SelectionMode = DataGridSelectionMode.Single,
                SelectionUnit = DataGridSelectionUnit.FullRow
            };
            for (int i = 0; i < headers.Length; i++)
            {
                dg.Columns.Add(new DataGridTextColumn
                {
                    Header = headers[i],
                    Width = new DataGridLength(widths[i]),
                    Binding = new System.Windows.Data.Binding(props[i])
                });
            }
            return dg;
        }

        private static ControlTemplate buttonTemplate;

        private static Button MakeButton(string text, bool primary, RoutedEventHandler handler)
        {
            if (buttonTemplate == null)
            {
                string xaml = @"
<ControlTemplate TargetType='Button' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Border x:Name='bd' CornerRadius='6' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>
    <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center' Margin='{TemplateBinding Padding}'/>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Opacity' Value='0.88'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='bd' Property='Opacity' Value='0.76'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter TargetName='bd' Property='Opacity' Value='0.45'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>";
                buttonTemplate = (ControlTemplate)XamlReader.Parse(xaml);
            }
            var b = new Button
            {
                Content = text,
                Height = 32,
                Padding = new Thickness(14, 0, 14, 0),
                Margin = new Thickness(0, 0, 8, 0),
                Cursor = Cursors.Hand,
                Template = buttonTemplate,
                BorderThickness = new Thickness(primary ? 0 : 1),
                Background = primary ? PclTheme.Brush(PclTheme.Main) : Brushes.White,
                Foreground = primary ? Brushes.White : PclTheme.Brush(PclTheme.MainPress),
                BorderBrush = PclTheme.Brush(PclTheme.Main),
                FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal
            };
            PclTheme.Track(delegate
            {
                if (primary)
                {
                    b.BorderBrush = PclTheme.Brush(PclTheme.Main);
                }
                else
                {
                    b.Foreground = PclTheme.Brush(PclTheme.MainPress);
                    b.BorderBrush = PclTheme.Brush(PclTheme.Main);
                }
            });
            if (handler != null) b.Click += handler;
            return b;
        }

        private static Button MakeLink(string text, RoutedEventHandler handler)
        {
            if (buttonTemplate == null) MakeButton("", false, null);
            var b = new Button
            {
                Content = text,
                FontSize = 11,
                Padding = new Thickness(6, 2, 6, 2),
                Cursor = Cursors.Hand,
                Template = buttonTemplate,
                Background = Brushes.Transparent,
                Foreground = PclTheme.Brush(PclTheme.Main),
                BorderThickness = new Thickness(0)
            };
            PclTheme.Track(delegate { b.Foreground = PclTheme.Brush(PclTheme.Main); });
            if (handler != null) b.Click += handler;
            return b;
        }

        private void CheckUpdate()
        {
            if (busy) { Log("当前有任务正在运行，稍后再试。"); return; }
            Log("正在检查更新：" + UpdateKit.Manifest);
            string cur = UpdateKit.CurrentVersion;
            var th = new System.Threading.Thread(delegate ()
            {
                UpdateInfo info = UpdateKit.Check();
                Dispatcher.Invoke((Action)delegate
                {
                    if (!info.Ok)
                    {
                        Log("检查更新失败：" + info.Error);
                        MessageBox.Show(this, "检查更新失败：\n" + info.Error + "\n\n（官网未上线时属正常现象）", "PCL Tools", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    if (UpdateKit.IsNewer(info.Latest, cur))
                    {
                        Log("发现新版本 " + info.Latest + "（当前 " + cur + "）。");
                        string msg = "发现新版本 " + info.Latest + "（当前 " + cur + "）\n发布日期：" + info.Date + "\n\n" +
                                     (info.Notes.Length > 0 ? info.Notes + "\n\n" : "") + "现在打开下载页？";
                        if (MessageBox.Show(this, msg, "PCL Tools 有新版本", MessageBoxButton.YesNo, MessageBoxImage.Information) == MessageBoxResult.Yes)
                        {
                            try { UpdateKit.OpenUrl(info.Url); } catch (Exception ex) { Log(ex.Message); }
                        }
                    }
                    else
                    {
                        Log("已是最新版本（" + cur + "）。");
                        MessageBox.Show(this, "当前已是最新版本：" + cur + "\n最新版本：" + info.Latest, "PCL Tools", MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                });
            });
            th.IsBackground = true;
            th.Start();
        }

        // ---------------- 逻辑 ----------------
        private void Log(string s)
        {
            logBox.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + s + Environment.NewLine);
            logBox.ScrollToEnd();
        }

        private void TryClipboard(string s)
        {
            try
            {
                if (string.IsNullOrEmpty(s)) return;
                System.Windows.Clipboard.SetText(s);
                Log("已复制到剪贴板。");
            }
            catch (Exception ex) { Log("复制失败：" + ex.Message); }
        }

        private void Identify()
        {
            string detail;
            identify = Core.DetectIdentify(out detail);
            if (identify.Length == 0)
            {
                txtIdentify.Text = "（未能自动识别）";
                Log("识别码探测失败：" + detail);
                return;
            }
            txtIdentify.Text = identify;
            if (txtJrrpIdentify != null) txtJrrpIdentify.Text = identify;
            Log("识别码：" + identify + "（依据 " + detail + "）");
        }

        private void Generate()
        {
            try
            {
                if (identify.Length == 0) { Log("没有识别码，无法计算。"); return; }
                string features = txtFeatures.Text.Trim();
                if (features.Length == 0) { Log("请填写解锁特性。"); return; }
                string code = Core.BuildCode(identify, features, key);
                txtCode.Text = code;
                Log("已生成土豆码（特性：" + features + "），长度 " + code.Length + " 字符。");
                CodeResult check = Core.ParseCode(code, identify, key);
                Log(check.Ok ? "自检通过：签名可被本机公钥验证。" : "自检失败：" + check.Error);
                TryClipboard(code);
            }
            catch (Exception ex) { Log("计算出错：" + ex.Message); }
        }

        private void VerifyDialog()
        {
            var f = new Window
            {
                Title = "校验土豆码",
                Width = 720,
                Height = 340,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                FontFamily = FontFamily,
                FontSize = 13,
                Background = new SolidColorBrush(Color.FromRgb(245, 245, 245))
            };
            var sp = new StackPanel { Margin = new Thickness(14) };
            var t = new TextBox { Height = 130, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("Consolas"), FontSize = 11, Text = txtCode.Text, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var outBox = new TextBox { Height = 90, IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), FontSize = 12, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var b = new Button { Content = "校验", Width = 90, Height = 30, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 8, 0, 0), Template = buttonTemplate };
            b.Background = PclTheme.Brush(PclTheme.Main);
            b.Foreground = Brushes.White;
            b.Click += delegate
            {
                CodeResult r = Core.ParseCode(t.Text, identify, key);
                if (!r.Ok) { outBox.Text = "校验失败：" + r.Error; return; }
                outBox.Text = "签名有效：" + (r.Official ? "官方私钥签发" : "本机私钥签发") + "\r\n" +
                              "识别码：" + identify + "\r\n" +
                              "负载（明文）：" + r.Payload + "\r\n" +
                              "解锁特性：" + r.Features;
                Log("校验土豆码：" + r.Features + "（" + (r.Official ? "官方" : "本机") + "）");
            };
            sp.Children.Add(t);
            sp.Children.Add(b);
            sp.Children.Add(outBox);
            f.Content = sp;
            f.ShowDialog();
        }

        private void UnlockDirect()
        {
            try
            {
                if (identify.Length == 0) { Log("没有识别码，无法写入设置。"); return; }
                bool changed;
                string list = Core.UnlockTheme(9, identify, out changed);
                Log(changed ? "已把主题 9（活跃橙）写入解锁列表。" : "主题 9 已在解锁列表中，无需重复写入。");
                Log("UiLauncherThemeHide2 = " + list);
                if (chkSetTheme.IsChecked == true && pclExe != null)
                {
                    Core.SetThemeInIni(pclExe, 9);
                    Log("已把 Setup.ini 的 UiLauncherTheme 设为 9，下次启动即为活跃橙。");
                    RefreshThemeList();
                }
                Log("如果 PCL 正在运行，请先退出再重新打开。");
            }
            catch (Exception ex) { Log("解锁失败：" + ex.Message); }
        }

        private void InstallKey()
        {
            try
            {
                if (pclExe == null) { Log("未找到 PCL 主程序。"); return; }
                if (Core.PclRunning()) { Log("请先退出 PCL 再安装公钥。"); return; }
                string r = Core.InstallPublicKey(pclExe, key.PubB64);
                Log(r);
                string cur = Core.ReadEncrypted("Potatoes", identify, "");
                var feats = new List<string>();
                foreach (string c in Core.SplitList(cur))
                {
                    CodeResult pr = Core.ParseCode(c, identify, key);
                    if (pr.Ok)
                        foreach (string f in pr.Payload.Split(','))
                            if (f.Trim().Length > 0) feats.Add(f.Trim());
                }
                foreach (string f in txtFeatures.Text.Split(','))
                    if (f.Trim().Length > 0) feats.Add(f.Trim());
                var uniq = feats.Distinct().ToList();
                string newCode = Core.BuildCode(identify, string.Join(",", uniq.ToArray()), key);
                Core.WriteEncrypted("Potatoes", newCode, identify);
                Log("已把土豆码特性迁移到本机密钥：" + string.Join(",", uniq.ToArray()));
                Log("重新打开 PCL，上面算出的土豆码即可使用。");
            }
            catch (Exception ex) { Log("安装公钥失败：" + ex.Message); }
        }

        private void RestoreKey()
        {
            try
            {
                if (pclExe == null) { Log("未找到 PCL 主程序。"); return; }
                if (Core.PclRunning()) { Log("请先退出 PCL 再还原。"); return; }
                Log(Core.RestoreOfficialKey(pclExe));
            }
            catch (Exception ex) { Log("还原失败：" + ex.Message); }
        }

        private void BrowsePcl()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择 Plain Craft Launcher 2.exe",
                Filter = "PCL 主程序|Plain Craft Launcher 2.exe|可执行文件|*.exe"
            };
            if (dlg.ShowDialog(this) == true)
            {
                pclExe = dlg.FileName;
                UpdatePclInfo();
                RefreshPatchState();
                RefreshThemeList();
            }
        }

        private void UpdatePclInfo()
        {
            if (pclExe == null)
            {
                labPclPath.Text = "PCL：未找到（可点击“指定 PCL…”手动选择）";
                labPclPath.Foreground = new SolidColorBrush(Color.FromRgb(178, 34, 34));
                labPclVersion.Text = "";
                labPcl.Text = "未找到 PCL 主程序（部分功能不可用）";
                return;
            }
            labPclPath.Text = "PCL：" + pclExe;
            labPclPath.Foreground = PclTheme.Brush(TextDark);
            string ver = Patcher.VersionOf(pclExe);
            labPclVersion.Text = "版本：" + (ver ?? "未知") + (Patcher.VersionSupported(ver) ? "" : "（不受支持）");
            labPclVersion.Foreground = Patcher.VersionSupported(ver) ? PclTheme.Brush(TextGray) : new SolidColorBrush(Color.FromRgb(178, 34, 34));
            labPcl.Text = "PCL：" + pclExe;
        }

        private void RefreshPatchState()
        {
            var rows = new List<PclRow>();
            if (pclExe == null)
            {
                labPatchState.Text = "状态：未找到 PCL";
                lvPatches.ItemsSource = rows;
                return;
            }
            var list = Patcher.GetStatus(pclExe);
            int applied = 0;
            foreach (PatchInfo p in list)
            {
                if (p.Applied) applied++;
                rows.Add(new PclRow { A = p.Name, B = p.Detail, C = p.Applied ? "已解锁" : "未解锁" });
            }
            lvPatches.ItemsSource = rows;
            labPatchState.Text = "补丁状态：" + applied + " / " + list.Count + " 已应用";
            labPatchState.Foreground = applied == list.Count ? new SolidColorBrush(Color.FromRgb(20, 120, 40)) : PclTheme.Brush(TextGray);
        }

        private void DoUnlock()
        {
            if (busy) return;
            try
            {
                if (pclExe == null) { Log("未找到 PCL 主程序。"); return; }
                if (MessageBox.Show(this, "即将为以下 PCL 打补丁：\r\n" + pclExe +
                    "\r\n\r\n这会修改 PCL 主程序（先自动备份，可还原），并禁用其自动更新。\r\n请确认 PCL 已退出。是否继续？",
                    "解锁下载功能", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
                busy = true;
                Log("开始解锁下载功能…");
                string r = Patcher.Apply(pclExe, Log);
                Log(r);
                RefreshPatchState();
                MessageBox.Show(this, r, "完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Log("解锁失败：" + ex.Message);
                MessageBox.Show(this, ex.Message, "解锁失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally { busy = false; }
        }

        private void DoRestore()
        {
            if (busy) return;
            try
            {
                if (pclExe == null) { Log("未找到 PCL 主程序。"); return; }
                if (MessageBox.Show(this, "将用备份覆盖当前 PCL 主程序：\r\n" + pclExe + "\r\n是否继续？",
                    "还原原版", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
                busy = true;
                Log(Patcher.Restore(pclExe, Log));
                RefreshPatchState();
            }
            catch (Exception ex)
            {
                Log("还原失败：" + ex.Message);
                MessageBox.Show(this, ex.Message, "还原失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally { busy = false; }
        }

        private void DoRestoreUpdate()
        {
            if (busy) return;
            try
            {
                if (pclExe == null) { Log("未找到 PCL 主程序。"); return; }
                if (MessageBox.Show(this, "将从原版备份恢复 ModSecret.UpdateStart，使 PCL 的自动更新重新生效。\r\n注意：这会让补丁版被官方更新覆盖（下载解锁也会随之失效）。\r\n\r\n是否继续？",
                    "恢复自动更新", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
                busy = true;
                Log("正在恢复自动更新…");
                Log(Patcher.RestoreUpdate(pclExe, Log));
                RefreshPatchState();
                MessageBox.Show(this, "自动更新已恢复。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Log("恢复自动更新失败：" + ex.Message);
                MessageBox.Show(this, ex.Message, "恢复失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally { busy = false; }
        }

        private void DoHideTheme42()
        {
            if (busy) return;
            try
            {
                if (pclExe == null) { Log("未找到 PCL 主程序。"); return; }
                if (MessageBox.Show(this, "将从原版备份恢复 PageSetupUI 构造函数，移除设置页里的“星空蓝”按钮。\r\n\r\n是否继续？",
                    "移除星空蓝按钮", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
                busy = true;
                Log("正在移除星空蓝按钮…");
                Log(Patcher.HideTheme42(pclExe, Log));
                RefreshPatchState();
                MessageBox.Show(this, "星空蓝按钮已移除。", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Log("移除星空蓝按钮失败：" + ex.Message);
                MessageBox.Show(this, ex.Message, "移除失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally { busy = false; }
        }

        private static Slider CreateSlider(int min, int max, out TextBlock label)
        {
            var s = new Slider
            {
                Minimum = min,
                Maximum = max,
                TickFrequency = 1,
                IsSnapToTickEnabled = true,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 4, 8, 4)
            };
            label = new TextBlock { Text = ((int)s.Value).ToString() };
            return s;
        }

        private void LoadCustomColorFromIni(bool writeBack)
        {
            if (pclExe == null) return;
            int[] v = Core.ReadThemeSettings(pclExe);
            suppressColorEvent = true;
            try
            {
                sldHue.Value = Math.Max(0, Math.Min(360, v[1]));
                sldSat.Value = Math.Max(0, Math.Min(100, v[2]));
                sldLight.Value = Math.Max(0, Math.Min(40, v[3]));
                sldDelta.Value = Math.Max(0, Math.Min(180, v[4]));
                labHue.Text = ((int)sldHue.Value).ToString();
                labSat.Text = ((int)sldSat.Value).ToString();
                labLight.Text = ((int)sldLight.Value).ToString();
                labDelta.Text = ((int)sldDelta.Value).ToString();
            }
            finally { suppressColorEvent = false; }
            if (writeBack) Log("已从 PCL 读回自定义颜色：色相 " + v[1] + "，饱和度 " + v[2] + "，亮度 " + v[3] + "，色相偏移 " + v[4] + "。");
        }

        private void OnCustomColorChanged(bool toPcl)
        {
            if (suppressColorEvent || sldHue == null) return;
            int hue = (int)sldHue.Value;
            int sat = (int)sldSat.Value;
            int light = (int)sldLight.Value;
            int delta = (int)sldDelta.Value;
            if (labHue != null)
            {
                labHue.Text = hue.ToString();
                labSat.Text = sat.ToString();
                labLight.Text = light.ToString();
                labDelta.Text = delta.ToString();
            }
            if (toPcl && pclExe != null)
            {
                try
                {
                    Core.WriteIniValue(pclExe, "UiLauncherHue", hue.ToString());
                    Core.WriteIniValue(pclExe, "UiLauncherSat", sat.ToString());
                    Core.WriteIniValue(pclExe, "UiLauncherLight", light.ToString());
                    Core.WriteIniValue(pclExe, "UiLauncherDelta", delta.ToString());
                    lastColorWrite = DateTime.Now;
                    Log("已写入自定义颜色：色相 " + hue + "，饱和度 " + sat + "，亮度 " + light + "，色相偏移 " + delta + "。");
                }
                catch (Exception ex) { Log("写入自定义颜色失败：" + ex.Message); }
            }
            int cur;
            string now = pclExe != null ? Core.ReadThemeInIni(pclExe) : null;
            if (now != null && int.TryParse(now, out cur) && cur == 14)
                PclTheme.Apply(new int[] { 14, hue, sat, light, delta });
            if (toPcl && PclBridge.Running)
            {
                if (PclBridge.SetCustomColor(hue, sat, light, delta)) Log("已让 PCL 立刻套用新的自定义颜色。");
                else Log("PCL 正在运行，但没能自动拖动它的滑块；重启 PCL 后同样会生效。");
            }
        }

        private void ApplyCustomColor(bool toPcl)
        {
            OnCustomColorChanged(toPcl);
        }

        private void UpdateThemeLabel()
        {
            if (labThemeNow == null) return;
            string now = pclExe != null ? Core.ReadThemeInIni(pclExe) : null;
            string name = "";
            int id;
            if (now != null && int.TryParse(now, out id))
            {
                ThemeItem t = ThemeKit.Find(id);
                if (t != null) name = "（" + t.Name + "）";
            }
            labThemeNow.Text = now != null
                ? "当前 PCL 的 UiLauncherTheme：" + now + name
                : "未读取到当前主题（请先运行一次 PCL）";
        }

        /// <summary>盯着 PCL\Setup.ini：PCL 里换主题后，这个窗口立刻跟着换色。</summary>
        private void StartIniWatcher()
        {
            try
            {
                if (iniWatcher != null) { iniWatcher.Dispose(); iniWatcher = null; }
                if (pclExe == null) return;
                string ini = Core.SetupIniPath(pclExe);
                string dir = Path.GetDirectoryName(ini);
                if (!Directory.Exists(dir)) return;
                var w = new FileSystemWatcher(dir, Path.GetFileName(ini));
                w.NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime;
                w.EnableRaisingEvents = true;
                FileSystemEventHandler h = delegate
                {
                    try
                    {
                        Dispatcher.BeginInvoke((Action)delegate { ReloadThemeFromIni(); });
                    }
                    catch { }
                };
                w.Changed += h;
                w.Created += h;
                iniWatcher = w;
            }
            catch (Exception ex) { Log("监听 Setup.ini 失败：" + ex.Message); }
        }

        private DateTime lastIniReload = DateTime.MinValue;

        private void ReloadThemeFromIni()
        {
            if (pclExe == null) return;
            if ((DateTime.Now - lastIniReload).TotalMilliseconds < 120) return;
            if ((DateTime.Now - lastColorWrite).TotalMilliseconds < 900) return;
            lastIniReload = DateTime.Now;
            int before = PclTheme.ThemeId;
            PclTheme.Load(pclExe);
            UpdateThemeLabel();
            if (PclTheme.ThemeId != before &&
                (currentPage == 1 || currentPage == 4))
                Log("检测到 PCL 主题变化，已同步为 " + PclTheme.ThemeId + "。");
        }
        private void RefreshThemeList()
        {
            if (lvThemes == null) return;
            List<string> unlocked = identify.Length > 0 ? Core.GetUnlockedThemes(identify) : new List<string>(new[] { "0", "1", "2", "3", "4", "42" });
            var rows = new List<ThemeRow>();
            foreach (ThemeItem t in ThemeKit.All)
            {
                string kind;
                if (t.Id == 8) kind = "Rank 判定";
                else if (t.Id == 14) kind = "需 5 个隐藏";
                else if (t.Id == 42) kind = "内置解锁";
                else kind = unlocked.Contains(t.Id.ToString()) ? "可用" : "隐藏";
                rows.Add(new ThemeRow { Id = t.Id.ToString(), Name = t.Name, Kind = kind, Desc = t.Desc, ThemeId = t.Id });
            }
            lvThemes.ItemsSource = rows;
            string now = pclExe != null ? Core.ReadThemeInIni(pclExe) : null;
            labThemeNow.Text = now != null ? "当前 PCL 的 UiLauncherTheme：" + now : "未读取到当前主题（请先运行一次 PCL）";
        }

        private void ApplySelectedTheme()
        {
            var row = lvThemes.SelectedItem as ThemeRow;
            if (row == null) { Log("请先在列表中选择一个主题。"); return; }
            ApplyTheme(row.ThemeId);
        }

        private void ApplyTheme(int id)
        {
            try
            {
                if (pclExe == null) { Log("未找到 PCL 主程序。"); return; }
                ThemeItem t = ThemeKit.Find(id);
                if (t == null) { Log("未知主题：" + id); return; }
                bool running = Core.PclRunning();
                string r = ThemeKit.Apply(pclExe, identify, id, t.Hidden);
                Log(r);
                if (id == 42 && !running)
                    Log("星空蓝（42）已写入 Setup.ini；PCL 设置页不会多出按钮（那是编译进界面的固定列表），但启动后主题与标题栏即变为星空蓝。");
                if (running)
                {
                    Log("检测到 PCL 正在运行，正在通知它立刻切换…");
                    if (PclBridge.SelectTheme(id)) Log("已让 PCL 立刻切到「" + t.Name + "」。");
                    else Log("没能通过界面自动化切换（PCL 可能不在设置页，或控件没找到）；重启 PCL 后同样会生效。");
                }
                RefreshThemeList();
                PclTheme.Load(pclExe);
                UpdateThemeLabel();
            }
            catch (Exception ex)
            {
                Log("应用主题失败：" + ex.Message);
                MessageBox.Show(this, ex.Message, "应用主题失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void UnlockAllThemes()
        {
            try
            {
                if (identify.Length == 0) { Log("没有识别码，无法写入解锁列表。"); return; }
                var ids = new List<int> { 0, 1, 2, 3, 4 };
                foreach (ThemeItem t in ThemeKit.All)
                {
                    // 秋仪金（8）看 Rank 等级、自定义（14）看已解锁数量，二者都不走 UiLauncherThemeHide2
                    if (t.Id == 8 || t.Id == 14 || t.Id == 42) continue;
                    ids.Add(t.Id);
                }
                string list = Core.SetUnlockedThemes(identify, ids);
                Log("已把 5、6、7、9、10、11、12、13 写入解锁列表，并清除了无效的 8/14 项。");
                Log("秋仪金（8）需要 Rank ≥ 23、自定义（14）需要已解锁 5 个隐藏主题，二者不走解锁列表，未处理。");
                Log("UiLauncherThemeHide2 = " + list);
                RefreshThemeList();
            }
            catch (Exception ex) { Log("解锁主题失败：" + ex.Message); }
        }

        private void LockSelectedTheme()
        {
            var row = lvThemes.SelectedItem as ThemeRow;
            if (row == null) { Log("请先在列表中选择一个主题。"); return; }
            int id;
            if (!int.TryParse(row.Id, out id)) return;
            if (!Core.IsLockableTheme(id)) { Log("主题 " + id + "（" + row.Name + "）不支持锁定：" + LockUnsupportedReason(id)); return; }
            try
            {
                if (identify.Length == 0) { Log("没有识别码，无法写入解锁列表。"); return; }
                bool changed;
                string list = Core.LockTheme(id, identify, out changed);
                Log(changed ? "已锁定主题 " + id + "（" + row.Name + "）：已从解锁列表移除。"
                            : "主题 " + id + "（" + row.Name + "）本来就不在解锁列表里。");
                WarnIfCurrentTheme(id);
                Log("UiLauncherThemeHide2 = " + list);
                RefreshThemeList();
            }
            catch (Exception ex) { Log("锁定主题失败：" + ex.Message); }
        }

        private void UnlockSelectedTheme()
        {
            var row = lvThemes.SelectedItem as ThemeRow;
            if (row == null) { Log("请先在列表中选择一个主题。"); return; }
            int id;
            if (!int.TryParse(row.Id, out id)) return;
            if (!Core.IsLockableTheme(id)) { Log("主题 " + id + "（" + row.Name + "）不能这样解锁：" + LockUnsupportedReason(id)); return; }
            try
            {
                if (identify.Length == 0) { Log("没有识别码，无法写入解锁列表。"); return; }
                bool changed;
                string list = Core.UnlockTheme(id, identify, out changed);
                Log(changed ? "已解锁主题 " + id + "（" + row.Name + "）。" : "主题 " + id + "（" + row.Name + "）已经是解锁状态。");
                Log("UiLauncherThemeHide2 = " + list);
                RefreshThemeList();
            }
            catch (Exception ex) { Log("解锁主题失败：" + ex.Message); }
        }

        private void LockAllThemes()
        {
            try
            {
                if (identify.Length == 0) { Log("没有识别码，无法写入解锁列表。"); return; }
                List<int> removed = Core.LockAllHiddenThemes(identify);
                Log(removed.Count > 0
                    ? "已锁定全部普通隐藏主题，移除 " + removed.Count + " 项：" + string.Join("、", removed.ConvertAll(x => x.ToString()).ToArray())
                    : "解锁列表里没有普通隐藏主题，无需锁定。");
                Log("秋仪金（8）、自定义（14）、星空蓝（42）与默认主题（0–4）不参与锁定。");
                WarnIfCurrentThemeRemoved(removed);
                Log("UiLauncherThemeHide2 = " + Core.ReadEncrypted("UiLauncherThemeHide2", identify, "<none>"));
                RefreshThemeList();
            }
            catch (Exception ex) { Log("锁定主题失败：" + ex.Message); }
        }

        private static string LockUnsupportedReason(int id)
        {
            if (id == 8) return "秋仪金看 Rank 等级（CurrentRank ≥ 23），不走 UiLauncherThemeHide2。";
            if (id == 14) return "自定义看已解锁的隐藏主题数量（≥ 5 个），不走 UiLauncherThemeHide2。";
            if (id == 42) return "星空蓝在 PCL 内部恒为已解锁。";
            return "它是默认主题（0–4），本来就无需解锁。";
        }

        private void WarnIfCurrentTheme(int id)
        {
            if (pclExe == null) return;
            string now = Core.ReadThemeInIni(pclExe);
            int nowId;
            if (now != null && int.TryParse(now, out nowId) && nowId == id)
                Log("注意：PCL 当前主题正是它（" + id + "），下次启动会回落到龙猫蓝（0）。");
        }

        private void WarnIfCurrentThemeRemoved(List<int> removed)
        {
            if (pclExe == null) return;
            string now = Core.ReadThemeInIni(pclExe);
            int nowId;
            if (now != null && int.TryParse(now, out nowId) && removed.Contains(nowId))
                Log("注意：PCL 当前主题正是 " + nowId + "，它已被锁定，下次启动会回落到龙猫蓝（0）。");
        }

        private void RevealPuzzle()
        {
            try
            {
                string code = ThemeKit.PuzzleUnlockCode(identify);
                if (code == null) { Log("没有识别码，无法生成极客蓝答案。"); return; }
                Log("已揭示极客蓝（主题 11）解密土豆码：" + code);
                var r = MessageBox.Show(this,
                    "极客蓝（主题 11）解密游戏的土豆码：\r\n\r\n" + code + "\r\n\r\n" +
                    "用法：打开 PCL → 设置 → 其他 → 输入土豆码（或在作者要求的入口输入）。\r\n" +
                    "（为避免影响解密游戏，该码不会直接显示在主题列表中）\r\n\r\n是否复制到剪贴板？",
                    "揭示极客蓝答案", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (r == MessageBoxResult.Yes) TryClipboard(code);
            }
            catch (Exception ex) { Log("揭示失败：" + ex.Message); }
        }

        // ---------------- 今日人品 ----------------
        private static bool TryParseDate(string s, out DateTime date)
        {
            s = (s ?? "").Trim();
            string[] fmts = { "yyyy-M-d", "yyyy/M/d", "yyyy.M.d", "yyyyMMdd", "yyyy-M-d H:m", "yyyy/M/d H:m" };
            if (DateTime.TryParseExact(s, fmts, CultureInfo.InvariantCulture, DateTimeStyles.None, out date)) return true;
            return DateTime.TryParse(s, out date);
        }

        private void JrrpInit()
        {
            if (txtJrrpIdentify == null) return;
            if (txtJrrpIdentify.Text.Trim().Length == 0) txtJrrpIdentify.Text = identify;
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (txtJrrpStart.Text.Trim().Length == 0) txtJrrpStart.Text = today;
            if (txtJrrpDate.Text.Trim().Length == 0) txtJrrpDate.Text = today;
            JrrpCalcOne();
        }

        private void UseLocalIdentifyForJrrp()
        {
            if (identify.Length == 0) { Log("尚未探测到本机识别码。"); return; }
            txtJrrpIdentify.Text = identify;
            Log("今日人品：已切换为本机识别码 " + identify + "。");
        }

        private void JrrpFind()
        {
            try
            {
                string id = (txtJrrpIdentify.Text ?? "").Trim();
                if (id.Length < 5) { Log("今日人品：识别码无效（至少 5 个字符）。"); return; }
                int target;
                if (!int.TryParse((txtJrrpTarget.Text ?? "").Trim(), out target) || target < 0 || target > 100)
                { Log("今日人品：目标人品值需为 0–100 的整数。"); return; }
                DateTime start;
                if (!TryParseDate(txtJrrpStart.Text, out start)) { Log("今日人品：起始日期格式应为 yyyy-MM-dd。"); return; }

                const int MaxDays = 3653; // 10 年
                int offset;
                Nullable<DateTime> first = JrrpCalc.NextDate(target, start, id, MaxDays, out offset);
                if (first == null)
                {
                    txtJrrpOut.Text = "在 " + start.ToString("yyyy-MM-dd") + " 起的 10 年内，没有出现人品值 " + target + " 的日期。";
                    Log("今日人品：枚举 10 年未命中 " + target + " 分。");
                    return;
                }
                List<DateTime> hits = JrrpCalc.Collect(target, start, id, 6, MaxDays);
                int total = 0;
                DateTime dd = start.Date;
                for (int i = 0; i < MaxDays; i++, dd = dd.AddDays(1))
                    if (JrrpCalc.Value(dd, id) == target) total++;
                var sb = new StringBuilder();
                sb.AppendLine("下次命中：" + first.Value.ToString("yyyy-MM-dd") + "（" + WeekName(first.Value) + "），距今 " + offset + " 天");
                sb.Append("随后 " + Math.Max(0, hits.Count - 1) + " 次：");
                if (hits.Count <= 1) sb.Append("（10 年内再无）");
                for (int i = 1; i < hits.Count; i++)
                    sb.Append((i > 1 ? "、" : "") + hits[i].ToString("yyyy-MM-dd"));
                sb.AppendLine();
                sb.Append("10 年内共出现 " + total + " 次（平均每 " + (total > 0 ? Math.Round(3653.0 / total, 1) : 0) + " 天一次）；");
                sb.Append("PCL 原文提示：" + JrrpCalc.Comment(target));
                txtJrrpOut.Text = sb.ToString();
                Log("今日人品：从 " + start.ToString("yyyy-MM-dd") + " 起，第 " + offset + " 天（" + first.Value.ToString("yyyy-MM-dd") + "）出现 " + target + " 分。");
            }
            catch (Exception ex) { Log("今日人品计算出错：" + ex.Message); }
        }

        private static string WeekName(DateTime d)
        {
            string[] w = { "周日", "周一", "周二", "周三", "周四", "周五", "周六" };
            return w[(int)d.DayOfWeek];
        }

        private void JrrpCalcOne()
        {
            if (txtJrrpDate == null) return;
            try
            {
                string id = (txtJrrpIdentify.Text ?? "").Trim();
                if (id.Length < 5) { txtJrrpOut2.Text = "请先填写识别码。"; return; }
                DateTime d;
                if (!TryParseDate(txtJrrpDate.Text, out d)) { txtJrrpOut2.Text = "日期格式应为 yyyy-MM-dd。"; Log("今日人品：日期格式错误。"); return; }
                int v = JrrpCalc.Value(d, id);
                int raw = JrrpCalc.RawScore(d.Year, d.DayOfYear, d.Day, id);
                string extra = d.Date == DateTime.Today ? "（即 PCL 里“今日人品”显示的值）" : "";
                txtJrrpOut2.Text = d.ToString("yyyy-MM-dd") + "（" + WeekName(d) + "）人品值 " + v + " / 100 " + extra + "\r\n" +
                                   "原始值 num = " + raw + "，" + JrrpCalc.Comment(v);
                Log("今日人品：" + d.ToString("yyyy-MM-dd") + " → " + v + " 分。");
            }
            catch (Exception ex) { Log("今日人品计算出错：" + ex.Message); }
        }

        private void DoInjectThemeButton()
        {
            try
            {
                if (pclExe == null) { Log("未找到 PCL 主程序。"); return; }
                if (Core.PclRunning()) { Log("检测到 PCL 正在运行，请先退出。"); return; }
                if (MessageBox.Show(this,
                    "将修改 PCL 主程序，在「设置 → 个性化 → 主题」列表中永久加入第 16 个按钮“星空蓝”。\r\n" +
                    "（会先备份原版，可随时还原）\r\n\r\n是否继续？",
                    "把星空蓝加入 PCL 设置列表", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
                Log("正在向 PCL 设置页注入星空蓝按钮…");
                string r = Patcher.ApplyThemeButton(pclExe, Log);
                Log(r);
                RefreshPatchState();
                MessageBox.Show(this, r, "完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Log("加入失败：" + ex.Message);
                MessageBox.Show(this, ex.Message, "加入失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
