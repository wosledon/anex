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

using Microsoft.Extensions.Logging;

namespace Anex.Client.Core.Security;

public sealed class RedactingLogger<T> : ILogger<T>
{
    private readonly ILogger<T> _inner;

    public RedactingLogger(ILogger<T> inner) => _inner = inner;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => _inner.BeginScope(state);

    public bool IsEnabled(LogLevel logLevel) => _inner.IsEnabled(logLevel);

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        var message = LogRedactor.Redact(formatter(state, exception));
        var safeException = exception is null ? null : new SafeException(LogRedactor.Redact(exception.ToString()));
        _inner.Log(logLevel, eventId, message, safeException, static (text, error) => text);
    }

    private sealed class SafeException : Exception
    {
        public SafeException(string message) : base(message)
        {
        }
    }
}
