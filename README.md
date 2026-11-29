Melik Buğra Kara 250541110
# YMH219-ChatApp

TCP/IP tabanlı, asenkron çalışan, çoklu oda ve özel mesaj destekli **Sunucu–İstemci Sohbet Uygulaması**.

## Projenin Amacı

Bu proje, C# ve .NET Windows Forms kullanarak aynı bilgisayarda veya aynı yerel ağda çalışabilen bir TCP/IP sohbet uygulaması geliştirmek amacıyla hazırlanmıştır. Sunucu (`ChatServerApp`) ve istemci (`ChatApp`) ayrı çalıştırılabilir uygulamalar olarak tasarlanmıştır.

## Kullanılan Teknolojiler

- .NET 10 / C# (Windows Forms)
- `System.Net.Sockets` (`TcpListener`, `TcpClient`, `NetworkStream`)
- `StreamReader` / `StreamWriter` (UTF-8)
- `System.Text.Json`
- `async` / `await` ve `CancellationToken`

## Özellikler

- Aynı bilgisayarda (`127.0.0.1`) veya yerel ağda çalışma
- Bağımsız Console sunucu uygulaması (`ChatServerApp`) ve `serverconfig.json` ile ayar yönetimi
- Kullanıcı adı ile bağlanma ve tekrar eden kullanıcı adını engelleme
- Çoklu sohbet odası ve bağlantı sırasında oda değiştirme
- Çevrimiçi kullanıcıya özel mesaj gönderme (kullanıcıya çift tıklayarak, alıcı seçerek veya `/pm kullanıcı mesaj` ile)
- Mesajları `[SS:dd:sn]` zaman bilgisiyle gösterme
- Bağlan, Mesaj Gönder ve Bağlantıyı Kes işlevleri ile anlık bağlantı durumu gösterimi
- Bağlantı hatalarını uygulamayı kapatmadan kullanıcıya bildirme
- Sunucu tarafında bağlı istemcilerin kullanıcı adı, IP, port, oda ve bağlanma zamanını listeleme
- Sohbet geçmişini ve sunucu günlüğünü dosyaya kaydetme (manuel ve otomatik kayıt)

## Sunucu Yapılandırması (`ChatServerApp/serverconfig.json`)

```json
{
  "BindAddress": "0.0.0.0",
  "Port": 5000,
  "DefaultRooms": [
    "#genel",
    "#yazilim",
    "#sohbet"
  ],
  "MaxClients": 50,
  "SaveLogsToFile": false,
  "LogFilePath": "server-logs.txt"
}
```

## Çalıştırma Adımları

### Gereksinimler
- Windows 10 / 11
- [.NET 10 SDK](https://dotnet.microsoft.com/) (veya Visual Studio)

### 1. Çözümü Derleme
```powershell
dotnet build ChatApp.slnx
```

### 2. Sunucuyu Başlatma
```powershell
dotnet run --project ChatServerApp/ChatServerApp.csproj
```

### 3. İstemciyi Başlatma
Yeni bir terminalde (birden fazla istemci için birden çok kez çalıştırabilirsiniz):
```powershell
dotnet run --project ChatApp.csproj
```
1. **IP**, **Port**, **Kullanıcı Adı** ve **Oda** bilgilerini girip **Bağlan** butonuna tıklayın.
2. Mesaj yazıp **Mesaj Gönder** (veya `Enter`) ile sohbete başlayın.

## Ekran Görüntüleri

<img width="914" height="580" alt="image" src="https://github.com/user-attachments/assets/ec39da13-0186-4e40-ba43-24752344e960" />
<img width="1106" height="610" alt="image" src="https://github.com/user-attachments/assets/7c343514-46eb-480d-85e9-6b85a6cf9b40" />
<img width="1856" height="959" alt="image" src="https://github.com/user-attachments/assets/88ab3ee6-cc82-4b44-bfe0-5b691d8a28b0" />

