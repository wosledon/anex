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
// Modified to accept a sign-in provider option (2026-12-25).

using System.CommandLine;
using Anex.Client.Core.Api;
using Anex.Client.Core.Authentication;

namespace Anex.Cli;

public sealed class CliApplication
{
    private readonly ICliCommands _commands;
    private readonly TextWriter _output;
    private readonly TextWriter _error;

    public CliApplication(ICliCommands commands, TextWriter? output = null, TextWriter? error = null)
    {
        _commands = commands;
        _output = output ?? Console.Out;
        _error = error ?? Console.Error;
    }

    public Option<bool> TokenPrintOption { get; } = new("--print") { Description = "Write only the short-lived access token to stdout." };

    public RootCommand CreateRootCommand()
    {
        var root = new RootCommand("Anex enterprise AI gateway client.");
        var login = new Command("login", "Sign in with company SSO/MFA.");
        var device = new Option<bool>("--device") { Description = "Use the OAuth device-code flow." };
        var noBrowser = new Option<bool>("--no-browser") { Description = "Print the authorization URL instead of opening a browser." };
        var provider = new Option<string>("--provider") { Description = "Identity provider ID to use when multiple providers are configured." };
        login.Add(device);
        login.Add(noBrowser);
        login.Add(provider);
        login.SetAction(async (ParseResult result, CancellationToken cancellationToken) =>
            await RunAsync(() => _commands.LoginAsync(result.GetValue(device), result.GetValue(noBrowser), cancellationToken,
                result.GetValue(provider))));

        var logout = new Command("logout", "Revoke the current device session and remove local credentials.");
        logout.SetAction(async (ParseResult result, CancellationToken cancellationToken) =>
            await RunAsync(() => _commands.LogoutAsync(cancellationToken)));

        var status = new Command("status", "Show account, organization, device, and token status.");
        status.SetAction(async (ParseResult result, CancellationToken cancellationToken) =>
            await RunAsync(() => _commands.StatusAsync(cancellationToken)));

        var token = new Command("token", "Access the current short-lived token.");
        token.Add(TokenPrintOption);
        token.SetAction(async (ParseResult result, CancellationToken cancellationToken) =>
        {
            if (!result.GetValue(TokenPrintOption))
            {
                _error.WriteLine("Refusing to print a token without --print. Use 'anex token --print'.");
                return CliExitCodes.UsageError;
            }

            return await RunAsync(() => _commands.TokenAsync(true, cancellationToken));
        });

        var connect = new Command("connect", "Configure an Anex-compatible client.");
        var copilot = new Command("copilot", "Configure GitHub Copilot CLI.");
        var launch = new Option<bool>("--launch") { Description = "Launch Copilot CLI after configuration." };
        var localProxy = new Option<bool>("--local-proxy") { Description = "Use the Anex loopback connector." };
        var copilotModel = new Option<string>("--model") { Description = "Logical Anex model name.", DefaultValueFactory = _ => "company-default" };
        copilot.Add(launch);
        copilot.Add(localProxy);
        copilot.Add(copilotModel);
        copilot.SetAction(async (ParseResult result, CancellationToken cancellationToken) =>
            await RunAsync(() => _commands.ConnectCopilotAsync(
                result.GetValue(launch),
                result.GetValue(localProxy),
                result.GetRequiredValue(copilotModel),
                cancellationToken)));
        connect.Add(copilot);

        var zcode = new Command("zcode", "Configure ZCode and start the loopback connector.");
        var zcodeModel = new Option<string>("--model") { Description = "Logical Anex model name.", DefaultValueFactory = _ => "company-default" };
        zcode.Add(zcodeModel);
        zcode.SetAction(async (ParseResult result, CancellationToken cancellationToken) =>
            await RunAsync(() => _commands.ConnectZCodeAsync(result.GetRequiredValue(zcodeModel), cancellationToken)));
        connect.Add(zcode);
        root.Add(connect);

        var proxy = new Command("proxy", "Run the loopback-only Anex connector.");
        var port = new Option<int?>("--port") { Description = "Loopback connector port." };
        proxy.Add(port);
        proxy.SetAction(async (ParseResult result, CancellationToken cancellationToken) =>
            await RunAsync(() => _commands.ProxyAsync(result.GetValue(port), cancellationToken)));

        var doctor = new Command("doctor", "Check configuration, credentials, gateway, OIDC, and connector health.");
        doctor.SetAction(async (ParseResult result, CancellationToken cancellationToken) =>
            await RunAsync(() => _commands.DoctorAsync(cancellationToken)));

        var workspace = new Command("workspace", "Manage the current Anex workspace context.");
        var workspaceInit = new Command("init", "Create .anex/workspace.json without uploading the local path.");
        var workspacePath = new Option<string?>("--path") { Description = "Workspace directory." };
        workspaceInit.Add(workspacePath);
        workspaceInit.SetAction(async (ParseResult result, CancellationToken cancellationToken) =>
            await RunAsync(() => _commands.WorkspaceInitAsync(result.GetValue(workspacePath), cancellationToken)));
        workspace.Add(workspaceInit);
        root.Add(workspace);

        var events = new Command("events", "Manage the encrypted offline event queue.");
        var eventsFlush = new Command("flush", "Upload queued usage events.");
        eventsFlush.SetAction(async (ParseResult result, CancellationToken cancellationToken) =>
            await RunAsync(() => _commands.EventsFlushAsync(cancellationToken)));
        events.Add(eventsFlush);
        root.Add(events);

        root.Add(login);
        root.Add(logout);
        root.Add(status);
        root.Add(token);
        root.Add(proxy);
        root.Add(doctor);
        return root;
    }

    private async Task<int> RunAsync(Func<Task<int>> action)
    {
        try
        {
            return await action();
        }
        catch (AuthenticationRequiredException exception)
        {
            _error.WriteLine(exception.Message);
            return CliExitCodes.AuthenticationRequired;
        }
        catch (ApiException exception)
        {
            _error.WriteLine($"Anex API error {exception.StatusCode}: {exception.Message}");
            return CliExitCodes.OperationalError;
        }
        catch (OperationCanceledException)
        {
            return CliExitCodes.Success;
        }
        catch (Exception exception)
        {
            _error.WriteLine(exception.Message);
            return CliExitCodes.OperationalError;
        }
    }
}
