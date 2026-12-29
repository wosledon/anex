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
// Modified to terminate the launched Copilot process when its wait is canceled (2026-12-29).

using System.ComponentModel;
using System.Diagnostics;
using Anex.Client.Core;
using Anex.Client.Core.Authentication;
using Anex.Client.Core.Connector;
using Spectre.Console;

namespace Anex.Cli;

public sealed class CliCommands : ICliCommands
{
    private readonly IAnexClient _client;
    private readonly TextWriter _output;
    private readonly TextWriter _error;
    private readonly IAnsiConsole _console;
    private readonly IUserCodePresenter _userCodePresenter;

    public CliCommands(
        IAnexClient client,
        TextWriter output,
        TextWriter error,
        IAnsiConsole console,
        IUserCodePresenter userCodePresenter)
    {
        _client = client;
        _output = output;
        _error = error;
        _console = console;
        _userCodePresenter = userCodePresenter;
    }

    public async Task<int> LoginAsync(bool deviceFlow, bool noBrowser, CancellationToken cancellationToken,
        string? providerId = null)
    {
        if (deviceFlow)
        {
            await _client.Authentication.LoginDeviceAsync(_userCodePresenter, cancellationToken);
        }
        else
        {
            await _client.Authentication.LoginAuthorizationCodeAsync(!noBrowser, cancellationToken, providerId);
        }

        _console.MarkupLine("[green]Signed in to Anex.[/]");
        return CliExitCodes.Success;
    }

    public async Task<int> LogoutAsync(CancellationToken cancellationToken)
    {
        await _client.Tokens.RevokeAsync(cancellationToken);
        _console.MarkupLine("Signed out. The device session and local refresh credential were revoked.");
        return CliExitCodes.Success;
    }

    public async Task<int> StatusAsync(CancellationToken cancellationToken)
    {
        var token = await _client.Tokens.GetStatusAsync(cancellationToken);
        var session = token.IsAuthenticated ? await _client.Api.GetCurrentSessionAsync(cancellationToken) : null;
        var table = new Table().Border(TableBorder.Rounded).AddColumn("Property").AddColumn("Value");
        table.AddRow("Authenticated", token.IsAuthenticated ? "Yes" : "No");
        table.AddRow("Employee", token.EmployeeId ?? "-");
        table.AddRow("Organization", token.OrganizationId ?? "-");
        table.AddRow("Device", token.DeviceId ?? "-");
        table.AddRow("Session", token.SessionId ?? "-");
        table.AddRow("Client", session?.Session.ClientType.ToString() ?? _client.Options.ClientType.ToString());
        table.AddRow("Access token expires", token.AccessTokenExpiresAt?.ToString("O") ?? "-");
        table.AddRow("Refresh token expires", token.RefreshTokenExpiresAt?.ToString("O") ?? "-");
        table.AddRow("Last rotation", token.LastRefreshedAt?.ToString("O") ?? "-");
        table.AddRow("Connector", _client.Connector.Status.IsRunning ? _client.Connector.Status.Address?.ToString() ?? "Running" : "Stopped");
        _console.Write(table);
        return CliExitCodes.Success;
    }

    public async Task<int> TokenAsync(bool print, CancellationToken cancellationToken)
    {
        if (!print)
        {
            _error.WriteLine("Refusing to print a token without --print. Use 'anex token --print'.");
            return CliExitCodes.UsageError;
        }

        var token = await _client.Tokens.GetAccessTokenAsync(cancellationToken: cancellationToken);
        await _output.WriteLineAsync(token);
        return CliExitCodes.Success;
    }

