// Copyright (c) 2026 Anex contributors
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using Anex.Application.Common;
using Anex.Domain.Cost;

namespace Anex.Application.Cost;

public sealed class CurrencyConverter(IUnitOfWork unitOfWork, ICostPolicy policy) : ICurrencyConverter
{
    private ExchangeRate[]? _rates;

    public string DefaultCurrency => Normalize(policy.DefaultCurrency) ?? "CNY";

    public decimal? Rate(string fromCurrency, string toCurrency, DateTimeOffset at)
    {
        var from = Normalize(fromCurrency);
        var to = Normalize(toCurrency);
        if (from is null || to is null)
        {
            return null;
        }

        if (from == to)
        {
            return 1m;
        }

        var direct = Latest(from, to, at);
        if (direct is not null)
        {
            return direct.Rate;
        }

        var inverse = Latest(to, from, at);
        if (inverse is not null)
        {
            return 1m / inverse.Rate;
        }

        var baseCurrency = DefaultCurrency;
        if (from != baseCurrency && to != baseCurrency)
        {
            var toBase = Rate(from, baseCurrency, at);
            var fromBase = Rate(baseCurrency, to, at);
            if (toBase is not null && fromBase is not null)
            {
                return toBase * fromBase;
            }
        }

        return null;
    }

    public decimal? Convert(decimal amount, string fromCurrency, string toCurrency, DateTimeOffset at)
    {
        var rate = Rate(fromCurrency, toCurrency, at);
        return rate is null ? null : amount * rate.Value;
    }

    public static string? Normalize(string? currency)
    {
        var value = currency?.Trim().ToUpperInvariant();
        return value is { Length: 3 } && value.All(char.IsLetter) ? value : null;
    }

    private ExchangeRate? Latest(string baseCurrency, string quoteCurrency, DateTimeOffset at)
    {
        _rates ??= unitOfWork.Repository<ExchangeRate>().Query().ToArray();
        return _rates
            .Where(rate => rate.Rate > 0 && rate.EffectiveAt <= at &&
                Normalize(rate.BaseCurrency) == baseCurrency && Normalize(rate.QuoteCurrency) == quoteCurrency)
            .OrderByDescending(rate => rate.EffectiveAt)
            .FirstOrDefault();
    }
}
