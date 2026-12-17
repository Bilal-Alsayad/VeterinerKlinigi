# Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| | |
|---|---|
| **Öğrenci numarası** | G221210552 |
| **Adı soyadı** | Bilal Alsayad |
| **Ders grubu** | 2. Öğretim A |
| **GitHub bağlantısı** | https://github.com/Bilal-Alsayad/VeterinerKlinigi |

**İçindekiler:** [Proje hakkında](#proje-hakkında) · [Ekran görüntüleri](#ekran-görüntüleri) · [Randevu kuralları](#randevu-kuralları) · [Veritabanı modeli](#veritabanı-modeli) · [Projeyi çalıştırma](#projeyi-çalıştırma) · [Deneme hesapları](#deneme-hesapları) · [Adım adım kullanım](#adım-adım-kullanım) · [API](#api) · [MCP](#mcp) · [Testler](#testler) · [Klasörler](#klasörler)

## Proje hakkında

Bu proje, Sakarya Üniversitesi Web Programlama dersi için hazırladığım bir veteriner kliniği uygulaması. Sistemde birden fazla klinik var. Üyeler evcil hayvanlarını ekleyip randevu alabiliyor. Veterinerler randevuları onaylıyor ya da reddediyor. Yönetici de klinikleri, hizmetleri, veterinerleri ve üyeleri yönetiyor.

Projeyi ASP.NET Core MVC (.NET 10), PostgreSQL ve Entity Framework Core ile yaptım. Giriş ve roller için ASP.NET Core Identity, arayüz için Bootstrap 5 ve jQuery kullandım. Bunlara ek olarak bir REST API ve yapay zeka asistanlarının bağlanabildiği bir MCP sunucusu yazdım.

## Kim ne yapabiliyor?

**Üye:** Kayıt olup hayvanlarını ekliyor, isterse fotoğraf da yükleyebiliyor. Randevu alırken hizmeti ve günü seçiyor, sistem o gün uygun olan hekimleri ve boş saatleri gösteriyor. Aşısı geciken hayvanın kartı "Hayvanlarım" sayfasında kırmızı, aşısı 7 gün içinde yaklaşanınki sarı görünüyor. Aynı uyarılar üye panelinde de çıkıyor.

**Veteriner:** Çalıştığı saatleri ve izin günlerini kendisi giriyor. Gelen randevuları onaylıyor veya reddediyor, muayeneden sonra not yazabiliyor. Hastalarının aşı kayıtlarını da o tutuyor.

**Yönetici:** Klinikleri, çalışma saatlerini, tatilleri, hizmetleri, hekimleri, hayvan türlerini ve uzmanlıkları yönetiyor. Üyelerin bilgilerini ve hayvanlarını görüyor, üye hesabını düzenleyebiliyor, silebiliyor veya pasife alabiliyor. Rapor sayfasında tamamlanan ve ücreti alınan işlemleri tek tek, toplam tutarla birlikte görüyor.

Giriş yapmadan da ana sayfada kliniklere, çalışma saatlerine, hizmetlere ve hekimlere bakılabiliyor.

## Ekran görüntüleri

Görüntülerdeki klinikler, kişiler ve randevular örnek verilerden geliyor.

**Ana sayfa:** Kliniklerin o an açık olup olmadığı görünüyor. Aşağıda klinikler, hizmetler ve hekimler listeleniyor.

![Ana sayfa](docs/ekran-goruntuleri/ana-sayfa.png)

**Randevu alma:** Hizmet, hayvan ve tarih seçilince uygun hekimler ve saatleri listeleniyor. Dolu saatler kırmızı ve üstü çizili.

![Randevu alma sayfası](docs/ekran-goruntuleri/randevu-al.png)

**Üye paneli:** Yaklaşan randevular ve aşı uyarıları.

![Üye paneli](docs/ekran-goruntuleri/uye-paneli.png)

**Veterinerin randevuları:** Bekleyen randevular buradan onaylanıyor veya reddediliyor.

![Veterinerin randevu listesi](docs/ekran-goruntuleri/hekim-randevular.png)

**Üyeler:** Yönetici üyeleri ve hayvanlarını buradan görüyor, hesapları düzenliyor.

![Yöneticinin üye listesi](docs/ekran-goruntuleri/uyeler.png)

**Hizmet raporu:** Tamamlanan ve ücreti alınan her işlem tarihi, hayvanı, hekimi ve tutarıyla listeleniyor.

![Hizmet raporu](docs/ekran-goruntuleri/hizmet-raporu.png)

MCP ile ilgili iki ekran görüntüsü de [MCP](#mcp) bölümünde. Ana sayfadaki kedi ve köpek fotoğrafı Pexels'ten (JacLou- DL, fotoğraf no 37891869).

## Randevu kuralları

Randevu alınırken şunlar kontrol ediliyor:

- Klinik o saatte açık mı, o gün tatil mi?
- Hekim o gün çalışıyor mu, izinli mi?
- Hekimin veya hayvanın aynı saatte başka randevusu var mı?
- Hekim seçilen hizmeti veriyor mu?
- Hayvanın türü özel bir uzmanlık istiyor mu? Örneğin kuş için hekimin "Egzotik hayvan" uzmanlığı olmalı.

Üyeler en fazla 60 gün sonrasına randevu alabiliyor ve aynı anda en fazla 5 açık randevuları olabiliyor. Randevuya 24 saatten az kaldıysa üye iptal edemiyor, yönetici edebiliyor.

Yeni randevu her zaman "Bekliyor" durumunda başlıyor, hekim ya da yönetici onaylayınca kesinleşiyor. Saati geçmiş bir randevu artık onaylanamıyor, sadece reddedilebiliyor veya iptal edilebiliyor. İki kişi aynı saati aynı anda almaya çalışırsa sadece biri alabiliyor. Bunun için randevu kaydını serializable transaction içinde yapıyorum.

Bu kuralların hepsi `RandevuService` içinde. Site, API ve MCP aynı servisi kullandığı için kuralları tekrar yazmam gerekmedi.

## Veritabanı modeli

Veritabanını Code First ile oluşturdum, yani tablolar C# sınıflarından migration ile çıkıyor. Diyagramda önemli sütunlar var, Identity'nin kendi tablolarından sadece kullanıcı tablosunu gösterdim.

![Veritabanı şeması](docs/ekran-goruntuleri/database-schema.png)

Birkaç açıklama:

- Merkezdeki tablo `Randevular`. Her randevu bir hayvana, bir hizmete ve bir hekime bağlı.
- Bir hekimin birden fazla uzmanlığı ve hizmeti olabiliyor, bunlar `VeterinerUzmanlik` ve `VeterinerHizmet` ara tablolarında duruyor.
- Süre ve ücret randevuya kopyalanıyor. Böylece hizmetin fiyatı sonradan değişse bile eski randevular ve ciro raporu değişmiyor.
- `Turler` tablosundaki `GerekliUzmanlikId` boş olabiliyor. Doluysa o türdeki hayvana sadece o uzmanlığı olan hekim bakabiliyor.
- İlişkilerde otomatik silme (cascade) kapalı, yani bir kayıt silinince ona bağlı geçmiş kayıtlar kendiliğinden silinmiyor.
- Klinik, hizmet, hekim ve hayvan kayıtlarını silmiyorum, `IsActive` sütunuyla pasife alıyorum. Böylece eski randevular bozulmuyor. Üyeler için de `AspNetUsers` tablosunda aynı sütun var. Sadece hiç randevusu olmayan üye, hayvanlarıyla birlikte gerçekten siliniyor.

## Projeyi çalıştırma

Bilgisayarda .NET 10 SDK ve PostgreSQL kurulu olmalı. PostgreSQL'de elle veritabanı oluşturmaya gerek yok, uygulama kendisi oluşturuyor.

1. Projeyi indirin:

   ```bash
   git clone https://github.com/Bilal-Alsayad/VeterinerKlinigi.git
   cd VeterinerKlinigi
   ```

2. Veritabanı bağlantısını User Secrets'a ekleyin. Kullanıcı adı ve şifreyi kendi PostgreSQL bilgilerinizle değiştirin:

   ```bash
   dotnet user-secrets set "ConnectionStrings:Default" "Host=localhost;Port=5432;Database=vetklinik;Username=postgres;Password=sifreniz" --project src/VetKlinik.Web
   ```

   Bağlantı bilgisini `appsettings.json` yerine User Secrets'ta tuttum, böylece şifre GitHub'a gitmiyor.

3. Uygulamayı başlatın:

   ```bash
   dotnet run --project src/VetKlinik.Web
   ```

4. Konsolda `Now listening on: http://localhost:5124` yazısı çıkınca tarayıcıda http://localhost:5124 adresini açın.

Uygulama ilk açılışta migration'ları kendisi uyguluyor ve örnek verileri (2 klinik, 4 veteriner, 2 üye, hayvanlar, randevular ve aşı kayıtları) ekliyor.

İlk açılışta konsolda kırmızı bir veritabanı bağlantı hatası görünebilir. Veritabanı henüz oluşmadığı için çıkıyor, sonra uygulama onu oluşturup devam ediyor.

## Deneme hesapları

| Rol | E-posta | Şifre |
|---|---|---|
| Üye | elif.yilmaz@ornek.com | uye123 |
| Üye | murat.celik@ornek.com | uye123 |
| Veteriner | ayse.kaya@vetklinik.com | vet123 |
| Veteriner | mehmet.demir@vetklinik.com | vet123 |
| Veteriner | zeynep.arslan@vetklinik.com | vet123 |
| Veteriner | can.yildiz@vetklinik.com | vet123 |
| Yönetici | g221210552@sakarya.edu.tr | sau |

Bu hesaplar ve örnek klinikler sadece Development ortamında yükleniyor. Başka bir ortamda da yüklensin isterseniz `Seed:Demo=true` ayarını ekleyin. Bu ayar yoksa yönetici hesabı şifresiz oluşuyor.

`sau` yöneticinin sadece ilk şifresi. Değiştirmek için [admin-sifresi.sql](src/VetKlinik.Web/Data/Sql/admin-sifresi.sql) dosyasına yeni şifreyi yazıp uygulamanın veritabanında (pgAdmin veya psql) çalıştırmak yeterli. Uygulama sonraki açılışlarda bu şifreye dokunmuyor. Şifre yazılı dosyayı commit etmeyin.

## Adım adım kullanım

Bu bölümde her rolle neler yapılabildiğini sırayla yazdım. Örnekler deneme hesaplarındaki verilerle.

### Üye olarak

1. **Kayıt olma:** Sağ üstteki **Kayıt ol** düğmesine basın. Ad, Soyad, E-posta, Şifre ve Şifre (tekrar) alanlarını doldurup **Kayıt ol** deyin. Hesap açılınca otomatik giriş yapılıyor ve üye paneline (**Panelim**) geçiliyor. Denemek için hazır hesap da kullanılabilir: `elif.yilmaz@ornek.com` / `uye123`.
2. **Hayvan ekleme:** Üstteki menüden **Hayvanlarım** sayfasına girip **Hayvan ekle** düğmesine basın. Ad, Tür, Irk, Doğum tarihi ve Kilo (kg) alanlarını doldurun. Fotoğraf isteğe bağlı. **Kaydet** deyince hayvan listede bir kart olarak görünüyor.
3. **Aşı uyarılarına bakma:** Elif'in hesabında Karabaş'ın kartı kırmızı ("Gecikti: Kuduz aşısı"), Pamuk'unki sarı ("Yaklaşıyor: Karma aşı"). Karta tıklayınca hayvanın detay sayfasında geçmiş, yaklaşan ve geciken aşılar ayrı ayrı görünüyor. Aşı kaydını üye giremiyor, onu veteriner giriyor.
4. **Randevu alma:** Menüdeki **Randevu al** düğmesine basın. Form üç adımlı:
   1. *Klinik ve hizmet:* Önce kliniği, sonra hizmeti seçin (örneğin Pati Veteriner Kliniği, Muayene).
   2. *Evcil hayvan ve tarih:* Hayvanı ve günü seçin.
   3. *Hekim ve saat:* O gün o hizmeti verebilen hekimler ve saatleri çıkıyor, boş saatlerden birini seçin. Başka bir randevuyla çakışan saatler listeden kalkmıyor, kırmızı ve üstü çizili görünüyor ve seçilemiyor. Örneğin 30 dakikalık bir hizmette 10:30'da randevu varsa 10:15, 10:30 ve 10:45 dolu görünüyor, çünkü bu saatlerde başlayan randevu 10:30'daki ile çakışır.

   Son olarak **Randevu talebi oluştur** düğmesine basın. Randevu "Bekliyor" durumunda oluşuyor ve hekim onaylayınca kesinleşiyor. Uzmanlık kuralını görmek için hayvan olarak Mavi'yi (muhabbet kuşu) seçebilirsiniz. Pati kliniğinde listede sadece Egzotik hayvan uzmanlığı olan Ayşe Kaya kalıyor.
5. **Randevuları takip etme ve iptal:** **Randevularım** sayfasında randevuların durumu görünüyor (Bekliyor, Onaylandı, Reddedildi, Tamamlandı, İptal). Randevuya 24 saatten fazla varsa yanında **İptal** düğmesi var. Reddedilen randevuda hekimin yazdığı neden, tamamlanan randevuda da muayene notu görünüyor.

### Veteriner olarak

Örnek hesap: `ayse.kaya@vetklinik.com` / `vet123`. Giriş yapınca **Bugün** sayfası açılıyor, orada o günün randevuları var.

1. **Çalışma saatlerini girme:** **Müsaitlik** sayfasında Gün, Başlangıç ve Bitiş seçip **Ekle** deyin. Bu saatler kliniğin açık olduğu saatlerin içinde olmalı, değilse form hata veriyor.
2. **İzin günü ekleme:** **İzinler** sayfasında tarihi ve isteğe bağlı bir açıklamayı yazıp **Ekle** deyin. O gün için hekime randevu alınamıyor.
3. **Randevuyu onaylama veya reddetme:** **Randevular** sayfasında bekleyen randevuların yanında **Onayla** ve **Reddet** düğmeleri var. Randevunun saati geçtiyse **Onayla** görünmüyor. Reddederken açılan pencereye isteğe bağlı bir red nedeni yazılabiliyor, üye bu nedeni görüyor.
4. **Randevuyu tamamlama:** Onaylanmış randevunun saati geldikten sonra **Tamamla** düğmesi çıkıyor. Açılan pencereye muayene notu yazılabiliyor. Not sonradan **Not ekle** veya **Notu düzenle** ile değiştirilebiliyor.
5. **Aşı kaydı ekleme:** **Hastalar** sayfasından hayvanı açıp **Aşı ekle** düğmesine basın. Aşı adı, Yapıldığı tarih ve isteğe bağlı Sonraki doz tarihi girilip kaydediliyor. Sonraki doz tarihi geçince üyenin ekranında o hayvan kırmızı görünmeye başlıyor. Bütün kayıtlar **Aşı kayıtları** sayfasında da listeleniyor.
6. **Profil:** **Profil** sayfasında hekim kendi unvanını güncelleyebiliyor. Ad, e-posta ve klinik bilgisini sadece yönetici değiştirebiliyor.

### Yönetici olarak

Örnek hesap: `g221210552@sakarya.edu.tr` / `sau`. Giriş yapınca yönetim paneli açılıyor, soldaki menüde bütün sayfalar var. Yeni bir klinik kurmak için sıra şöyle:

1. **Klinik ekleme:** **Klinikler** sayfasında **Yeni klinik** düğmesine basın. Klinik adı, adres ve telefonu girip kaydedin.
2. **Çalışma saatleri ve tatiller:** Kliniğin detay sayfasında *Çalışma saatleri* bölümündeki **Düzenle** ile her günün açılış ve kapanış saatini girin. Kapalı olan günlerde **Kapalı** kutusunu işaretleyin. Aynı sayfadaki *Tatil günleri* bölümüne tarih ve açıklama yazıp **Ekle** deyince o gün kliniğe randevu alınamıyor.
3. **Hizmet ekleme:** **Hizmetler** sayfasında **Yeni hizmet** düğmesine basın. Klinik, Hizmet adı, Açıklama, Süre (dakika) ve Ücret (₺) alanlarını doldurup kaydedin.
4. **Hekim ekleme:** **Hekimler** sayfasında **Yeni hekim** düğmesine basın. Ad, Soyad, E-posta, Başlangıç şifresi, Klinik, Unvan ve Uzmanlıklar alanlarını doldurup **Kaydet ve devam et** deyin. Hekimin kullanıcı hesabı da bu sırada oluşuyor. Açılan düzenleme sayfasındaki *Verdiği hizmetler* bölümünden hekimin hangi hizmetleri verdiğini işaretleyip **Kaydet** deyin. Sonra hekimin detay sayfası açılıyor, orada hekimin müsaitlik saatleri ve izinleri de girilebiliyor. Hekim kendi hesabıyla hemen giriş yapabiliyor. Ayrılan bir hekim **Pasife al** ile kapatılıyor, **Aktif et** ile geri açılıyor. Pasif hekim giriş yapamıyor ve ona randevu alınamıyor.
5. **Türler ve uzmanlıklar:** **Uzmanlıklar** ve **Türler** sayfalarından yeni kayıt eklenebiliyor. Bir türe *Gerekli uzmanlık* seçilirse o türdeki hayvanlara sadece o uzmanlığa sahip hekimler randevu verebiliyor.
6. **Randevular ve hayvanlar:** **Randevular** sayfasında bütün kliniklerin randevuları var. Yönetici de randevuyu onaylayıp reddedebiliyor, 24 saat kuralına takılmadan iptal edebiliyor. Randevunun detay sayfasındaki **Sil** ise kaydı kalıcı olarak siliyor. **Evcil hayvanlar** ve **Aşı kayıtları** sayfalarında da bütün kayıtlar düzenlenebiliyor.
7. **Üyeler:** **Üyeler** sayfasında bütün üyeler, e-postaları ve hayvanları listeleniyor. **Detay** ile üyenin sayfası açılıyor, hayvanları oradan da düzenlenebiliyor. **Düzenle** ile üyenin adı, soyadı ve e-postası değiştirilebiliyor. E-posta değişirse üye artık yeni adresle giriş yapıyor. Son düğme üyenin durumuna göre değişiyor:
   - Hiç randevusu yoksa **Sil** çıkıyor. Hesap, hayvanları ve aşı kayıtlarıyla birlikte kalıcı olarak siliniyor.
   - Randevusu varsa **Pasife al** çıkıyor. Üye artık giriş yapamıyor ama muayene geçmişi ve ödeme kayıtları kalıyor. Gelecekteki randevuları kendiliğinden iptal olmuyor, onay sayfası kaç tane olduğunu yazıyor.
   - Pasif üyede **Aktif et** çıkıyor ve hesap tekrar açılıyor.
8. **Rapor:** **Hizmet raporu** sayfasında tamamlanan ve ücreti alınan işlemler en yeniden eskiye doğru listeleniyor. Her satırda tarih, hizmet, hayvan ve sahibi, klinik ve hekim, tutar var. En altta toplam yazıyor. Başlangıç ve bitiş tarihi veya klinik seçip **Filtrele** deyince liste ve toplam ona göre değişiyor.

### Yetki kontrolünü deneme

Her kullanıcı sadece kendi kayıtlarını görebiliyor. Bunu adres çubuğundaki id'yi değiştirerek denemek mümkün:

1. Elif'in hesabıyla giriş yapın ve **Hayvanlarım** sayfasından Pamuk'u açın. Adres `/Hayvanlarim/Detay/1` oluyor.
2. Adresteki `1`'i `4` yapın. 4 numaralı hayvan Murat'ın köpeği (onun adı da Pamuk). Sayfa açılmıyor, **404** dönüyor.
3. Aynısı API'de de var: `/api/hayvanlar/1/asilar` Elif'e açılıyor, `/api/hayvanlar/4/asilar` 404 veriyor.

Kaydın varlığını bile belli etmemek için 403 yerine 404 döndürüyorum. Rol kontrolü de var. Örneğin üye hesabıyla `/Admin` adresine girilmeye çalışılırsa erişim engelleniyor.

## API

Uygulama çalışırken API'nin dokümantasyonuna http://localhost:5124/scalar adresinden bakılabilir, istekler oradan denenebilir.

| İstek | Ne yapıyor | Kim kullanabilir |
|---|---|---|
| `GET /api/veterinerler` | Hekimleri listeler | Herkes |
| `GET /api/klinikler/{id}/hizmetler` | Kliniğin hizmetlerini listeler | Herkes |
| `GET /api/hizmetler/{id}/uygun-hekimler?tarih=...` | Seçilen gündeki boş saatleri (`saatler`) ve dolu saatleri (`doluSaatler`) verir | Herkes |
| `GET /api/hayvanlar/{id}/asilar` | Hayvanın aşı takvimini verir | Giriş yapanlar |
| `GET /api/randevular/{id}` | Randevu detayını verir | Giriş yapanlar |
| `POST /api/randevular` | Yeni randevu oluşturur | Üye |
| `GET /api/raporlar/hizmetler` | Her hizmet için randevu sayısını ve ciroyu verir | Yönetici |

Giriş isteyen isteklerde sitedeki oturum kullanılıyor, yani önce siteye giriş yapmak yeterli. Herkes sadece görmeye yetkisi olan kayıtları görüyor. Mesela bir üye başkasının hayvanını sorgularsa 404 alıyor. Giriş yapmadan çağrılırsa 401 dönüyor.

API veritabanı sınıflarını doğrudan döndürmüyor, bunun için ayrı DTO'lar yazdım. Hatalar da ProblemDetails biçiminde dönüyor.

### API'yi deneme

1. **Herkese açık istekler:** Bunları doğrudan tarayıcıda açmak yeterli, örneğin http://localhost:5124/api/veterinerler veya http://localhost:5124/api/hizmetler/1/uygun-hekimler?tarih=2026-12-22. İkincisi o gün çalışan hekimleri, boş saatlerini ve randevuyla dolmuş saatlerini veriyor.
2. **Giriş isteyen istekler:** Aynı tarayıcıda siteye Elif'in hesabıyla giriş yapın, sonra http://localhost:5124/api/hayvanlar/1/asilar adresini açın. Pamuk'un aşı takvimi JSON olarak geliyor.
3. **POST isteği:** Giriş yaptığınız tarayıcıda http://localhost:5124/scalar adresini açın. Soldan *RandevularApi* altındaki `POST /api/randevular` isteğini seçip **Test Request** düğmesine basın. Body kısmına aşağıdaki örnekteki JSON'u yazıp **Send** deyin. Scalar sitedeki oturumu kullandığı için ayrıca token girmeye gerek yok. Giriş yapmadan gönderilirse 401 dönüyor.

Örnekteki tarih geçmişte kalmışsa onu ileri bir iş günüyle değiştirin. Boş saatleri 1. adımdaki `uygun-hekimler` isteğiyle bulabilirsiniz.

### Örnek istek ve cevap

Elif'in hesabıyla Pamuk için muayene randevusu alma:

```http
POST /api/randevular
Content-Type: application/json

{
  "evcilHayvanId": 1,
  "hizmetId": 1,
  "veterinerId": 1,
  "baslangic": "2026-12-22T10:30"
}
```

Saat boşsa randevu oluşuyor ve `201 Created` dönüyor:

```json
{
  "id": 11,
  "evcilHayvanId": 1,
  "hayvanAdi": "Pamuk",
  "hizmetId": 1,
  "hizmetAdi": "Muayene",
  "veterinerId": 1,
  "veterinerAdSoyad": "Ayşe Kaya",
  "klinikId": 1,
  "klinikAdi": "Pati Veteriner Kliniği",
  "baslangic": "2026-12-22T10:30",
  "bitis": "2026-12-22T11:00",
  "sureDakika": 30,
  "ucret": 500.00,
  "durum": "Bekliyor",
  "redNedeni": null,
  "muayeneNotu": null
}
```

Aynı istek bir daha gönderilirse saat artık dolu olduğu için `409 Conflict` ve nedeni dönüyor:

```json
{ "neden": "Hekimin 10:30–11:00 arasında başka bir randevusu var." }
```

## MCP

Projede bir de MCP sunucusu var. Bununla üyeler VS Code Copilot gibi bir yapay zeka asistanı üzerinden hayvanlarını ve aşı takvimini sorgulayabiliyor, boş saatlere bakıp randevu alabiliyor veya iptal edebiliyor. Sunucuyu `ModelContextProtocol.AspNetCore` paketiyle yazdım, adresi `/mcp`.

| Araç | Ne yapıyor |
|---|---|
| `hayvanlarim` | Üyenin hayvanlarını listeler |
| `hizmetleri_listele(klinikAdi)` | Hizmetleri süre ve ücretleriyle listeler, klinik adı isteğe bağlı |
| `uygun_saatler(hizmetId, tarih)` | O gün boş olan hekimleri ve saatleri listeler |
| `asi_takvimi(hayvanAdi)` | Hayvanın geçmiş, yaklaşan ve geciken aşılarını verir |
| `randevu_olustur(hayvanAdi, hizmetId, veterinerId, tarihSaat)` | Randevu oluşturur, olmuyorsa nedenini söyler |
| `randevularim(durum)` | Üyenin randevularını listeler, durum filtresi isteğe bağlı |
| `randevu_iptal(randevuId)` | Randevuyu iptal eder |

Sunucuya bağlanmak için kişisel bir token gerekiyor, token olmadan 401 dönüyor. Token sadece Üye rolündeki hesaplarda çalışıyor. Veritabanında tokenın kendisini değil, SHA-256 özetini saklıyorum. Araçlar sadece token sahibinin hayvanlarını ve randevularını gösteriyor. Örneğin Elif "Pamuk" diye sorduğunda Murat'ın aynı adlı köpeği değil, kendi kedisi geliyor.

Araçlar da randevuyu `RandevuService` üzerinden alıyor. Yani sitede geçerli olan bütün kurallar MCP'de de geçerli.

### VS Code ile deneme

Ben VS Code'daki GitHub Copilot Chat ile denedim. Adımlar:

1. Uygulamayı çalıştırın (`dotnet run --project src/VetKlinik.Web`). MCP sunucusu uygulamanın içinde olduğu için uygulama açık kalmalı.
2. Tarayıcıda Elif'in hesabıyla giriş yapın. Sağ üstte adınıza tıklayıp **MCP Tokenları** sayfasını açın.
3. *Yeni token oluştur* bölümüne bir ad yazın (örneğin "VS Code") ve **Oluştur** deyin. Çıkan tokenı **Kopyala** düğmesiyle kopyalayın. Token `vk_` ile başlıyor ve sadece bu bir kere gösteriliyor. Kaybolursa yenisini oluşturmak gerekiyor. Aynı sayfadan eski tokenlar **İptal et** ile kapatılabiliyor.

   ![MCP Tokenları sayfası](docs/ekran-goruntuleri/mcp-token.png)

4. Projenin klasörünü VS Code'da açın. Bağlantı ayarları [.vscode/mcp.json](.vscode/mcp.json) dosyasında hazır: sunucunun adresi `http://localhost:5124/mcp` ve token `Authorization: Bearer` başlığıyla gönderiliyor. Bu dosyayı açınca `vetklinik` sunucusunun üstünde **Start** yazısı çıkıyor.
5. **Start**'a basın. VS Code tokenı soruyor, 3. adımda kopyaladığınız tokenı yapıştırın. Token dosyaya yazılmıyor, VS Code kendi içinde saklıyor. Bağlantı kurulunca sunucunun yanında 7 araç görünüyor.
6. Copilot Chat'i açın (Ctrl+Alt+I) ve modu **Agent** yapın.
7. Bir soru sorun, örneğin "Pamuk'un bir sonraki aşısı ne zaman?". Copilot aracı çalıştırmak için izin isterse **Allow** deyin.

Copilot `asi_takvimi` aracını çağırıp cevabı veritabanındaki gerçek kayıtlardan veriyor:

![VS Code Copilot Chat'te MCP ile aşı sorgusu](docs/ekran-goruntuleri/mcp-vscode.png)

Başka denenebilecek sorular:

- "Hayvanlarımı listeler misin?"
- "Pati kliniğinde hangi hizmetler var?"
- "22 Aralık'ta muayene için boş saatler neler?"
- "Pamuk için 22 Aralık saat 10:30'a muayene randevusu al."
- "Randevularımı göster" ve "Şu randevuyu iptal et"

Dolu bir saate randevu istendiğinde araç hata vermek yerine nedenini söylüyor, Copilot da bunu kullanıcıya aktarıyor.

## Testler

```bash
dotnet test
```

Testleri xUnit ile yazdım. Randevu kurallarını, yetkileri, üye yönetimini, aşı takvimini, API'yi ve MCP'yi kapsıyor. Testler bellekte çalışan SQLite kullandığı için PostgreSQL'in açık olması gerekmiyor.

## Klasörler

- `src/VetKlinik.Web`: uygulamanın kendisi
  - `Areas/Admin`: yönetici sayfaları
  - `Controllers` ve `Views`: üye, veteriner ve herkese açık sayfalar (API `Controllers/Api` içinde)
  - `Services`: iş kuralları
  - `Data`: DbContext, migration'lar ve örnek veriler
  - `Mcp`: MCP araçları
- `tests/VetKlinik.Tests`: testler
- `docs/ekran-goruntuleri`: bu dosyadaki ekran görüntüleri ve veritabanı şeması
