/*
 * api.c - algo_api.h ile disari acilan tum DLL fonksiyonlari.
 * Tum girisler kontrol edilir ve hatali parametrede -1 (veya -1LL) dondurulur.
 */
#include <string.h>
#include "algo_api.h"
#include "internal.h"

static void zero_stats(Stats *st) {
    if (st) {
        memset(st, 0, sizeof(*st));
    }
}

API int algo_ping(void) {
    return 42;
}

API int algo_load_books(const char *path) {
    return catalog_load(path);
}

API int algo_book_count(void) {
    return g_bookCount;
}

API int algo_get_book(int index, Book *out) {
    if (!g_books || index < 0 || index >= g_bookCount || !out) {
        return -1;
    }
    *out = g_books[index];
    return 0;
}

API int algo_get_isbn_order(int *out, int n) {
    int i;
    if (!g_books || !g_isbnOrder || !out || n <= 0 || n > g_bookCount) {
        return -1;
    }
    for (i = 0; i < n; i++) {
        out[i] = g_isbnOrder[i];
    }
    return n;
}

API void algo_unload(void) {
    catalog_unload();
    step_cleanup();
}

API void algo_set_logging(int on, int maxSteps) {
    step_set_logging(on, maxSteps);
}

API int algo_step_count(void) {
    return step_count();
}

API int algo_get_steps(Step *out, int max) {
    if (!out || max <= 0) return -1;
    return step_copy(out, max);
}

API int algo_search(int algo, long long key, int n, Stats *st) {
    int pos = -1;
    double ms;

    zero_stats(st);
    if (!g_books || !g_isbnSortedKeys || n <= 0 || n > g_bookCount) {
        return -1;
    }
    if (algo < 0 || algo >= SEARCH_COUNT) {
        return -1;
    }

    step_clear();
    stats_reset();
    timer_start();

    pos = search_run(algo, g_isbnSortedKeys, n, key);

    ms = timer_ms();
    stats_fill(st, ms, (long long)pos);
    return pos;
}

API int algo_sort(int algo, int key, int *order, int n, Stats *st) {
    int i;
    int rc;
    double ms;

    zero_stats(st);
    if (!g_books || g_bookCount <= 0 || !order || n <= 0) {
        return -1;
    }
    if (algo < 0 || algo >= SORT_COUNT) {
        return -1;
    }
    if (key < KEY_TITLE || key > KEY_ISBN) {
        return -1;
    }
    for (i = 0; i < n; i++) {
        if (order[i] < 0 || order[i] >= g_bookCount) {
            return -1;
        }
    }

    step_clear();
    stats_reset();
    timer_start();

    rc = sort_books(algo, key, order, n);

    ms = timer_ms();
    if (rc != 0) return -1;

    stats_fill(st, ms, 0);
    return 0;
}

API int algo_suggest(const char *query, int k, int *outIdx, int *outDist, Stats *st) {
    int prevLog;
    int cnt;
    double ms;

    zero_stats(st);
    if (!g_books || g_bookCount <= 0 || !query || !outIdx || !outDist || k < 1 || k > 10) {
        return -1;
    }

    step_clear();
    stats_reset();
    prevLog = step_suspend();
    timer_start();

    cnt = edit_suggest_n(query, g_bookCount, k, 1, outIdx, outDist);

    ms = timer_ms();
    step_resume(prevLog);

    if (cnt < 0) return -1;
    stats_fill(st, ms, (long long)cnt);
    return cnt;
}

API int algo_edit_table(const char *a, const char *b, int *outTable, int maxCells) {
    if (!a || !b || !outTable || maxCells <= 0) {
        return -1;
    }
    step_clear();
    stats_reset();
    return edit_distance_table(a, b, outTable, maxCells);
}

API int algo_lcs_table(const char *a, const char *b, int *outTable, int maxCells) {
    if (!a || !b || !outTable || maxCells <= 0) {
        return -1;
    }
    step_clear();
    stats_reset();
    return lcs_table(a, b, outTable, maxCells);
}

/* LCS ile en yakin k baslik. outLcs[i] = sorgu ile i. basligin ortak alt dizi uzunlugu. */
API int algo_suggest_lcs(const char *query, int k, int *outIdx, int *outLcs, Stats *st) {
    int prevLog;
    int cnt, i, qlen;
    double ms;

    zero_stats(st);
    if (!g_books || g_bookCount <= 0 || !query || !outIdx || !outLcs || k < 1 || k > 10) {
        return -1;
    }

    step_clear();
    stats_reset();
    prevLog = step_suspend();
    timer_start();

    cnt = edit_suggest_n(query, g_bookCount, k, 3, outIdx, outLcs);

    ms = timer_ms();
    step_resume(prevLog);

    if (cnt < 0) return -1;
    qlen = (int)strlen(query);
    for (i = 0; i < cnt; i++) {
        int tlen = (int)strlen(g_books[outIdx[i]].title);
        outLcs[i] = (qlen + tlen - outLcs[i]) / 2;   /* mesafe -> LCS uzunlugu */
    }
    stats_fill(st, ms, (long long)cnt);
    return cnt;
}

API int algo_gen_requests(Request *out, int n, unsigned int seed) {
    if (!out || n <= 0) return -1;
    gen_requests_impl(out, n, seed);
    return 0;
}

API long long algo_schedule(int algo, const Request *req, int n,
                            int *outAccepted, Stats *st) {
    int prevLog = 1;
    long long total;
    double ms;

    zero_stats(st);
    if (!req || !outAccepted || n <= 0) return -1LL;
    if (algo < SCHED_GREEDY || algo > SCHED_PARTITION) return -1LL;
    if (algo == SCHED_BRUTE && n > 20) return -1LL;

    step_clear();
    stats_reset();
    if (algo == SCHED_BRUTE) {
        prevLog = step_suspend();
    }
    timer_start();

    total = schedule_run(algo, req, n, outAccepted, st);

    ms = timer_ms();
    if (algo == SCHED_BRUTE) {
        step_resume(prevLog);
    }

    if (total < 0) return -1LL;
    stats_fill(st, ms, total);
    return total;
}

API int algo_benchmark(int task, int algo, int n, int inputType,
                       int repeats, Stats *out) {
    zero_stats(out);
    return benchmark_run(task, algo, n, inputType, repeats, out);
}
