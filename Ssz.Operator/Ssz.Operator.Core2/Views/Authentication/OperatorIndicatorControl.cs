using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Ssz.Operator.Core.Properties;

namespace Ssz.Operator.Core.Authentication
{
    /// <summary>
    ///     The always-visible sign-in affordance shown over every play screen: a small badge in the
    ///     top-right corner with a lock and the current operator's name. Clicking it signs in (or,
    ///     when already signed in, offers to change operator or sign out). Pure Avalonia, so it works
    ///     the same on Windows, Astra Linux and RED OS.
    ///     <para>
    ///         It hides itself when no sign-in mechanism is configured
    ///         (<see cref="OperatorSession.IsAvailable"/> is false), e.g. a developer build.
    ///     </para>
    /// </summary>
    public sealed class OperatorIndicatorControl : Button
    {
        #region construction and destruction

        public OperatorIndicatorControl()
        {
            HorizontalAlignment = HorizontalAlignment.Right;
            VerticalAlignment = VerticalAlignment.Top;
            Margin = new Thickness(0, 8, 12, 0);
            Padding = new Thickness(10, 5);
            CornerRadius = new CornerRadius(14);
            Background = new SolidColorBrush(Color.FromArgb(0xC0, 0x30, 0x30, 0x30));
            Foreground = Brushes.White;
            BorderThickness = new Thickness(0);
            Cursor = new Avalonia.Input.Cursor(Avalonia.Input.StandardCursorType.Hand);

            _glyphTextBlock = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 14
            };
            _nameTextBlock = new TextBlock
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 0, 0)
            };

            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Children = { _glyphTextBlock, _nameTextBlock }
            };

            Click += OnClick;
        }

        /// <summary>
        ///     Put <paramref name="content"/> and a sign-in badge in the same cell, badge on top, so
        ///     the badge floats over the play screen without disturbing its layout. The badge hides
        ///     itself when no sign-in mechanism is configured.
        /// </summary>
        public static Control WrapWithIndicator(Control content)
        {
            var grid = new Grid();
            grid.Children.Add(content);
            grid.Children.Add(new OperatorIndicatorControl());
            return grid;
        }

        #endregion

        #region protected functions

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            OperatorSession.Changed += UpdateView;
            UpdateView();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            OperatorSession.Changed -= UpdateView;
            base.OnDetachedFromVisualTree(e);
        }

        #endregion

        #region private functions

        private void UpdateView()
        {
            IsVisible = OperatorSession.IsAvailable;
            if (!IsVisible)
                return;

            bool authenticated = OperatorSession.IsAuthenticated;
            _glyphTextBlock.Text = authenticated ? "\U0001F464" : "\U0001F512"; // 👤 / 🔒
            _nameTextBlock.Text = authenticated
                ? OperatorSession.UserName
                : OperatorUIResources.Operator_NotSignedIn;
        }

        private async void OnClick(object? sender, Avalonia.Interactivity.RoutedEventArgs e)
        {
            if (OperatorSession.IsAuthenticated)
            {
                ShowSignedInMenu();
                return;
            }

            await ShowLoginDialogAsync();
        }

        private void ShowSignedInMenu()
        {
            var changeItem = new MenuItem { Header = OperatorUIResources.Login_Title };
            changeItem.Click += async (_, _) => await ShowLoginDialogAsync();

            var signOutItem = new MenuItem { Header = OperatorUIResources.Operator_SignOut };
            signOutItem.Click += async (_, _) =>
            {
                try
                {
                    await OperatorSession.LogoutAsync();
                }
                catch (Exception ex)
                {
                    MessageBoxHelper.ShowError(ex.Message);
                }
            };

            var flyout = new MenuFlyout();
            flyout.Items.Add(changeItem);
            flyout.Items.Add(signOutItem);
            flyout.ShowAt(this);
        }

        private async System.Threading.Tasks.Task ShowLoginDialogAsync()
        {
            try
            {
                var dialog = new LoginWindow();
                if (TopLevel.GetTopLevel(this) is Window owner)
                    await dialog.ShowDialog(owner);
                else
                    dialog.Show();
            }
            catch (Exception ex)
            {
                MessageBoxHelper.ShowError(ex.Message);
            }
        }

        #endregion

        #region private fields

        private readonly TextBlock _glyphTextBlock;
        private readonly TextBlock _nameTextBlock;

        #endregion
    }
}
