using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BinanceArbitrageBot.Models
{
    /// <summary>Binance depth stream'inden gelen emir defteri verisi.</summary>
    public class BinanceDepthModel
    {
        [JsonPropertyName("bids")]
        public List<List<string>> Bids { get; set; } = new List<List<string>>();

        [JsonPropertyName("asks")]
        public List<List<string>> Asks { get; set; } = new List<List<string>>(); 
    }
}