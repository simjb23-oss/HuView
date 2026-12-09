// HuView (휴뷰) v0.1 - 휴롬 사내 전용 가벼운 사진 뷰어
// 원칙: 네트워크 코드 없음 · 열어 본 기록 저장 없음 · 설치 없이 exe 하나
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("HuView")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyCompany("Hurom")]
[assembly: AssemblyProduct("HuView 휴뷰")]

public class HuApp : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        HuApp app = new HuApp();
        L.Init("auto"); L.Start();
        string file = null; string side = null;
        foreach (string a in args) { if (a == "--right" || a == "--left") side = a; else if (file == null) file = a; }
        app.Run(new Viewer(file, side));
    }
}

public class NaturalComparer : IComparer<string>
{
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    static extern int StrCmpLogicalW(string a, string b);
    public int Compare(string a, string b) { return StrCmpLogicalW(a, b); }
}

public class Viewer : Window
{
    static readonly string[] Exts = { ".jpg", ".jpeg", ".jpe", ".png", ".bmp", ".gif", ".tif", ".tiff", ".ico", ".webp", ".heic", ".heif", ".jxr", ".wdp", ".dng" };

    List<string> files = new List<string>();
    int idx = -1;
    string current;
    BitmapSource img;
    bool fit = true;
    double zoom = 1.0;
    double rot = 0;      // 사용자 회전
    bool flip = false;
    double baseRot = 0;  // EXIF 회전
    bool baseFlip = false;
    Point pan = new Point(0, 0);

    Grid host;
    Image view = new Image();
    ScaleTransform flipT = new ScaleTransform(1, 1);
    RotateTransform rotT = new RotateTransform(0);
    ScaleTransform zoomT = new ScaleTransform(1, 1);
    TranslateTransform panT = new TranslateTransform(0, 0);
    TextBlock info = new TextBlock();
    TextBlock status = new TextBlock();
    TextBlock hint = new TextBlock();
    int bgMode = 0;
    Brush[] bgs = { new SolidColorBrush(Color.FromRgb(24, 24, 27)), new SolidColorBrush(Color.FromRgb(110, 110, 115)), Brushes.White, Brushes.Black };
    DispatcherTimer slide;
    Dictionary<string, BitmapSource> cache = new Dictionary<string, BitmapSource>();
    List<string> cacheOrder = new List<string>();
    bool dragging = false;
    Point dragStart, panStart;
    WindowState prevState; WindowStyle prevStyle; bool full = false;
    // 간단 수정(원본은 건드리지 않음, 저장은 새 파일로만)
    bool selMode = false, selecting = false, edited = false;
    Point selA, selB;
    Border selBox = new Border();
    List<BitmapSource> undo = new List<BitmapSource>();
    // 썸네일 줄
    ScrollViewer stripScroll = new ScrollViewer();
    StackPanel strip = new StackPanel();
    List<Border> thumbs = new List<Border>();

