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
// Modified: replaced the temporary scaffold with the Anex CLI entry point.

using Anex.Client.Core;
using Anex.Client.Core.Configuration;
using Microsoft.Extensions.Logging;
using Spectre.Console;

namespace Anex.Cli;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var options = AnexClientConfigurationLoader.Load();
        using var loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.AddProvider(new StderrLoggerProvider(Console.Error));
            builder.SetMinimumLevel(LogLevel.Information);
        });
        await using var client = AnexClientServices.Create(options, loggerFactory: loggerFactory);
        var console = AnsiConsole.Console;
        var commands = new CliCommands(
            client,
            Console.Out,
            Console.Error,
            console,
            new SpectreUserCodePresenter(console));
        var application = new CliApplication(commands, Console.Out, Console.Error);
        var root = application.CreateRootCommand();
        var parseResult = root.Parse(args);
        if (parseResult.Errors.Count > 0)
        {
            foreach (var error in parseResult.Errors)
            {
                Console.Error.WriteLine(error.Message);
            }

            return CliExitCodes.UsageError;
        }

        return await parseResult.InvokeAsync();
    }
}

