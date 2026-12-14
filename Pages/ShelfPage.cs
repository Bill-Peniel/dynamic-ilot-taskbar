using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Ilot.Core;
using Ilot.Services;
using static Ilot.Lang;

namespace Ilot.Pages;

// Drop files on the island, take them back from here into any window.
public class ShelfPage : StackPanel, IIslandPage
{
    readonly Action _save;
    readonly Shelf _shelf;
    readonly Button _clear;
    readonly UniformGrid _tiles = new() { Columns = 5, Rows = 2, Height = 148 };
    readonly TextBlock _empty = new()
    {
        FontSize = 13, Foreground = Ui.DimText,
        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
    };
    bool _active;

    public FrameworkElement View => this;
    public bool IsWanted(Settings s) => s.ShowShelf;

    // True while one of our files is being dragged out.
    public bool DraggingOut { get; private set; }
    public event Action? DragEnded;

    public ShelfPage(List<string> files, Action save, Style pill)
    {
        _save = save;
        _shelf = new Shelf(files);
        Width = 380;
        var header = new DockPanel { Height = 30, Margin = new Thickness(0, 0, 0, 8) };
        _clear = new Button { Style = pill, Margin = new Thickness() };
        _clear.Click += (_, _) => { _shelf.Clear(); Changed(); };
        DockPanel.SetDock(_clear, Dock.Right);
        header.Children.Add(_clear);
        var title = new TextBlock { FontSize = 17, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        header.Children.Add(title);
        Follow(title, TextBlock.TextProperty, "Étagère");
        Follow(_clear, ContentControl.ContentProperty, "Vider");
        Follow(_empty, TextBlock.TextProperty, "Déposez des fichiers ici pour les garder sous la main");
        Children.Add(header);

        var area = new Grid();
        area.Children.Add(new System.Windows.Shapes.Rectangle
        {
            RadiusX = 12, RadiusY = 12, Stroke = Ui.FaintText, StrokeDashArray = [4, 3], Opacity = 0.6,
        });
        area.Children.Add(_empty);
        area.Children.Add(_tiles);
        Children.Add(area);
        Draw();
    }

    public void Add(string[] files) { if (_shelf.Add(files)) Changed(); }

    public void SetActive(bool active)
    {
        if (active && !_active) _ = PruneAsync();
        _active = active;
    }

    // Forget deleted files, but not those of an unplugged drive. In the background: a network drive may answer slowly.
    async Task PruneAsync()
    {
        var paths = _shelf.Paths.ToList();
        var gone = await Task.Run(() => paths.Where(p => !Path.Exists(p) && Directory.Exists(Path.GetPathRoot(p))).ToList());
        if (gone.Count(_shelf.Remove) > 0) Changed();
    }

    void Changed() { _save(); Draw(); }

    void Draw()
    {
        _tiles.Children.Clear();
        foreach (var path in _shelf.Paths) _tiles.Children.Add(new Tile(this, path));
        bool empty = _shelf.Paths.Count == 0;
        _empty.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        _clear.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
    }

    class Tile : Border, INoSwipe
    {
        static readonly Brush Over = Ui.Brush(Color.FromArgb(0x28, 0xFF, 0xFF, 0xFF));

        readonly ShelfPage _page;
        readonly string _path;
        Point? _pressed;

        public Tile(ShelfPage page, string path)
        {
            (_page, _path) = (page, path);
            CornerRadius = new CornerRadius(10);
            Background = Brushes.Transparent;
            Margin = new Thickness(2);
            Cursor = Cursors.Hand;
            ToolTip = path;

            var name = Path.GetFileName(path.TrimEnd('\\'));
            var image = new Image { Width = 36, Height = 36, Margin = new Thickness(0, 6, 0, 4), Stretch = Stretch.Uniform };
            var content = new StackPanel();
            content.Children.Add(image);
            content.Children.Add(new TextBlock
            {
                Text = name == "" ? path : name, FontSize = 11, Margin = new Thickness(4, 0, 4, 0),
                TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center,
            });
            var remove = new Border
            {
                Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = Ui.Brush(Color.FromRgb(0x3F, 0x3F, 0x46)),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 3, 3, 0), Visibility = Visibility.Hidden,
                Child = new TextBlock
                {
                    Text = "", FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 8,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            };
            Follow(remove, ToolTipProperty, "Retirer de l'étagère");
            var grid = new Grid();
            grid.Children.Add(content);
            grid.Children.Add(remove);
            Child = grid;

            MouseEnter += (_, _) => { Background = Over; remove.Visibility = Visibility.Visible; };
            MouseLeave += (_, _) => { Background = Brushes.Transparent; remove.Visibility = Visibility.Hidden; _pressed = null; };
            remove.MouseLeftButtonDown += (_, e) => e.Handled = true;
            remove.MouseLeftButtonUp += (_, e) => { e.Handled = true; _page._shelf.Remove(_path); _page.Changed(); };
            MouseLeftButtonDown += (_, e) => _pressed = e.GetPosition(this);
            MouseLeftButtonUp += (_, _) => { if (_pressed != null) Open(); _pressed = null; };
            MouseMove += OnMove;
            _ = LoadAsync(image);
        }

        async Task LoadAsync(Image image)
        {
            try { image.Source = await Task.Run(() => ShellImage.Load(_path, 72)); }
            catch (Exception e) { Log.Write(e); }
        }

        void OnMove(object sender, MouseEventArgs e)
        {
            if (_pressed is not { } start || e.LeftButton != MouseButtonState.Pressed) return;
            var moved = e.GetPosition(this) - start;
            if (Math.Abs(moved.X) < 5 && Math.Abs(moved.Y) < 5) return;
            _pressed = null;
            _page.DraggingOut = true;
            // Copy only: dropping on a folder of the same drive would otherwise move the original.
            try { DragDrop.DoDragDrop(this, new DataObject(DataFormats.FileDrop, new[] { _path }), DragDropEffects.Copy); }
            finally { _page.DraggingOut = false; _page.DragEnded?.Invoke(); }
        }

        void Open()
        {
            try { Process.Start(new ProcessStartInfo(_path) { UseShellExecute = true })?.Dispose(); }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException) { Log.Write(e.Message); }
        }
    }
}
