# 🚀 Binance ↔ Solana DEX Arbitraj Botu

CEX-DEX arbitraj fırsatlarını gerçek zamanlı tespit eden, çift bacaklı (dual-leg) emir gönderen bir araştırma projesi. Binance order book'unu WebSocket ile, Solana tarafını Jupiter API ile izler; net kâr hesabı komisyonlar ve ağ ücretleri düşülerek yapılır.

> ⚠️ **Bu bir Ar-Ge / eğitim projesidir.** Canlı kullanım için tasarlanmamıştır — nedenini aşağıda dürüstçe anlattım. Yatırım tavsiyesi değildir.

## Mimari

```
┌─────────────────────────────────────────────────────────────┐
│                        Program.cs                            │
│              (Başlatma + Graceful Shutdown)                  │
└──────┬──────────────────┬──────────────────┬────────────────┘
       │                  │                  │
┌──────▼──────┐   ┌───────▼────────┐  ┌──────▼───────┐
│ DataKatmanı │   │  MotorKatmanı  │  │   Zırhlar    │
│             │   │                │  │              │
│ WebSocket   │──▶│ SpreadAnalyzer │◀─│  KillSwitch  │
│ Manager     │   │ (Karar Motoru) │  │ (Acil Fren)  │
│             │   │                │  └──────────────┘
│ OrderBook   │   │ ProfitCalc.    │
│ (RAM, lock) │   └───────┬────────┘
│             │           │
│ SolanaDex   │   ┌───────▼────────┐
│ Manager     │   │ UygulamaKatmanı│
│             │   │ OrderExecutor  │──▶ Binance Testnet (HMAC-SHA256)
│ SolanaOrder │◀──│                │
│ Executor    │───┼────────────────┼──▶ Jupiter v6 + Solana RPC
└─────────────┘   └────────────────┘
```

**Veri akışı:** Binance `solusdt@depth20@100ms` WebSocket akışı → RAM'de kilitli (thread-safe) order book. Jupiter Price API → DEX fiyatı (bayat fiyat korumalı). Karar motoru her iki yönü de sürekli değerlendirir: *Binance'ten al → DEX'te sat* ve *DEX'te al → Binance'te sat*.

## Öne Çıkan Teknik Özellikler

- **Thread-safe order book** — WebSocket thread'i yazar, karar motoru okur; `lock` ile korunur
- **Fragmented WebSocket mesaj birleştirme** — `EndOfMessage` kontrolü ile parçalı frame'ler doğru toplanır
- **Otomatik yeniden bağlanma** — bağlantı kopunca 3 sn bekleyip tekrar dener
- **HMAC-SHA256 imzalı Binance emirleri** — `FOK` (Fill-or-Kill) ile kısmi dolum riski sıfırlanır
- **Web3 transaction imzalama** — Jupiter'den alınan swap transaction'ı Solnet ile yerel olarak imzalanıp RPC'ye gönderilir
- **Kill Switch** — art arda 3 başarısız işlemde veya karar motoru çökerse tüm sistemi durdurur
- **Bayat fiyat koruması** — DEX fiyatı 5 saniyeden eskiyse işlem açılmaz
- **Simülasyon modu** — API anahtarı tanımlı değilse bot hiçbir gerçek emir göndermez

## Kurulum

```bash
git clone <repo-url>
cd BinanceArbitrageBot
dotnet run
```

Anahtar tanımlamazsan bot **güvenli simülasyon modunda** açılır. Canlı (testnet) mod için:

```bash
export BINANCE_API_KEY="testnet-anahtarin"
export BINANCE_API_SECRET="testnet-secretin"
export SOLANA_PRIVATE_KEY="burner-cuzdan-base58-key"   # SADECE birkaç dolarlık burner cüzdan!
```

Örnek için `.env.example` dosyasına bak. **Anahtarları asla koda veya git'e koyma.**

## Neden Canlıda Kârlı Değil? (ve Ne Öğrendim)

Bu bölümü bilerek yazıyorum, çünkü bir sistemin sınırlarını bilmek onu yazmak kadar öğretici:

1. **Gecikme uçurumu:** Bot DEX fiyatını ~1.5 sn'de bir REST ile sorguluyor. Gerçek arbitrajcılar borsayla aynı veri merkezinde sunucu, özel Solana RPC node'ları ve Jito bundle'ları kullanıyor. Bir fırsat bize göründüğünde çoktan kapanmış oluyor.
2. **Maliyet duvarı:** Binance taker (%0.1) + Jupiter swap (%0.3) + Solana priority fee derken gidiş-dönüş maliyet ~%0.4+. Bu bariyeri aşan spread'ler son derece nadir ve milisaniyeler içinde yok oluyor.
3. **Tek bacak riski (leg risk):** İki emir atomik değil. Binance bacağı geçip DEX bacağı reddedilirse elinde açık pozisyon kalır — arbitrajın "risksiz" olduğu varsayımı burada çöker.
4. **Fiyat ≠ gerçekleşme:** Price API'nin gösterdiği fiyat, gerçek swap'ta alacağın fiyat değil; slippage her hesabı bozar.

**Kazanımlar:** WebSocket yaşam döngüsü yönetimi, thread-safe veri yapıları, HMAC istek imzalama, Solana transaction modeli, hata sayaçlı devre kesici (circuit breaker) tasarımı ve en önemlisi — piyasa mikro yapısının teoriyle pratiği arasındaki fark.

## Teknoloji

C# / .NET 9 · `System.Net.WebSockets` · `System.Text.Json` · [Solnet](https://github.com/bmresearch/Solnet) (Solana RPC + Wallet) · Binance Spot Testnet API · Jupiter Aggregator v6

## Sorumluluk Reddi

Bu yazılım yalnızca eğitim amaçlıdır. Kripto para ticareti yüksek risk içerir; bu kodun kullanımından doğabilecek hiçbir zarardan yazar sorumlu değildir.
