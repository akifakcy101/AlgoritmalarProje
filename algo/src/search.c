/*
 * search.c - Linear, Binary, Interpolation Search ve upper_bound_le.
 *
 * Zaman / Bellek Karmasikligi:
 * - Linear Search:        En iyi O(1), Ortalama O(n),      En kotu O(n)      | Ek bellek: O(1)
 * - Binary Search:        En iyi O(1), Ortalama O(log n),  En kotu O(log n)  | Ek bellek: O(1)
 * - Interpolation Search: En iyi O(1), Ortalama O(log log n) (duzgun dagilimda),
 *                         En kotu O(n) (carpik dagilimda)                   | Ek bellek: O(1)
 * - Jump Search:          En iyi O(1), Ortalama O(sqrt n), En kotu O(sqrt n) | Ek bellek: O(1)
 * - Exponential Search:   En iyi O(1), Ortalama O(log i),  En kotu O(log n)  | Ek bellek: O(1)
 *                         (i = aranan elemanin konumu)
 */
#include <math.h>
#include "internal.h"

int search_linear(const long long *keys, int n, long long key) {
    int i;
    if (!keys || n <= 0) return -1;
    for (i = 0; i < n; i++) {
        log_step(STEP_PROBE, i, 0);
        g_cmp++;
        if (keys[i] == key) {
            return i;
        }
    }
    return -1;
}

int search_binary(const long long *keys, int n, long long key) {
    int lo = 0;
    int hi = n - 1;
    if (!keys || n <= 0) return -1;

    while (lo <= hi) {
        int mid = lo + (hi - lo) / 2;
        log_step(STEP_RANGE, lo, hi);
        log_step(STEP_PROBE, mid, 0);
        g_cmp++;
        if (keys[mid] == key) {
            return mid;
        }
        if (keys[mid] < key) {
            lo = mid + 1;
        } else {
            hi = mid - 1;
        }
    }
    return -1;
}

int search_interp(const long long *keys, int n, long long key) {
    int lo = 0;
    int hi = n - 1;
    if (!keys || n <= 0) return -1;

    while (lo <= hi && key >= keys[lo] && key <= keys[hi]) {
        int pos;
        log_step(STEP_RANGE, lo, hi);

        if (keys[hi] == keys[lo]) {
            log_step(STEP_PROBE, lo, 0);
            g_cmp++;
            if (keys[lo] == key) return lo;
            break;
        }

        {
            double frac = (double)(key - keys[lo]) / (double)(keys[hi] - keys[lo]);
            pos = lo + (int)(frac * (double)(hi - lo));
            if (pos < lo) pos = lo;
            if (pos > hi) pos = hi;
        }

        log_step(STEP_PROBE, pos, 0);
        g_cmp++;
        if (keys[pos] == key) {
            return pos;
        }
        if (keys[pos] < key) {
            lo = pos + 1;
        } else {
            hi = pos - 1;
        }
    }
    return -1;
}

/* Jump Search: sqrt(n) buyuklugunde bloklarla atlar, anahtari gecen blogun
 * icinde bastan sona bakar. */
int search_jump(const long long *keys, int n, long long key) {
    int step, prev = 0, end, i;
    if (!keys || n <= 0) return -1;

    step = (int)sqrt((double)n);
    if (step < 1) step = 1;

    /* 1. asama: blok sonlarina bakarak dogru blogu bul */
    for (;;) {
        end = prev + step - 1;
        if (end > n - 1) end = n - 1;
        log_step(STEP_RANGE, prev, n - 1);
        log_step(STEP_PROBE, end, 0);
        g_cmp++;
        if (keys[end] == key) return end;
        if (keys[end] > key) break;
        prev = end + 1;
        if (prev >= n) return -1;
    }

    /* 2. asama: blogun icinde dogrusal arama */
    for (i = prev; i < end; i++) {
        log_step(STEP_RANGE, i, end);
        log_step(STEP_PROBE, i, 0);
        g_cmp++;
        if (keys[i] == key) return i;
        if (keys[i] > key) return -1;
    }
    return -1;
}

/* Exponential Search: 1, 2, 4, 8... konumlarina bakarak anahtari iceren araligi
 * bulur, sonra o aralikta Binary Search yapar. */
int search_exp(const long long *keys, int n, long long key) {
    int bound = 1, lo, hi;
    if (!keys || n <= 0) return -1;

    log_step(STEP_RANGE, 0, n - 1);
    log_step(STEP_PROBE, 0, 0);
    g_cmp++;
    if (keys[0] == key) return 0;
    if (keys[0] > key) return -1;

    /* 1. asama: araligi ikiye katlayarak buyut */
    while (bound < n) {
        log_step(STEP_RANGE, bound / 2 + 1, n - 1);
        log_step(STEP_PROBE, bound, 0);
        g_cmp++;
        if (keys[bound] == key) return bound;
        if (keys[bound] > key) break;
        bound *= 2;
    }

    /* 2. asama: [bound/2 + 1, min(bound, n) - 1] araliginda Binary Search */
    lo = bound / 2 + 1;
    hi = (bound < n ? bound : n) - 1;
    while (lo <= hi) {
        int mid = lo + (hi - lo) / 2;
        log_step(STEP_RANGE, lo, hi);
        log_step(STEP_PROBE, mid, 0);
        g_cmp++;
        if (keys[mid] == key) return mid;
        if (keys[mid] < key) lo = mid + 1;
        else hi = mid - 1;
    }
    return -1;
}

/* Algoritma numarasina gore ilgili aramayi cagirir. */
int search_run(int algo, const long long *keys, int n, long long key) {
    switch (algo) {
        case SEARCH_LINEAR: return search_linear(keys, n, key);
        case SEARCH_BINARY: return search_binary(keys, n, key);
        case SEARCH_INTERP: return search_interp(keys, n, key);
        case SEARCH_JUMP:   return search_jump(keys, n, key);
        case SEARCH_EXP:    return search_exp(keys, n, key);
        default:            return -1;
    }
}

/* arr[0..n-1] sirali dizisinde arr[idx] <= target olan en buyuk indeksi dondurur, yoksa -1 */
int upper_bound_le(const int *arr, int n, int target) {
    int lo = 0;
    int hi = n - 1;
    int ans = -1;
    if (!arr || n <= 0) return -1;

    while (lo <= hi) {
        int mid = lo + (hi - lo) / 2;
        g_cmp++;
        if (arr[mid] <= target) {
            ans = mid;
            lo = mid + 1;
        } else {
            hi = mid - 1;
        }
    }
    return ans;
}
