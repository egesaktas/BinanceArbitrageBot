using System;
using System.Threading;
using System.Threading.Tasks;
using BinanceArbitrageBot.DataKatmani;
using BinanceArbitrageBot.MotorKatmani;
using BinanceArbitrageBot.UygulamaKatmani;
using BinanceArbitrageBot.Zirhlar;

namespace BinanceArbitrageBot
{
    class Program
    {
        static async Task Main(string[] args)
        {
            Console.WriteLine("DEX Arbitraj Botu başlatılıyor...\n");

            CancellationTokenSource cts = new CancellationTokenSource();
            KillSwitch killSwitch = new KillSwitch(cts);

            OrderBook binanceBook = new OrderBook();
            WebSocketManager binanceWs = new WebSocketManager(binanceBook);
            SolanaDexManager solanaDex = new SolanaDexManager();

            // API anahtarları ortam değişkenlerinden okunur.
            // Tanımlı değilse bot simülasyon modunda çalışır ve gerçek emir göndermez.
            string apiKey = Environment.GetEnvironmentVariable("BINANCE_API_KEY") ?? "";
            string apiSecret = Environment.GetEnvironmentVariable("BINANCE_API_SECRET") ?? "";
            if (string.IsNullOrEmpty(apiKey))
                Console.WriteLine("[INFO] BINANCE_API_KEY tanımlı değil — Binance tarafı simülasyon modunda.");

            OrderExecutor executor = new OrderExecutor(apiKey, apiSecret);
            SolanaOrderExecutor solanaExecutor = new SolanaOrderExecutor();

            ProfitCalculator calculator = new ProfitCalculator(takerFeePercentage: 0.001m);
            SpreadAnalyzer brain = new SpreadAnalyzer(binanceBook, solanaDex, calculator, executor, solanaExecutor, killSwitch);

            Task binanceTask = binanceWs.StartListeningAsync(cts.Token);
            Task solanaTask = solanaDex.StartListeningAsync(cts.Token);
            Task brainTask = brain.StartAnalyzingAsync(cts.Token);

            Console.WriteLine("\nSistem aktif. Çıkmak için CTRL+C.\n");

            Console.CancelKeyPress += (sender, e) =>
            {
                Console.WriteLine("\nSistem güvenli bir şekilde kapatılıyor...");
                e.Cancel = true;
                cts.Cancel();
            };

            try
            {
                await Task.WhenAll(binanceTask, solanaTask, brainTask);
            }
            catch (OperationCanceledException) { }
        }
    }
}
