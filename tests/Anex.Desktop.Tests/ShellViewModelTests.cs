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
// Modified for the cross-surface Anex console redesign (2026-12-20).
// Modified to verify ZCode configuration failure rolls back connector startup (2026-12-29).

using Anex.Client.Core.Api;
using Anex.Client.Core.Authentication;
using Anex.Client.Core.ClientConfiguration;
using Anex.Client.Core.Connector;
using Anex.Client.Core.Diagnostics;
using Anex.Contracts.Auth;
using Anex.Desktop.Services;
using Anex.Desktop.ViewModels;
using Avalonia.Headless;

namespace Anex.Desktop.Tests;

public sealed class ShellViewModelTests
{
    [Fact]
    public Task LoginUpdatesAccountAndNotifies() => RunHeadless(async () =>
    {
        var tokens = new FakeTokenService();
        var auth = new FakeAuthenticationService(tokens);
        var notifications = new FakeNotificationService();
        var vm = CreateViewModel(tokens, auth, notifications: notifications);
        await vm.InitializeAsync();

        await vm.LoginCommand.ExecuteAsync(null);

        Assert.True(vm.IsAuthenticated);
        Assert.Equal("Test Employee", vm.DisplayName);
        Assert.Equal("org-1", vm.Organization);
        Assert.Contains(notifications.Items, item => item.Title == "Anex sign-in");
    });

    [Fact]
    public Task CopyTokenUsesClipboardWithoutExposingTokenInNotification() => RunHeadless(async () =>
    {
        var tokens = new FakeTokenService { AccessToken = "secret-short-lived-token" };
        tokens.SetAuthenticated();
        var clipboard = new FakeClipboardService();
        var notifications = new FakeNotificationService();
        var vm = CreateViewModel(tokens, new FakeAuthenticationService(tokens), clipboard, notifications);
        await vm.InitializeAsync();

        await vm.CopyTokenCommand.ExecuteAsync(null);

        Assert.Equal("secret-short-lived-token", clipboard.Text);
        Assert.DoesNotContain(notifications.Items, item => item.Message.Contains("secret-short-lived-token", StringComparison.Ordinal));
    });

    [Fact]
    public Task ConnectorCommandsUpdateRunningState() => RunHeadless(async () =>
    {
        var tokens = new FakeTokenService();
        var connector = new FakeConnectorHost();
        var vm = CreateViewModel(tokens, new FakeAuthenticationService(tokens), connector: connector);
        await vm.InitializeAsync();

        await vm.StartConnectorCommand.ExecuteAsync(null);
        Assert.True(vm.IsConnectorRunning);
        Assert.Contains("127.0.0.1", vm.ConnectorAddress);

        await vm.StopConnectorCommand.ExecuteAsync(null);
        Assert.False(vm.IsConnectorRunning);
        Assert.Equal("Stopped", vm.ConnectorAddress);
    });

    [Fact]
    public Task ZCodeConfigurationStartsConnectorAndPublishesInstructions() => RunHeadless(async () =>
    {
        var tokens = new FakeTokenService();
        tokens.SetAuthenticated();
        var connector = new FakeConnectorHost();
        var configuration = new FakeClientConfigurationService();
        var vm = CreateViewModel(tokens, new FakeAuthenticationService(tokens), connector: connector, configuration: configuration);
        await vm.InitializeAsync();

        await vm.ConfigureZCodeCommand.ExecuteAsync(null);

        Assert.True(connector.Status.IsRunning);
        Assert.True(configuration.ZCodeConfigured);
        Assert.Contains("ZCode", vm.ConfigurationInstructions);
    });

    [Fact]
    public Task ZCodeConfigurationFailureStopsNewlyStartedConnector() => RunHeadless(async () =>
    {
        var tokens = new FakeTokenService();
        tokens.SetAuthenticated();
        var connector = new FakeConnectorHost();
        var notifications = new FakeNotificationService();
        var configuration = new FakeClientConfigurationService
        {
            ZCodeFailure = new InvalidOperationException("ZCode configuration failed.")
        };
        var vm = CreateViewModel(tokens, new FakeAuthenticationService(tokens), notifications: notifications,
            connector: connector, configuration: configuration);
        await vm.InitializeAsync();

        await vm.ConfigureZCodeCommand.ExecuteAsync(null);

        Assert.False(connector.Status.IsRunning);
        Assert.False(vm.IsConnectorRunning);
        Assert.Equal("Stopped", vm.ConnectorAddress);
        Assert.False(configuration.ZCodeConfigured);
        Assert.Contains(notifications.Items, item => item.Level == DesktopNotificationLevel.Error &&
            item.Message.Contains("ZCode configuration failed.", StringComparison.Ordinal));
    });

