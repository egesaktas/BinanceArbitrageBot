using System;
using System.Collections.Generic;
using System.Linq;
using BinanceArbitrageBot.Models;

namespace BinanceArbitrageBot.DataKatmani
{
    /// <summary>
    /// Borsanın emir defterinin RAM'deki canlı kopyası.
    /// WebSocket thread'i yazar, karar motoru okur; erişim lock ile korunur.
    /// </summary>
    public class OrderBook
    {
        private readonly object _lockObj = new object();

        public Dictionary<decimal, decimal> Bids { get; private set; } = new Dictionary<decimal, decimal>();
        public Dictionary<decimal, decimal> Asks { get; private set; } = new Dictionary<decimal, decimal>();

        public void UpdateBook(BinanceDepthModel depthData)
        {
            lock (_lockObj)
            {
                Bids.Clear();
                foreach (var bid in depthData.Bids)
                {
                    decimal price = Convert.ToDecimal(bid[0], System.Globalization.CultureInfo.InvariantCulture);
                    decimal quantity = Convert.ToDecimal(bid[1], System.Globalization.CultureInfo.InvariantCulture);
                    if (quantity > 0) Bids[price] = quantity;
                }

                Asks.Clear();
                foreach (var ask in depthData.Asks)
                {
                    decimal price = Convert.ToDecimal(ask[0], System.Globalization.CultureInfo.InvariantCulture);
                    decimal quantity = Convert.ToDecimal(ask[1], System.Globalization.CultureInfo.InvariantCulture);
                    if (quantity > 0) Asks[price] = quantity;
                }
            }
        }

        public decimal GetBestBid()
        {
            lock (_lockObj) { return Bids.Keys.Count > 0 ? Bids.Keys.Max() : 0; }
        }

        public decimal GetBestAsk()
        {
            lock (_lockObj) { return Asks.Keys.Count > 0 ? Asks.Keys.Min() : 0; }
        }
    }
}
