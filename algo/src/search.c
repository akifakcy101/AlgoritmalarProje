/*
 * search.c - Linear, Binary, Interpolation Search ve upper_bound_le.
 *
 * Zaman / Bellek Karmasikligi:
 * - Linear Search:        En iyi O(1), Ortalama O(n),      En kotu O(n)      | Ek bellek: O(1)
 * - Binary Search:        En iyi O(1), Ortalama O(log n),  En kotu O(log n)  | Ek bellek: O(1)
 * - Interpolation Search: En iyi O(1), Ortalama O(log log n) (duzgun dagilimda),
 *                         En kotu O(n) (carpik dagilimda)                   | Ek bellek: O(1)
 */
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