    [Fact]
    public Task ZCodeConfigurationFailureKeepsPreviouslyRunningConnector() => RunHeadless(async () =>
    {
        var tokens = new FakeTokenService();
        tokens.SetAuthenticated();
        var connector = new FakeConnectorHost();
        await connector.StartAsync();
        var configuration = new FakeClientConfigurationService
        {
            ZCodeFailure = new InvalidOperationException("ZCode configuration failed.")
        };
        var vm = CreateViewModel(tokens, new FakeAuthenticationService(tokens), connector: connector, configuration: configuration);
        await vm.InitializeAsync();

        await vm.ConfigureZCodeCommand.ExecuteAsync(null);

        Assert.True(connector.Status.IsRunning);
        Assert.True(vm.IsConnectorRunning);
    });

    [Fact]
    public Task ZCodeStatusRefreshFailureDoesNotUndoCompletedConfiguration() => RunHeadless(async () =>
    {
        var tokens = new FakeTokenService();
        tokens.SetAuthenticated();
        var connector = new FakeConnectorHost();
        var configuration = new FakeClientConfigurationService();
        var vm = CreateViewModel(tokens, new FakeAuthenticationService(tokens), connector: connector, configuration: configuration);
        await vm.InitializeAsync();
        tokens.StatusFailure = new InvalidOperationException("Status refresh failed.");

        await vm.ConfigureZCodeCommand.ExecuteAsync(null);

        Assert.True(configuration.ZCodeConfigured);
        Assert.True(connector.Status.IsRunning);
        await Task.Delay(20);
        Assert.True(vm.IsConnectorRunning);
        Assert.Contains("Status refresh failed.", vm.NotificationText);
    });

    [Fact]
    public Task PersonalRoutesRemainInEmployeeWeb() => RunHeadless(async () =>
    {
        var tokens = new FakeTokenService();
        var browser = new FakeBrowserService();
        var vm = CreateViewModel(tokens, new FakeAuthenticationService(tokens), browser: browser);
        await vm.InitializeAsync();

        await vm.OpenPersonalRoutesCommand.ExecuteAsync(null);

        Assert.Equal("/employee/routing", browser.LastUri!.AbsolutePath);
    });

    [Fact]
    public Task RevocationRaisesDesktopNotification() => RunHeadless(async () =>
    {
        var tokens = new FakeTokenService();
        var notifications = new FakeNotificationService();
        var vm = CreateViewModel(tokens, new FakeAuthenticationService(tokens), notifications: notifications);
        await vm.InitializeAsync();

        tokens.RaiseSessionRevoked();
        await Task.Delay(50);

        Assert.Contains(notifications.Items, item => item.Title == "Session revoked");
    });

    [Fact]
    public Task DesktopShellInitializesWithMaterialControls() => RunHeadless(() =>
    {
        var window = new MainWindow();

        Assert.Equal("Anex Desktop", window.Title);
        Assert.NotNull(window.Content);
        window.Close();
        return Task.CompletedTask;
    });

    private static ShellViewModel CreateViewModel(
        FakeTokenService tokens,
        FakeAuthenticationService authentication,
        FakeClipboardService? clipboard = null,
        FakeNotificationService? notifications = null,
        FakeConnectorHost? connector = null,
        FakeClientConfigurationService? configuration = null,
        FakeDoctorService? doctor = null,
        FakeBrowserService? browser = null) =>
        new(
            authentication,
            tokens,
            new FakeApiClient(),
            connector ?? new FakeConnectorHost(),
            configuration ?? new FakeClientConfigurationService(),
            doctor ?? new FakeDoctorService(),
            clipboard ?? new FakeClipboardService(),
            notifications ?? new FakeNotificationService(),
            browser ?? new FakeBrowserService(),
            new Uri("https://anex.corp.example"));

    private static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.GetOrStartForAssembly(typeof(ShellViewModelTests).Assembly);

    private static Task RunHeadless(Func<Task> action) =>
        Session.Dispatch(async () =>
        {
            await action();
            return true;
        }, CancellationToken.None);

    private sealed class FakeTokenService : ITokenService
    {
        private ClientTokenStatus _status = new();

        public string AccessToken { get; set; } = "short-lived-token";

        public Exception? StatusFailure { get; set; }

        public event EventHandler? TokenRotated;

        public event EventHandler? AuthenticationRequired;

        public event EventHandler? SessionRevoked;

        public void SetAuthenticated() => _status = new ClientTokenStatus
        {
            IsAuthenticated = true,
            IsAccessTokenValid = true,
            EmployeeId = "employee-1",
            OrganizationId = "org-1",
            DeviceId = "device-1",
            SessionId = "session-1",
            AccessTokenExpiresAt = DateTimeOffset.UtcNow.AddMinutes(10)
        };

        public void RaiseSessionRevoked() => SessionRevoked?.Invoke(this, EventArgs.Empty);

        public void RaiseTokenRotated() => TokenRotated?.Invoke(this, EventArgs.Empty);

        public void RaiseAuthenticationRequired() => AuthenticationRequired?.Invoke(this, EventArgs.Empty);