    public Viewer(string arg, string side)
    {
        Title = "휴뷰 HuView";
        Width = 1100; Height = 760; MinWidth = 400; MinHeight = 300;
        Background = bgs[0];
        AllowDrop = true;
        Drop += OnDrop;
        if (side != null)
        {
            Rect wa = SystemParameters.WorkArea;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Width = wa.Width / 2; Height = wa.Height; Top = wa.Top;
            Left = side == "--right" ? wa.Left + wa.Width / 2 : wa.Left;
        }

        Grid root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        host = new Grid { ClipToBounds = true, Background = Brushes.Transparent };
        view.Stretch = Stretch.Fill;
        view.HorizontalAlignment = HorizontalAlignment.Center;
        view.VerticalAlignment = VerticalAlignment.Center;
        view.RenderTransformOrigin = new Point(0.5, 0.5);
        RenderOptions.SetBitmapScalingMode(view, BitmapScalingMode.HighQuality);
        TransformGroup tg = new TransformGroup();
        tg.Children.Add(flipT); tg.Children.Add(rotT); tg.Children.Add(zoomT); tg.Children.Add(panT);
        view.RenderTransform = tg;
        host.Children.Add(view);

        hint.Text = "사진을 여기로 끌어다 놓거나 Ctrl+O 로 여세요";
        hint.Foreground = new SolidColorBrush(Color.FromRgb(150, 150, 155));
        hint.FontSize = 18;
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        hint.VerticalAlignment = VerticalAlignment.Center;
        host.Children.Add(hint);

        info.Foreground = Brushes.White; info.FontSize = 13; info.Padding = new Thickness(10);
        info.Background = new SolidColorBrush(Color.FromArgb(170, 0, 0, 0));
        info.HorizontalAlignment = HorizontalAlignment.Left; info.VerticalAlignment = VerticalAlignment.Top;
        info.Margin = new Thickness(10); info.Visibility = Visibility.Collapsed; info.IsHitTestVisible = false;
        host.Children.Add(info);
        selBox.BorderBrush = Brushes.DeepSkyBlue; selBox.BorderThickness = new Thickness(2);
        selBox.Background = new SolidColorBrush(Color.FromArgb(40, 0, 160, 255));
        selBox.HorizontalAlignment = HorizontalAlignment.Left; selBox.VerticalAlignment = VerticalAlignment.Top;
        selBox.Visibility = Visibility.Collapsed; selBox.IsHitTestVisible = false;
        host.Children.Add(selBox);
        Grid.SetRow(host, 0);
        root.Children.Add(host);

        status.Foreground = new SolidColorBrush(Color.FromRgb(190, 190, 195));
        status.Background = new SolidColorBrush(Color.FromRgb(36, 36, 40));
        status.Padding = new Thickness(10, 4, 10, 4); status.FontSize = 12;
        Grid.SetRow(status, 2);
        root.Children.Add(status);
        stripScroll.Content = strip; strip.Orientation = Orientation.Horizontal;
        stripScroll.HorizontalScrollBarVisibility = ScrollBarVisibility.Auto; stripScroll.VerticalScrollBarVisibility = ScrollBarVisibility.Disabled;
        stripScroll.Background = new SolidColorBrush(Color.FromRgb(30, 30, 34)); stripScroll.Height = 96; stripScroll.Visibility = Visibility.Collapsed;
        Grid.SetRow(stripScroll, 1);
        root.Children.Add(stripScroll);
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Border ad = HuromAd.Make(true); Grid.SetRow(ad, 3); root.Children.Add(ad);
        Content = root;

        host.MouseWheel += OnWheel;
        host.MouseLeftButtonDown += OnDown;
        host.MouseLeftButtonUp += OnUp;
        host.MouseMove += OnMove;
        // 오른쪽 클릭 메뉴 (알씨 방식)
        ContextMenu cm = new ContextMenu();
        AddItem(cm, "해상도 바꿔 저장...", delegate { int before = undo.Count; ResizeImage(); if (undo.Count > before) SaveAs(); });
        AddItem(cm, "형식(JPG/PNG/BMP) 바꿔 저장...", delegate { SaveAs(); });
        AddItem(cm, "새 파일로 저장...  (Ctrl+S)", delegate { SaveAs(); });
        cm.Items.Add(new Separator());
        AddItem(cm, "영역 선택 → 자르기 · 모자이크  (X)", delegate { ToggleSelect(); });
        AddItem(cm, "오른쪽으로 회전  (R)", delegate { rot += 90; if (fit) ApplyFit(); Apply(); });
        AddItem(cm, "되돌리기  (Ctrl+Z)", delegate { Undo(); });
        cm.Items.Add(new Separator());
        AddItem(cm, "사진 복사  (Ctrl+C)", delegate { if (img != null) { Clipboard.SetImage(img); Notice("사진을 복사했습니다"); } });
        AddItem(cm, "탐색기에서 보기  (E)", delegate { if (current != null) System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + current + "\""); });
        AddItem(cm, "정보 보기  (I)", delegate { info.Visibility = info.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; UpdateInfo(); });
        host.ContextMenu = cm;
        host.SizeChanged += delegate { if (fit) ApplyFit(); Apply(); };
        PreviewKeyDown += OnKey;
        Closed += delegate { cache.Clear(); };

        slide = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        slide.Tick += delegate { Step(1, true); };

