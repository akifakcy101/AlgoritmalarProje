/*
 * gen_data.c - Sabit seed (2026) ile 50.000 satirlik ASCII books.csv uretir.
 * Zaman/bellek karmasikligi: O(N) zaman, O(N) bellek (N = 50.000 kitap).
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#define BOOK_COUNT 50000

static unsigned int g_state = 2026u;

static unsigned int rng_next(void) {
    unsigned int x = g_state;
    x ^= x << 13;
    x ^= x >> 17;
    x ^= x << 5;
    g_state = x;
    return x;
}

static const char *ADJECTIVES[] = {
    "Kayip", "Gizli", "Karanlik", "Sessiz", "Sonsuz",
    "Eski", "Yeni", "Altin", "Gumus", "Demir",
    "Mavi", "Kizil", "Yesil", "Beyaz", "Siyah",
    "Uzak", "Yakin", "Derin", "Yuksek", "Buyuk",
    "Kucuk", "Hizli", "Yavas", "Parlak", "Golgeli",
    "Unutulmus", "Sakli", "Kutsal", "Vahsi", "Sakin",
    "Soguk", "Sicak", "Ruzgarli", "Yagmurlu", "Yildizli",
    "Bilinmeyen", "Gorunmez", "Yalniz", "Cesur", "Bilge"
};

static const char *NOUNS1[] = {
    "Sehrin", "Denizin", "Ormanin", "Dagin", "Colun",
    "Gecenin", "Sabahin", "Zamanin", "Ruyanin", "Golgenin",
    "Kalenin", "Kulelerin", "Koprunun", "Yolun", "Vadinin",
    "Adanin", "Limanin", "Bahcenin", "Sarayin", "Kutuphanenin",
    "Bilimin", "Sanatin", "Tarihin", "Matematigin", "Fizigin",
    "Yildizlarin", "Bulutlarin", "Nehrin", "Topragin", "Atesin",
    "Ruzgarin", "Firtinanin", "Isigin", "Sesin", "Hafizanin"
};

static const char *NOUNS2[] = {
    "Haritasi", "Sirlari", "Kitabi", "Hikayesi", "Gunlugu",
    "Anahtari", "Kapisi", "Yolculugu", "Masali", "Efsanesi",
    "Izleri", "Yankisi", "Aynasi", "Kulesi", "Bahcesi",
    "Mektuplari", "Notlari", "Sarkisi", "Oyunu", "Kaderi",
    "Defteri", "Atlaslari", "Kronigi", "Simgesi", "Dengesi",
    "Kurami", "Ilkeleri", "Yontemi", "Anlatisi", "Kiyisi",
    "Karanligi", "Aydinligi", "Umutlari", "Dusleri", "Anilari"
};

static const char *FIRST_NAMES[] = {
    "Ahmet", "Mehmet", "Mustafa", "Ali", "Hasan",
    "Huseyin", "Emre", "Burak", "Can", "Murat",
    "Kemal", "Omer", "Yusuf", "Kerem", "Deniz",
    "Ayse", "Fatma", "Zeynep", "Elif", "Merve",
    "Selin", "Ece", "Derya", "Esra", "Buse",
    "Ibrahim", "Tarık", "Sinan", "Orhan", "Kaan",
    "Cem", "Tolga", "Baris", "Serkan", "Volkan",
    "Nihan", "Irem", "Asli", "Defne", "Melis"
};

static const char *LAST_NAMES[] = {
    "Yilmaz", "Kaya", "Demir", "Celik", "Sahin",
    "Yildiz", "Yildirim", "Ozturk", "Aydin", "Ozdemir",
    "Arslan", "Dogan", "Kilic", "Aslan", "Cetin",
    "Kara", "Koc", "Kurt", "Ozkan", "Simsek",
    "Polat", "Ozcan", "Korkmaz", "Cakir", "Erdogan",
    "Yavuz", "Can", "Acar", "Sen", "Aksoy",
    "Gunes", "Bozkurt", "Bulut", "Keskin", "Ucar",
    "Tekin", "Turan", "Gul", "Tas", "Kaplan"
};

/* Turkce karakter olmadan ASCII isim listesi icin guvenli yardimci */
static void make_title(char *buf, size_t cap) {
    int adjCount = (int)(sizeof(ADJECTIVES) / sizeof(ADJECTIVES[0]));
    int n1Count = (int)(sizeof(NOUNS1) / sizeof(NOUNS1[0]));
    int n2Count = (int)(sizeof(NOUNS2) / sizeof(NOUNS2[0]));
    const char *w1 = ADJECTIVES[rng_next() % (unsigned int)adjCount];
    const char *w2 = NOUNS1[rng_next() % (unsigned int)n1Count];
    const char *w3 = NOUNS2[rng_next() % (unsigned int)n2Count];
    int threeWords = (int)(rng_next() % 10u) < 8; /* cogunlukla 3, bazen 2 kelime */

    if (threeWords) {
        snprintf(buf, cap, "%s %s %s", w1, w2, w3);
    } else {
        snprintf(buf, cap, "%s %s", w1, w3);
    }
}

static void make_author(char *buf, size_t cap) {
    int fCount = (int)(sizeof(FIRST_NAMES) / sizeof(FIRST_NAMES[0]));
    int lCount = (int)(sizeof(LAST_NAMES) / sizeof(LAST_NAMES[0]));
    const char *fn = FIRST_NAMES[rng_next() % (unsigned int)fCount];
    const char *ln = LAST_NAMES[rng_next() % (unsigned int)lCount];
    if (strcmp(fn, "Tar\xC4\xB1k") == 0) fn = "Tarik";
    snprintf(buf, cap, "%s %s", fn, ln);
}

int main(int argc, char **argv) {
    const char *outPath = (argc > 1) ? argv[1] : "books.csv";
    long long *isbns = (long long *)malloc((size_t)BOOK_COUNT * sizeof(long long));
    FILE *fp;
    long long cur = 9780000000000LL;
    int i;

    if (!isbns) {
        fprintf(stderr, "Bellek ayrilamadi\n");
        return 1;
    }

    /* 978 ile baslayan 13 haneli kesinlikle benzersiz ISBN'ler uret */
    for (i = 0; i < BOOK_COUNT; i++) {
        cur += 1LL + (long long)(rng_next() % 190000u);
        isbns[i] = cur;
    }

    /* Fisher-Yates ile karistir */
    for (i = BOOK_COUNT - 1; i > 0; i--) {
        int j = (int)(rng_next() % (unsigned int)(i + 1));
        long long tmp = isbns[i];
        isbns[i] = isbns[j];
        isbns[j] = tmp;
    }

    fp = fopen(outPath, "wb");
    if (!fp) {
        fprintf(stderr, "Dosya acilamadi: %s\n", outPath);
        free(isbns);
        return 1;
    }

    fprintf(fp, "isbn,title,author,year,shelf\n");
    for (i = 0; i < BOOK_COUNT; i++) {
        char title[64];
        char author[48];
        int year;
        int shelf;

        make_title(title, sizeof(title));
        make_author(author, sizeof(author));
        year = 1950 + (int)(rng_next() % 77u);
        shelf = 1 + (int)(rng_next() % 40u);

        fprintf(fp, "%lld,%s,%s,%d,%d\n",
                isbns[i], title, author, year, shelf);
    }

    fclose(fp);
    free(isbns);
    printf("Uretildi: %s (%d kayit)\n", outPath, BOOK_COUNT);
    return 0;
}
