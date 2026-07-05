using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BinanceArbitrageBot.DataKatmani
{
    /// <summary>
    /// Jupiter Price API üzerinden SOL/USD fiyatını periyodik olarak çeker.
    /// </summary>
    public class SolanaDexManager
    {
        private static readonly HttpClient _httpClient = new HttpClient();
        private readonly string _jupiterApiUrl = "https://lite-api.jup.ag/price/v3?ids=So11111111111111111111111111111111111111112,SOL";

        public decimal CurrentPrice { get; private set; }

        /// <summary>
        /// Fiyatın en son güncellendiği an. API sessizce hata verirse CurrentPrice
        /// bayat kalır; SpreadAnalyzer bu damgaya bakarak eski fiyatla işlem açmaz.
        /// </summary>
        public DateTime LastUpdateUtc { get; private set; } = DateTime.MinValue;

        public SolanaDexManager()
        {
            if (!_httpClient.DefaultRequestHeaders.Contains("User-Agent"))
            {
                _httpClient.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
            }
        }

        public async Task StartListeningAsync(CancellationToken cancellationToken)
        {
            Console.WriteLine("[OK] Jupiter DEX fiyat akışı başlatıldı.");

            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    var response = await _httpClient.GetAsync(_jupiterApiUrl, cancellationToken);
                    if (response.IsSuccessStatusCode)
                    {
                        var jsonString = await response.Content.ReadAsStringAsync(cancellationToken);
                        using (JsonDocument doc = JsonDocument.Parse(jsonString))
                        {
                            var root = doc.RootElement;
                            JsonElement targetElement = root.TryGetProperty("data", out JsonElement dataElement) ? dataElement : root;

                            if (targetElement.TryGetProperty("So11111111111111111111111111111111111111112", out JsonElement solData) ||
                                targetElement.TryGetProperty("SOL", out solData))
                            {
                                if (solData.TryGetProperty("price", out JsonElement priceElement) || solData.TryGetProperty("usdPrice", out priceElement))
                                {
                                    string priceStr = (priceElement.ValueKind == JsonValueKind.String ? priceElement.GetString() : priceElement.GetRawText()) ?? "0";
                                    if (decimal.TryParse(priceStr, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal dexPrice))
                                    {
                                        CurrentPrice = dexPrice;
                                        LastUpdateUtc = DateTime.UtcNow;
                                    }
                                }
                            }
                        }
                    }
                }
                catch (OperationCanceledException) { break; }
                catch (Exception) { /* Geçici ağ hataları yoksayılır; bayat fiyat koruması devrede. */ }

                await Task.Delay(1500, cancellationToken);
            }
        }
    }
}
