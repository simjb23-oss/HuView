// HuView3D (휴뷰 3D) v0.1 - 휴뷰 추가기능: 3D 모델 보기 전용
// 지원: STL(바이너리/ASCII)  |  STEP(STP)는 변환 엔진이 필요해 아직 미지원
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
[assembly: AssemblyVersion("0.1.0.0")]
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
        Grid.SetRow(vp, 0); root.Children.Add(vp);

        status.Foreground = new SolidColorBrush(Color.FromRgb(190, 190, 195));
        status.Background = new SolidColorBrush(Color.FromRgb(36, 36, 40));
        status.Padding = new Thickness(10, 4, 10, 4); status.FontSize = 12;
        status.Text = "휴뷰 3D  |  STL 파일을 끌어다 놓으세요  |  왼쪽 드래그 회전 · 오른쪽 드래그 이동 · 휠 확대 · W 와이어 · 0 처음 시점";
        Grid.SetRow(status, 1); root.Children.Add(status);
        Content = root;

        MouseDown += delegate(object s, MouseButtonEventArgs e) { last = e.GetPosition(this); left = e.LeftButton == MouseButtonState.Pressed; right = e.RightButton == MouseButtonState.Pressed || e.MiddleButton == MouseButtonState.Pressed; CaptureMouse(); };
        MouseUp += delegate { left = right = false; ReleaseMouseCapture(); };
        MouseMove += OnMove;
        MouseWheel += delegate(object s, MouseWheelEventArgs e) { dist *= e.Delta > 0 ? 0.88 : 1 / 0.88; UpdateCam(); };
        MouseDoubleClick += delegate { ResetView(); };
        KeyDown += delegate(object s, KeyEventArgs e)
        {
            if (e.Key == Key.D0 || e.Key == Key.NumPad0) ResetView();
            else if (e.Key == Key.W) { wire = !wire; Rebuild(); }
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
            if (ext == ".stp" || ext == ".step")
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
            L.Show(this, "STEP(STP)를 열려면 변환 엔진 step2stl.exe 가 필요합니다.\n\n" +
                "사내 배포 폴더에서 받아 HuView3D.exe 와 같은 폴더에 넣으세요.\n(대신 STL 로 내보낸 파일은 바로 열립니다)",
                "휴뷰 3D", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (converting) return;
        converting = true;
        string tmp = Path.Combine(Path.GetTempPath(), "huview3d_" + Guid.NewGuid().ToString("N") + ".stl");
        temps.Add(tmp);
        status.Text = "STEP 변환 중... (큰 파일은 수십 초 걸릴 수 있습니다)";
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

    void Rebuild()
    {
        if (mesh == null) return;
        Rect3D b = mesh.Bounds;
        center = new Point3D(b.X + b.SizeX / 2, b.Y + b.SizeY / 2, b.Z + b.SizeZ / 2);
        radius = Math.Max(0.001, Math.Sqrt(b.SizeX * b.SizeX + b.SizeY * b.SizeY + b.SizeZ * b.SizeZ) / 2);
        GeometryModel3D gm = new GeometryModel3D(mesh, new DiffuseMaterial(new SolidColorBrush(wire ? Color.FromRgb(60, 60, 70) : Color.FromRgb(170, 185, 205))));
        gm.BackMaterial = new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(120, 90, 90)));
        Model3DGroup g = new Model3DGroup(); g.Children.Add(gm);
        if (wire) g.Children.Add(WireModel(mesh));
        modelHost.Content = g;
        panOff = new Vector3D(); dist = radius * 3.2; UpdateCam();
        status.Text = Path.GetFileName(path) + "    삼각형 " + (mesh.TriangleIndices.Count / 3).ToString("N0") +
            "    크기 " + b.SizeX.ToString("0.##") + " x " + b.SizeY.ToString("0.##") + " x " + b.SizeZ.ToString("0.##") +
            "    (왼쪽 회전 · 오른쪽 이동 · 휠 확대 · W 와이어 · 0 처음 시점)";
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
