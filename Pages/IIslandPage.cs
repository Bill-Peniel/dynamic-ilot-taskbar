using System.Windows;

namespace Ilot.Pages;

// One page of the open island. To add one: implement this and list it in IslandWindow.InitPages.
public interface IIslandPage
{
    FrameworkElement View { get; }
    bool IsWanted(Settings settings);

    void ApplySettings(Settings settings) { }

    // Called with true when the page comes on screen, possibly several times in a row.
    void SetActive(bool active) { }

    // Once per second, on screen or not.
    void Tick() { }
}

sealed class HomePage(FrameworkElement view) : IIslandPage
{
    public FrameworkElement View => view;
    public bool IsWanted(Settings settings) => true;
}

// Elements that handle horizontal drags themselves: no page swipe from there.
interface INoSwipe;
