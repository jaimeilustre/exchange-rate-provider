using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;

namespace ExchangeRateUpdater
{
    public class ExchangeRateProvider
    {
        /// <summary>
        /// Should return exchange rates among the specified currencies that are defined by the source. But only those defined
        /// by the source, do not return calculated exchange rates. E.g. if the source contains "CZK/USD" but not "USD/CZK",
        /// do not return exchange rate "USD/CZK" with value calculated as 1 / "CZK/USD". If the source does not provide
        /// some of the currencies, ignore them.
        /// </summary>
		
		private const string RatesUrl = "https://www.cnb.cz/en/financial-markets/foreign-exchange-market/central-bank-exchange-rate-fixing/central-bank-exchange-rate-fixing/daily.txt";

		private static readonly Currency CzechKoruna = new Currency("CZK");

		// Extracting rates from url
		private static string DownloadRates() {
			using var httpClient = new HttpClient();

			try {
				return httpClient.GetStringAsync(RatesUrl).GetAwaiter().GetResult();
			}
			catch (Exception e) {
				throw new InvalidOperationException($"Cannot download exchange rates from '{RatesUrl}'.", e);
			}
		}

		// Validating data
		private static void ValidateData(string[] lines) {
			if (lines.Length < 3) {
				throw new InvalidOperationException("Invalid CNB data: Missing data");
			}

			const string expectedHeader = "Country|Currency|Amount|Code|Rate";

			if (!lines[1].Equals(expectedHeader, StringComparison.Ordinal)) {
                throw new InvalidOperationException("Invalid CNB data: Different format.");
            }
		}

		// Parse each line in data
		private static ExchangeRate ParseLine(string line, HashSet<string> requestedCodes) {
            var columns = line.Split('|');

            if (columns.Length != 5) {
                throw new InvalidOperationException($"Invalid CNB rate in line: '{line}'.");
            }

            if (!decimal.TryParse(columns[2], NumberStyles.Number, CultureInfo.InvariantCulture, out var amount)) {
                throw new InvalidOperationException($"Invalid amount in line: '{line}'.");
            }

            if (!requestedCodes.Contains(columns[3])) {
                return null;
            }

            if (!decimal.TryParse(columns[4], NumberStyles.Number, CultureInfo.InvariantCulture, out var rate)) {
                throw new InvalidOperationException($"Invalid rate in line: '{line}'.");
            }

            if (amount <= 0) {
                throw new InvalidOperationException($"Amount cannot be less than or equal to 0 in line: '{line}'.");
            }

            return new ExchangeRate(new Currency(columns[3]), CzechKoruna, rate / amount);
        }

		// Wrapper to parse rates line by line
		private static IEnumerable<ExchangeRate> ParseRates(string content, HashSet<string> requestedCodes) {
			var result = new List<ExchangeRate>();

			var lines = content.Split(new[] {"\r\n", "\n"}, StringSplitOptions.RemoveEmptyEntries);

			ValidateData(lines);

			foreach(var line in lines.Skip(2)) {
				var exchangeRate = ParseLine(line, requestedCodes);

				if (exchangeRate != null) {
					result.Add(exchangeRate);
				}
			}
			return result;
		}

		public IEnumerable<ExchangeRate> GetExchangeRates(IEnumerable<Currency> currencies) {
			if (currencies == null) {
				throw new ArgumentNullException(nameof(currencies));
			}

			var requestedCodes = currencies.Select(c => c.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);

			var responseContent = DownloadRates();

			return ParseRates(responseContent, requestedCodes);
        }
    }
}