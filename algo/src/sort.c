/*
 * sort.c - Merge Sort ve Quick Sort (Lomuto + median-of-three, kucuk parcaya ozyineleme).
 *
 * Zaman / Bellek Karmasikligi:
 * - Merge Sort: En iyi O(n log n), Ortalama O(n log n), En kotu O(n log n)
 *               Ek bellek: O(n) (yardimci dizi) + O(log n) yigin
 * - Quick Sort: En iyi O(n log n), Ortalama O(n log n), En kotu O(n^2)
 *               Ek bellek: O(1) dizi + O(log n) yigin (kucuk parcaya ozyineleme garantili)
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

static void merge_req_range(SchedItem *a, SchedItem *tmp, int lo, int mid, int hi) {
    int i = lo;
    int j = mid + 1;
    int k = lo;

    for (int p = lo; p <= hi; p++) {
        tmp[p] = a[p];
    }

    while (i <= mid && j <= hi) {
        g_cmp++;
        if (tmp[i].end < tmp[j].end ||
            (tmp[i].end == tmp[j].end && tmp[i].start <= tmp[j].start)) {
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

static void merge_req_rec(SchedItem *a, SchedItem *tmp, int lo, int hi) {
    int mid;
    if (lo >= hi) return;
    depth_enter();
    mid = lo + (hi - lo) / 2;
    merge_req_rec(a, tmp, lo, mid);
    merge_req_rec(a, tmp, mid + 1, hi);
    merge_req_range(a, tmp, lo, mid, hi);
    depth_leave();
}

int sort_merge_requests_by_end(SchedItem *items, int n) {
    SchedItem *tmp;
    if (!items || n <= 0) return -1;
    if (n == 1) return 0;
    tmp = (SchedItem *)cmalloc((size_t)n * sizeof(SchedItem));
    if (!tmp) return -1;
    merge_req_rec(items, tmp, 0, n - 1);
    cfree(tmp);
    return 0;
}
