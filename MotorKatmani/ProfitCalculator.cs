using System;

namespace BinanceArbitrageBot.MotorKatmani
{
    /// <summary>
    /// Brüt spread'den komisyonları ve ağ ücretlerini düşerek net kârı hesaplar.
    /// </summary>
    public class ProfitCalculator
    {
        private readonly decimal _takerFeePercentage;

        public ProfitCalculator(decimal takerFeePercentage = 0.001m)
        {
            _takerFeePercentage = takerFeePercentage;
        }

        /// <param name="buyPrice">Alış tarafındaki fiyat</param>
        /// <param name="sellPrice">Satış tarafındaki fiyat</param>
        /// <param name="tradeAmount">İşlem miktarı (baz varlık cinsinden)</param>
        /// <param name="buyFeePercentage">Alış tarafı komisyon oranı</param>
        /// <param name="sellFeePercentage">Satış tarafı komisyon oranı</param>
        /// <param name="networkFeeUsdt">Ağ ücreti (USDT)</param>
        /// <returns>Tüm maliyetler düşüldükten sonraki net kâr (USDT)</returns>
        public decimal CalculateNetProfit(
            decimal buyPrice,
            decimal sellPrice,
            decimal tradeAmount,
            decimal buyFeePercentage = 0.001m,
            decimal sellFeePercentage = 0.001m,
            decimal networkFeeUsdt = 0.0m)
        {
            if (buyPrice == 0 || sellPrice == 0 || tradeAmount == 0)
                return 0;

            decimal buyCost = buyPrice * tradeAmount;
            decimal buyFee = buyCost * buyFeePercentage;
            decimal totalBuyCost = buyCost + buyFee + networkFeeUsdt;

            decimal sellRevenue = sellPrice * tradeAmount;
            decimal sellFee = sellRevenue * sellFeePercentage;
            decimal netSellRevenue = sellRevenue - sellFee;

            return netSellRevenue - totalBuyCost;
        }

        public bool IsProfitable(decimal netProfit, decimal minimumRequiredProfit)
        {
            return netProfit >= minimumRequiredProfit;
        }
    }
}
