using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using static Ilot.Lang;

namespace Ilot.Pages;

public class CalendarPage : StackPanel, IIslandPage
{
    readonly TextBlock _title = new() { FontSize = 17, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
    readonly TextBlock _week = new() { FontSize = 12, Foreground = Ui.DimText, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 3, 0, 0) };
    readonly UniformGrid _days = new() { Columns = 7, Margin = new Thickness(0, 4, 0, 0) };
    readonly UniformGrid _names = new() { Columns = 7, Margin = new Thickness(0, 10, 0, 0) };
    readonly Button _today;
    DateTime _month;
    DateTime _drawn;

    Brush _accent = Brushes.White, _onAccent = Brushes.Black;
    bool _active;

    public FrameworkElement View => this;
    public bool IsWanted(Settings s) => s.ShowCalendar;

    public CalendarPage(Style pill, Style iconPill)
    {
        Width = 380;
        var header = new DockPanel();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, -6, 0) };
        DockPanel.SetDock(buttons, Dock.Right);
        _today = Button("", pill, () => Show(DateTime.Today));
        buttons.Children.Add(_today);
        buttons.Children.Add(Button("", iconPill, () => Show(_month.AddMonths(-1))));
        buttons.Children.Add(Button("", iconPill, () => Show(_month.AddMonths(1))));
        header.Children.Add(buttons);
        header.Children.Add(_title);
        header.Children.Add(_week);
        Children.Add(header);

        Children.Add(_names);
        Children.Add(_days);
        ShowNames();
        Show(DateTime.Today);
    }

    static Button Button(string text, Style style, Action click)
    {
        var b = new Button { Content = text, Style = style };
        b.Click += (_, _) => click();
        return b;
    }

    public void ApplySettings(Settings s)
    {
        var accent = Ui.ReadableOnBlack(Ui.Color(s.Accent, Colors.MediumPurple));
        _accent = Ui.Brush(accent);
        _onAccent = Ui.Luminance(accent) > 0.3 ? Brushes.Black : Brushes.White;
        ShowNames();
        Show(DateTime.Today);
    }

    // Texts that only depend on the language.
    void ShowNames()
    {
        _today.Content = T("Aujourd'hui");
        _names.Children.Clear();
        for (int i = 1; i <= 7; i++) // from Monday
            _names.Children.Add(new TextBlock
            {
                Text = Culture.DateTimeFormat.AbbreviatedDayNames[i % 7], FontSize = 11, Foreground = Ui.DimText, HorizontalAlignment = HorizontalAlignment.Center,
            });
    }

    public void SetActive(bool active)
    {
        if (active && !_active) Show(DateTime.Today);
        _active = active;
    }

    // Midnight may pass while the page stays open.
    public void Tick() { if (_drawn != DateTime.Today) Show(_month); }

    void Show(DateTime date)
    {
        var today = DateTime.Today;
        _drawn = today;
        _month = new DateTime(date.Year, date.Month, 1);
        bool current = _month.Year == today.Year && _month.Month == today.Month;
        var name = _month.ToString("MMMM yyyy", Culture);
        _title.Text = char.ToUpper(name[0], Culture) + name[1..];
        _week.Text = current ? T("Semaine {0}", ISOWeek.GetWeekOfYear(today)) : "";
        _today.Visibility = current ? Visibility.Collapsed : Visibility.Visible;

        _days.Children.Clear();
        var day = _month.AddDays(-(((int)_month.DayOfWeek + 6) % 7)); // back to Monday
        for (int i = 0; i < 42; i++, day = day.AddDays(1)) // always six rows: no jump between months
        {
            bool isToday = day == today, inMonth = day.Month == _month.Month;
            bool weekend = day.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            _days.Children.Add(new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13),
                Background = isToday ? _accent : null,
                Child = new TextBlock
                {
                    Text = day.Day.ToString(), FontSize = 13,
                    FontWeight = isToday ? FontWeights.SemiBold : FontWeights.Normal,
                    Foreground = isToday ? _onAccent : !inMonth ? Ui.FaintText : weekend ? Ui.DimText : Brushes.White,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            });
        }
    }
}
