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

namespace Anex.Cli;

internal sealed class StderrLoggerProvider : ILoggerProvider
{
    private readonly TextWriter _writer;

    public StderrLoggerProvider(TextWriter writer) => _writer = writer;

    public ILogger CreateLogger(string categoryName) => new StderrLogger(_writer, categoryName);

    public void Dispose()
    {
    }

    private sealed class StderrLogger : ILogger
    {
        private readonly TextWriter _writer;
        private readonly string _category;

        public StderrLogger(TextWriter writer, string category)
        {
            _writer = writer;
            _category = category;
        }

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            _writer.WriteLine($"[{logLevel}] {_category}: {formatter(state, exception)}");
    }
}
