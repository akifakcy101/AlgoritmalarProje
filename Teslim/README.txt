BMT317 Algoritmalar Dönem Projesi.

- Akif Akçay (24181617014)
- Yavuz Selim Kibiroğlu (24181616021)

50.000 kitaplık bir katalogda arama, sıralama, yanlış yazılan kitap adına öneri ve çalışma salonu rezervasyonu yapan masaüstü uygulaması. Algoritmalar C ile yazıldı (`algo.dll`), arayüz Unity ile yapıldı.

## Uygulamayı çalıştırma

Windows 64 bit gerekir. Kurulum yoktur.

1. `Uygulama` klasörünü bilgisayara çıkarın. Zip'in içinden çalıştırmayın.
2. `KutuphaneUnity.exe` dosyasını açın.
3. Sağ üstte "50.000 kitap yüklendi" yazısı görünmelidir.
4. Kapatmak için sağ üstteki Çıkış düğmesine basın.

`.exe` dosyası yanındaki klasörler olmadan çalışmaz.


## Klasörler

| Klasör | İçeriği |
| --- | --- |
| `Uygulama` | Çalışan uygulama |
| `KaynakKod/algo` | C kodları, test programı ve veri üretici |
| `KaynakKod/KutuphaneUnity` | Unity projesi |
| `KaynakKod/deney_sonuclari` | Rapordaki sürelerin alındığı CSV dosyaları |

## Kaynak koddan derleme

**C tarafı** (CMake 3.20 ve MinGW 64 bit):

cd KaynakKod/algo
cmake -G "MinGW Makefiles" -DCMAKE_BUILD_TYPE=Release -B build
cmake --build build

CLion ile de `algo` klasörü açılıp Release profiliyle derlenebilir. Oluşan `algo.dll`, `KutuphaneUnity/Assets/Plugins/x86_64` klasörüne kopyalanır. Hazır derlenmiş hali orada zaten vardır.

**Test programı** (`algo` klasöründe çalıştırılır):

```
build\console_test.exe books.csv
```

Sonunda "TUM KONTROLLER GECTI" yazmalıdır.

**Unity tarafı:** Proje Unity 6.3 LTS (6000.3.29f1) ile açılır, `Assets/Scenes/SampleScene` sahnesinde Play'e basılır.
