/*
 * catalog.c - CSV dosyasindan kitap katalogunu okur ve ISBN sirali indeksi hazirlar.
 * Zaman/bellek karmasikligi: Yukleme O(N log N) zaman (Merge Sort ile ISBN siralamasi),
 * O(N) bellek (kitap dizisi + ISBN indeks dizileri).
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "internal.h"

#ifdef _WIN32
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#endif

Book *g_books = NULL;
int g_bookCount = 0;
int *g_isbnOrder = NULL;
long long *g_isbnSortedKeys = NULL;

static void trim_newline(char *s) {
    size_t len = strlen(s);
    while (len > 0 && (s[len - 1] == '\n' || s[len - 1] == '\r')) {
        s[--len] = '\0';
    }
}

static void copy_trunc(char *dst, size_t cap, const char *src) {
    size_t i = 0;
    if (!dst || cap == 0) return;
    if (!src) {
        dst[0] = '\0';
        return;
    }
    while (i + 1 < cap && src[i] != '\0') {
        dst[i] = src[i];
        i++;
    }
    dst[i] = '\0';
}

static int parse_csv_line(char *line, Book *out) {
    char *fields[5];
    char *p = line;
    int f = 0;
    char *endptr = NULL;

    trim_newline(line);
    if (line[0] == '\0') return 0;

    fields[f++] = p;
    while (*p != '\0' && f < 5) {
        if (*p == ',') {
            *p = '\0';
            fields[f++] = p + 1;
        }
        p++;
    }
    if (f < 5) return 0;

    memset(out, 0, sizeof(*out));
    out->isbn = strtoll(fields[0], &endptr, 10);
    if (endptr == fields[0]) return 0;

    copy_trunc(out->title, sizeof(out->title), fields[1]);
    copy_trunc(out->author, sizeof(out->author), fields[2]);
    out->year = (int)strtol(fields[3], NULL, 10);
    out->shelf = (int)strtol(fields[4], NULL, 10);
    return 1;
}

/* Dosyayi acar. Unity yolu UTF-8 gonderebildigi icin ("Akif Akcay" gibi Turkce
 * karakterli klasorlerde) ilk deneme basarisiz olursa yolu genis karaktere cevirip
 * _wfopen ile tekrar dener. */
static FILE *open_path(const char *path) {
    FILE *fp = fopen(path, "r");
#ifdef _WIN32
    if (!fp) {
        wchar_t wpath[1024];
        if (MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, path, -1, wpath, 1024) > 0) {
            fp = _wfopen(wpath, L"r");
        }
    }
#endif
    return fp;
}

int catalog_load(const char *path) {
    FILE *fp;
    char line[512];
    Book *arr = NULL;
    int cap = 0;
    int count = 0;
    int firstLine = 1;
    int prevLog;
    int i;

    if (!path || path[0] == '\0') return -1;

    catalog_unload();

    fp = open_path(path);
    if (!fp) return -1;

    while (fgets(line, sizeof(line), fp) != NULL) {
        Book b;
        if (firstLine) {
            firstLine = 0;
            continue;
        }
        if (!parse_csv_line(line, &b)) continue;

        if (count == cap) {
            int newCap = (cap == 0) ? 1024 : cap * 2;
            Book *tmp = (Book *)realloc(arr, (size_t)newCap * sizeof(Book));
            if (!tmp) {
                fclose(fp);
                free(arr);
                return -1;
            }
            arr = tmp;
            cap = newCap;
        }
        arr[count++] = b;
    }
    fclose(fp);

    if (count == 0) {
        free(arr);
        return -1;
    }

    g_books = arr;
    g_bookCount = count;

    g_isbnOrder = (int *)malloc((size_t)count * sizeof(int));
    g_isbnSortedKeys = (long long *)malloc((size_t)count * sizeof(long long));
    if (!g_isbnOrder || !g_isbnSortedKeys) {
        catalog_unload();
        return -1;
    }

    for (i = 0; i < count; i++) {
        g_isbnOrder[i] = i;
    }

    /* Katalog hazirlarken adim kaydini ve sayaclari etkileme */
    prevLog = step_suspend();
    if (sort_merge_books(KEY_ISBN, g_isbnOrder, count) != 0) {
        step_resume(prevLog);
        catalog_unload();
        return -1;
    }
    step_resume(prevLog);
    stats_reset();

    for (i = 0; i < count; i++) {
        g_isbnSortedKeys[i] = g_books[g_isbnOrder[i]].isbn;
    }

    return g_bookCount;
}

void catalog_unload(void) {
    free(g_books);
    free(g_isbnOrder);
    free(g_isbnSortedKeys);
    g_books = NULL;
    g_isbnOrder = NULL;
    g_isbnSortedKeys = NULL;
    g_bookCount = 0;
}
