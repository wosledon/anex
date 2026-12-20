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

using Microsoft.AspNetCore.DataProtection;

namespace Anex.Client.Core.Events;

public sealed class DataProtectionEventProtector : IEventProtector
{
    private readonly IDataProtector _protector;

    public DataProtectionEventProtector(string keyDirectory)
    {
        Directory.CreateDirectory(keyDirectory);
        var provider = DataProtectionProvider.Create(new DirectoryInfo(keyDirectory));
        _protector = provider.CreateProtector("Anex.Client.Core.Events.v1");
    }

    public string Protect(string plaintext) => _protector.Protect(plaintext);

    public string Unprotect(string protectedText) => _protector.Unprotect(protectedText);
}
