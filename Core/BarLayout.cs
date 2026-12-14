namespace Ilot.Core;

public readonly record struct Box(int Left, int Top, int Right, int Bottom)
{
    public bool IsEmpty => Right <= Left;
}

// What was measured. Sizes in physical pixels; Left, Right and the cursor are relative to the bar.
public readonly record struct BarInput(
    int Top, int Width, int Height, int ScreenHeight,
    double Left, double Right, double LeftIcons, double RightIcons,
    int CursorX, int CursorY, bool Hover);

// What to apply. The real icons sit between IconsLeft and IconsRight, ours on each side of them.
public readonly record struct BarState(
    int IconsLeft, int IconsRight, bool SlidOut, bool Sliding, bool Armed, bool OverOwnIcons, Box Keep);

// Geometry of the styled taskbar. No Windows call here.
public static class BarLayout
{
    // Edges of the pill around the real icons, relative to the bar.
    public static (double Left, double Right) Target(
        int barLeft, int barRight, int iconsLeft, int iconsRight, double leftIcons, double rightIcons, double padding) =>
        (Math.Max(barLeft, iconsLeft - (leftIcons > 0 ? leftIcons : padding)) - barLeft,
         Math.Min(barRight, iconsRight + (rightIcons > 0 ? rightIcons : padding)) - barLeft);

    // One animation step; snaps to the target once close enough.
    public static double Ease(double current, double target, double epsilon)
    {
        double next = current + (target - current) * 0.2;
        return Math.Abs(next - target) < epsilon ? target : next;
    }

    public static BarState Compute(in BarInput b)
    {
        double iconsLeft = Math.Min(b.Left + b.LeftIcons, b.Right);
        double iconsRight = Math.Max(b.Right - b.RightIcons, iconsLeft);

        bool inBar = b.CursorY >= 0 && b.CursorY < b.Height;
        bool slidOut = b.Top >= b.ScreenHeight - 4; // auto-hidden, 2 px left on screen
        bool sliding = !slidOut && b.Top > b.ScreenHeight - b.Height;
        bool armed = slidOut && inBar; // mouse on the bottom edge: the bar is about to slide in
        bool overOwn = b.Hover && !slidOut && (b.CursorX < iconsLeft || b.CursorX >= iconsRight);

        // Bits of the real taskbar kept outside the pill to catch the mouse:
        Box keep =
            armed ? new(b.CursorX - 5, 1, b.CursorX + 6, 2) // a speck under the cursor
            : slidOut ? new(0, 1, b.Width, 2)               // the whole bottom line of the screen
            : overOwn ? new(b.CursorX - 1, b.CursorY - 1, b.CursorX + 2, b.CursorY + 2) // else Windows hides the bar
            : default;
        return new((int)iconsLeft, (int)iconsRight, slidOut, sliding, armed, overOwn, keep);
    }
}
