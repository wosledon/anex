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

namespace Anex.Desktop.Services;

public enum DesktopNotificationLevel
{
    Information,
    Warning,
    Error
}

public sealed record DesktopNotification(string Title, string Message, DesktopNotificationLevel Level);

public interface INotificationService
{
    event EventHandler<DesktopNotification>? Raised;

    void Show(string title, string message, DesktopNotificationLevel level = DesktopNotificationLevel.Information);
}
