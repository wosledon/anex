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
// Modified to accept an optional sign-in provider (2026-12-25).

using Anex.Contracts.Auth;

namespace Anex.Client.Core.Authentication;

public interface IAuthenticationService
{
    Task<UserInfoResponse> LoginAuthorizationCodeAsync(
        bool openBrowser = true,
        CancellationToken cancellationToken = default,
        string? providerId = null);

    Task<UserInfoResponse> LoginDeviceAsync(
        IUserCodePresenter presenter,
        CancellationToken cancellationToken = default);

    Task<UserInfoResponse?> GetUserInfoAsync(CancellationToken cancellationToken = default);
}
