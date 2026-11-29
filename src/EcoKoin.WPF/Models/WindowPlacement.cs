using System.Windows;

namespace EcoKoin.WPF.Models
{
    internal static class WindowPlacement
    {
        /// <summary>
        /// Makes <paramref name="next"/> open exactly where <paramref name="previous"/> is: same position and size,
        /// and maximised when the previous window was maximised. Without this, a window created while the user is
        /// full screen opens at its default size and the app seems to "shrink" when pages change.
        /// Call before <paramref name="next"/> is shown.
        /// </summary>
        public static void Inherit(Window previous, Window next)
        {
            // RestoreBounds is the normal-state rectangle, also while the window is maximised or minimised.
            Rect bounds = previous.WindowState == WindowState.Normal
                ? new Rect(previous.Left, previous.Top, previous.Width, previous.Height)
                : previous.RestoreBounds;
            if (bounds.IsEmpty || double.IsNaN(bounds.Left) || double.IsNaN(bounds.Top)
                || bounds.Width <= 0 || bounds.Height <= 0)
                return;

            next.WindowStartupLocation = WindowStartupLocation.Manual;
            next.Left = bounds.Left;
            next.Top = bounds.Top;
            next.Width = bounds.Width;
            next.Height = bounds.Height;
            next.WindowState = previous.WindowState == WindowState.Minimized
                ? WindowState.Normal
                : previous.WindowState;
        }
    }
}