        if (!string.IsNullOrEmpty(arg)) Open(arg);
        UpdateStatus();
    }

    static void AddItem(ContextMenu m, string text, Action a)
    {
        MenuItem mi = new MenuItem { Header = text };
        mi.Click += delegate { a(); };
        m.Items.Add(mi);
    }

    // ---------- 열기 / 목록 ----------
    static bool IsImage(string p) { return Exts.Contains(Path.GetExtension(p).ToLowerInvariant()); }

    // 추가기능(3D 보기 등): 같은 폴더의 HuView3D.exe 가 있을 때만 연결. 인터넷으로 내려받지 않는다(사내 배포본만).
    static readonly string[] AddonExts = { ".stp", ".step", ".stl" };

    bool OpenWithAddon(string path)
    {
        if (!AddonExts.Contains(Path.GetExtension(path).ToLowerInvariant())) return false;
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        string addon = Path.Combine(dir, "HuView3D.exe");
        if (File.Exists(addon))
        {
            System.Diagnostics.Process.Start(addon, "\"" + path + "\"");
        }
        else
        {
            L.Show(this, "3D 파일(STP·STEP·STL)은 추가기능 '휴뷰 3D'가 필요합니다.\n\n" +
                "사내 배포 폴더에서 HuView3D.exe 를 받아 HuView.exe 와 같은 폴더에 넣으세요.",
                "추가기능 필요", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        return true;
    }

    void Open(string path)
    {
        if (OpenWithAddon(path)) return;
        try
        {
            if (Directory.Exists(path))
            {
                BuildList(path, null);
            }
            else if (File.Exists(path))
            {
                BuildList(Path.GetDirectoryName(Path.GetFullPath(path)), Path.GetFullPath(path));
            }
            if (files.Count == 0) { Notice("열 수 있는 사진이 없습니다"); return; }
            if (idx < 0) idx = 0;
            if (stripScroll.Visibility == Visibility.Visible) BuildStrip();
            Show(files[idx]);
        }
        catch (Exception e) { Notice("열기 실패: " + e.Message); }
    }

    void BuildList(string dir, string pick)
    {
        files = Directory.EnumerateFiles(dir).Where(IsImage).ToList();
        files.Sort(new NaturalComparer());
        idx = pick == null ? 0 : files.FindIndex(f => string.Equals(f, pick, StringComparison.OrdinalIgnoreCase));
        if (idx < 0 && pick != null) { files.Add(pick); files.Sort(new NaturalComparer()); idx = files.IndexOf(pick); }
    }

    void Show(string path)
    {
        BitmapSource bmp = Load(path);
        if (bmp == null) return;
        current = path; img = bmp;
        view.Source = bmp;
        view.Width = bmp.PixelWidth; view.Height = bmp.PixelHeight;
        hint.Visibility = Visibility.Collapsed;
        rot = 0; flip = false; pan = new Point(0, 0); fit = true;
        edited = false; undo.Clear(); selMode = false; selecting = false; selBox.Visibility = Visibility.Collapsed;
        ReadOrientation(path);
        ApplyFit(); Apply();
        UpdateInfo(); UpdateStatus(); MarkThumb();
        Title = Path.GetFileName(path) + " - 휴뷰";
        Dispatcher.BeginInvoke(new Action(Prefetch), DispatcherPriority.Background);
    }

    BitmapSource Load(string path)
    {
        BitmapSource hit;
        if (cache.TryGetValue(path, out hit)) return hit;
        try
        {
            byte[] data = File.ReadAllBytes(path); // 파일을 잠그지 않는다
            using (MemoryStream ms = new MemoryStream(data))
            {
                BitmapDecoder dec = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                BitmapSource f = dec.Frames[0];
                if (f.CanFreeze) f.Freeze();
                Remember(path, f);
                return f;
            }
        }
        catch (Exception)
        {
            Notice("열 수 없는 형식이거나 손상된 파일입니다: " + Path.GetFileName(path) +
                   (Path.GetExtension(path).ToLowerInvariant().StartsWith(".he") ? "  (HEIC 는 Windows 'HEIF 이미지 확장'이 필요)" : ""));
            return null;
        }
    }

    void Remember(string path, BitmapSource b)
    {
        cache[path] = b; cacheOrder.Remove(path); cacheOrder.Add(path);
        while (cacheOrder.Count > 5) { cache.Remove(cacheOrder[0]); cacheOrder.RemoveAt(0); }
    }

    void Prefetch()
    {
        if (idx < 0) return;
        try
        {
            if (idx + 1 < files.Count) Load(files[idx + 1]);
            if (idx - 1 >= 0) Load(files[idx - 1]);
        }
        catch (Exception) { }
    }

    void ReadOrientation(string path)
    {
        baseRot = 0; baseFlip = false;
        try
        {
            using (FileStream fs = File.OpenRead(path))
            {
                BitmapDecoder dec = BitmapDecoder.Create(fs, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
                BitmapMetadata md = dec.Frames[0].Metadata as BitmapMetadata;
                if (md == null) return;
                object o = md.GetQuery("/app1/ifd/{ushort=274}");
                if (o == null) return;
                switch (Convert.ToInt32(o))
                {
                    case 2: baseFlip = true; break;
                    case 3: baseRot = 180; break;
                    case 4: baseFlip = true; baseRot = 180; break;
                    case 5: baseFlip = true; baseRot = 270; break;
                    case 6: baseRot = 90; break;
                    case 7: baseFlip = true; baseRot = 90; break;
                    case 8: baseRot = 270; break;
                }
            }
        }
        catch (Exception) { }
    }

    // ---------- 보기 변환 ----------
    double TotalRot { get { return ((baseRot + rot) % 360 + 360) % 360; } }

    void ApplyFit()
    {
        if (img == null) return;
        bool swap = ((int)TotalRot / 90) % 2 == 1;
        double w = swap ? img.PixelHeight : img.PixelWidth;
        double h = swap ? img.PixelWidth : img.PixelHeight;
        double vw = host.ActualWidth, vh = host.ActualHeight;
        if (vw <= 0 || vh <= 0) return;
        zoom = Math.Min(1.0, Math.Min(vw / w, vh / h));
        pan = new Point(0, 0);
    }

    void Apply()
    {
        flipT.ScaleX = (baseFlip ^ flip) ? -1 : 1;
        rotT.Angle = TotalRot;
        zoomT.ScaleX = zoom; zoomT.ScaleY = zoom;
        panT.X = pan.X; panT.Y = pan.Y;
        UpdateStatus();
    }

    void ZoomAt(double factor, Point p)
    {
        if (img == null) return;
        double nz = Math.Max(0.02, Math.Min(32, zoom * factor));
        double k = nz / zoom;
        Point c = new Point(p.X - host.ActualWidth / 2, p.Y - host.ActualHeight / 2);
        pan = new Point(c.X - (c.X - pan.X) * k, c.Y - (c.Y - pan.Y) * k);
        zoom = nz; fit = false; Apply();
    }

    void ZoomCenter(double factor) { ZoomAt(factor, new Point(host.ActualWidth / 2, host.ActualHeight / 2)); }

    void SetFit() { fit = true; ApplyFit(); Apply(); }
    void SetActual() { fit = false; zoom = 1; pan = new Point(0, 0); Apply(); }

    // ---------- 이동 ----------
    void Step(int d, bool wrap)
    {
        if (files.Count == 0) return;
        int n = idx + d;
        if (n < 0) n = wrap ? files.Count - 1 : 0;
        if (n >= files.Count) n = wrap ? 0 : files.Count - 1;
        if (n == idx) return;
        idx = n; Show(files[idx]);
    }

    // ---------- 입력 ----------
    void OnWheel(object s, MouseWheelEventArgs e)
    {
        ZoomAt(e.Delta > 0 ? 1.15 : 1 / 1.15, e.GetPosition(host));
    }
    void OnDown(object s, MouseButtonEventArgs e)
    {
        if (selMode && img != null)
        {
            selecting = true; selA = e.GetPosition(host); selB = selA; host.CaptureMouse(); DrawSel(); return;
        }
        if (e.ClickCount == 2) { if (fit) SetActual(); else SetFit(); return; }
        dragging = true; dragStart = e.GetPosition(host); panStart = pan; host.CaptureMouse(); Cursor = Cursors.SizeAll;
    }
    void OnUp(object s, MouseButtonEventArgs e)
    {
        if (selecting) { selecting = false; host.ReleaseMouseCapture(); Notice("선택됨 — Enter: 자르기 · M: 모자이크 · X: 선택 끝"); return; }
        dragging = false; host.ReleaseMouseCapture(); Cursor = Cursors.Arrow;
    }
    void OnMove(object s, MouseEventArgs e)
    {
        if (selecting) { selB = e.GetPosition(host); DrawSel(); return; }
        if (!dragging) return;
        Point p = e.GetPosition(host);
        pan = new Point(panStart.X + p.X - dragStart.X, panStart.Y + p.Y - dragStart.Y);
        fit = false; Apply();
    }
    void OnDrop(object s, DragEventArgs e)
    {
        string[] d = e.Data.GetData(DataFormats.FileDrop) as string[];
        if (d != null && d.Length > 0) Open(d[0]);
    }

    void OnKey(object s, KeyEventArgs e)
    {
        bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
        bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        switch (e.Key)
        {
            case Key.Right: case Key.Down: case Key.PageDown: case Key.Space: Step(1, false); break;
            case Key.Left: case Key.Up: case Key.PageUp: case Key.Back: Step(-1, false); break;
            case Key.Home: if (files.Count > 0) { idx = 0; Show(files[0]); } break;
            case Key.End: if (files.Count > 0) { idx = files.Count - 1; Show(files[idx]); } break;
            case Key.Add: case Key.OemPlus: ZoomCenter(1.25); break;
            case Key.Subtract: case Key.OemMinus: ZoomCenter(1 / 1.25); break;
            case Key.D0: case Key.NumPad0: SetFit(); break;
            case Key.D1: case Key.NumPad1: SetActual(); break;
            case Key.R: rot += shift ? -90 : 90; if (fit) ApplyFit(); Apply(); break;
            case Key.H: flip = !flip; Apply(); break;
            case Key.I: info.Visibility = info.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible; UpdateInfo(); break;
            case Key.B: bgMode = (bgMode + 1) % bgs.Length; Background = bgs[bgMode]; break;
            case Key.F11: case Key.F: ToggleFull(); break;
            case Key.Escape: if (full) ToggleFull(); else if (slide.IsEnabled) ToggleSlide(); break;
            case Key.S: if (ctrl) SaveAs(); else ToggleSlide(); break;
            case Key.E:
                if (ctrl) ResizeImage();
                else if (current != null) System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + current + "\"");
                break;
            case Key.X: ToggleSelect(); break;
            case Key.T: ToggleStrip(); break;
            case Key.V: Compare(); break;
            case Key.Enter: CropSel(); break;
            case Key.M: MosaicSel(); break;
            case Key.Z: if (ctrl) Undo(); break;
            case Key.Delete: DeleteCurrent(); break;
            case Key.O: if (ctrl) PickFile(); break;
            case Key.D: if (ctrl) { if (shift) Unregister(); else RegisterDefault(); } break;
            case Key.C:
                if (ctrl && img != null)
                {
                    if (shift) Clipboard.SetText(current);
                    else Clipboard.SetImage(img);
                    Notice(shift ? "경로를 복사했습니다" : "사진을 복사했습니다 (메일·메신저에 Ctrl+V)");
                }
                break;
            default: return;
        }
        e.Handled = true;
    }

    // ---------- 썸네일 줄 / 2장 비교 ----------
    void ToggleStrip()
    {
        if (stripScroll.Visibility == Visibility.Visible) { stripScroll.Visibility = Visibility.Collapsed; return; }
        stripScroll.Visibility = Visibility.Visible;
        BuildStrip();
    }

    void BuildStrip()
    {
        strip.Children.Clear(); thumbs.Clear();
        for (int i = 0; i < files.Count; i++)
        {
            int n = i;
            Border b = new Border { Width = 90, Height = 84, Margin = new Thickness(3), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Background = Brushes.Black };
            b.Child = new Image { Stretch = Stretch.Uniform };
            b.MouseLeftButtonDown += delegate { idx = n; Show(files[n]); };
            b.ToolTip = Path.GetFileName(files[i]);
            strip.Children.Add(b); thumbs.Add(b);
            string path = files[i]; Border bb = b;
            Dispatcher.BeginInvoke(new Action(delegate { LoadThumb(path, bb); }), DispatcherPriority.Background);
        }
        MarkThumb();
    }

    void LoadThumb(string path, Border b)
    {
        try
        {
            byte[] data = File.ReadAllBytes(path);
            BitmapImage bi = new BitmapImage();
            bi.BeginInit(); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelHeight = 84;
            bi.StreamSource = new MemoryStream(data); bi.EndInit(); bi.Freeze();
            ((Image)b.Child).Source = bi;
        }
        catch (Exception) { }
    }

    void MarkThumb()
    {
        for (int i = 0; i < thumbs.Count; i++) thumbs[i].BorderBrush = i == idx ? Brushes.DeepSkyBlue : Brushes.Transparent;
        if (idx >= 0 && idx < thumbs.Count && stripScroll.Visibility == Visibility.Visible)
            stripScroll.ScrollToHorizontalOffset(Math.Max(0, idx * 96 - stripScroll.ActualWidth / 2 + 48));
    }

    // 지금 사진을 왼쪽 반, 다음 사진을 새 창으로 오른쪽 반에 띄운다
    void Compare()
    {
        if (current == null || files.Count < 2) { Notice("비교하려면 같은 폴더에 사진이 2장 이상 있어야 합니다"); return; }
        string next = files[(idx + 1) % files.Count];
        Rect wa = SystemParameters.WorkArea;
        if (full) ToggleFull();
        WindowState = WindowState.Normal;
        Left = wa.Left; Top = wa.Top; Width = wa.Width / 2; Height = wa.Height;
        System.Diagnostics.Process.Start(Assembly.GetExecutingAssembly().Location, "\"" + next + "\" --right");
        Notice("오른쪽 창에 다음 사진을 띄웠습니다 (양쪽 창에서 각각 ←/→ 로 넘기며 비교)");
    }

    // ---------- 간단 수정 ----------
    BitmapSource Freeze(BitmapSource b) { if (b.CanFreeze && !b.IsFrozen) b.Freeze(); return b; }

    // 회전·반전을 실제 픽셀에 반영한다
    void Bake()
    {
        if (img == null) return;
        BitmapSource b = img;
        if (baseFlip ^ flip) b = new TransformedBitmap(b, new ScaleTransform(-1, 1));
        if (TotalRot != 0) b = new TransformedBitmap(b, new RotateTransform(TotalRot));
        baseRot = 0; baseFlip = false; rot = 0; flip = false;
        SetImage(Freeze(b), false);
    }

    void SetImage(BitmapSource b, bool markEdited)
    {
        img = b; view.Source = b; view.Width = b.PixelWidth; view.Height = b.PixelHeight;
        if (markEdited) edited = true;
        if (fit) ApplyFit();
        Apply(); UpdateInfo();
    }

    void Push() { undo.Add(img); if (undo.Count > 10) undo.RemoveAt(0); }

    void Undo()
    {
        if (undo.Count == 0) { Notice("되돌릴 내용이 없습니다"); return; }
        BitmapSource b = undo[undo.Count - 1]; undo.RemoveAt(undo.Count - 1);
        SetImage(b, true); Notice("되돌렸습니다");
    }

    void ToggleSelect()
    {
        if (img == null) return;
        selMode = !selMode;
        if (selMode) { Bake(); Cursor = Cursors.Cross; Notice("선택 모드 — 끌어서 영역 선택, Enter: 자르기, M: 모자이크, X: 끝"); }
        else { Cursor = Cursors.Arrow; selBox.Visibility = Visibility.Collapsed; Notice("선택 모드 끝"); }
    }

    void DrawSel()
    {
        double x = Math.Min(selA.X, selB.X), y = Math.Min(selA.Y, selB.Y);
        selBox.Margin = new Thickness(x, y, 0, 0);
        selBox.Width = Math.Abs(selA.X - selB.X); selBox.Height = Math.Abs(selA.Y - selB.Y);
        selBox.Visibility = Visibility.Visible;
    }

    // 화면에서 고른 영역 -> 사진 픽셀 영역
    bool SelRect(out Int32Rect r)
    {
        r = new Int32Rect(0, 0, 0, 0);
        if (img == null || selBox.Visibility != Visibility.Visible) return false;
        double cx = host.ActualWidth / 2 + pan.X, cy = host.ActualHeight / 2 + pan.Y;
        double x1 = (Math.Min(selA.X, selB.X) - cx) / zoom + img.PixelWidth / 2.0;
        double y1 = (Math.Min(selA.Y, selB.Y) - cy) / zoom + img.PixelHeight / 2.0;
        double x2 = (Math.Max(selA.X, selB.X) - cx) / zoom + img.PixelWidth / 2.0;
        double y2 = (Math.Max(selA.Y, selB.Y) - cy) / zoom + img.PixelHeight / 2.0;
        int ix1 = (int)Math.Max(0, Math.Floor(x1)), iy1 = (int)Math.Max(0, Math.Floor(y1));
        int ix2 = (int)Math.Min(img.PixelWidth, Math.Ceiling(x2)), iy2 = (int)Math.Min(img.PixelHeight, Math.Ceiling(y2));
        if (ix2 - ix1 < 2 || iy2 - iy1 < 2) return false;
        r = new Int32Rect(ix1, iy1, ix2 - ix1, iy2 - iy1);
        return true;
    }

    void CropSel()
    {
        Int32Rect r;
        if (!selMode || !SelRect(out r)) return;
        Push();
        BitmapSource c = Freeze(new CroppedBitmap(img, r));
        selBox.Visibility = Visibility.Collapsed; fit = true;
        SetImage(c, true); Notice("자르기 완료 — Ctrl+S 로 새 파일에 저장 · Ctrl+Z 되돌리기");
    }

    void MosaicSel()
    {
        Int32Rect r;
        if (!selMode || !SelRect(out r)) return;
        Push();
        BitmapSource src = new FormatConvertedBitmap(img, PixelFormats.Bgra32, null, 0);
        int w = src.PixelWidth, h = src.PixelHeight, stride = w * 4;
        byte[] px = new byte[stride * h];
        src.CopyPixels(px, stride, 0);
        int block = Math.Max(8, Math.Max(r.Width, r.Height) / 12);
        for (int by = r.Y; by < r.Y + r.Height; by += block)
            for (int bx = r.X; bx < r.X + r.Width; bx += block)
            {
                int ex = Math.Min(bx + block, r.X + r.Width), ey = Math.Min(by + block, r.Y + r.Height);
                long sb = 0, sg = 0, sr = 0, sa = 0; int n = 0;
                for (int y = by; y < ey; y++)
                    for (int x = bx; x < ex; x++)
                    {
                        int o = y * stride + x * 4;
                        sb += px[o]; sg += px[o + 1]; sr += px[o + 2]; sa += px[o + 3]; n++;
                    }
                if (n == 0) continue;
                byte ab = (byte)(sb / n), ag = (byte)(sg / n), ar = (byte)(sr / n), aa = (byte)(sa / n);
                for (int y = by; y < ey; y++)
                    for (int x = bx; x < ex; x++)
                    {
                        int o = y * stride + x * 4;
                        px[o] = ab; px[o + 1] = ag; px[o + 2] = ar; px[o + 3] = aa;
                    }
            }
        BitmapSource res = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, stride);
        selBox.Visibility = Visibility.Collapsed;
        SetImage(Freeze(res), true); Notice("모자이크 적용 — Ctrl+S 로 새 파일에 저장 · Ctrl+Z 되돌리기");
    }

    void ResizeImage()
    {
        if (img == null) return;
        Bake();
        string s = Microsoft.VisualBasic.Interaction.InputBox("긴 변을 몇 픽셀로 줄일까요? (현재 " + Math.Max(img.PixelWidth, img.PixelHeight) + ")", "크기 줄이기", "1600");
        int n;
        if (!int.TryParse(s, out n) || n < 16) return;
        int cur = Math.Max(img.PixelWidth, img.PixelHeight);
        if (n >= cur) { Notice("지금보다 작은 값만 됩니다"); return; }
        Push();
        double k = (double)n / cur;
        fit = true;
        SetImage(Freeze(new TransformedBitmap(img, new ScaleTransform(k, k))), true);
        Notice("크기를 줄였습니다 — Ctrl+S 로 새 파일에 저장");
    }

    // 항상 '새 파일'로만 저장한다(원본 덮어쓰기 없음). 다시 인코딩하므로 위치·기기 정보(EXIF)는 들어가지 않는다.
    void SaveAs()
    {
        if (img == null || current == null) return;
        Bake();
        Microsoft.Win32.SaveFileDialog dlg = new Microsoft.Win32.SaveFileDialog();
        dlg.Filter = "PNG|*.png|JPEG|*.jpg|BMP|*.bmp";
        dlg.FileName = Path.GetFileNameWithoutExtension(current) + "_수정";
        dlg.InitialDirectory = Path.GetDirectoryName(current);
        dlg.OverwritePrompt = true;
        if (dlg.ShowDialog() != true) return;
        if (string.Equals(Path.GetFullPath(dlg.FileName), Path.GetFullPath(current), StringComparison.OrdinalIgnoreCase))
        { Notice("원본 파일에는 덮어쓸 수 없습니다. 다른 이름으로 저장하세요"); return; }
        try
        {
            BitmapEncoder enc;
            string ext = Path.GetExtension(dlg.FileName).ToLowerInvariant();
            if (ext == ".jpg" || ext == ".jpeg") { JpegBitmapEncoder j = new JpegBitmapEncoder(); j.QualityLevel = 90; enc = j; }
            else if (ext == ".bmp") enc = new BmpBitmapEncoder();
            else enc = new PngBitmapEncoder();
            BitmapSource outImg = img;
            if (enc is JpegBitmapEncoder && outImg.Format != PixelFormats.Bgr32) outImg = new FormatConvertedBitmap(outImg, PixelFormats.Bgr32, null, 0);
            enc.Frames.Add(BitmapFrame.Create(outImg));
            using (FileStream fs = File.Create(dlg.FileName)) enc.Save(fs);
            Notice("저장했습니다 (위치·기기 정보 제외): " + dlg.FileName);
        }
        catch (Exception e) { Notice("저장 실패: " + e.Message); }
    }

    // ---------- 기본 뷰어 등록 (현재 사용자 영역 HKCU 만 씀, 관리자 권한 불필요) ----------
    const string AppKey = "HuView";
    const string ProgId = "HuView.Image";

    void RegisterDefault()
    {
        string exe = Assembly.GetExecutingAssembly().Location;
        if (L.Show(this,
            "휴뷰를 사진 기본 프로그램 후보로 등록합니다.\n\n" + exe +
            "\n\n이 파일을 옮기거나 지우면 연결이 끊어집니다. 고정된 폴더에 두었는지 확인하세요.\n계속할까요?",
            "기본 뷰어 설정", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            Microsoft.Win32.RegistryKey cu = Microsoft.Win32.Registry.CurrentUser;
            string cmd = "\"" + exe + "\" \"%1\"";
            using (var k = cu.CreateSubKey(@"Software\Classes\" + ProgId))
            {
                k.SetValue("", L.T("휴뷰 사진"));
                using (var i = k.CreateSubKey("DefaultIcon")) i.SetValue("", exe + ",0");
                using (var c = k.CreateSubKey(@"shell\open\command")) c.SetValue("", cmd);
            }
            using (var k = cu.CreateSubKey(@"Software\Classes\Applications\HuView.exe"))
            {
                k.SetValue("FriendlyAppName", L.T("휴뷰"));
                using (var c = k.CreateSubKey(@"shell\open\command")) c.SetValue("", cmd);
                using (var s = k.CreateSubKey("SupportedTypes")) foreach (string x in Exts) s.SetValue(x, "");
            }
            using (var k = cu.CreateSubKey(@"Software\" + AppKey + @"\Capabilities"))
            {
                k.SetValue("ApplicationName", L.T("휴뷰 HuView"));
                k.SetValue("ApplicationDescription", L.T("휴롬 사내 전용 사진 뷰어"));
                using (var f = k.CreateSubKey("FileAssociations")) foreach (string x in Exts) f.SetValue(x, ProgId);
            }
            using (var k = cu.CreateSubKey(@"Software\RegisteredApplications")) k.SetValue(AppKey, @"Software\" + AppKey + @"\Capabilities");
            foreach (string x in Exts)
                using (var k = cu.CreateSubKey(@"Software\Classes\" + x + @"\OpenWithProgids")) k.SetValue(ProgId, new byte[0], Microsoft.Win32.RegistryValueKind.None);
            Notice("등록했습니다. 열린 Windows 설정에서 '휴뷰'를 선택하세요 (Windows 정책상 마지막 선택은 사용자가 직접 해야 합니다)");
            System.Diagnostics.Process.Start("ms-settings:defaultapps?registeredAppUser=" + AppKey);
        }
        catch (Exception e) { Notice("등록 실패: " + e.Message); }
    }

    void Unregister()
    {
        if (L.Show(this, "휴뷰의 기본 프로그램 등록을 해제합니다. 계속할까요?", "등록 해제", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            Microsoft.Win32.RegistryKey cu = Microsoft.Win32.Registry.CurrentUser;
            cu.DeleteSubKeyTree(@"Software\Classes\" + ProgId, false);
            cu.DeleteSubKeyTree(@"Software\Classes\Applications\HuView.exe", false);
            cu.DeleteSubKeyTree(@"Software\" + AppKey, false);
            using (var k = cu.OpenSubKey(@"Software\RegisteredApplications", true)) if (k != null) k.DeleteValue(AppKey, false);
            foreach (string x in Exts)
                using (var k = cu.OpenSubKey(@"Software\Classes\" + x + @"\OpenWithProgids", true)) if (k != null) k.DeleteValue(ProgId, false);
            Notice("등록을 해제했습니다");
        }
        catch (Exception e) { Notice("해제 실패: " + e.Message); }
    }

    void PickFile()
    {
        Microsoft.Win32.OpenFileDialog dlg = new Microsoft.Win32.OpenFileDialog();
        dlg.Filter = L.T("사진|") + string.Join(";", Exts.Select(x => "*" + x)) + "|모든 파일|*.*";
        if (dlg.ShowDialog() == true) Open(dlg.FileName);
    }

    void ToggleFull()
    {
        if (!full) { prevState = WindowState; prevStyle = WindowStyle; WindowStyle = WindowStyle.None; WindowState = WindowState.Maximized; status.Visibility = Visibility.Collapsed; full = true; }
        else { WindowStyle = prevStyle; WindowState = prevState; status.Visibility = Visibility.Visible; full = false; }
    }

    void ToggleSlide()
    {
        if (slide.IsEnabled) { slide.Stop(); Notice("슬라이드쇼 중지"); }
        else if (files.Count > 1) { slide.Start(); Notice("슬라이드쇼 시작 (3초, Esc 또는 S 로 중지)"); }
    }

    void DeleteCurrent()
    {
        if (current == null) return;
        if (L.Show(this, Path.GetFileName(current) + "\n\n휴지통으로 보낼까요?", "삭제", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try
        {
            string gone = current;
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(gone, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            cache.Remove(gone); cacheOrder.Remove(gone);
            files.Remove(gone);
            if (files.Count == 0) { img = null; view.Source = null; current = null; idx = -1; hint.Visibility = Visibility.Visible; UpdateStatus(); return; }
            if (idx >= files.Count) idx = files.Count - 1;
            if (stripScroll.Visibility == Visibility.Visible) BuildStrip();
            Show(files[idx]);
        }
        catch (Exception e) { Notice("삭제 실패: " + e.Message); }
    }

    // ---------- 표시 ----------
    void Notice(string msg) { status.Text = msg; }

    void UpdateStatus()
    {
        if (img == null || current == null) { status.Text = "휴뷰 HuView  |  사진을 끌어다 놓거나 Ctrl+O  |  기본 뷰어 설정: Ctrl+D"; return; }
        status.Text = Path.GetFileName(current) + "    " + img.PixelWidth + " x " + img.PixelHeight +
                      "    " + Math.Round(zoom * 100) + "%" + "    " + (idx + 1) + " / " + files.Count +
                      (slide != null && slide.IsEnabled ? "    ▶ 슬라이드쇼" : "");
    }

    void UpdateInfo()
    {
        if (info.Visibility != Visibility.Visible || current == null || img == null) return;
        StringBuilder sb = new StringBuilder();
        FileInfo fi = new FileInfo(current);
        sb.AppendLine(fi.Name);
        sb.AppendLine(img.PixelWidth + " x " + img.PixelHeight + " 픽셀   " + (fi.Length / 1024) + " KB");
        sb.AppendLine("수정일 " + fi.LastWriteTime.ToString("yyyy-MM-dd HH:mm"));
        try
        {
            using (FileStream fs = File.OpenRead(current))
            {
                BitmapMetadata md = BitmapDecoder.Create(fs, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0].Metadata as BitmapMetadata;
                if (md != null)
                {
                    if (!string.IsNullOrEmpty(md.DateTaken)) sb.AppendLine("촬영일 " + md.DateTaken);
                    if (!string.IsNullOrEmpty(md.CameraModel)) sb.AppendLine("카메라 " + md.CameraModel);
                }
            }
        }
        catch (Exception) { }
        sb.Append(fi.DirectoryName);
        info.Text = sb.ToString();
    }
}
