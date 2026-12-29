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
// Modified to roll back a newly started connector when ZCode configuration fails (2026-12-29).

using Anex.Client.Core.Api;
using Anex.Client.Core.Authentication;
using Anex.Client.Core.ClientConfiguration;
using Anex.Client.Core.Connector;
using Anex.Client.Core.Diagnostics;
using Anex.Desktop.Services;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Anex.Desktop.ViewModels;

public sealed partial class ShellViewModel : ObservableObject, IDisposable
{
    private readonly IAuthenticationService _authentication;
    private readonly ITokenService _tokens;
    private readonly IAnexApiClient _api;
    private readonly IConnectorHost _connector;
    private readonly IClientConfigurationService _clientConfiguration;
    private readonly IDoctorService _doctor;
    private readonly IClipboardService _clipboard;
    private readonly INotificationService _notifications;
    private readonly IBrowserService _browser;
    private readonly Uri _gatewayBaseUri;
    private bool _initialized;

    public ShellViewModel(
        IAuthenticationService authentication,
        ITokenService tokens,
        IAnexApiClient api,
        IConnectorHost connector,
        IClientConfigurationService clientConfiguration,
        IDoctorService doctor,
        IClipboardService clipboard,
        INotificationService notifications,
        IBrowserService browser,
        Uri gatewayBaseUri)
    {
        _authentication = authentication;
        _tokens = tokens;
        _api = api;
        _connector = connector;
        _clientConfiguration = clientConfiguration;
        _doctor = doctor;
        _clipboard = clipboard;
        _notifications = notifications;
        _browser = browser;
        _gatewayBaseUri = gatewayBaseUri;
    }

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private bool useDeviceFlow;

    [ObservableProperty]
    private bool isAuthenticated;

    [ObservableProperty]
    private bool isConnectorRunning;

    [ObservableProperty]
    private string selectedModel = "company-default";

    [ObservableProperty]
    private string displayName = "Not signed in";

    [ObservableProperty]
    private string organization = "-";

    [ObservableProperty]
    private string device = "-";

    [ObservableProperty]
    private string session = "-";

    [ObservableProperty]
    private string tokenExpiry = "-";

    [ObservableProperty]
    private string connectorAddress = "Stopped";

    [ObservableProperty]
    private string notificationText = string.Empty;

    [ObservableProperty]
    private string configurationInstructions = "Select a client to generate its Anex configuration.";

    [ObservableProperty]
    private string diagnosticsText = "Run diagnostics to check credentials, gateway, OIDC, and connector health.";

    public async Task InitializeAsync()
    {
        if (_initialized)
        {
            return;
        }

        _initialized = true;
        _tokens.TokenRotated += OnTokenRotated;
        _tokens.AuthenticationRequired += OnAuthenticationRequired;
        _tokens.SessionRevoked += OnSessionRevoked;
        _connector.StateChanged += OnConnectorStateChanged;
        _notifications.Raised += OnNotificationRaised;
        await RefreshStatusAsync();
    }

    [RelayCommand]
    private async Task LoginAsync() => await RunAsync(async () =>
    {
        if (UseDeviceFlow)
        {
            await _authentication.LoginDeviceAsync(new DesktopUserCodePresenter(_notifications));
        }
        else
        {
            await _authentication.LoginAuthorizationCodeAsync(openBrowser: true);
        }

        await RefreshStatusAsync();
        _notifications.Show("Anex sign-in", "Company sign-in completed.", DesktopNotificationLevel.Information);
    });

    [RelayCommand]
    private async Task LogoutAsync() => await RunAsync(async () =>
    {
        await _tokens.RevokeAsync();
        await RefreshStatusAsync();
        _notifications.Show("Anex sign-out", "The device session was revoked.", DesktopNotificationLevel.Information);
    });

    [RelayCommand]
    private async Task CopyTokenAsync() => await RunAsync(async () =>
    {
        var token = await _tokens.GetAccessTokenAsync();
        await _clipboard.SetTextAsync(token);
        _notifications.Show("Token copied", "The short-lived token was copied to the clipboard.", DesktopNotificationLevel.Information);
    });

    [RelayCommand]
    private Task RefreshAsync() => RunAsync(RefreshStatusAsync);

    [RelayCommand]
    private async Task StartConnectorAsync() => await RunAsync(async () =>
    {
        await _connector.StartAsync();
        await RefreshStatusAsync();
        _notifications.Show("Local connector", "The loopback connector is running.", DesktopNotificationLevel.Information);
    });

    [RelayCommand]
    private async Task StopConnectorAsync() => await RunAsync(async () =>
    {
        await _connector.StopAsync();
        await RefreshStatusAsync();
        _notifications.Show("Local connector", "The loopback connector was stopped.", DesktopNotificationLevel.Information);
    });

    [RelayCommand]
    private async Task DiagnoseAsync() => await RunAsync(async () =>
    {
        var report = await _doctor.RunAsync();
        DiagnosticsText = string.Join(
            Environment.NewLine,
            report.Checks.Select(check => $"{(check.Success ? "OK" : "ATTENTION")}  {check.Name}: {check.Detail}"));
        _notifications.Show(
            "Diagnostics",
            report.IsHealthy ? "All diagnostic checks passed." : "One or more diagnostic checks need attention.",
            report.IsHealthy ? DesktopNotificationLevel.Information : DesktopNotificationLevel.Warning);
    });

