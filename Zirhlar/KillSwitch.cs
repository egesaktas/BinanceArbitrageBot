using System;
using System.Threading;

namespace BinanceArbitrageBot.Zirhlar
{
    /// <summary>
    /// Acil durum devre kesicisi. Kritik hata durumunda tüm arka plan
    /// görevlerini (WebSocket, fiyat akışı, karar motoru) iptal eder.
    /// </summary>
    public class KillSwitch
    {
        private readonly CancellationTokenSource _cts;

        public KillSwitch(CancellationTokenSource cts)
        {
            _cts = cts;
        }

        public void Trigger(string reason)
        {
            Console.WriteLine($"\n[KILL SWITCH] Sistem acil olarak durduruldu. Sebep: {reason}\n");
            _cts.Cancel();
        }
    }
}
