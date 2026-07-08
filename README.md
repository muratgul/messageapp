# Uçtan Uca Şifreli Mesajlaşma Uygulaması (WhatsApp Web Klonu)

Bu proje, WhatsApp Web arayüzüne benzer, uçtan uca şifrelemeye (E2EE) sahip, gerçek zamanlı bir web mesajlaşma uygulamasıdır. Kullanıcılar birebir ve grup mesajlaşmaları yapabilir, resim ve dosya gönderebilirler. 

Uygulamanın şifreleme modeli sayesinde, sunucu (backend) dahi gönderilen mesajların metin içeriğini, paylaşılan resimleri veya dosyaları asla okuyamaz veya görüntüleyemez.

---

## 🛠️ Teknoloji Yığını

*   **Frontend:** Vue 3 (Composition API), Vite, TypeScript, Lucide Icons, Vanilla CSS (Glassmorphism & Modern Dark Theme).
*   **Backend:** .NET 10 (ASP.NET Core Web API), Entity Framework Core, SQLite (Veritabanı), SignalR (Real-time WebSockets), JWT Bearer Authentication.
*   **Güvenlik (E2EE):** Web Cryptography API (`window.crypto.subtle`) - RSA-OAEP (2048-bit) ve AES-GCM (256-bit).

---

## 🔒 Uçtan Uca Şifreleme (E2EE) Güvenlik Modeli

Uygulamada uygulanan güvenlik katmanı şu şekildedir:

### 1. Anahtar Yönetimi
*   **Kayıt Olurken (Register):** Tarayıcı, yerel olarak rastgele bir **RSA-OAEP 2048-bit Key Pair (Özel ve Açık Anahtar)** oluşturur. 
    *   **Özel Anahtar (Private Key):** Asla tarayıcı dışına çıkmaz ve tarayıcının güvenli **IndexedDB** veritabanında saklanır.
    *   **Açık Anahtar (Public Key):** Sunucuya gönderilir ve veritabanında saklanır. Diğer kullanıcıların bu kullanıcıya şifreli mesaj gönderebilmesi için erişime açılır.
*   **Yeni Cihaz Girişi:** Kullanıcı başka bir cihaz veya tarayıcıdan giriş yaptığında, yerel özel anahtarı olmadığı için sistem otomatik olarak yeni bir RSA anahtar çifti üretir, özel anahtarı o cihazın IndexedDB'sine kaydeder ve yeni açık anahtarı sunucuya göndererek günceller.

### 2. Birebir (1-to-1) Mesaj Şifreleme
1.  **Gönderici (A):** Rastgele tek seferlik simetrik bir **AES-GCM 256-bit anahtarı** üretir.
2.  Mesaj içeriğini (varsa dosya detaylarıyla birlikte) bu AES anahtarı ile şifreler.
3.  AES anahtarını, Alıcının (B) RSA Açık Anahtarı ile şifreler (`encryptedKeyForReceiver`).
4.  AES anahtarını, kendi (A) RSA Açık Anahtarı ile şifreler (`encryptedKeyForSender` - geçmişi görebilmesi için).
5.  Şifrelenmiş mesajı ve iki adet şifrelenmiş AES anahtarını sunucuya gönderir.
6.  **Alıcı (B):** Mesajı aldığında, kendi RSA Özel Anahtarını kullanarak `encryptedKeyForReceiver` verisini çözer ve AES anahtarını elde eder. Bu AES anahtarı ile mesaj içeriğini çözer.

### 3. Grup Sohbeti Mesaj Şifreleme
1.  **Grup Oluşturucu:** Rastgele bir simetrik **Grup AES-GCM 256-bit anahtarı** üretir.
2.  Bu grup anahtarını, gruba eklenen tüm üyelerin ayrı ayrı RSA Açık Anahtarları ile şifreler.
3.  Bu şifreli grup anahtarlarını veritabanına (`GroupMember` tablosu) kaydeder.
4.  Gruba gönderilen her mesaj, bu Grup AES anahtarı ile şifrelenir.
5.  Grup üyeleri, sunucudan kendi adlarına şifrelenmiş grup anahtarını alırlar, kendi RSA Özel Anahtarları ile çözerler ve yerel belleklerinde saklarlar. Gelen tüm grup mesajlarını bu ortak grup anahtarı ile çözerler.

