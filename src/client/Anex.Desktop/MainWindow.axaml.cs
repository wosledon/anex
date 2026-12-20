// Copyright 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
// http://www.apache.org/licenses/LICENSE-2.0
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.
// Modified: replaced the scaffold with the MVVM shell, tray icon, notifications, and close-to-tray behavior.

using System.Runtime.InteropServices;
using Anex.Desktop.Services;
using Anex.Desktop.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.Input;

namespace Anex.Desktop;

public partial class MainWindow : Window
{
    private readonly ShellViewModel? _viewModel;
    private readonly INotificationService? _notifications;
    private TrayIcon? _trayIcon;
    private bool _allowClose;

    public MainWindow()
    {
        InitializeComponent();
    }

    public MainWindow(ShellViewModel viewModel, INotificationService notifications)
    {
        _viewModel = viewModel;
        _notifications = notifications;
        InitializeComponent();
        DataContext = viewModel;
        SetupTrayIcon();
    }

    public ShellViewModel ViewModel => _viewModel ?? throw new InvalidOperationException("The design-time window has no view model.");

    private async void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (_viewModel is not null)
        {
            await _viewModel.InitializeAsync();
        }
    }

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        if (_notifications is not null)
        {
            _notifications.Raised -= OnNotification;
        }

        _trayIcon?.Dispose();
        _trayIcon = null;
        _viewModel?.Dispose();
    }

    private void SetupTrayIcon()
    {
        var bitmap = CreateTrayBitmap();
        var menu = new NativeMenu();
        menu.Items.Add(new NativeMenuItem("Show Anex Desktop") { Command = new RelayCommand(ShowWindow) });
        menu.Items.Add(new NativeMenuItem("Quit Anex Desktop") { Command = new RelayCommand(Quit) });
        _trayIcon = new TrayIcon
        {
            Icon = new WindowIcon(bitmap),
            ToolTipText = "Anex Desktop",
            IsVisible = true,
            Menu = menu
        };
        if (_notifications is not null)
        {
            _notifications.Raised += OnNotification;
        }
    }

    private static Bitmap CreateTrayBitmap()
    {
        const int size = 32;
        var bitmap = new WriteableBitmap(new PixelSize(size, size), new Vector(96, 96), PixelFormat.Rgba8888, AlphaFormat.Premul);
        var pixels = new byte[size * size * 4];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var dx = x - size / 2.0;
                var dy = y - size / 2.0;
                if (dx * dx + dy * dy <= 14 * 14)
                {
                    var offset = (y * size + x) * 4;
                    pixels[offset] = 0x1E;
                    pixels[offset + 1] = 0x88;
                    pixels[offset + 2] = 0xE5;
                    pixels[offset + 3] = 0xFF;
                }
            }
        }

        using var framebuffer = bitmap.Lock();
        Marshal.Copy(pixels, 0, framebuffer.Address, pixels.Length);
        return bitmap;
    }

    private void ShowWindow()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void Quit()
    {
        _allowClose = true;
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime lifetime)
        {
            lifetime.Shutdown();
        }
        else
        {
            Close();
        }
    }

    private void OnNotification(object? sender, DesktopNotification notification)
    {
        if (_trayIcon is not null)
        {
            _trayIcon.ToolTipText = $"{notification.Title}: {notification.Message}";
        }

        ShowWindow();
    }
}
