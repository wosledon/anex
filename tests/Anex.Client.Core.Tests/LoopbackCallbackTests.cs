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

using System.Net;
using Anex.Client.Core.Authentication;

namespace Anex.Client.Core.Tests;

public sealed class LoopbackCallbackTests
{
    [Fact]
    public async Task CallbackValidatesStateAndReturnsCode()
    {
        using var listener = new LoopbackCallbackListener(new Uri("http://127.0.0.1:0/callback"));
        var wait = listener.WaitAsync("expected-state", TimeSpan.FromSeconds(5));
        using var client = new HttpClient();

        var response = await client.GetAsync($"{listener.RedirectUri}?code=test-code&state=expected-state");
        var result = await wait;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("test-code", result.Code);
        Assert.Equal("expected-state", result.State);
    }

    [Fact]
    public async Task CallbackRejectsMismatchedState()
    {
        using var listener = new LoopbackCallbackListener(new Uri("http://127.0.0.1:0/callback"));
        var wait = listener.WaitAsync("expected-state", TimeSpan.FromSeconds(5));
        using var client = new HttpClient();

        var response = await client.GetAsync($"{listener.RedirectUri}?code=test-code&state=wrong-state");

        await Assert.ThrowsAsync<AuthenticationRequiredException>(() => wait);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
