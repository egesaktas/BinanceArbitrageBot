using System;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace BinanceArbitrageBot.UygulamaKatmani
{
    /// <summary>
    /// Binance Spot Testnet'e HMAC-SHA256 imzalı emir gönderir.
    /// API anahtarı tanımlı değilse simülasyon modunda çalışır.
    /// </summary>
    public class OrderExecutor
    {
        private readonly string _apiKey;
        private readonly string _apiSecret;
        private readonly string _baseUrl = "https://testnet.binance.vision";
        private static readonly HttpClient _httpClient = new HttpClient();

        public OrderExecutor(string apiKey, string apiSecret)
        {
            _apiKey = apiKey;
            _apiSecret = apiSecret;

            if (!string.IsNullOrEmpty(_apiKey) &&
                !_httpClient.DefaultRequestHeaders.Contains("X-MBX-APIKEY"))
            {
                _httpClient.DefaultRequestHeaders.Add("X-MBX-APIKEY", _apiKey);
            }
        }

        /// <returns>Emir başarılıysa true; SpreadAnalyzer bu değerle hata sayacını yönetir.</returns>
        public async Task<bool> ExecuteOrderAsync(string symbol, string side, decimal quantity, decimal price)
        {
            if (string.IsNullOrEmpty(_apiKey) || string.IsNullOrEmpty(_apiSecret))
            {
                Console.WriteLine($"[SİMÜLASYON] {side} | {symbol} | Miktar: {quantity} | Fiyat: {price}");
                return true;
            }

            try
            {
                string timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();

                // SOLUSDT fiyat ve miktar hassasiyeti: 2 ondalık.
                string priceStr = Math.Round(price, 2).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
                string quantityStr = Math.Round(quantity, 2).ToString("F2", System.Globalization.CultureInfo.InvariantCulture);

                // FOK (Fill-or-Kill): emir ya tamamen dolar ya da iptal edilir;
                // kısmi dolum kaynaklı açık pozisyon riski engellenir.
                string queryString = $"symbol={symbol}&side={side}&type=LIMIT&timeInForce=FOK&quantity={quantityStr}&price={priceStr}&timestamp={timestamp}";

                string signature = CreateSignature(queryString, _apiSecret);
                string finalUrl = $"{_baseUrl}/api/v3/order?{queryString}&signature={signature}";

                Console.WriteLine($"[CANLI] {side} emri Binance Testnet'e iletiliyor...");

                var response = await _httpClient.PostAsync(finalUrl, null);
                string responseString = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"[OK] Borsa yanıtı: {responseString}\n");
                    return true;
                }

                Console.WriteLine($"[ERROR] Emir reddedildi: {responseString}\n");
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Emir iletilemedi: {ex.Message}");
                return false;
            }
        }

        private string CreateSignature(string message, string secret)
        {
            byte[] keyBytes = Encoding.UTF8.GetBytes(secret);
            byte[] messageBytes = Encoding.UTF8.GetBytes(message);

            using (HMACSHA256 hmacsha256 = new HMACSHA256(keyBytes))
            {
                byte[] hashMessage = hmacsha256.ComputeHash(messageBytes);
                return BitConverter.ToString(hashMessage).Replace("-", "").ToLower();
            }
        }
    }
}
