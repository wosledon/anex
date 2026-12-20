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

namespace Anex.Core.Primitives;

public enum ResultErrorKind
{
    Validation,
    NotFound,
    Conflict,
    Unauthorized,
    Forbidden,
    Unavailable,
    Failure
}

public sealed record ResultError(
    ResultErrorKind Kind,
    string Code,
    string Message,
    IReadOnlyDictionary<string, string[]>? Errors = null)
{
    public static ResultError Validation(string code, string message) => new(ResultErrorKind.Validation, code, message);

    public static ResultError NotFound(string code, string message) => new(ResultErrorKind.NotFound, code, message);

    public static ResultError Failure(string code, string message) => new(ResultErrorKind.Failure, code, message);
}

public readonly record struct Result
{
    private Result(ResultError? error)
    {
        Error = error;
        IsSuccess = error is null;
    }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public ResultError? Error { get; }

    public static Result Success() => new(null);

    public static Result Failure(ResultError error) => new(error ?? throw new ArgumentNullException(nameof(error)));

    public static Result<T> Success<T>(T value) => Result<T>.Success(value);

    public static Result<T> Failure<T>(ResultError error) => Result<T>.Failure(error);
}

public readonly record struct Result<T>
{
    private Result(T value, ResultError? error, bool isSuccess)
    {
        Value = value;
        Error = error;
        IsSuccess = isSuccess;
    }

    public T Value { get; }

    public bool IsSuccess { get; }

    public bool IsFailure => !IsSuccess;

    public ResultError? Error { get; }

    public static Result<T> Success(T value) => new(value, null, true);

    public static Result<T> Failure(ResultError error) =>
        new(default!, error ?? throw new ArgumentNullException(nameof(error)), false);

    public T ValueOr(T fallback) => IsSuccess ? Value : fallback;

    public Result<TNew> Map<TNew>(Func<T, TNew> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return IsSuccess ? Result<TNew>.Success(map(Value)) : Result<TNew>.Failure(Error!);
    }

    public Result<TNew> Bind<TNew>(Func<T, Result<TNew>> bind)
    {
        ArgumentNullException.ThrowIfNull(bind);
        return IsSuccess ? bind(Value) : Result<TNew>.Failure(Error!);
    }

    public Result<T> MapError(Func<ResultError, ResultError> map)
    {
        ArgumentNullException.ThrowIfNull(map);
        return IsSuccess ? this : Failure(map(Error!));
    }

    public Result ToResult() => IsSuccess ? Result.Success() : Result.Failure(Error!);

    public static implicit operator Result<T>(T value) => Success(value);
}
