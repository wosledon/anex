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

namespace Anex.Cli.Tests;

public sealed class CliApplicationTests
{
    [Fact]
    public async Task TokenPrintParsesAndWritesOnlyStdout()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var commands = new RecordingCommands(output);
        var app = new CliApplication(commands, output, error);

        var exitCode = await app.CreateRootCommand().Parse(new[] { "token", "--print" }).InvokeAsync();

        Assert.Equal(CliExitCodes.Success, exitCode);
        Assert.True(commands.TokenPrintRequested);
        Assert.Equal("short-lived-token" + Environment.NewLine, output.ToString());
        Assert.Equal(string.Empty, error.ToString());
    }

    [Fact]
    public async Task TokenWithoutPrintIsRejectedBeforeHandlerRuns()
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var commands = new RecordingCommands(output);
        var app = new CliApplication(commands, output, error);

        var exitCode = await app.CreateRootCommand().Parse(new[] { "token" }).InvokeAsync();

        Assert.Equal(CliExitCodes.UsageError, exitCode);
        Assert.False(commands.TokenPrintRequested);
        Assert.Equal(string.Empty, output.ToString());
        Assert.Contains("--print", error.ToString());
    }

    [Theory]
    [InlineData(new string[] { "login" }, "login")]
    [InlineData(new string[] { "login", "--device", "--no-browser" }, "login")]
    [InlineData(new string[] { "logout" }, "logout")]
    [InlineData(new string[] { "status" }, "status")]
    [InlineData(new string[] { "connect", "copilot", "--launch", "--local-proxy", "--model", "code-model" }, "copilot")]
    [InlineData(new string[] { "connect", "zcode", "--model", "code-model" }, "zcode")]
    [InlineData(new string[] { "proxy", "--port", "9090" }, "proxy")]
    [InlineData(new string[] { "doctor" }, "doctor")]
    [InlineData(new string[] { "workspace", "init", "--path", "repo" }, "workspace")]
    [InlineData(new string[] { "events", "flush" }, "events")]
    public async Task StableCommandsParse(string[] args, string expected)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var commands = new RecordingCommands(output);
        var app = new CliApplication(commands, output, error);

        var exitCode = await app.CreateRootCommand().Parse(args).InvokeAsync();

        Assert.Equal(CliExitCodes.Success, exitCode);
        Assert.Equal(expected, commands.LastCommand);
    }

    private sealed class RecordingCommands : ICliCommands
    {
        private readonly TextWriter _output;

        public RecordingCommands(TextWriter output) => _output = output;

        public string? LastCommand { get; private set; }

        public bool TokenPrintRequested { get; private set; }

        public Task<int> LoginAsync(bool deviceFlow, bool noBrowser, CancellationToken cancellationToken,
            string? providerId = null)
        {
            LastCommand = "login";
            return Task.FromResult(CliExitCodes.Success);
        }

        public Task<int> LogoutAsync(CancellationToken cancellationToken)
        {
            LastCommand = "logout";
            return Task.FromResult(CliExitCodes.Success);
        }

        public Task<int> StatusAsync(CancellationToken cancellationToken)
        {
            LastCommand = "status";
            return Task.FromResult(CliExitCodes.Success);
        }

        public Task<int> TokenAsync(bool print, CancellationToken cancellationToken)
        {
            LastCommand = "token";
            TokenPrintRequested = print;
            if (print)
            {
                _output.WriteLine("short-lived-token");
            }

            return Task.FromResult(CliExitCodes.Success);
        }

        public Task<int> ConnectCopilotAsync(bool launch, bool localProxy, string model, CancellationToken cancellationToken)
        {
            LastCommand = "copilot";
            return Task.FromResult(CliExitCodes.Success);
        }

        public Task<int> ConnectZCodeAsync(string model, CancellationToken cancellationToken)
        {
            LastCommand = "zcode";
            return Task.FromResult(CliExitCodes.Success);
        }

        public Task<int> ProxyAsync(int? port, CancellationToken cancellationToken)
        {
            LastCommand = "proxy";
            return Task.FromResult(CliExitCodes.Success);
        }

        public Task<int> DoctorAsync(CancellationToken cancellationToken)
        {
            LastCommand = "doctor";
            return Task.FromResult(CliExitCodes.Success);
        }

        public Task<int> WorkspaceInitAsync(string? path, CancellationToken cancellationToken)
        {
            LastCommand = "workspace";
            return Task.FromResult(CliExitCodes.Success);
        }

        public Task<int> EventsFlushAsync(CancellationToken cancellationToken)
        {
            LastCommand = "events";
            return Task.FromResult(CliExitCodes.Success);
        }
    }
}