    [RelayCommand]
    private async Task ConfigureCopilotAsync() => await RunAsync(async () =>
    {
        var result = await _clientConfiguration.ConfigureCopilotAsync(SelectedModel, useLocalConnector: false);
        ConfigurationInstructions = result.Instructions;
        _notifications.Show("Copilot CLI", "Copilot configuration is ready. No long-term Anex key was stored.", DesktopNotificationLevel.Information);
    });

    [RelayCommand]
    private async Task ConfigureZCodeAsync() => await RunAsync(async () =>
    {
        var startedConnector = false;
        var configurationCompleted = false;
        try
        {
            if (!_connector.Status.IsRunning)
            {
                await _connector.StartAsync();
                startedConnector = true;
            }

            var result = await _clientConfiguration.ConfigureZCodeAsync(SelectedModel);
            configurationCompleted = true;
            ConfigurationInstructions = result.Instructions;
            await RefreshStatusAsync();
            _notifications.Show("ZCode", "ZCode now uses the Anex loopback connector.", DesktopNotificationLevel.Information);
        }
        catch
        {
            if (startedConnector && !configurationCompleted)
            {
                await _connector.StopAsync();
                IsConnectorRunning = _connector.Status.IsRunning;
                ConnectorAddress = _connector.Status.Address?.ToString() ?? "Stopped";
            }

            throw;
        }
    });

    [RelayCommand]
    private async Task ConfigureIdeAsync() => await RunAsync(async () =>
    {
        var result = await _clientConfiguration.ConfigureIdeAsync(SelectedModel);
        ConfigurationInstructions = result.Instructions;
        _notifications.Show("IDE plugin", "IDE integration settings are ready.", DesktopNotificationLevel.Information);
    });

    [RelayCommand]
    private Task OpenPersonalRoutesAsync() => _browser.OpenAsync(new Uri(_gatewayBaseUri, "/employee/routing"));

    [RelayCommand]
    private Task OpenPersonalSuppliersAsync() => _browser.OpenAsync(new Uri(_gatewayBaseUri, "/employee/suppliers"));

    private async Task RefreshStatusAsync()
    {
        var status = await _tokens.GetStatusAsync();
        IsAuthenticated = status.IsAuthenticated;
        DisplayName = status.EmployeeId ?? "Not signed in";
        Organization = status.OrganizationId ?? "-";
        Device = status.DeviceId ?? "-";
        Session = status.SessionId ?? "-";
        TokenExpiry = status.AccessTokenExpiresAt?.ToString("O") ?? "-";
        IsConnectorRunning = _connector.Status.IsRunning;
        ConnectorAddress = _connector.Status.Address?.ToString() ?? "Stopped";
        if (!status.IsAuthenticated)
        {
            return;
        }

        try
        {
            var user = await _authentication.GetUserInfoAsync();
            if (user is not null)
            {
                DisplayName = user.Name ?? user.Email ?? user.EmployeeId;
                Organization = user.OrgNodeId;
            }
        }
        catch (AuthenticationRequiredException)
        {
            IsAuthenticated = false;
            DisplayName = "Session expired";
        }
        catch (ApiException exception)
        {
            _notifications.Show("Status", $"Could not refresh account details: {exception.Message}", DesktopNotificationLevel.Warning);
        }
    }

    private async Task RunAsync(Func<Task> action)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await action();
        }
        catch (AuthenticationRequiredException exception)
        {
            NotificationText = exception.Message;
            _notifications.Show("Anex authentication", exception.Message, DesktopNotificationLevel.Warning);
            await RefreshStatusAsync();
        }
        catch (Exception exception)
        {
            NotificationText = exception.Message;
            _notifications.Show("Anex error", exception.Message, DesktopNotificationLevel.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OnTokenRotated(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() => _ = RefreshStatusAsync());

    private void OnAuthenticationRequired(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            NotificationText = "The Anex session expired. Sign in again.";
            _notifications.Show("Session expired", NotificationText, DesktopNotificationLevel.Warning);
            _ = RefreshStatusAsync();
        });

    private void OnSessionRevoked(object? sender, EventArgs e) =>
        Dispatcher.UIThread.Post(() =>
        {
            NotificationText = "The Anex device session was revoked. Sign in again.";
            _notifications.Show("Session revoked", NotificationText, DesktopNotificationLevel.Warning);
            _ = RefreshStatusAsync();
        });

    private void OnConnectorStateChanged(object? sender, ConnectorStatus status) =>
        Dispatcher.UIThread.Post(() =>
        {
            IsConnectorRunning = status.IsRunning;
            ConnectorAddress = status.Address?.ToString() ?? "Stopped";
        });

    private void OnNotificationRaised(object? sender, DesktopNotification notification) =>
        Dispatcher.UIThread.Post(() => NotificationText = $"{notification.Title}: {notification.Message}");

    public void Dispose()
    {
        _tokens.TokenRotated -= OnTokenRotated;
        _tokens.AuthenticationRequired -= OnAuthenticationRequired;
        _tokens.SessionRevoked -= OnSessionRevoked;
        _connector.StateChanged -= OnConnectorStateChanged;
        _notifications.Raised -= OnNotificationRaised;
    }

    private sealed class DesktopUserCodePresenter : IUserCodePresenter
    {
        private readonly INotificationService _notificationService;

        public DesktopUserCodePresenter(INotificationService notificationService) => _notificationService = notificationService;

        public Task PresentAsync(Anex.Contracts.Auth.DeviceAuthorizationResponse response, CancellationToken cancellationToken = default)
        {
            _notificationService.Show(
                "Company sign-in",
                $"Open {response.VerificationUri} and enter code {response.UserCode}.",
                DesktopNotificationLevel.Information);
            return Task.CompletedTask;
        }
    }
}
