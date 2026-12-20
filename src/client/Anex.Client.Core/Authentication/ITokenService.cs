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

using Anex.Contracts.Auth;

namespace Anex.Client.Core.Authentication;

public interface ITokenService
{
    event EventHandler? TokenRotated;

    event EventHandler? AuthenticationRequired;

    event EventHandler? SessionRevoked;

    Task<string> GetAccessTokenAsync(bool forceRefresh = false, CancellationToken cancellationToken = default);

    Task CompleteLoginAsync(TokenResponse response, UserInfoResponse? userInfo, CancellationToken cancellationToken = default);

    Task<TokenResponse> RefreshAsync(CancellationToken cancellationToken = default);

    Task InvalidateAccessTokenAsync(CancellationToken cancellationToken = default);

    Task RevokeAsync(CancellationToken cancellationToken = default);

    Task ClearAsync(CancellationToken cancellationToken = default);

    Task<ClientTokenStatus> GetStatusAsync(CancellationToken cancellationToken = default);
}
