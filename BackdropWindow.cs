using System.Numerics;
using System.Runtime.InteropServices;
using System.Windows.Media.Animation;
using Windows.UI;
using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using Forms = System.Windows.Forms;
using WpfColor = System.Windows.Media.Color;
using WpfColors = System.Windows.Media.Colors;

namespace Ilot;

// Click-through window right behind the translucent taskbar.
// Drawn by Windows.UI.Composition: real backdrop blur, and animations run in DWM, not here.
public sealed class BackdropWindow : IDisposable
{
    const float Rim = 2; // drawn outside the clipped taskbar, so it stays bright

    readonly Host _host = new();
    readonly object _dispatcherQueue;
    readonly Compositor _compositor;
    readonly DesktopWindowTarget _target;
    readonly ContainerVisual _root;
    readonly Pill _main, _tray;

    public IntPtr Handle => _host.Handle;
    public bool IsVisible { get; private set; }

    public BackdropWindow()
    {
        _dispatcherQueue = CreateDispatcherQueue();
        _compositor = new Compositor();
        _target = CreateTarget(_compositor, _host.Handle);
        _root = _compositor.CreateContainerVisual();
        _target.Root = _root;
        _main = new Pill(_compositor);
        _tray = new Pill(_compositor);
        _root.Children.InsertAtTop(_main.Root);
        _root.Children.InsertAtTop(_tray.Root);
    }

    public void Show() { Native.ShowWindow(Handle, 8); IsVisible = true; } // SW_SHOWNA
    public void Hide() { Native.ShowWindow(Handle, 0); IsVisible = false; }

    public void ApplyStyle(Settings s)
    {
        _main.Build(s);
        _tray.Build(s);
    }

    // Physical pixels, relative to the taskbar window.
    public void Place(double radius, (double L, double R) main, (double L, double R)? tray, int height, int inset)
    {
        _main.Place(main, radius, height, inset);
        _tray.Root.IsVisible = tray != null;
        if (tray is { } t) _tray.Place(t, radius, height, inset);
    }

    public void Dispose()
    {
        _target.Dispose();
        _compositor.Dispose();
        _host.DestroyHandle();
        GC.KeepAlive(_dispatcherQueue);
    }

    sealed class Pill
    {
        readonly Compositor _c;
        readonly CompositionRoundedRectangleGeometry _outer, _inner;
        readonly CompositionGeometricClip _outerClip, _innerClip;
        readonly CompositionEasingFunction _linear, _smooth;

        bool _border = true;

        public ContainerVisual Root { get; }

        public Pill(Compositor c)
        {
            _c = c;
            _outer = c.CreateRoundedRectangleGeometry();
            _inner = c.CreateRoundedRectangleGeometry();
            _outerClip = c.CreateGeometricClip(_outer);
            _innerClip = c.CreateGeometricClip(_inner);
            _linear = c.CreateLinearEasingFunction();
            _smooth = c.CreateCubicBezierEasingFunction(new(0.45f, 0), new(0.55f, 1));
            Root = c.CreateContainerVisual();
            Root.Clip = _outerClip;
        }

        public void Place((double L, double R) x, double radius, int height, int inset)
        {
            var size = new Vector2(MathF.Max(0, (float)(x.R - x.L) + 2 * Rim), height - 2 * inset + 2 * Rim);
            Root.Offset = new((float)x.L - Rim, inset - Rim, 0);
            float cut = _border ? 0 : Rim; // no border: clip it away
            if (Root.Size == size && _outer.Offset.X == cut && _inner.CornerRadius.X == (float)radius) return;
            Root.Size = size;
            _outer.Offset = new(cut);
            _outer.Size = Vector2.Max(Vector2.Zero, size - new Vector2(2 * cut));
            _outer.CornerRadius = new((float)radius + Rim - cut);
            _inner.Offset = new(Rim);
            _inner.Size = Vector2.Max(Vector2.Zero, size - new Vector2(2 * Rim));
            _inner.CornerRadius = new((float)radius);
        }

