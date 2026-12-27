# Süre

[![CI](https://github.com/07enesavci/sure/actions/workflows/ci.yml/badge.svg)](https://github.com/07enesavci/sure/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/github/license/07enesavci/sure)](LICENSE)
[![Release](https://img.shields.io/github/v/release/07enesavci/sure?sort=semver)](https://github.com/07enesavci/sure/releases)

Hangi oyunu ne kadar oynadığını sayar, haftayı grafikte gösterir. Steam dışındaki oyunlar da dahil.

<img src="docs/sure.png" width="560" alt="Süre: haftalık toplam, günlük çubuk grafik ve oyun listesi">

## İndirme

[**Sure.exe**](../../releases/latest/download/Sure.exe) dosyasını indir ve çift tıkla. Kurulum yok, tek dosya. Kaldırmak için dosyayı ve `%AppData%\Sure` klasörünü sil; **Windows açılınca başla** açıksa önce onu kapat.

Exe imzalı değildir. Windows ilk açılışta "Windows kişisel bilgisayarınızı korudu" diyebilir: **Ek bilgi**, sonra **Yine de çalıştır**.

## Kullanım

Programı aç ve oyununu oyna. Steam, Epic, Riot, Xbox, GOG, EA, Ubisoft, Rockstar ve Amazon oyunlarını, Minecraft'ı ve Roblox'u kendisi tanır.

- Başka bir oyun için **Oyun ekle**: açık programlardan seç veya exe dosyasını göster.
- Bir oyuna tıklayınca grafik yalnızca onu gösterir. Yeniden tıklayınca hepsi döner.
- **…** ile adını değiştir veya listeden kaldır.
- **Windows açılınca başla** açıksa hiçbir oyun kaçmaz.

## Nasıl sayar

- Yalnızca oyun **öndeyken** sayar. Arkada açık duran oyun, uyku ve kilit ekranı sayılmaz. Bu yüzden Steam'in gösterdiğinden az çıkabilir.
- Saniyede bir, öndeki pencerenin hangi programa ait olduğuna bakar. Ekranı ve tuşları izlemez, oyuna dokunmaz.
- 30 saniyede bir kaydeder. Elektrik kesilirse en çok son 30 saniye kaybolur.

Yönetici izni ve internet gerekmez. Kayıtlar `%AppData%\Sure\sureler.json` dosyasındadır ve bilgisayarından çıkmaz.

## Derleme

Windows ve .NET SDK 9 veya üstü gerekir. Program .NET Framework 4.8 kullanır; Windows 10 (1903+) ve 11'de hazır gelir.

```
dotnet build Sure.sln -c Release
dotnet test Sure.sln -c Release
```

Exe `src/Sure/bin/Release/net48` klasörüne yazılır. `Category=Desktop` testleri birkaç saniye pencere açar. Gerçek klavye ve fare isteyenler oturum kilitliyken atlanır.
