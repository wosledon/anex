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

using System.Text.Json;

namespace Anex.Contracts.Protocols;

public sealed record OpenAiErrorEnvelope(
    OpenAiErrorDetail Error);

public sealed record OpenAiErrorDetail(
    string Type,
    string Message,
    string? Param = null,
    JsonElement? Code = null);

public sealed record AnthropicErrorEnvelope(
    string Type,
    AnthropicErrorDetail Error);

public sealed record AnthropicErrorDetail(
    string Type,
    string Message,
    JsonElement? Details = null);