### 4. Dosya ve Görsel Paylaşımı
1.  Gönderici, seçilen dosyayı (resim, pdf, vb.) okur ve dosyaya özel tek seferlik bir **AES-GCM anahtarı** üretir.
2.  Dosya içeriğini bu anahtar ile şifreler ve sunucuya `/api/messages/upload` endpoint'i üzerinden yükler. Sunucu sadece şifrelenmiş anlamsız byte yığınını saklar.
3.  Dosyanın indirme URL'sini, boyutunu, adını ve bu dosyayı çözmek için gereken AES anahtarı ile IV değerini içeren bir JSON hazırlar.
4.  Bu JSON'ı sohbetin (birebir veya grup) anahtarı ile şifreleyip standart mesaj olarak gönderir.
5.  Alıcı mesajı çözdüğünde dosya bilgilerini ve şifre çözme anahtarlarını görür. Dosyayı sunucudan şifreli olarak indirir, yerel olarak şifresini çözer ve tarayıcıda `URL.createObjectURL` ile gösterir/indirir.

---

## 📁 Proje Yapısı

```
Messaging/
├── backend/                  # .NET 10 Web API Projesi
│   ├── Controllers/          # API Kontrolcüleri (Auth, Users, Messages, Groups)
│   ├── Data/                 # DB Context
│   ├── Hubs/                 # SignalR Chat Hub
│   ├── Models/               # Veritabanı Modelleri
│   ├── Properties/           # launchSettings.json
│   ├── Program.cs            # Giriş ve Servis Yapılandırması
│   └── chat.db               # SQLite Veritabanı (Çalışınca otomatik oluşur)
│
├── frontend/                 # Vue 3 + TypeScript Projesi
│   ├── src/
│   │   ├── components/       # Vue Bileşenleri (Login.vue, Chat.vue)
│   │   ├── utils/            # E2EE Crypto Kütüphanesi (crypto.ts)
│   │   ├── App.vue           # Oturum yönetimi ve yönlendirme
│   │   ├── main.ts           # Vue Giriş Noktası
│   │   └── style.css         # Premium Glassmorphism Tasarım CSS
│   ├── index.html            # Ana HTML
│   └── vite.config.ts        # Vite Yapılandırması
```

---

## 🚀 Çalıştırma Talimatları

### 1. Backend Projesini Başlatma
Sisteminizde .NET SDK (v8, v9 veya v10) yüklü olmalıdır.

```bash
cd backend
dotnet run
```
*   Backend varsayılan olarak **`http://localhost:5034`** adresinde çalışmaya başlayacaktır.
*   İlk çalışmada SQLite veritabanı dosyası (`chat.db`) otomatik olarak oluşturulacaktır.

### 2. Frontend Projesini Başlatma
Sisteminizde Node.js yüklü olmalıdır.

```bash
cd frontend
npm install
npm run dev
```
*   Frontend varsayılan olarak **`http://localhost:5173`** adresinde çalışacaktır.
*   Tarayıcınızda `http://localhost:5173` adresine giderek uygulamayı kullanmaya başlayabilirsiniz.

---

## 🧪 Test Adımları
1.  İki farklı tarayıcı penceresi (veya biri gizli sekme) açın.
2.  Birinci pencerede `Kullanici1` adıyla kayıt olun ve giriş yapın.
3.  İkinci pencerede `Kullanici2` adıyla kayıt olun ve giriş yapın.
4.  `Kullanici1` penceresinde sağ üstteki **Yeni Birebir Sohbet** ikonuna (artı simgeli kişi) tıklayıp listeden `Kullanici2`yi seçin.
5.  Karşılıklı olarak mesajlaşın, dosya ve görsel gönderin.
6.  Üst menüdeki **Grup Oluştur** (iki kişi simgesi) butonuna tıklayıp, grup adı belirleyerek `Kullanici2`yi gruba ekleyin. Grupta toplu şifreli mesajlaşmayı deneyimleyin.
