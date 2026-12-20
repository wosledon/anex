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

using Anex.Client.Core.Authentication;
using Anex.Contracts.Auth;
using Spectre.Console;

namespace Anex.Cli;

public sealed class SpectreUserCodePresenter : IUserCodePresenter
{
    private readonly IAnsiConsole _console;

    public SpectreUserCodePresenter(IAnsiConsole console) => _console = console;

    public Task PresentAsync(DeviceAuthorizationResponse response, CancellationToken cancellationToken = default)
    {
        _console.MarkupLine($"Open [bold]{Markup.Escape(response.VerificationUri)}[/] and enter code [bold]{Markup.Escape(response.UserCode)}[/].");
        if (!string.IsNullOrWhiteSpace(response.VerificationUriComplete))
        {
            _console.MarkupLine($"Or open [bold]{Markup.Escape(response.VerificationUriComplete)}[/].");
        }

        return Task.CompletedTask;
    }
}
