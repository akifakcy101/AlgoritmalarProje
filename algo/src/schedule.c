/*
 * schedule.c - Calisma salonu rezervasyonu:
 *   - Greedy (Activity Selection)
 *   - DP (Weighted Interval Scheduling)
 *   - Kaba Kuvvet (Brute Force, n <= 20)
 *
 * Zaman / Bellek Karmasikligi:
 * - Greedy: En iyi / Ortalama / En kotu O(n log n) zaman (siralama), O(n) bellek
 * - DP:     En iyi / Ortalama / En kotu O(n log n) zaman (siralama + ikili arama), O(n) bellek
 * - Brute:  En iyi / Ortalama / En kotu O(n * 2^n) zaman (n <= 20), O(n) bellek
 */
#include <stdlib.h>
#include <string.h>
#include "internal.h"

void gen_requests_impl(Request *out, int n, unsigned int seed) {
    unsigned int x = (seed == 0u) ? 1u : seed;
    const int pri[6] = {5, 3, 3, 1, 1, 1};
    int i;

    for (i = 0; i < n; i++) {
        int start, dur, p;

        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        start = 540 + 15 * (int)(x % 40u);

        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        dur = 30 + 15 * (int)(x % 11u);

        x ^= x << 13; x ^= x >> 17; x ^= x << 5;
        p = pri[x % 6u];

        out[i].id = i + 1;
        out[i].start = start;
        out[i].end = (start + dur > 1260) ? 1260 : start + dur;
        out[i].priority = p;
    }
}

static long long run_greedy(const SchedItem *items, int n, int *acceptedSorted) {
    int lastEnd = -1;
    long long total = 0;
    int i;

    for (i = 0; i < n; i++) {
        g_cmp++;
        if (items[i].start >= lastEnd) {
            acceptedSorted[i] = 1;
            lastEnd = items[i].end;
            total += (long long)items[i].priority;
            log_step(STEP_ACCEPT, items[i].id, 0);
        } else {
            acceptedSorted[i] = 0;
            log_step(STEP_REJECT, items[i].id, 0);
        }
    }
    return total;
}

static long long run_dp(const SchedItem *items, int n, int *acceptedSorted) {
    long long *M = (long long *)cmalloc((size_t)(n + 1) * sizeof(long long));
    int *p = (int *)cmalloc((size_t)(n + 1) * sizeof(int));
    int *ends = (int *)cmalloc((size_t)n * sizeof(int));
    int j, i;
    long long total;

    if (!M || !p || !ends) {
        cfree(M);
        cfree(p);
        cfree(ends);
        return -1LL;
    }

    for (i = 0; i < n; i++) {
        ends[i] = items[i].end;
    }

    M[0] = 0;
    p[0] = 0;
    for (j = 1; j <= n; j++) {
        int idx = upper_bound_le(ends, j - 1, items[j - 1].start);
        long long take, skip;
        p[j] = idx + 1;
        take = (long long)items[j - 1].priority + M[p[j]];
        skip = M[j - 1];
        g_cmp++;
        if (take >= skip) {
            M[j] = take;
        } else {
            M[j] = skip;
        }
        g_moves++;
    }

    memset(acceptedSorted, 0, (size_t)n * sizeof(int));
    j = n;
    while (j > 0) {
        long long take = (long long)items[j - 1].priority + M[p[j]];
        g_cmp++;
        if (take >= M[j - 1]) {
            acceptedSorted[j - 1] = 1;
            log_step(STEP_ACCEPT, items[j - 1].id, 0);
            j = p[j];
        } else {
            j--;
        }
    }

    for (i = 0; i < n; i++) {
        if (!acceptedSorted[i]) {
            log_step(STEP_REJECT, items[i].id, 0);
        }
    }

    total = M[n];
    cfree(M);
    cfree(p);
    cfree(ends);
    return total;
}

static long long run_brute(const SchedItem *items, int n, int *acceptedSorted) {
    unsigned int totalMasks = 1u << n;
    unsigned int mask;
    unsigned int bestMask = 0u;
    long long bestScore = -1LL;
    int i;

    for (mask = 0u; mask < totalMasks; mask++) {
        int lastEnd = -1;
        long long score = 0;
        int valid = 1;

        for (i = 0; i < n; i++) {
            if (mask & (1u << i)) {
                g_cmp++;
                if (items[i].start < lastEnd) {
                    valid = 0;
                    break;
                }
                lastEnd = items[i].end;
                score += (long long)items[i].priority;
            }
        }
        if (valid && score > bestScore) {
            bestScore = score;
            bestMask = mask;
        }
    }

    for (i = 0; i < n; i++) {
        acceptedSorted[i] = (bestMask & (1u << i)) ? 1 : 0;
    }
    return bestScore;
}

long long schedule_run(int algo, const Request *req, int n,
                       int *outAccepted, Stats *st) {
    SchedItem *items;
    int *acceptedSorted;
    long long total = -1LL;
    int i;
    (void)st;

    if (!req || n <= 0) return -1LL;
    if (algo != SCHED_GREEDY && algo != SCHED_DP && algo != SCHED_BRUTE) return -1LL;
    if (algo == SCHED_BRUTE && n > 20) return -1LL;

    items = (SchedItem *)cmalloc((size_t)n * sizeof(SchedItem));
    acceptedSorted = (int *)cmalloc((size_t)n * sizeof(int));
    if (!items || !acceptedSorted) {
        cfree(items);
        cfree(acceptedSorted);
        return -1LL;
    }

    for (i = 0; i < n; i++) {
        items[i].id = req[i].id;
        items[i].start = req[i].start;
        items[i].end = req[i].end;
        items[i].priority = req[i].priority;
        items[i].origIdx = i;
        acceptedSorted[i] = 0;
    }

    sort_merge_requests_by_end(items, n);

    if (algo == SCHED_GREEDY) {
        total = run_greedy(items, n, acceptedSorted);
    } else if (algo == SCHED_DP) {
        total = run_dp(items, n, acceptedSorted);
    } else {
        total = run_brute(items, n, acceptedSorted);
    }

    if (total >= 0 && outAccepted) {
        for (i = 0; i < n; i++) {
            outAccepted[items[i].origIdx] = acceptedSorted[i];
        }
    }

    cfree(items);
    cfree(acceptedSorted);
    return total;
}