        public void Build(Settings s)
        {
            _border = s.BarBorder;
            Root.Children.RemoveAll();
            Root.StopAnimation("Opacity");
            Root.Opacity = 1;
            var c1 = ToWinRt(Ui.Color(s.BarColor1, WpfColors.MediumPurple));
            var c2 = ToWinRt(Ui.Color(s.BarColor2, WpfColors.DarkTurquoise));
            bool flow = s.BarAnimation == BarAnimation.Flow;

            // First the rim (full pill), then the body, clipped 2 px inside.
            var body = Layer(Root);
            body.Clip = _innerClip;

            switch (s.BarStyle)
            {
                case BarStyle.Gradient:
                    SlidingGradient(Root, c1, c2, flow);
                    Fill(body, _c.CreateColorBrush(Color.FromArgb(1, 0, 0, 0)));
                    break;

                case BarStyle.Solid:
                    Fill(Root, _c.CreateColorBrush(Lighten(c1, 0.25f)));
                    Fill(body, _c.CreateColorBrush(c1));
                    break;

                case BarStyle.LiquidGlass:
                    Fill(Root, _c.CreateHostBackdropBrush());
                    // Light catches two opposite corners of the rim.
                    Fill(Root, Gradient(new(0, 0), new(1, 1), (0, White(230)), (0.3f, White(60)), (0.7f, White(40)), (1, White(200))));
                    Fill(body, _c.CreateHostBackdropBrush());
                    Fill(body, _c.CreateColorBrush(White(26)));
                    Fill(body, Gradient(new(0, 0), new(0, 1), (0, White(120)), (0.28f, White(30)), (0.6f, White(4)), (1, White(64))));
                    if (flow) Sheen(body);
                    break;

                case BarStyle.Frosted:
                    Fill(Root, _c.CreateHostBackdropBrush());
                    Fill(Root, _c.CreateColorBrush(White(70)));
                    Fill(body, _c.CreateHostBackdropBrush());
                    Fill(body, Gradient(new(0, 0), new(1, 0), (0, Alpha(c1, 120)), (1, Alpha(c2, 120))));
                    if (flow) Sheen(body);
                    break;

                case BarStyle.Neon:
                    SlidingGradient(Root, c1, c2, flow);
                    Fill(body, _c.CreateColorBrush(Color.FromArgb(255, 6, 6, 10)));
                    // Glow bleeding inwards from the rim.
                    Fill(body, Gradient(new(0, 0), new(0, 1), (0, Alpha(c1, 110)), (0.45f, Alpha(c1, 0)), (0.55f, Alpha(c2, 0)), (1, Alpha(c2, 110))));
                    break;

                case BarStyle.Aurora:
                    Fill(Root, _c.CreateColorBrush(White(60)));
                    Fill(body, _c.CreateColorBrush(Color.FromArgb(255, 8, 10, 24)));
                    Blob(body, c1, 0.0f, 0.35f, 11, flow);
                    Blob(body, c2, 0.6f, 0.2f, 14, flow);
                    Blob(body, Mix(c1, c2), 0.3f, 0.65f, 17, flow);
                    break;

                case BarStyle.Transparent:
                    Fill(Root, _c.CreateColorBrush(White(1)));
                    break;
            }
            // Everything added to Root after the body would cover it.
            Root.Children.Remove(body);
            Root.Children.InsertAtTop(body);

            if (s.BarAnimation == BarAnimation.Breathe)
            {
                var a = _c.CreateScalarKeyFrameAnimation();
                a.InsertKeyFrame(0, 0.45f);
                a.InsertKeyFrame(1, 1, _smooth);
                Start(Root, "Opacity", a, 2.6);
            }
        }

