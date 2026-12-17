using System;
using System.Collections.Generic;
using System.IO;
using Ssz.Utils; 
using Ssz.Operator.Core;
using Ssz.Operator.Core.Commands;
using Ssz.Operator.Core.Commands.DsCommandOptions;
using Ssz.Operator.Core.ControlsPlay;
using Ssz.Operator.Core.ControlsPlay.VirtualKeyboards;
using Ssz.Operator.Core.DataAccess;
using Ssz.Operator.Core.Addons;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Threading;
using System.ComponentModel;

namespace Ssz.Operator.Core
{
    public class DesktopPlayWindow : Window, IPlayWindow
    {
        #region construction and destruction

        /// <summary>
        ///     rootWindowNum - number of root window starting from 1. If 0, then not root window.
        ///     Not changed during window lifetime.
        /// </summary>
        /// <param name="parentWindow"></param>
        /// <param name="rootWindowNum"></param>
        /// <param name="autoCloseMs"></param>
        public DesktopPlayWindow(IPlayWindow? parentWindow,
            int rootWindowNum,
            int autoCloseMs)
        {
            ParentWindow = parentWindow;
            RootWindowNum = rootWindowNum;

            PlayControlWrapper = new PlayControlWrapper(this); // Because of threading issues
            // Float the operator sign-in badge (top-right) and the windows menu (top-left) over the
            // play screen. The sign-in state is global, so the badge is shown on the primary root
            // window only (RootWindowNum == 1), not repeated on every root/child window. It hides
            // itself when sign-in is not configured; the menu shows only on root windows in desktop
            // play mode.
            Control playContent = PlayControlWrapper;
            if (RootWindowNum == 1)
                playContent = Authentication.OperatorIndicatorControl.WrapWithIndicator(playContent);
            Content = PlayWindowMenuControl.AddTo(playContent, this);

            MainFrame = new Frame(this, @"");

            //var uri = new Uri("pack://application:,,,/Images/Ssz.Operator.ico",
            //    UriKind.RelativeOrAbsolute);
            //Icon = BitmapFrame.Create(uri);
            
            DataContext = new DataValueViewModel(this, false);

            if (autoCloseMs > 0)
            {   
                PointerEntered += (sender, args) =>
                {
                    foreach (var cancellationTokenSource in _autoClose_CancellationTokenSources)
                    {
                        cancellationTokenSource.Cancel();
                    }
                    _autoClose_CancellationTokenSources.Clear();
                };

                PointerExited += (sender, args) =>
                {
                    CancellationTokenSource cts = new();
                    _autoClose_CancellationTokenSources.Add(cts);
                    var cancellationToken = cts.Token;
                    Task.Run(async () =>
                    {
                        await Task.Delay(autoCloseMs);
                        if (!cancellationToken.IsCancellationRequested)
                        {
                            Dispatcher.UIThread.Invoke(() =>
                            {
                                try
                                {
                                    Close();
                                }
                                catch (Exception)
                                {
                                }
                            });
                        }
                    });
                };
            }
        }

        #endregion

        #region public functions        

        public IPlayWindow? ParentWindow { get; private set; }

        /// <summary>
        ///     Depends on RootWindowNum property.
        /// </summary>
        public bool IsRootWindow { get { return RootWindowNum != 0; } }

        /// <summary>
        ///     Number of root window starting from 1. If 0, then not root window.
        ///     Not changed during window lifetime.
        /// </summary>
        public int RootWindowNum { get; private set; }
        
        public PlayControlWrapper PlayControlWrapper { get; }        

        public Frame MainFrame { get; }

        public string WindowCategory { get; set; } = @"";
        
        public CaseInsensitiveOrderedDictionary<List<object?>> WindowVariables { get; } = new();

        /// <summary>
        ///     Gives the window the thin title bar of a tool window, with only the close button, as
        ///     WPF did for its tool windows. Avalonia has no such window style, so on Windows it is
        ///     set on the native window; elsewhere the window keeps its title bar, the minimize and
        ///     maximize buttons being taken away by the caller.
        /// </summary>
        public void SetToolWindowStyle()
        {
            if (!OperatingSystem.IsWindows())
                return;

            IntPtr hwnd = TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;
            if (hwnd == IntPtr.Zero)
                return;

            try
            {
                // The thinner title bar must not change the room the page has, so the window is
                // made smaller by what its client area grew.
                GetClientRect(hwnd, out RECT clientBefore);

                long exStyle = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
                // As WPF did: a tool window that is to be on the taskbar keeps its button there.
                exStyle |= WS_EX_TOOLWINDOW;
                if (ShowInTaskbar)
                    exStyle |= WS_EX_APPWINDOW;
                SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(exStyle));
                SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);

                GetClientRect(hwnd, out RECT clientAfter);
                GetWindowRect(hwnd, out RECT windowRect);
                int dw = (clientAfter.Right - clientAfter.Left) - (clientBefore.Right - clientBefore.Left);
                int dh = (clientAfter.Bottom - clientAfter.Top) - (clientBefore.Bottom - clientBefore.Top);
                if (dw != 0 || dh != 0)
                    SetWindowPos(hwnd, IntPtr.Zero, 0, 0,
                        windowRect.Right - windowRect.Left - dw, windowRect.Bottom - windowRect.Top - dh,
                        SWP_NOMOVE | SWP_NOZORDER | SWP_NOACTIVATE);
            }
            catch (Exception)
            {
                // The window is then shown with the usual title bar.
            }
        }

        #endregion

        #region protected functions

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);

            PlayControlWrapper.Dispose();

            ((DataValueViewModel) DataContext!).Dispose();
        }

        #endregion

        #region private functions        

        #endregion

        #region private fields

        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TOOLWINDOW = 0x00000080;
        private const long WS_EX_APPWINDOW = 0x00040000;
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_FRAMECHANGED = 0x0020;

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT rect);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        private readonly List<CancellationTokenSource> _autoClose_CancellationTokenSources = new();

        #endregion
    }
}