/*
 * sort.c - Merge Sort ve Quick Sort (Lomuto + median-of-three, kucuk parcaya ozyineleme).
 *
 * Zaman / Bellek Karmasikligi:
 * - Merge Sort: En iyi O(n log n), Ortalama O(n log n), En kotu O(n log n)
 *               Ek bellek: O(n) (yardimci dizi) + O(log n) yigin
 * - Quick Sort: En iyi O(n log n), Ortalama O(n log n), En kotu O(n^2)
 *               Ek bellek: O(1) dizi + O(log n) yigin (kucuk parcaya ozyineleme garantili)
 * - Bubble Sort:    En iyi O(n) (sirali girdi), Ortalama O(n^2), En kotu O(n^2) | Ek bellek: O(1)
 * - Selection Sort: En iyi O(n^2), Ortalama O(n^2), En kotu O(n^2)            | Ek bellek: O(1)
 *                   (en fazla n-1 swap)
 * - Insertion Sort: En iyi O(n) (sirali girdi), Ortalama O(n^2), En kotu O(n^2) | Ek bellek: O(1)
 * - Shell Sort:     Knuth araliklari (1, 4, 13, 40...): en kotu O(n^1.5),
 *                   pratikte yaklasik O(n^1.25)                                 | Ek bellek: O(1)
 * - Heap Sort:      En iyi O(n log n), Ortalama O(n log n), En kotu O(n log n)  | Ek bellek: O(1)
 */
#include <stdlib.h>
#include <string.h>
#include "internal.h"

static int cmp_book_idx(int idxA, int idxB, int key) {
    log_step(STEP_COMPARE, idxA, idxB);
    g_cmp++;
    switch (key) {
        case KEY_TITLE:
            return strcmp(g_books[idxA].title, g_books[idxB].title);
        case KEY_AUTHOR:
            return strcmp(g_books[idxA].author, g_books[idxB].author);
        case KEY_YEAR:
            return (g_books[idxA].year > g_books[idxB].year) -
                   (g_books[idxA].year < g_books[idxB].year);
        case KEY_ISBN:
            return (g_books[idxA].isbn > g_books[idxB].isbn) -
                   (g_books[idxA].isbn < g_books[idxB].isbn);
        default:
            return 0;
    }
}

static void merge_books_range(int *a, int *tmp, int lo, int mid, int hi, int key) {
    int i = lo;
    int j = mid + 1;
    int k = lo;

    for (int p = lo; p <= hi; p++) {
        tmp[p] = a[p];
    }

    while (i <= mid && j <= hi) {
        if (cmp_book_idx(tmp[i], tmp[j], key) <= 0) {
            a[k] = tmp[i++];
        } else {
            a[k] = tmp[j++];
        }
        g_moves++;
        log_step(STEP_WRITE, k, a[k]);
        k++;
    }
    while (i <= mid) {
        a[k] = tmp[i++];
        g_moves++;
        log_step(STEP_WRITE, k, a[k]);
        k++;
    }
    while (j <= hi) {
        a[k] = tmp[j++];
        g_moves++;
        log_step(STEP_WRITE, k, a[k]);
        k++;
    }
}

static void merge_sort_books_rec(int *a, int *tmp, int lo, int hi, int key) {
    int mid;
    if (lo >= hi) return;
    depth_enter();
    mid = lo + (hi - lo) / 2;
    merge_sort_books_rec(a, tmp, lo, mid, key);
    merge_sort_books_rec(a, tmp, mid + 1, hi, key);
    merge_books_range(a, tmp, lo, mid, hi, key);
    depth_leave();
}

int sort_merge_books(int key, int *order, int n) {
    int *tmp;
    if (!order || n <= 0) return -1;
    if (n == 1) return 0;

    tmp = (int *)cmalloc((size_t)n * sizeof(int));
    if (!tmp) return -1;

    merge_sort_books_rec(order, tmp, 0, n - 1, key);
    cfree(tmp);
    return 0;
}

static void swap_pos(int *a, int i, int j) {
    if (i == j) return;
    {
        int tmp = a[i];
        a[i] = a[j];
        a[j] = tmp;
    }
    g_moves++;
    log_step(STEP_SWAP, i, j);
}