        ContainerVisual Layer(ContainerVisual parent)
        {
            var v = _c.CreateContainerVisual();
            v.RelativeSizeAdjustment = Vector2.One;
            parent.Children.InsertAtTop(v);
            return v;
        }

        SpriteVisual Fill(ContainerVisual parent, CompositionBrush brush)
        {
            var v = _c.CreateSpriteVisual();
            v.RelativeSizeAdjustment = Vector2.One;
            v.Brush = brush;
            parent.Children.InsertAtTop(v);
            return v;
        }

        CompositionLinearGradientBrush Gradient(Vector2 from, Vector2 to, params (float At, Color Color)[] stops)
        {
            var b = _c.CreateLinearGradientBrush();
            b.StartPoint = from;
            b.EndPoint = to;
            foreach (var (at, color) in stops) b.ColorStops.Add(_c.CreateColorGradientStop(at, color));
            return b;
        }

        // Two periods wide, sliding by exactly one: the loop is seamless.
        void SlidingGradient(ContainerVisual parent, Color c1, Color c2, bool flow)
        {
            if (!flow) { Fill(parent, Gradient(new(0, 0), new(1, 0), (0, c1), (1, c2))); return; }
            var v = Fill(parent, Gradient(new(0, 0), new(1, 0), (0, c1), (0.25f, c2), (0.5f, c1), (0.75f, c2), (1, c1)));
            v.RelativeSizeAdjustment = new(2, 1);
            Slide(v, -1, 0, 9, _linear, false);
        }

        void Sheen(ContainerVisual parent)
        {
            var v = Fill(parent, Gradient(new(0, 0), new(1, 0.4f), (0, White(0)), (0.5f, White(110)), (1, White(0))));
            v.RelativeSizeAdjustment = new(0.22f, 1);
            Slide(v, -0.3f, 2.2f, 8, _smooth, false); // the overshoot is the pause between two passes
        }

        void Blob(ContainerVisual parent, Color color, float from, float to, double seconds, bool move)
        {
            var b = _c.CreateRadialGradientBrush();
            b.ColorStops.Add(_c.CreateColorGradientStop(0, color));
            b.ColorStops.Add(_c.CreateColorGradientStop(1, Alpha(color, 0)));
            var v = Fill(parent, b);
            v.RelativeSizeAdjustment = new(0.6f, 2.4f);
            if (move) Slide(v, from - 0.15f, to, seconds, _smooth, true);
            else v.RelativeOffsetAdjustment = new(from, -0.7f, 0);
            if (move) v.Offset = Vector3.Zero;
        }

        void Slide(Visual v, float from, float to, double seconds, CompositionEasingFunction ease, bool alternate)
        {
            float y = v.RelativeSizeAdjustment.Y > 1 ? -0.7f : 0;
            var a = _c.CreateVector3KeyFrameAnimation();
            a.InsertKeyFrame(0, new(from, y, 0));
            a.InsertKeyFrame(1, new(to, y, 0), ease);
            Start(v, "RelativeOffsetAdjustment", a, seconds, alternate);
        }

        static void Start(Visual v, string property, KeyFrameAnimation a, double seconds, bool alternate = true)
        {
            a.Duration = TimeSpan.FromSeconds(seconds);
            a.IterationBehavior = AnimationIterationBehavior.Forever;
            if (alternate) a.Direction = Windows.UI.Composition.AnimationDirection.Alternate;
            v.StartAnimation(property, a);
        }

