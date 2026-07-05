using System;
using System.Threading;
using System.Threading.Tasks;
using BinanceArbitrageBot.DataKatmani;
using BinanceArbitrageBot.UygulamaKatmani;
using BinanceArbitrageBot.Zirhlar;

namespace BinanceArbitrageBot.MotorKatmani
{
    /// <summary>
    /// Karar motoru: Binance ve DEX fiyatlarını sürekli karşılaştırır,
    /// net kâr eşiği aşıldığında iki bacaklı arbitraj emri tetikler.
    /// </summary>
    public class SpreadAnalyzer
    {
        private readonly OrderBook _binanceBook;
        private readonly SolanaDexManager _dexManager;
        private readonly ProfitCalculator _profitCalculator;
        private readonly OrderExecutor _binanceExecutor;
        private readonly SolanaOrderExecutor _solanaExecutor;
        private readonly KillSwitch _killSwitch;

        private decimal _tradeVolumeUsdt = 50.00m;
        private const decimal _minProfitUsdt = 0.05m;

        // DEX fiyatı bu süreden eskiyse işlem açılmaz (bayat fiyat koruması).
        private const double _maxPriceAgeSeconds = 5.0;

        private DateTime _lastTradeTime = DateTime.MinValue;
        private int _consecutiveFailures = 0;
        private const int _maxConsecutiveFailures = 3;

        private const string SolMint = "So11111111111111111111111111111111111111112";
        private const string UsdtMint = "Es9vMFrzaCERmJfrF4H2FYD4KCoNkY11McCe8BenwNYB";

        public SpreadAnalyzer(OrderBook binanceBook, SolanaDexManager dexManager, ProfitCalculator profitCalculator, OrderExecutor binanceExecutor, SolanaOrderExecutor solanaExecutor, KillSwitch killSwitch)
        {
            _binanceBook = binanceBook;
            _dexManager = dexManager;
            _profitCalculator = profitCalculator;
            _binanceExecutor = binanceExecutor;
            _solanaExecutor = solanaExecutor;
            _killSwitch = killSwitch;
        }

        public async Task StartAnalyzingAsync(CancellationToken cancellationToken)
        {
            Console.WriteLine("Karar motoru başlatıldı (çift bacaklı mod).");
            Console.WriteLine($"Slippage toleransı: %0.5 | Min. kâr eşiği: {_minProfitUsdt}$ | İşlem hacmi: {_tradeVolumeUsdt}$\n");

            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    decimal binanceBid = _binanceBook.GetBestBid();
                    decimal binanceAsk = _binanceBook.GetBestAsk();
                    decimal dexPrice = _dexManager.CurrentPrice;

                    bool dexPriceFresh = (DateTime.UtcNow - _dexManager.LastUpdateUtc).TotalSeconds <= _maxPriceAgeSeconds;

                    if (binanceBid > 0 && binanceAsk > 0 && dexPrice > 0 && dexPriceFresh)
                    {
                        decimal tradeAmountSol = Math.Round(_tradeVolumeUsdt / binanceAsk, 2);
                        decimal tradeAmountLamports = Math.Round(tradeAmountSol * 1_000_000_000m, 0); // SOL: 9 ondalık

                        decimal profit1 = _profitCalculator.CalculateNetProfit(
                            buyPrice: binanceAsk,
                            sellPrice: dexPrice,
                            tradeAmount: tradeAmountSol,
                            buyFeePercentage: 0.001m,   // Binance taker
                            sellFeePercentage: 0.003m,  // Jupiter swap
                            networkFeeUsdt: 0.10m);     // Solana priority fee

                        decimal profit2 = _profitCalculator.CalculateNetProfit(
                            buyPrice: dexPrice,
                            sellPrice: binanceBid,
                            tradeAmount: tradeAmountSol,
                            buyFeePercentage: 0.003m,
                            sellFeePercentage: 0.001m,
                            networkFeeUsdt: 0.10m);

                        // Fırsat 1: Binance'ten al, DEX'te sat
                        if (profit1 >= _minProfitUsdt && (DateTime.UtcNow - _lastTradeTime).TotalSeconds > 2.0)
                        {
                            Console.WriteLine($"\n[FIRSAT] Binance'ten AL, DEX'te SAT (tahmini net kâr: {profit1:0.00}$)");

                            _lastTradeTime = DateTime.UtcNow;

                            Task<bool> binanceTask = _binanceExecutor.ExecuteOrderAsync("SOLUSDT", "BUY", tradeAmountSol, binanceAsk);
                            Task<bool> dexTask = _solanaExecutor.ExecuteDexSwapAsync(SolMint, UsdtMint, tradeAmountLamports, "SELL");

                            await HandleTradeResultAsync(binanceTask, dexTask);
                        }
                        // Fırsat 2: DEX'te al, Binance'te sat
                        else if (profit2 >= _minProfitUsdt && (DateTime.UtcNow - _lastTradeTime).TotalSeconds > 2.0)
                        {
                            Console.WriteLine($"\n[FIRSAT] DEX'te AL, Binance'te SAT (tahmini net kâr: {profit2:0.00}$)");

                            _lastTradeTime = DateTime.UtcNow;

                            decimal usdtAmountMicro = Math.Round(_tradeVolumeUsdt * 1_000_000m, 0); // USDT: 6 ondalık

                            Task<bool> binanceTask = _binanceExecutor.ExecuteOrderAsync("SOLUSDT", "SELL", tradeAmountSol, binanceBid);
                            Task<bool> dexTask = _solanaExecutor.ExecuteDexSwapAsync(UsdtMint, SolMint, usdtAmountMicro, "BUY");

                            await HandleTradeResultAsync(binanceTask, dexTask);
                        }
                    }

                    await Task.Delay(5, cancellationToken);
                }
            }
            catch (OperationCanceledException) { /* Normal kapatma. */ }
            catch (Exception ex)
            {
                _killSwitch.Trigger($"Karar motoru çöktü: {ex.Message}");
            }
        }

        /// <summary>
        /// Her iki bacağın sonucunu bekler ve hata sayacını yönetir.
        /// Executor'lar exception fırlatmak yerine bool döndürür; böylece
        /// başarısızlıklar burada güvenilir şekilde sayılır ve eşik aşıldığında
        /// kill switch tetiklenir.
        /// </summary>
        private async Task HandleTradeResultAsync(Task<bool> binanceTask, Task<bool> dexTask)
        {
            bool[] results;
            try
            {
                results = await Task.WhenAll(binanceTask, dexTask);
            }
            catch (Exception ex)
            {
                RegisterFailure($"Beklenmedik hata: {ex.Message}");
                return;
            }

            if (results[0] && results[1])
            {
                _consecutiveFailures = 0;
                Console.WriteLine("[OK] Arbitraj döngüsü tamamlandı.\n");
                return;
            }

            // Tek bacak riski: bir taraf gerçekleşti, diğeri gerçekleşmedi — pozisyon açıkta.
            RegisterFailure($"Binance: {(results[0] ? "OK" : "HATA")}, DEX: {(results[1] ? "OK" : "HATA")}");
        }

        private void RegisterFailure(string detail)
        {
            _consecutiveFailures++;
            Console.WriteLine($"[ERROR] İşlem hatası: {detail} (art arda: {_consecutiveFailures}/{_maxConsecutiveFailures})");

            if (_consecutiveFailures >= _maxConsecutiveFailures)
                _killSwitch.Trigger($"Art arda {_maxConsecutiveFailures} başarısız işlem.");
        }
    }
}
