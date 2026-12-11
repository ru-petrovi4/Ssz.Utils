using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Ssz.Operator.Core.Properties;

namespace Ssz.Operator.Core.Authentication
{
    /// <summary>
    ///     A cross-platform (Windows, Astra Linux, RED OS) sign-in dialog: login and password, and -
    ///     where offered - signing in as the current operating-system account. On a successful
    ///     sign-in it closes; <see cref="OperatorSession"/> then reconnects the data provider.
    /// </summary>
    public sealed class LoginWindow : Window
    {
        #region construction and destruction

        public LoginWindow()
        {
            Title = OperatorUIResources.Login_Title;
            Icon = null;
            CanResize = false;
            SizeToContent = SizeToContent.WidthAndHeight;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            MinWidth = 340;

            _userNameTextBox = new TextBox
            {
                Watermark = OperatorUIResources.Login_UserName,
                Text = OperatorSession.UserName
            };
            _passwordTextBox = new TextBox
            {
                Watermark = OperatorUIResources.Login_Password,
                PasswordChar = '•'
            };
            _passwordTextBox.KeyDown += OnPasswordKeyDown;

            _errorTextBlock = new TextBlock
            {
                Foreground = Brushes.IndianRed,
                TextWrapping = TextWrapping.Wrap,
                IsVisible = false,
                MaxWidth = 320
            };

            _signInButton = new Button
            {
                Content = OperatorUIResources.Login_SignInButton,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                IsDefault = true
            };
            _signInButton.Click += async (_, _) => await SignInAsync(SignInKind.Password);

            var cancelButton = new Button
            {
                Content = OperatorUIResources.Login_Cancel,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                IsCancel = true
            };
            cancelButton.Click += (_, _) => Close();

            var buttonsGrid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,8,*"),
                Margin = new Thickness(0, 4, 0, 0)
            };
            Grid.SetColumn(_signInButton, 0);
            Grid.SetColumn(cancelButton, 2);
            buttonsGrid.Children.Add(_signInButton);
            buttonsGrid.Children.Add(cancelButton);

            var panel = new StackPanel
            {
                Margin = new Thickness(20),
                Spacing = 8
            };
            panel.Children.Add(new TextBlock { Text = OperatorUIResources.Login_UserName });
            panel.Children.Add(_userNameTextBox);
            panel.Children.Add(new TextBlock { Text = OperatorUIResources.Login_Password });
            panel.Children.Add(_passwordTextBox);

            if (OperatorSession.Authentication?.SupportsCurrentWindowsUser == true && OperatingSystem.IsWindows())
            {
                _currentWindowsUserButton = new Button
                {
                    Content = OperatorUIResources.Login_CurrentWindowsUser,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 4, 0, 0)
                };
                _currentWindowsUserButton.Click += async (_, _) => await SignInAsync(SignInKind.CurrentWindowsUser);
                panel.Children.Add(_currentWindowsUserButton);
            }

            panel.Children.Add(_errorTextBlock);
            panel.Children.Add(buttonsGrid);

            Content = panel;

            Opened += (_, _) => _userNameTextBox.Focus();
        }

        #endregion

        #region private functions

        private async void OnPasswordKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                await SignInAsync(SignInKind.Password);
            }
        }

        private async Task SignInAsync(SignInKind kind)
        {
            if (_busy)
                return;
            SetBusy(true);
            try
            {
                OperatorLogonResult result = kind == SignInKind.CurrentWindowsUser
                    ? await OperatorSession.LogonAsCurrentWindowsUserAsync()
                    : await OperatorSession.LogonAsync(_userNameTextBox.Text ?? @"", _passwordTextBox.Text ?? @"");

                if (result.Succeeded)
                {
                    Close();
                    return;
                }

                string message = result.ErrorMessage
                    ?? (result.Rejected
                        ? OperatorUIResources.Login_Rejected
                        : OperatorUIResources.Login_ServerUnavailable);
                ShowError(message);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            _busy = busy;
            _userNameTextBox.IsEnabled = !busy;
            _passwordTextBox.IsEnabled = !busy;
            _signInButton.IsEnabled = !busy;
            if (_currentWindowsUserButton is not null)
                _currentWindowsUserButton.IsEnabled = !busy;
            _signInButton.Content = busy
                ? OperatorUIResources.Login_InProgress
                : OperatorUIResources.Login_SignInButton;
        }

        private void ShowError(string message)
        {
            _errorTextBlock.Text = message;
            _errorTextBlock.IsVisible = !string.IsNullOrEmpty(message);
        }

        #endregion

        #region private fields

        private readonly TextBox _userNameTextBox;
        private readonly TextBox _passwordTextBox;
        private readonly TextBlock _errorTextBlock;
        private readonly Button _signInButton;
        private readonly Button? _currentWindowsUserButton;
        private bool _busy;

        private enum SignInKind
        {
            Password,
            CurrentWindowsUser
        }

        #endregion
    }
}
