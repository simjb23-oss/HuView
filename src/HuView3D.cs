// HuView3D (휴뷰 3D) v0.2 - 휴뷰 추가기능: 3D 모델 보기 전용
// 지원: STL(바이너리/ASCII) · STEP(STP) · IGES(IGS) — STEP·IGES 는 변환 엔진 step2stl.exe 가 STL 로 바꿔 보여 준다
// 0.2: IGES 열기 · 두 점 길이 재기(M) · 단면 보기(S, [ ]) · 화면 PNG 저장(Ctrl+S) · 파일 열기(Ctrl+O)
// 원칙: 네트워크 코드 없음 · 기록 저장 없음 · 읽기 전용
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

[assembly: AssemblyTitle("HuView3D")]
[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyCompany("Hurom")]

public class App3D : Application
{
    [STAThread]
    public static void Main(string[] args)
    {
        App3D app = new App3D();
        L.Init("auto"); L.Start();
        app.Run(new Viewer3D(args.Length > 0 ? args[0] : null));
    }
}

public class Viewer3D : Window
{
    Viewport3D vp = new Viewport3D();
    PerspectiveCamera cam = new PerspectiveCamera();
    ModelVisual3D modelHost = new ModelVisual3D();
    TextBlock status = new TextBlock();
    Point3D center = new Point3D();
    double radius = 10, yaw = 35, pitch = 25, dist = 30;
    Vector3D panOff = new Vector3D();
    Point last; bool left, right;
    bool wire = false;
    MeshGeometry3D mesh;
    string path;
    ModelVisual3D markHost = new ModelVisual3D();
    bool measuring = false;
    List<Point3D> picks = new List<Point3D>();
    int secAxis = -1;          // -1 끔, 0 X, 1 Y, 2 Z
    double secPos = 0.5;       // 모델 크기 안에서 자르는 위치(0~1)
    const string Help = "왼쪽 회전 · 오른쪽 이동 · 휠 확대 · W 와이어 · M 길이 재기 · S 단면 · [ ] 단면 이동 · Ctrl+S PNG 저장 · 0 처음 시점";