        static Color ToWinRt(WpfColor c) => Color.FromArgb(255, c.R, c.G, c.B);
        static Color Alpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);
        static Color White(byte a) => Color.FromArgb(a, 255, 255, 255);
        static Color Mix(Color a, Color b) => Color.FromArgb(255, (byte)((a.R + b.R) / 2), (byte)((a.G + b.G) / 2), (byte)((a.B + b.B) / 2));
        static Color Lighten(Color c, float k) => Color.FromArgb(255, (byte)(c.R + (255 - c.R) * k), (byte)(c.G + (255 - c.G) * k), (byte)(c.B + (255 - c.B) * k));
    }

    // ---- Win32 plumbing ----

    sealed class Host : Forms.NativeWindow
    {
        const int WS_POPUP = unchecked((int)0x80000000), WS_EX_TOPMOST = 8, WS_EX_NOREDIRECTIONBITMAP = 0x200000;

        public Host()
        {
            CreateHandle(new Forms.CreateParams
            {
                Caption = "Ilot - fond de barre",
                Style = WS_POPUP,
                ExStyle = WS_EX_TOPMOST | WS_EX_NOREDIRECTIONBITMAP
                    | (int)(Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE),
            });
            Native.SetLayeredWindowAttributes(Handle, 0, 255, 2);
            int on = 1;
            DwmSetWindowAttribute(Handle, 17, ref on, 4); // DWMWA_USE_HOSTBACKDROPBRUSH
        }
    }

    [ComImport, Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICompositorDesktopInterop
    {
        void CreateDesktopWindowTarget(IntPtr hwnd, [MarshalAs(UnmanagedType.Bool)] bool topmost, out IntPtr target);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct DispatcherQueueOptions { public int Size, ThreadType, ApartmentType; }

    [DllImport("CoreMessaging.dll", PreserveSig = false)]
    static extern void CreateDispatcherQueueController(DispatcherQueueOptions o, [MarshalAs(UnmanagedType.IUnknown)] out object controller);

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h, int attribute, ref int value, int size);

    // A Compositor needs a DispatcherQueue on its thread; WPF does not create one.
    static object CreateDispatcherQueue()
    {
        CreateDispatcherQueueController(new() { Size = 12, ThreadType = 2, ApartmentType = 0 }, out var controller);
        return controller;
    }

    static DesktopWindowTarget CreateTarget(Compositor compositor, IntPtr hwnd)
    {
        var unknown = ((WinRT.IWinRTObject)compositor).NativeObject.ThisPtr;
        var interop = (ICompositorDesktopInterop)Marshal.GetObjectForIUnknown(unknown);
        interop.CreateDesktopWindowTarget(hwnd, false, out var ptr);
        try { return DesktopWindowTarget.FromAbi(ptr); }
        finally { Marshal.Release(ptr); }
    }
}

static class Ui
{
    public static WpfColor Color(string hex, WpfColor fallback)
    {
        try { return (WpfColor)System.Windows.Media.ColorConverter.ConvertFromString(hex); }
        catch (FormatException) { return fallback; }
    }

    public static readonly System.Windows.Media.Brush DimText = Brush(WpfColor.FromRgb(0xA1, 0xA1, 0xAA));
    public static readonly System.Windows.Media.Brush FaintText = Brush(WpfColor.FromRgb(0x5A, 0x5A, 0x63));

    public static double Luminance(WpfColor c)
    {
        static double Lin(byte v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

    // Lightens dark accents until they reach a 3:1 contrast on the black island.
    public static WpfColor ReadableOnBlack(WpfColor c)
    {
        while ((Luminance(c) + 0.05) / 0.05 < 3)
            c = WpfColor.FromRgb((byte)(c.R + (255 - c.R) * 0.08 + 1), (byte)(c.G + (255 - c.G) * 0.08 + 1), (byte)(c.B + (255 - c.B) * 0.08 + 1));
        return c;
    }

    // Frozen brushes can be shared between elements safely.
    public static System.Windows.Media.SolidColorBrush Brush(WpfColor color)
    {
        var b = new System.Windows.Media.SolidColorBrush(color);
        b.Freeze();
        return b;
    }

    public static DoubleAnimation Loop(double from, double to, double seconds, bool reverse)
    {
        var a = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds)) { RepeatBehavior = RepeatBehavior.Forever, AutoReverse = reverse };
        Timeline.SetDesiredFrameRate(a, 20); // keeps the iGPU idle
        return a;
    }
}