    public async Task<int> ConnectCopilotAsync(bool launch, bool localProxy, string model, CancellationToken cancellationToken)
    {
        var startedConnector = false;
        try
        {
            if (localProxy && !_client.Connector.Status.IsRunning)
            {
                await StartConnectorAsync(cancellationToken);
                startedConnector = true;
            }

            var result = await _client.ClientConfiguration.ConfigureCopilotAsync(model, localProxy, cancellationToken);
            _output.WriteLine(result.Instructions);
            _output.WriteLine();
            if (!launch)
            {
                return CliExitCodes.Success;
            }

            var startInfo = new ProcessStartInfo("copilot")
            {
                UseShellExecute = false,
                RedirectStandardOutput = false,
                RedirectStandardError = false
            };
            startInfo.Environment["COPILOT_PROVIDER_TYPE"] = "openai";
            startInfo.Environment["COPILOT_PROVIDER_BASE_URL"] = result.Endpoint;
            startInfo.Environment["COPILOT_PROVIDER_WIRE_API"] = "completions";
            startInfo.Environment["COPILOT_MODEL"] = model;
            startInfo.Environment["COPILOT_PROVIDER_API_KEY_COMMAND"] = "anex token --print";
            using var process = CopilotProcessLifecycle.Start(startInfo);
            var exited = await process.WaitForExitAsync(cancellationToken);
            if (!exited)
            {
                _error.WriteLine("Copilot CLI was canceled.");
                return CliExitCodes.OperationalError;
            }

            return process.ExitCode == 0 ? CliExitCodes.Success : CliExitCodes.OperationalError;
        }
        catch (Win32Exception)
        {
            _error.WriteLine("Copilot CLI was not found or could not be started. Install it, then run 'anex connect copilot --launch'.");
            return CliExitCodes.OperationalError;
        }
        finally
        {
            if (startedConnector)
            {
                await _client.Connector.StopAsync(CancellationToken.None);
            }
        }
    }

    public async Task<int> ConnectZCodeAsync(string model, CancellationToken cancellationToken)
    {
        var startedConnector = false;
        try
        {
            if (!_client.Connector.Status.IsRunning)
            {
                await StartConnectorAsync(cancellationToken);
                startedConnector = true;
            }

            var result = await _client.ClientConfiguration.ConfigureZCodeAsync(model, cancellationToken);
            _output.WriteLine($"Configured {result.Target}: {result.ConfigFilePath}");
            _output.WriteLine(result.Instructions);
            _output.WriteLine($"Anex connector is running at {_client.Connector.Status.Address}. Press Ctrl+C to stop.");
            try
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                return CliExitCodes.Success;
            }

            return CliExitCodes.Success;
        }
        finally
        {
            if (startedConnector)
            {
                await _client.Connector.StopAsync(CancellationToken.None);
            }
        }
    }

    public async Task<int> ProxyAsync(int? port, CancellationToken cancellationToken)
    {
        await StartConnectorAsync(port, cancellationToken);
        _output.WriteLine($"Anex connector is running at {_client.Connector.Status.Address} (loopback only). Press Ctrl+C to stop.");
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return CliExitCodes.Success;
        }
        finally
        {
            await _client.Connector.StopAsync(CancellationToken.None);
        }

        return CliExitCodes.Success;
    }

    public async Task<int> DoctorAsync(CancellationToken cancellationToken)
    {
        var report = await _client.Doctor.RunAsync(cancellationToken);
        var table = new Table().Border(TableBorder.Rounded).AddColumn("Check").AddColumn("Result").AddColumn("Detail");
        foreach (var check in report.Checks)
        {
            table.AddRow(check.Name, check.Success ? "[green]OK[/]" : "[red]Attention[/]", Markup.Escape(check.Detail));
        }

        _console.Write(table);
        return report.IsHealthy ? CliExitCodes.Success : CliExitCodes.OperationalError;
    }

    public async Task<int> WorkspaceInitAsync(string? path, CancellationToken cancellationToken)
    {
        var workspace = await _client.Workspace.InitializeAsync(path ?? Directory.GetCurrentDirectory(), cancellationToken);
        _console.MarkupLine($"Initialized workspace [bold]{Markup.Escape(workspace.WorkspaceId)}[/] at [bold]{Markup.Escape(Path.Combine(path ?? Directory.GetCurrentDirectory(), ".anex", "workspace.json"))}[/].");
        return CliExitCodes.Success;
    }

    public async Task<int> EventsFlushAsync(CancellationToken cancellationToken)
    {
        var uploaded = await _client.Events.FlushAsync(cancellationToken);
        _console.MarkupLine($"Uploaded [bold]{uploaded}[/] event(s). [bold]{_client.Events.PendingCount}[/] remain queued.");
        return CliExitCodes.Success;
    }

    private Task StartConnectorAsync(CancellationToken cancellationToken) =>
        _client.Connector is LoopbackConnectorHost host
            ? host.StartAsync(_client.Options.ConnectorPort, cancellationToken)
            : _client.Connector.StartAsync(cancellationToken);

    private Task StartConnectorAsync(int? port, CancellationToken cancellationToken) =>
        port is null
            ? StartConnectorAsync(cancellationToken)
            : _client.Connector is LoopbackConnectorHost host
                ? host.StartAsync(port.Value, cancellationToken)
                : _client.Connector.StartAsync(cancellationToken);
}