static int partition_books(int *a, int lo, int hi, int key) {
    int mid = lo + (hi - lo) / 2;
    int pivotBook;
    int i, j;

    /* median-of-three: lo, mid, hi sirala ve medyani hi'ye tasi */
    if (cmp_book_idx(a[mid], a[lo], key) < 0) swap_pos(a, lo, mid);
    if (cmp_book_idx(a[hi], a[lo], key) < 0)  swap_pos(a, lo, hi);
    if (cmp_book_idx(a[hi], a[mid], key) < 0) swap_pos(a, mid, hi);
    swap_pos(a, mid, hi);

    pivotBook = a[hi];
    i = lo - 1;
    for (j = lo; j < hi; j++) {
        if (cmp_book_idx(a[j], pivotBook, key) <= 0) {
            i++;
            swap_pos(a, i, j);
        }
    }
    swap_pos(a, i + 1, hi);
    return i + 1;
}

static void quick_sort_books_rec(int *a, int lo, int hi, int key) {
    depth_enter();
    while (lo < hi) {
        int p = partition_books(a, lo, hi, key);
        if (p - lo < hi - p) {
            quick_sort_books_rec(a, lo, p - 1, key);
            lo = p + 1;
        } else {
            quick_sort_books_rec(a, p + 1, hi, key);
            hi = p - 1;
        }
    }
    depth_leave();
}

int sort_quick_books(int key, int *order, int n) {
    if (!order || n <= 0) return -1;
    if (n == 1) return 0;
    quick_sort_books_rec(order, 0, n - 1, key);
    return 0;
}

/* --- Benchmark icin duz int dizisi siralamalari --- */

static void merge_ints_range(int *a, int *tmp, int lo, int mid, int hi) {
    int i = lo;
    int j = mid + 1;
    int k = lo;

    for (int p = lo; p <= hi; p++) {
        tmp[p] = a[p];
    }

    while (i <= mid && j <= hi) {
        g_cmp++;
        if (tmp[i] <= tmp[j]) {
            a[k++] = tmp[i++];
        } else {
            a[k++] = tmp[j++];
        }
        g_moves++;
    }
    while (i <= mid) {
        a[k++] = tmp[i++];
        g_moves++;
    }
    while (j <= hi) {
        a[k++] = tmp[j++];
        g_moves++;
    }
}

static void merge_sort_ints_rec(int *a, int *tmp, int lo, int hi) {
    int mid;
    if (lo >= hi) return;
    depth_enter();
    mid = lo + (hi - lo) / 2;
    merge_sort_ints_rec(a, tmp, lo, mid);
    merge_sort_ints_rec(a, tmp, mid + 1, hi);
    merge_ints_range(a, tmp, lo, mid, hi);
    depth_leave();
}

int sort_merge_ints(int *arr, int n) {
    int *tmp;
    if (!arr || n <= 0) return -1;
    if (n == 1) return 0;
    tmp = (int *)cmalloc((size_t)n * sizeof(int));
    if (!tmp) return -1;
    merge_sort_ints_rec(arr, tmp, 0, n - 1);
    cfree(tmp);
    return 0;
}

static void swap_int_only(int *a, int i, int j) {
    if (i == j) return;
    {
        int tmp = a[i];
        a[i] = a[j];
        a[j] = tmp;
    }
    g_moves++;
}

static int partition_ints(int *a, int lo, int hi) {
    int mid = lo + (hi - lo) / 2;
    int pivot, i, j;

    g_cmp++;
    if (a[mid] < a[lo]) swap_int_only(a, lo, mid);
    g_cmp++;
    if (a[hi] < a[lo])  swap_int_only(a, lo, hi);
    g_cmp++;
    if (a[hi] < a[mid]) swap_int_only(a, mid, hi);
    swap_int_only(a, mid, hi);

    pivot = a[hi];
    i = lo - 1;
    for (j = lo; j < hi; j++) {
        g_cmp++;
        if (a[j] <= pivot) {
            i++;
            swap_int_only(a, i, j);
        }
    }
    swap_int_only(a, i + 1, hi);
    return i + 1;
}

static void quick_sort_ints_rec(int *a, int lo, int hi) {
    depth_enter();
    while (lo < hi) {
        int p = partition_ints(a, lo, hi);
        if (p - lo < hi - p) {
            quick_sort_ints_rec(a, lo, p - 1);
            lo = p + 1;
        } else {
            quick_sort_ints_rec(a, p + 1, hi);
            hi = p - 1;
        }
    }
    depth_leave();
}

