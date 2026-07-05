using System;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BinanceArbitrageBot.Models;

namespace BinanceArbitrageBot.DataKatmani
{
    public class WebSocketManager
    {
        private readonly OrderBook _orderBook;
        private readonly string _webSocketUrl = "wss://stream.binance.com:9443/ws/solusdt@depth20@100ms";

        public WebSocketManager(OrderBook orderBook)
        {
            _orderBook = orderBook;
        }

        public async Task StartListeningAsync(CancellationToken cancellationToken)
        {
            // Bağlantı koparsa döngü başa döner ve yeniden bağlanır.
            while (!cancellationToken.IsCancellationRequested)
            {
                using (ClientWebSocket client = new ClientWebSocket())
                {
                    try
                    {
                        await client.ConnectAsync(new Uri(_webSocketUrl), cancellationToken);
                        Console.WriteLine("[OK] Binance WebSocket bağlantısı kuruldu.");

                        byte[] buffer = new byte[1024 * 64];

                        while (client.State == WebSocketState.Open &&
                               !cancellationToken.IsCancellationRequested)
                        {
                            // Parçalı (fragmented) mesajlar EndOfMessage gelene kadar birleştirilir.
                            var messageBuilder = new StringBuilder();
                            WebSocketReceiveResult result;

                            do
                            {
                                result = await client.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);

                                if (result.MessageType == WebSocketMessageType.Close)
                                {
                                    await client.CloseAsync(WebSocketCloseStatus.NormalClosure, string.Empty, cancellationToken);
                                    Console.WriteLine("[WARN] Binance bağlantıyı kapattı, yeniden bağlanılıyor...");
                                    break;
                                }

                                messageBuilder.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));

                            } while (!result.EndOfMessage);

                            string message = messageBuilder.ToString();
                            if (string.IsNullOrEmpty(message)) continue;

                            try
                            {
                                var depthData = JsonSerializer.Deserialize<BinanceDepthModel>(message);
                                if (depthData != null)
                                {
                                    _orderBook.UpdateBook(depthData);
                                }
                            }
                            catch (Exception ex)
                            {
                                Console.WriteLine($"[WARN] Binance veri hatası: {ex.Message}");
                            }
                        }
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[ERROR] WebSocket hatası: {ex.Message}");
                    }
                }

                if (!cancellationToken.IsCancellationRequested)
                {
                    Console.WriteLine("[INFO] 3 saniye içinde yeniden bağlanılıyor...");
                    await Task.Delay(3000, cancellationToken);
                }
            }
        }
    }
}
