using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Ssz.Operator.Core.Commands;
using Ssz.Operator.Core.Properties;

namespace Ssz.Operator.Core
{
    /// <summary>
    ///     A small always-visible menu button floated in the top-left corner of a root Play window.
    ///     It is the cross-platform replacement for the WPF window system menu (Alt+Space), which was
    ///     Windows-only: a pure Avalonia flyout that works the same on Windows, Astra Linux and RED OS.
    ///
    ///     From it the operator can open another root Play window and save the current windows layout
    ///     (positions, sizes, maximized state and count). The saved layout is written by
    ///     <see cref="AppRegistryOptions"/> to the user's settings file and restored on the next launch
    ///     by <see cref="WindowsManager"/>.
    ///
    ///     The button is shown only for root windows in desktop play mode (faceplates and the browser
    ///     single-view host do not get it).
    /// </summary>
    public sealed class PlayWindowMenuControl : Button
    {
        #region construction and destruction

        public PlayWindowMenuControl(IPlayWindow playWindow)
        {
            _playWindow = playWindow;

            HorizontalAlignment = HorizontalAlignment.Left;
            VerticalAlignment = VerticalAlignment.Top;
            Margin = new Thickness(12, 8, 0, 0);
            Padding = new Thickness(10, 5);
            CornerRadius = new CornerRadius(14);
            Background = new SolidColorBrush(Color.FromArgb(0xC0, 0x30, 0x30, 0x30));
            Foreground = Brushes.White;
            BorderThickness = new Thickness(0);
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);
            Content = new TextBlock
            {
                Text = "\u2630", // ☰
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center
            };
            ToolTip.SetTip(this, OperatorUIResources.Play_WindowMenuTooltip);

            IsVisible = _playWindow.IsRootWindow &&
                        DsProject.Instance.Mode == DsProject.DsProjectModeEnum.DesktopPlayMode;

            Click += OnClick;
        }

        /// <summary>
        ///     Add the window menu button into the same cell as <paramref name="content"/>, floating
        ///     over the play screen without disturbing its layout. Expects <paramref name="content"/>
        ///     to be a <see cref="Grid"/> (as produced by the sign-in indicator wrapper); otherwise it
        ///     returns the content unchanged.
        /// </summary>
        public static Control AddTo(Control content, IPlayWindow playWindow)
        {
            if (content is Grid grid)
                grid.Children.Add(new PlayWindowMenuControl(playWindow));
            return content;
        }

        #endregion

        #region private functions

        private void OnClick(object? sender, RoutedEventArgs e)
        {
            var newWindowItem = new MenuItem { Header = OperatorUIResources.Play_NewRootWindowMenuItem };
            newWindowItem.Click += (_, _) =>
                CommandsManager.NotifyCommand(_playWindow.MainFrame, CommandsManager.ShowNewRootWindowCommand, null);

            var saveItem = new MenuItem { Header = OperatorUIResources.Play_SaveWindowsPositionsMenuItem };
            saveItem.Click += (_, _) =>
            {
                PlayDsProjectView.SaveCurrentPlayWindowsConfiguration(false);
                MessageBoxHelper.ShowInfo(OperatorUIResources.Play_WindowsPositionsSaved);
            };

            var flyout = new MenuFlyout();
            flyout.Items.Add(newWindowItem);
            flyout.Items.Add(saveItem);
            flyout.ShowAt(this);
        }

        #endregion

        #region private fields

        private readonly IPlayWindow _playWindow;

        #endregion
    }
}