int sort_quick_ints(int *arr, int n) {
    if (!arr || n <= 0) return -1;
    if (n == 1) return 0;
    quick_sort_ints_rec(arr, 0, n - 1);
    return 0;
}

/* --- Rezervasyon icin bitis saatine gore kararli Merge Sort --- */

/* byStart = 0: bitise gore (esitlikte baslangic), byStart = 1: baslangica gore (esitlikte bitis) */
static int req_before(const SchedItem *x, const SchedItem *y, int byStart) {
    if (byStart) {
        if (x->start != y->start) return x->start < y->start;
        return x->end <= y->end;
    }
    if (x->end != y->end) return x->end < y->end;
    return x->start <= y->start;
}

static void merge_req_range(SchedItem *a, SchedItem *tmp, int lo, int mid, int hi, int byStart) {
    int i = lo;
    int j = mid + 1;
    int k = lo;

    for (int p = lo; p <= hi; p++) {
        tmp[p] = a[p];
    }

    while (i <= mid && j <= hi) {
        g_cmp++;
        if (req_before(&tmp[i], &tmp[j], byStart)) {
            a[k++] = tmp[i++];
        } else {
            a[k++] = tmp[j++];
        }
        g_moves++;
    }
    while (i <= mid) {
        a[k++] = tmp[i++];
        g_moves++;
    }
    while (j <= hi) {
        a[k++] = tmp[j++];
        g_moves++;
    }
}

static void merge_req_rec(SchedItem *a, SchedItem *tmp, int lo, int hi, int byStart) {
    int mid;
    if (lo >= hi) return;
    depth_enter();
    mid = lo + (hi - lo) / 2;
    merge_req_rec(a, tmp, lo, mid, byStart);
    merge_req_rec(a, tmp, mid + 1, hi, byStart);
    merge_req_range(a, tmp, lo, mid, hi, byStart);
    depth_leave();
}

int sort_merge_requests_by_end(SchedItem *items, int n) {
    SchedItem *tmp;
    if (!items || n <= 0) return -1;
    if (n == 1) return 0;
    tmp = (SchedItem *)cmalloc((size_t)n * sizeof(SchedItem));
    if (!tmp) return -1;
    merge_req_rec(items, tmp, 0, n - 1, 0);
    cfree(tmp);
    return 0;
}

int sort_merge_requests_by_start(SchedItem *items, int n) {
    SchedItem *tmp;
    if (!items || n <= 0) return -1;
    if (n == 1) return 0;
    tmp = (SchedItem *)cmalloc((size_t)n * sizeof(SchedItem));
    if (!tmp) return -1;
    merge_req_rec(items, tmp, 0, n - 1, 1);
    cfree(tmp);
    return 0;
}

/* --- Bubble, Selection, Insertion, Shell ve Heap Sort ---
 * Ayni kod hem kitap siralamasinda (dizi = kitap indeksleri, adim kaydi var)
 * hem de benchmark'ta (dizi = tam sayi anahtarlar) kullanilir. Aradaki fark
 * yalnizca karsilastirma, swap ve yazma islemlerindedir. */

typedef struct {
    int books;   /* 1: dizi kitap indeksi tutar, 0: dizi tam sayi anahtar tutar */
    int key;     /* kitap siralamasinda anahtar (KEY_*) */
} SortCtx;

/* x ve y dizideki iki deger: x < y ise negatif, esitse 0, buyukse pozitif */
static int ctx_cmp(const SortCtx *c, int x, int y) {
    if (c->books) return cmp_book_idx(x, y, c->key);
    g_cmp++;
    return (x > y) - (x < y);
}

static void ctx_swap(const SortCtx *c, int *a, int i, int j) {
    if (c->books) swap_pos(a, i, j);
    else swap_int_only(a, i, j);
}

static void ctx_write(const SortCtx *c, int *a, int pos, int val) {
    a[pos] = val;
    g_moves++;
    if (c->books) log_step(STEP_WRITE, pos, val);
}

/* Bubble Sort: komsulari karsilastirip buyugu saga tasir. Son swap'in yeri
 * bir sonraki turun sinirini belirler; hic swap olmazsa siralama biter. */
