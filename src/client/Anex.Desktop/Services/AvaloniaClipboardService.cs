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

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Input.Platform;

namespace Anex.Desktop.Services;

public sealed class AvaloniaClipboardService : IClipboardService
{
    public Task SetTextAsync(string text) => GetClipboard().SetTextAsync(text);

    public Task<string?> GetTextAsync() => ClipboardExtensions.TryGetTextAsync(GetClipboard());

    private static IClipboard GetClipboard()
    {
        var lifetime = Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        return lifetime?.MainWindow?.Clipboard
            ?? throw new InvalidOperationException("The Anex Desktop window is not available for clipboard access.");
    }
}
