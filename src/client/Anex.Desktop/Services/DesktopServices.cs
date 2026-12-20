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

using Anex.Client.Core;
using Anex.Desktop.ViewModels;
using DryIoc;

namespace Anex.Desktop.Services;

public static class DesktopServices
{
    public static Container Build(IAnexClient client)
    {
        var container = new Container();
        container.RegisterInstance<IAnexClient>(client);
        container.RegisterInstance<IClipboardService>(new AvaloniaClipboardService());
        container.RegisterInstance<INotificationService>(new DesktopNotificationService());
        container.RegisterInstance<IBrowserService>(new DesktopBrowserService());
        container.Register<ShellViewModel>(reuse: Reuse.Singleton);
        container.Register<MainWindow>(reuse: Reuse.Singleton);
        return container;
    }
}