static void bubble_sort(const SortCtx *c, int *a, int n) {
    int end = n - 1;
    while (end > 0) {
        int last = 0;
        int j;
        for (j = 0; j < end; j++) {
            if (ctx_cmp(c, a[j], a[j + 1]) > 0) {
                ctx_swap(c, a, j, j + 1);
                last = j;
            }
        }
        end = last;
    }
}

/* Selection Sort: her turda kalanlarin en kucugunu bulup basa koyar. */
static void selection_sort(const SortCtx *c, int *a, int n) {
    int i, j;
    for (i = 0; i < n - 1; i++) {
        int min = i;
        for (j = i + 1; j < n; j++) {
            if (ctx_cmp(c, a[j], a[min]) < 0) min = j;
        }
        ctx_swap(c, a, i, min);
    }
}

/* Aralikli insertion sort: gap = 1 iken normal Insertion Sort'tur. Elemanlar
 * swap yerine kaydirilir, eklenen eleman en sonda yerine yazilir. */
static void gapped_insertion(const SortCtx *c, int *a, int n, int gap) {
    int i;
    for (i = gap; i < n; i++) {
        int v = a[i];
        int j = i - gap;
        while (j >= 0 && ctx_cmp(c, a[j], v) > 0) {
            ctx_write(c, a, j + gap, a[j]);
            j -= gap;
        }
        if (j + gap != i) ctx_write(c, a, j + gap, v);
    }
}

static void insertion_sort(const SortCtx *c, int *a, int n) {
    gapped_insertion(c, a, n, 1);
}

/* Shell Sort: Knuth araliklari (1, 4, 13, 40, ...) ile buyukten kucuge. */
static void shell_sort(const SortCtx *c, int *a, int n) {
    int gap = 1;
    while (gap < n / 3) gap = 3 * gap + 1;
    while (gap >= 1) {
        gapped_insertion(c, a, n, gap);
        gap /= 3;
    }
}

/* i'deki elemani max-heap'te asagi indirir (ozyinelemesiz). */
static void sift_down(const SortCtx *c, int *a, int i, int size) {
    for (;;) {
        int left = 2 * i + 1;
        int child;
        if (left >= size) break;
        child = left;
        if (left + 1 < size && ctx_cmp(c, a[left + 1], a[left]) > 0) child = left + 1;
        if (ctx_cmp(c, a[child], a[i]) > 0) {
            ctx_swap(c, a, i, child);
            i = child;
        } else {
            break;
        }
    }
}

/* Heap Sort: once max-heap kurar, sonra en buyugu sona tasiyip heap'i kucultur. */
static void heap_sort(const SortCtx *c, int *a, int n) {
    int i;
    for (i = n / 2 - 1; i >= 0; i--) sift_down(c, a, i, n);
    for (i = n - 1; i > 0; i--) {
        ctx_swap(c, a, 0, i);
        sift_down(c, a, 0, i);
    }
}

static int run_simple(int algo, const SortCtx *c, int *a, int n) {
    switch (algo) {
        case SORT_BUBBLE:    bubble_sort(c, a, n);    return 0;
        case SORT_SELECTION: selection_sort(c, a, n); return 0;
        case SORT_INSERTION: insertion_sort(c, a, n); return 0;
        case SORT_SHELL:     shell_sort(c, a, n);     return 0;
        case SORT_HEAP:      heap_sort(c, a, n);      return 0;
        default:             return -1;
    }
}

/* Kitap indekslerini secilen algoritma ve anahtarla siralar. */
int sort_books(int algo, int key, int *order, int n) {
    SortCtx c;
    if (!order || n <= 0) return -1;
    if (algo == SORT_MERGE) return sort_merge_books(key, order, n);
    if (algo == SORT_QUICK) return sort_quick_books(key, order, n);
    if (n == 1) return 0;
    c.books = 1;
    c.key = key;
    return run_simple(algo, &c, order, n);
}

/* Benchmark icin tam sayi dizisini secilen algoritmayla siralar. */
int sort_ints(int algo, int *arr, int n) {
    SortCtx c;
    if (!arr || n <= 0) return -1;
    if (algo == SORT_MERGE) return sort_merge_ints(arr, n);
    if (algo == SORT_QUICK) return sort_quick_ints(arr, n);
    if (n == 1) return 0;
    c.books = 0;
    c.key = 0;
    return run_simple(algo, &c, arr, n);
}
