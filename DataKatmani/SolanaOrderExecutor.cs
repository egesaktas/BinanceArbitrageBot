using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Solnet.Wallet;
using Solnet.Rpc;
using Solnet.Rpc.Models;

namespace BinanceArbitrageBot.DataKatmani
{
    /// <summary>
    /// Jupiter Aggregator üzerinden Solana swap işlemlerini hazırlar, imzalar ve gönderir.
    /// SOLANA_PRIVATE_KEY tanımlı değilse simülasyon modunda çalışır.
    /// </summary>
    public class SolanaOrderExecutor
    {
        private readonly Account? _walletAccount;
        private readonly IRpcClient _rpcClient;
        private readonly HttpClient _httpClient;
        private readonly bool _simulationMode;

        public SolanaOrderExecutor()
        {
            _rpcClient = ClientFactory.GetClient(Cluster.MainNet);
            _httpClient = new HttpClient();

            // Güvenlik: private key ortam değişkeninden okunur, kodda tutulmaz.
            // Canlı kullanımda yalnızca düşük bakiyeli bir burner cüzdan kullanılmalıdır.
            string privateKeyBase58 = Environment.GetEnvironmentVariable("SOLANA_PRIVATE_KEY") ?? "";

            if (string.IsNullOrEmpty(privateKeyBase58))
            {
                _simulationMode = true;
                Console.WriteLine("[INFO] SOLANA_PRIVATE_KEY tanımlı değil — Web3 tarafı simülasyon modunda.");
                return;
            }

            byte[] secretBytes = DecodeBase58(privateKeyBase58);
            if (secretBytes.Length != 64)
            {
                _simulationMode = true;
                Console.WriteLine("[WARN] Private key uzunluğu hatalı (64 byte bekleniyor). Simülasyon modu aktif.");
                return;
            }

            // Solnet 64 byte'lık secret key'in tamamını ister; public key son 32 byte'tır.
            byte[] publicKey = new byte[32];
            Array.Copy(secretBytes, 32, publicKey, 0, 32);

            _walletAccount = new Account(secretBytes, publicKey);
            Console.WriteLine($"[OK] Web3 cüzdanı yüklendi. Adres: {_walletAccount.PublicKey}");
        }

        private byte[] DecodeBase58(string base58)
        {
            const string Alphabet = "123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";
            var result = new byte[base58.Length];
            int length = 0;
            foreach (char c in base58)
            {
                int val = Alphabet.IndexOf(c);
                if (val < 0) throw new FormatException("Geçersiz private key formatı.");
                for (int i = 0; i < length; i++)
                {
                    val += result[i] * 58;
                    result[i] = (byte)(val & 0xFF);
                    val >>= 8;
                }
                while (val > 0)
                {
                    result[length++] = (byte)(val & 0xFF);
                    val >>= 8;
                }
            }

            int leadingZeros = 0;
            foreach (char c in base58)
            {
                if (c == '1') leadingZeros++;
                else break;
            }

            var finalResult = new byte[leadingZeros + length];
            for (int i = 0; i < length; i++)
            {
                finalResult[finalResult.Length - 1 - i] = result[i];
            }
            return finalResult;
        }

        /// <returns>İşlem başarılıysa true; SpreadAnalyzer bu değerle hata sayacını yönetir.</returns>
        public async Task<bool> ExecuteDexSwapAsync(string inputMint, string outputMint, decimal amount, string side)
        {
            if (_simulationMode || _walletAccount == null)
            {
                Console.WriteLine($"[SİMÜLASYON][Web3] {side} | Giriş: {inputMint[..4]}.. | Miktar: {amount}");
                return true;
            }

            try
            {
                Console.WriteLine($"[Web3] Jupiter {side} işlemi hazırlanıyor (miktar: {amount})...");

                // asLegacyTransaction=true zorunlu: Jupiter varsayılan olarak versioned (v0)
                // transaction döner, Solnet'in Transaction.Deserialize'ı ise yalnızca
                // legacy formatı çözebilir.
                string quoteUrl = $"https://quote-api.jup.ag/v6/quote?inputMint={inputMint}&outputMint={outputMint}&amount={amount}&slippageBps=50&asLegacyTransaction=true";
                var quoteResponse = await _httpClient.GetStringAsync(quoteUrl);

                var swapReqBody = new
                {
                    quoteResponse = JsonSerializer.Deserialize<object>(quoteResponse),
                    userPublicKey = _walletAccount.PublicKey.ToString(),
                    wrapAndUnwrapSol = true,
                    asLegacyTransaction = true,
                    prioritizationFeeLamports = "auto"
                };

                var content = new StringContent(JsonSerializer.Serialize(swapReqBody), Encoding.UTF8, "application/json");
                var swapResponse = await _httpClient.PostAsync("https://quote-api.jup.ag/v6/swap", content);
                var swapJson = await swapResponse.Content.ReadAsStringAsync();

                using (JsonDocument doc = JsonDocument.Parse(swapJson))
                {
                    if (!doc.RootElement.TryGetProperty("swapTransaction", out JsonElement txElement))
                    {
                        Console.WriteLine($"[ERROR][Web3] Jupiter swap yanıtında işlem yok: {swapJson}");
                        return false;
                    }

                    string swapTransactionBase64 = txElement.GetString() ?? "";
                    if (string.IsNullOrEmpty(swapTransactionBase64)) return false;

                    byte[] txBytes = Convert.FromBase64String(swapTransactionBase64);
                    var tx = Transaction.Deserialize(txBytes);

                    tx.Sign(_walletAccount);

                    var result = await _rpcClient.SendTransactionAsync(tx.Serialize());

                    if (result.WasSuccessful)
                    {
                        Console.WriteLine($"[OK][Web3] İşlem hash: {result.Result}");
                        return true;
                    }

                    Console.WriteLine($"[ERROR][Web3] İşlem reddedildi: {result.Reason}");
                    return false;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR][Web3] {ex.Message}");
                return false;
            }
        }
    }
}
