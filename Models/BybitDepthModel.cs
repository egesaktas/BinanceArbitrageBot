using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BinanceArbitrageBot.Models
{
    // Bybit'ten gelen JSON verisi Binance'e benzer ama "data" adında bir alt katmanı vardır.
    public class BybitDepthModel
    {
        [JsonPropertyName("data")]
        // SARI UYARIYI ÇÖZEN KISIM: "= new BybitData()" ekleyerek null olmasını engelledik
        public BybitData Data { get; set; } = new BybitData();
    }

    public class BybitData
    {
        [JsonPropertyName("b")] // Bybit "bids" yerine kısaca "b" kullanır
        public List<List<string>> Bids { get; set; } = new List<List<string>>();

        [JsonPropertyName("a")] // Bybit "asks" yerine kısaca "a" kullanır
        public List<List<string>> Asks { get; set; } = new List<List<string>>();
    }
}