    public Viewer3D(string arg)
    {
        Title = "휴뷰 3D"; Width = 1000; Height = 700; Background = new SolidColorBrush(Color.FromRgb(24, 24, 27));
        AllowDrop = true;
        Drop += delegate(object s, DragEventArgs e) { string[] d = e.Data.GetData(DataFormats.FileDrop) as string[]; if (d != null && d.Length > 0) Load(d[0]); };

        Grid root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        cam.FieldOfView = 45; cam.UpDirection = new Vector3D(0, 0, 1);
        vp.Camera = cam; vp.ClipToBounds = true;
        Model3DGroup lights = new Model3DGroup();
        lights.Children.Add(new AmbientLight(Color.FromRgb(90, 90, 90)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(200, 200, 200), new Vector3D(-1, -1, -1)));
        lights.Children.Add(new DirectionalLight(Color.FromRgb(120, 120, 130), new Vector3D(1, 1, 0.5)));
        vp.Children.Add(new ModelVisual3D { Content = lights });
        vp.Children.Add(modelHost);
        vp.Children.Add(markHost);
        Grid.SetRow(vp, 0); root.Children.Add(vp);

        status.Foreground = new SolidColorBrush(Color.FromRgb(190, 190, 195));
        status.Background = new SolidColorBrush(Color.FromRgb(36, 36, 40));
        status.Padding = new Thickness(10, 4, 10, 4); status.FontSize = 12;
        status.Text = "휴뷰 3D  |  STL · STEP · IGES 파일을 끌어다 놓거나 Ctrl+O  |  " + Help;
        Grid.SetRow(status, 1); root.Children.Add(status);
        Content = root;

        MouseDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (measuring && e.ChangedButton == MouseButton.Left) { Pick(e.GetPosition(vp)); return; }
            last = e.GetPosition(this); left = e.LeftButton == MouseButtonState.Pressed; right = e.RightButton == MouseButtonState.Pressed || e.MiddleButton == MouseButtonState.Pressed; CaptureMouse();
        };
        MouseUp += delegate { left = right = false; ReleaseMouseCapture(); };
        MouseMove += OnMove;
        MouseWheel += delegate(object s, MouseWheelEventArgs e) { dist *= e.Delta > 0 ? 0.88 : 1 / 0.88; UpdateCam(); };
        MouseDoubleClick += delegate { if (!measuring) ResetView(); };
        KeyDown += delegate(object s, KeyEventArgs e)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (ctrl && e.Key == Key.S) SavePng();
            else if (ctrl && e.Key == Key.O) OpenDialog();
            else if (e.Key == Key.D0 || e.Key == Key.NumPad0) ResetView();
            else if (e.Key == Key.W) { wire = !wire; Redraw(); }
            else if (e.Key == Key.M) ToggleMeasure();
            else if (e.Key == Key.Escape) { if (measuring) ToggleMeasure(); }
            else if (e.Key == Key.S) { secAxis = secAxis == 2 ? -1 : secAxis + 1; secPos = 0.5; Redraw(); }
            else if (e.Key == Key.OemOpenBrackets && secAxis >= 0) { secPos = Math.Max(0, secPos - 0.02); Redraw(); }
            else if (e.Key == Key.OemCloseBrackets && secAxis >= 0) { secPos = Math.Min(1, secPos + 0.02); Redraw(); }
            else if (e.Key == Key.F11) { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }
        };
        SizeChanged += delegate { UpdateCam(); };

        if (!string.IsNullOrEmpty(arg)) Load(arg);
        UpdateCam();
    }

    void OnMove(object s, MouseEventArgs e)
    {
        Point p = e.GetPosition(this);
        double dx = p.X - last.X, dy = p.Y - last.Y; last = p;
        if (left) { yaw -= dx * 0.5; pitch = Math.Max(-89, Math.Min(89, pitch + dy * 0.5)); UpdateCam(); }
        else if (right)
        {
            double k = dist * 0.0016;
            double ya = yaw * Math.PI / 180;
            Vector3D rightV = new Vector3D(-Math.Sin(ya), Math.Cos(ya), 0);
            panOff += -rightV * (dx * k) + new Vector3D(0, 0, dy * k);
            UpdateCam();
        }
    }

    void ResetView() { yaw = 35; pitch = 25; panOff = new Vector3D(); dist = radius * 3.2; UpdateCam(); }

    void UpdateCam()
    {
        double ya = yaw * Math.PI / 180, pa = pitch * Math.PI / 180;
        Point3D c = center + panOff;
        Vector3D off = new Vector3D(dist * Math.Cos(pa) * Math.Cos(ya), dist * Math.Cos(pa) * Math.Sin(ya), dist * Math.Sin(pa));
        cam.Position = c + off;
        cam.LookDirection = -off;
        cam.NearPlaneDistance = Math.Max(0.001, dist * 0.01);
        cam.FarPlaneDistance = dist * 100 + radius * 10;
    }

    void Load(string p)
    {
        string ext = Path.GetExtension(p).ToLowerInvariant();
        try
        {
            if (ext == ".stp" || ext == ".step" || ext == ".igs" || ext == ".iges")
            {
                LoadStep(p);
                return;
            }
            if (ext != ".stl") { status.Text = "지원하지 않는 형식입니다: " + ext; return; }
            mesh = ReadStl(p); path = p;
            Rebuild();
            Title = Path.GetFileName(p) + " - 휴뷰 3D";
        }
        catch (Exception e) { status.Text = "열기 실패: " + e.Message; }
    }

    // STEP -> STL 변환은 같은 폴더(또는 engine 폴더)의 step2stl.exe 가 한다. 임시 STL 은 닫을 때 지운다.
    List<string> temps = new List<string>();
    bool converting = false;

    void LoadStep(string p)
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
        string eng = Path.Combine(dir, "step2stl.exe");
        if (!File.Exists(eng)) eng = Path.Combine(dir, "engine", "step2stl.exe");
        if (!File.Exists(eng))
        {
            L.Show(this, "STEP(STP) · IGES(IGS)를 열려면 변환 엔진 step2stl.exe 가 필요합니다.\n\n" +
                "사내 배포 폴더에서 받아 HuView3D.exe 와 같은 폴더에 넣으세요.\n(대신 STL 로 내보낸 파일은 바로 열립니다)",
                "휴뷰 3D", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (converting) return;
        converting = true;
        string tmp = Path.Combine(Path.GetTempPath(), "huview3d_" + Guid.NewGuid().ToString("N") + ".stl");
        temps.Add(tmp);
        status.Text = Path.GetExtension(p).ToUpperInvariant().TrimStart('.') + " 변환 중... (큰 파일은 수십 초 걸릴 수 있습니다)";
        System.Threading.ThreadPool.QueueUserWorkItem(delegate
        {
            string err = null;
            try
            {
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo(eng, "\"" + p + "\" \"" + tmp + "\"");
                psi.CreateNoWindow = true; psi.UseShellExecute = false; psi.RedirectStandardOutput = true;
                using (System.Diagnostics.Process pr = System.Diagnostics.Process.Start(psi))
                {
                    string o = pr.StandardOutput.ReadToEnd();
                    if (!pr.WaitForExit(180000)) { try { pr.Kill(); } catch (Exception) { } err = "변환 시간이 너무 오래 걸립니다(3분 초과)"; }
                    else if (pr.ExitCode != 0) err = "변환 실패: " + o.Trim();
                }
            }
            catch (Exception e) { err = "변환 실패: " + e.Message; }
            Dispatcher.BeginInvoke(new Action(delegate
            {
                converting = false;
                if (err != null) { status.Text = err; return; }
                try { mesh = ReadStl(tmp); path = p; Rebuild(); Title = Path.GetFileName(p) + " - 휴뷰 3D"; }
                catch (Exception e) { status.Text = "열기 실패: " + e.Message; }
            }));
        });
    }

    protected override void OnClosed(EventArgs e)
    {
        foreach (string t in temps) { try { File.Delete(t); } catch (Exception) { } }
        base.OnClosed(e);
    }

    // 새 모델을 열었을 때: 측정 · 단면을 비우고 시점을 맞춘다
    void Rebuild()
    {
        if (mesh == null) return;
        Rect3D b = mesh.Bounds;
        center = new Point3D(b.X + b.SizeX / 2, b.Y + b.SizeY / 2, b.Z + b.SizeZ / 2);
        radius = Math.Max(0.001, Math.Sqrt(b.SizeX * b.SizeX + b.SizeY * b.SizeY + b.SizeZ * b.SizeZ) / 2);
        picks.Clear(); secAxis = -1; secPos = 0.5;
        panOff = new Vector3D(); dist = radius * 3.2; UpdateCam();
        Redraw();
    }

    // 시점은 그대로 두고 모양(와이어 · 단면 · 측정 표시)만 다시 그린다
    void Redraw()
    {
        if (mesh == null) return;
        Rect3D b = mesh.Bounds;
        MeshGeometry3D shown = mesh;
        string sec = "";
        if (secAxis >= 0)
        {
            double lo = secAxis == 0 ? b.X : secAxis == 1 ? b.Y : b.Z;
            double len = secAxis == 0 ? b.SizeX : secAxis == 1 ? b.SizeY : b.SizeZ;
            double cut = lo + len * secPos;
            shown = Section(mesh, secAxis, cut);
            sec = "    단면 " + "XYZ"[secAxis] + " = " + cut.ToString("0.##") + " ([ ] 이동 · S 다음 축)";
        }
        GeometryModel3D gm = new GeometryModel3D(shown, new DiffuseMaterial(new SolidColorBrush(wire ? Color.FromRgb(60, 60, 70) : Color.FromRgb(170, 185, 205))));
        gm.BackMaterial = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(200, 90, 80)));   // 잘린 안쪽이 붉게 보인다
        Model3DGroup g = new Model3DGroup(); g.Children.Add(gm);
        if (wire) g.Children.Add(WireModel(shown));
        modelHost.Content = g;
        DrawMarks();
        status.Text = Path.GetFileName(path) + "    삼각형 " + (mesh.TriangleIndices.Count / 3).ToString("N0") +
            "    크기 " + b.SizeX.ToString("0.##") + " x " + b.SizeY.ToString("0.##") + " x " + b.SizeZ.ToString("0.##") + sec +
            (measuring ? "    " + MeasureText() : "    (" + Help + ")");
    }

    // ---------- 단면: 축에 수직인 평면으로 잘라 cut 보다 작은 쪽만 남긴다 ----------
    static MeshGeometry3D Section(MeshGeometry3D m, int axis, double cut)
    {
        MeshGeometry3D r = new MeshGeometry3D();
        int n = m.TriangleIndices.Count / 3;
        List<Point3D> poly = new List<Point3D>(4);
        for (int i = 0; i < n; i++)
        {
            Point3D a = m.Positions[m.TriangleIndices[i * 3]], b = m.Positions[m.TriangleIndices[i * 3 + 1]], c = m.Positions[m.TriangleIndices[i * 3 + 2]];
            double da = Co(a, axis) - cut, db = Co(b, axis) - cut, dc = Co(c, axis) - cut;
            if (da <= 0 && db <= 0 && dc <= 0) { Add(r, a, b, c); continue; }
            if (da > 0 && db > 0 && dc > 0) continue;
            poly.Clear();
            Point3D[] v = { a, b, c }; double[] d = { da, db, dc };
            for (int k = 0; k < 3; k++)
            {
                int j = (k + 1) % 3;
                if (d[k] <= 0) poly.Add(v[k]);
                if ((d[k] <= 0) != (d[j] <= 0)) { double t = d[k] / (d[k] - d[j]); poly.Add(v[k] + (v[j] - v[k]) * t); }
            }
            for (int k = 1; k + 1 < poly.Count; k++) Add(r, poly[0], poly[k], poly[k + 1]);
        }
        r.Freeze();
        return r;
    }

    static double Co(Point3D p, int axis) { return axis == 0 ? p.X : axis == 1 ? p.Y : p.Z; }

    // ---------- 길이 재기: 모델 위 두 점을 찍으면 거리 ----------
    void ToggleMeasure()
    {
        measuring = !measuring; picks.Clear();
        Cursor = measuring ? Cursors.Cross : null;
        if (mesh != null) Redraw();
        else status.Text = measuring ? MeasureText() : Help;
    }

    string MeasureText()
    {
        if (picks.Count == 0) return "길이 재기: 첫 점을 누르세요 (M · Esc 끝내기)";
        if (picks.Count == 1) return "길이 재기: 둘째 점을 누르세요";
        Vector3D d = picks[1] - picks[0];
        return "길이 " + d.Length.ToString("0.###") + "  (X " + Math.Abs(d.X).ToString("0.###") + " · Y " + Math.Abs(d.Y).ToString("0.###") +
            " · Z " + Math.Abs(d.Z).ToString("0.###") + ")  — 다시 누르면 새로 잽니다";
    }

    void Pick(Point at)
    {
        if (mesh == null) return;
        Point3D? hit = null;
        VisualTreeHelper.HitTest(vp, null, delegate(HitTestResult r)
        {
            RayMeshGeometry3DHitTestResult m = r as RayMeshGeometry3DHitTestResult;
            GeometryModel3D gm = m == null ? null : m.ModelHit as GeometryModel3D;
            if (m != null && m.VisualHit == modelHost && gm != null && !(gm.Material is EmissiveMaterial))   // 와이어 선은 건너뛴다
            { hit = m.PointHit; return HitTestResultBehavior.Stop; }
            return HitTestResultBehavior.Continue;
        }, new PointHitTestParameters(at));
        if (hit == null) return;
        if (picks.Count >= 2) picks.Clear();
        picks.Add(hit.Value);
        Redraw();
    }

    void DrawMarks()
    {
        if (!measuring || picks.Count == 0) { markHost.Content = null; return; }
        MeshGeometry3D m = new MeshGeometry3D();
        double s = radius * 0.012;
        foreach (Point3D p in picks) Cube(m, p, s);
        if (picks.Count == 2) Bar(m, picks[0], picks[1], s * 0.35);
        GeometryModel3D g = new GeometryModel3D(m, new EmissiveMaterial(Brushes.Gold));
        g.BackMaterial = g.Material;
        markHost.Content = g;
    }

    static void Cube(MeshGeometry3D m, Point3D c, double s)
    {
        int b = m.Positions.Count;
        for (int i = 0; i < 8; i++) m.Positions.Add(new Point3D(c.X + ((i & 1) == 0 ? -s : s), c.Y + ((i & 2) == 0 ? -s : s), c.Z + ((i & 4) == 0 ? -s : s)));
        int[] f = { 0, 2, 3, 0, 3, 1, 4, 5, 7, 4, 7, 6, 0, 1, 5, 0, 5, 4, 2, 6, 7, 2, 7, 3, 0, 4, 6, 0, 6, 2, 1, 3, 7, 1, 7, 5 };
        foreach (int i in f) m.TriangleIndices.Add(b + i);
    }

    // 두 점 사이를 십자 모양 띠 두 장으로 그린다(어느 방향에서 봐도 보이게)
    static void Bar(MeshGeometry3D m, Point3D a, Point3D c, double t)
    {
        Vector3D d = c - a; if (d.Length < 1e-12) return;
        Vector3D n1 = Vector3D.CrossProduct(d, new Vector3D(0, 0, 1));
        if (n1.Length < 1e-9 * d.Length) n1 = Vector3D.CrossProduct(d, new Vector3D(0, 1, 0));
        n1.Normalize();
        Vector3D n2 = Vector3D.CrossProduct(d, n1); n2.Normalize();
        foreach (Vector3D n in new Vector3D[] { n1 * t, n2 * t })
        {
            int b = m.Positions.Count;
            m.Positions.Add(a + n); m.Positions.Add(a - n); m.Positions.Add(c - n); m.Positions.Add(c + n);
            m.TriangleIndices.Add(b); m.TriangleIndices.Add(b + 1); m.TriangleIndices.Add(b + 2);
            m.TriangleIndices.Add(b); m.TriangleIndices.Add(b + 2); m.TriangleIndices.Add(b + 3);
        }
    }

    // ---------- 열기 · PNG 저장 (사용자가 고른 곳에만 쓴다) ----------
    void OpenDialog()
    {
        Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog();
        d.Filter = "3D 모델 (*.stl;*.stp;*.step;*.igs;*.iges)|*.stl;*.stp;*.step;*.igs;*.iges|모든 파일 (*.*)|*.*";
        if (d.ShowDialog(this) == true) Load(d.FileName);
    }

    void SavePng()
    {
        if (mesh == null || vp.ActualWidth < 1 || vp.ActualHeight < 1) return;
        Microsoft.Win32.SaveFileDialog d = new Microsoft.Win32.SaveFileDialog();
        d.Filter = "PNG 그림 (*.png)|*.png";
        d.FileName = Path.GetFileNameWithoutExtension(path) + "_3D.png";
        if (d.ShowDialog(this) != true) return;
        if (string.Equals(Path.GetFullPath(d.FileName), Path.GetFullPath(path), StringComparison.OrdinalIgnoreCase)) return;   // 원본 덮어쓰기 막기
        try
        {
            File.WriteAllBytes(d.FileName, RenderPng(2));
            status.Text = "PNG 저장: " + d.FileName;
        }
        catch (Exception e) { status.Text = "PNG 저장 실패: " + e.Message; }
    }

    // 보고서용으로 화면의 scale 배 해상도로 그린다
    byte[] RenderPng(double scale)
    {
        int w = (int)(vp.ActualWidth * scale), h = (int)(vp.ActualHeight * scale);
        DrawingVisual bg = new DrawingVisual();
        using (DrawingContext dc = bg.RenderOpen())
        {
            dc.DrawRectangle(Background, null, new Rect(0, 0, w, h));
            dc.PushTransform(new ScaleTransform(scale, scale));
            dc.DrawRectangle(new VisualBrush(vp), null, new Rect(0, 0, vp.ActualWidth, vp.ActualHeight));
            dc.Pop();
        }
        System.Windows.Media.Imaging.RenderTargetBitmap bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(bg);
        System.Windows.Media.Imaging.PngBitmapEncoder enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using (MemoryStream ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
    }

    static Model3D WireModel(MeshGeometry3D m)
    {
        // 얇은 선을 삼각형으로 흉내내지 않고, 모서리를 작은 사각 띠로 그린다(최대 20만 개 모서리)
        MeshGeometry3D w = new MeshGeometry3D();
        Rect3D b = m.Bounds; double t = Math.Max(b.SizeX, Math.Max(b.SizeY, b.SizeZ)) * 0.0012;
        int tri = Math.Min(m.TriangleIndices.Count / 3, 60000);
        for (int i = 0; i < tri; i++)
            for (int k = 0; k < 3; k++)
            {
                Point3D a = m.Positions[m.TriangleIndices[i * 3 + k]], c = m.Positions[m.TriangleIndices[i * 3 + (k + 1) % 3]];
                Vector3D d = c - a; Vector3D n = Vector3D.CrossProduct(d, new Vector3D(0, 0, 1));
                if (n.Length < 1e-9) n = Vector3D.CrossProduct(d, new Vector3D(0, 1, 0));
                n.Normalize(); n *= t;
                int bse = w.Positions.Count;
                w.Positions.Add(a + n); w.Positions.Add(a - n); w.Positions.Add(c - n); w.Positions.Add(c + n);
                w.TriangleIndices.Add(bse); w.TriangleIndices.Add(bse + 1); w.TriangleIndices.Add(bse + 2);
                w.TriangleIndices.Add(bse); w.TriangleIndices.Add(bse + 2); w.TriangleIndices.Add(bse + 3);
            }
        GeometryModel3D g = new GeometryModel3D(w, new EmissiveMaterial(Brushes.DeepSkyBlue));
        g.BackMaterial = new EmissiveMaterial(Brushes.DeepSkyBlue);
        return g;
    }

    // ---------- STL 읽기 ----------
    static MeshGeometry3D ReadStl(string p)
    {
        byte[] data = File.ReadAllBytes(p);
        MeshGeometry3D m = new MeshGeometry3D();
        bool binary = false;
        if (data.Length >= 84)
        {
            uint n = BitConverter.ToUInt32(data, 80);
            binary = (long)84 + 50L * n == data.Length;
        }
        if (binary) ReadBinary(data, m); else ReadAscii(System.Text.Encoding.ASCII.GetString(data), m);
        if (m.TriangleIndices.Count == 0) throw new InvalidDataException("삼각형이 없는 파일입니다");
        m.Freeze();
        return m;
    }

    static void ReadBinary(byte[] d, MeshGeometry3D m)
    {
        uint n = BitConverter.ToUInt32(d, 80);
        int o = 84;
        for (uint i = 0; i < n; i++)
        {
            o += 12; // 법선은 쓰지 않고 직접 계산
            Point3D a = P(d, o), b = P(d, o + 12), c = P(d, o + 24);
            Add(m, a, b, c);
            o += 38;
        }
    }

    static Point3D P(byte[] d, int o) { return new Point3D(BitConverter.ToSingle(d, o), BitConverter.ToSingle(d, o + 4), BitConverter.ToSingle(d, o + 8)); }

    static void ReadAscii(string text, MeshGeometry3D m)
    {
        List<Point3D> v = new List<Point3D>();
        foreach (string raw in text.Split('\n'))
        {
            string l = raw.Trim();
            if (!l.StartsWith("vertex", StringComparison.OrdinalIgnoreCase)) continue;
            string[] t = l.Split(new char[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            if (t.Length < 4) continue;
            v.Add(new Point3D(double.Parse(t[1], CultureInfo.InvariantCulture), double.Parse(t[2], CultureInfo.InvariantCulture), double.Parse(t[3], CultureInfo.InvariantCulture)));
            if (v.Count == 3) { Add(m, v[0], v[1], v[2]); v.Clear(); }
        }
    }

    static void Add(MeshGeometry3D m, Point3D a, Point3D b, Point3D c)
    {
        Vector3D n = Vector3D.CrossProduct(b - a, c - a);
        if (n.LengthSquared > 0) n.Normalize();
        int i = m.Positions.Count;
        m.Positions.Add(a); m.Positions.Add(b); m.Positions.Add(c);
        m.Normals.Add(n); m.Normals.Add(n); m.Normals.Add(n);
        m.TriangleIndices.Add(i); m.TriangleIndices.Add(i + 1); m.TriangleIndices.Add(i + 2);
    }
}