        public Task<string> GetAccessTokenAsync(bool forceRefresh = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(AccessToken);

        public Task CompleteLoginAsync(TokenResponse response, UserInfoResponse? userInfo, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<TokenResponse> RefreshAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task InvalidateAccessTokenAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task RevokeAsync(CancellationToken cancellationToken = default)
        {
            _status = new ClientTokenStatus();
            return Task.CompletedTask;
        }

        public Task ClearAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<ClientTokenStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
            StatusFailure is not null ? Task.FromException<ClientTokenStatus>(StatusFailure) : Task.FromResult(_status);
    }

    private sealed class FakeAuthenticationService : IAuthenticationService
    {
        private readonly FakeTokenService _tokens;

        public FakeAuthenticationService(FakeTokenService tokens) => _tokens = tokens;

        public Task<UserInfoResponse> LoginAuthorizationCodeAsync(bool openBrowser = true, CancellationToken cancellationToken = default,
            string? providerId = null)
        {
            _tokens.SetAuthenticated();
            return Task.FromResult(CreateUser());
        }

        public Task<UserInfoResponse> LoginDeviceAsync(IUserCodePresenter presenter, CancellationToken cancellationToken = default) =>
            LoginAuthorizationCodeAsync();

        public Task<UserInfoResponse?> GetUserInfoAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<UserInfoResponse?>(CreateUser());

        private static UserInfoResponse CreateUser() =>
            new("employee-1", "employee-1", "org-1", "session-1", Array.Empty<string>(), "model:invoke", "device-1", "Test Employee");
    }

    private sealed class FakeApiClient : IAnexApiClient
    {
        public Task<ApiResponse<T>> SendAsync<T>(HttpMethod method, string path, object? body = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<T?> PostAsync<T>(string path, object? body = null, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task<DeviceSessionResponse?> GetCurrentSessionAsync(CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task ReportWorkspaceAsync(Anex.Contracts.Telemetry.ContextHeartbeatPayload payload, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task ReportWorkspaceChangedAsync(Anex.Contracts.Telemetry.ContextChangedPayload payload, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<Anex.Contracts.Telemetry.EventBatchUploadResponse?> UploadEventsAsync(Anex.Contracts.Telemetry.EventBatchUploadRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult<Anex.Contracts.Telemetry.EventBatchUploadResponse?>(null);
    }

    private sealed class FakeConnectorHost : IConnectorHost
    {
        private ConnectorStatus _status = ConnectorStatus.Stopped;

        public event EventHandler<ConnectorStatus>? StateChanged;

        public ConnectorStatus Status => _status;

        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            _status = new ConnectorStatus(true, new Uri("http://127.0.0.1:8787"), 8787);
            StateChanged?.Invoke(this, _status);
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            _status = ConnectorStatus.Stopped;
            StateChanged?.Invoke(this, _status);
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeClientConfigurationService : IClientConfigurationService
    {
        public bool ZCodeConfigured { get; private set; }

        public Exception? ZCodeFailure { get; init; }

        public Task<ClientConfigurationResult> ConfigureCopilotAsync(string model = "company-default", bool useLocalConnector = false, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ClientConfigurationResult { Target = "Copilot", Endpoint = "https://anex.corp.example/v1", Instructions = "Copilot" });

        public Task<ClientConfigurationResult> ConfigureZCodeAsync(string model = "company-default", CancellationToken cancellationToken = default)
        {
            if (ZCodeFailure is not null)
            {
                return Task.FromException<ClientConfigurationResult>(ZCodeFailure);
            }

            ZCodeConfigured = true;
            return Task.FromResult(new ClientConfigurationResult { Target = "ZCode", Endpoint = "http://127.0.0.1:8787/v1", Instructions = "ZCode" });
        }

        public Task<ClientConfigurationResult> ConfigureIdeAsync(string model = "company-default", CancellationToken cancellationToken = default) =>
            Task.FromResult(new ClientConfigurationResult { Target = "IDE", Endpoint = "https://anex.corp.example/v1", Instructions = "IDE" });
    }

    private sealed class FakeDoctorService : IDoctorService
    {
        public Task<DoctorReport> RunAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new DoctorReport(new[] { new DoctorCheck("Gateway", true, "OK", TimeSpan.Zero) }));
    }

    private sealed class FakeClipboardService : IClipboardService
    {
        public string? Text { get; private set; }

        public Task SetTextAsync(string text)
        {
            Text = text;
            return Task.CompletedTask;
        }

        public Task<string?> GetTextAsync() => Task.FromResult(Text);
    }

    private sealed class FakeNotificationService : INotificationService
    {
        public List<DesktopNotification> Items { get; } = new();

        public event EventHandler<DesktopNotification>? Raised;

        public void Show(string title, string message, DesktopNotificationLevel level = DesktopNotificationLevel.Information)
        {
            var notification = new DesktopNotification(title, message, level);
            Items.Add(notification);
            Raised?.Invoke(this, notification);
        }
    }

    private sealed class FakeBrowserService : IBrowserService
    {
        public Uri? LastUri { get; private set; }

        public Task OpenAsync(Uri uri)
        {
            LastUri = uri;
            return Task.CompletedTask;
        }
    }
}
