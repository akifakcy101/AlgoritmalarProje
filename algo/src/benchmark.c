/*
 * benchmark.c - Diger modullerin medyan sure ve sayac deney donguleri.
 * Zaman/bellek karmasikligi: repeats tekrar calistirir, adim kaydi her zaman kapalidir.
 */
#include <stdlib.h>
#include <string.h>
#include "internal.h"

static void sort_doubles(double *arr, int n) {
    int i, j;
    for (i = 1; i < n; i++) {
        double key = arr[i];
        j = i - 1;
        while (j >= 0 && arr[j] > key) {
            arr[j + 1] = arr[j];
            j--;
        }
        arr[j + 1] = key;
    }
}

static double median_of(double *arr, int n) {
    sort_doubles(arr, n);
    if (n % 2 == 1) {
        return arr[n / 2];
    }
    return 0.5 * (arr[n / 2 - 1] + arr[n / 2]);
}

static int bench_search(int algo, int n, int inputType, int repeats, Stats *out) {
    long long *keys;
    long long *queries;
    double *times;
    int i, r;
    long long lastCmp = 0, lastMoves = 0, lastBytes = 0, lastRes = 0;
    int lastDepth = 0;
    const int Q = 1000;

    if (algo != SEARCH_LINEAR && algo != SEARCH_BINARY && algo != SEARCH_INTERP) return -1;
    if (inputType != INPUT_RANDOM && inputType != INPUT_SKEWED) return -1;

    keys = (long long *)malloc((size_t)n * sizeof(long long));
    queries = (long long *)malloc((size_t)Q * sizeof(long long));
    times = (double *)malloc((size_t)repeats * sizeof(double));
    if (!keys || !queries || !times) {
        free(keys); free(queries); free(times);
        return -1;
    }

    rng_seed(12345u + (unsigned int)n);
    {
        long long cur = 9780000000000LL;
        int k90 = (n * 9) / 10;
        for (i = 0; i < n; i++) {
            long long step;
            if (inputType == INPUT_SKEWED) {
                if (i < k90) {
                    step = 2LL * (1LL + (long long)(rng_next() % 10u));
                } else {
                    step = 2LL * (10000LL + (long long)(rng_next() % 100000u));
                }
            } else {
                step = 2LL * (1LL + (long long)(rng_next() % 1000u));
            }
            cur += step;
            keys[i] = cur;
        }
    }

    for (i = 0; i < Q; i++) {
        int idx = (int)(rng_next() % (unsigned int)n);
        if (i % 2 == 0) {
            queries[i] = keys[idx];          /* dizide var (cift) */
        } else {
            if (idx == n - 1 && n > 1) idx--;
            queries[i] = keys[idx] + 1LL;    /* dizide yok (tek) */
        }
    }

    /* 1 isinma calistirmasi */
    for (i = 0; i < Q; i++) {
        if (algo == SEARCH_LINEAR)      search_linear(keys, n, queries[i]);
        else if (algo == SEARCH_BINARY) search_binary(keys, n, queries[i]);
        else                            search_interp(keys, n, queries[i]);
    }

    for (r = 0; r < repeats; r++) {
        long long sumRes = 0;
        stats_reset();
        timer_start();
        for (i = 0; i < Q; i++) {
            int pos;
            if (algo == SEARCH_LINEAR)      pos = search_linear(keys, n, queries[i]);
            else if (algo == SEARCH_BINARY) pos = search_binary(keys, n, queries[i]);
            else                            pos = search_interp(keys, n, queries[i]);
            sumRes += (long long)pos;
        }
        times[r] = timer_ms();
        lastCmp = g_cmp;
        lastMoves = g_moves;
        lastBytes = g_peakBytes;
        lastDepth = g_maxDepth;
        lastRes = sumRes;
    }

    out->ms = median_of(times, repeats) / (double)Q;
    out->comparisons = (lastCmp + Q / 2) / Q;
    out->moves = (lastMoves + Q / 2) / Q;
    out->extraBytes = lastBytes;
    out->result = lastRes;
    out->maxDepth = lastDepth;
    out->pad = 0;

    free(keys);
    free(queries);
    free(times);
    return 0;
}

static int bench_sort(int algo, int n, int inputType, int repeats, Stats *out) {
    int *orig;
    int *work;
    double *times;
    int i, r;
    long long lastCmp = 0, lastMoves = 0, lastBytes = 0;
    int lastDepth = 0;

    if (algo != SORT_MERGE && algo != SORT_QUICK) return -1;
    if (inputType != INPUT_RANDOM && inputType != INPUT_SORTED &&
        inputType != INPUT_REVERSED && inputType != INPUT_DUPLICATES) {
        return -1;
    }

    orig = (int *)malloc((size_t)n * sizeof(int));
    work = (int *)malloc((size_t)n * sizeof(int));
    times = (double *)malloc((size_t)repeats * sizeof(double));
    if (!orig || !work || !times) {
        free(orig); free(work); free(times);
        return -1;
    }

    rng_seed(12345u + (unsigned int)n);
    for (i = 0; i < n; i++) {
        if (inputType == INPUT_SORTED) {
            orig[i] = i;
        } else if (inputType == INPUT_REVERSED) {
            orig[i] = n - 1 - i;
        } else if (inputType == INPUT_DUPLICATES) {
            orig[i] = (int)(rng_next() % 77u);
        } else {
            orig[i] = (int)(rng_next() & 0x7FFFFFFFu);
        }
    }

    /* 1 isinma */
    memcpy(work, orig, (size_t)n * sizeof(int));
    stats_reset();
    if (algo == SORT_MERGE) sort_merge_ints(work, n);
    else                    sort_quick_ints(work, n);

    for (r = 0; r < repeats; r++) {
        memcpy(work, orig, (size_t)n * sizeof(int));
        stats_reset();
        timer_start();
        if (algo == SORT_MERGE) sort_merge_ints(work, n);
        else                    sort_quick_ints(work, n);
        times[r] = timer_ms();
        lastCmp = g_cmp;
        lastMoves = g_moves;
        lastBytes = g_peakBytes;
        lastDepth = g_maxDepth;
    }

    out->ms = median_of(times, repeats);
    out->comparisons = lastCmp;
    out->moves = lastMoves;
    out->extraBytes = lastBytes;
    out->result = 0;
    out->maxDepth = lastDepth;
    out->pad = 0;

    free(orig);
    free(work);
    free(times);
    return 0;
}

static int bench_suggest(int algo, int n, int repeats, Stats *out) {
    static const char *QUERIES[20] = {
        "kyp sehrin hritasi",
        "gizi ormn sirlri",
        "uzk denz yolclugu",
        "esk zman masli",
        "altn kalenin kpsi",
        "krnlik gcenin ynkisi",
        "sssiz dagin izleri",
        "snsuz blimin kitbi",
        "mvi adnn ruyasi",
        "kizl nehrn aynasi",
        "bylge kutphne ntlari",
        "unutlmus srlar defteri",
        "skli bahcnin snati",
        "glgeli yldizlar srkisi",
        "rgarli vadi efsnesi",
        "sgin yagmurlu kiyisi",
        "ylniz tprik kadri",
        "prlak sbh gunlugu",
        "dren firtna anlri",
        "blnmyen trhin izi"
    };
    const int Q = 20;
    double *times;
    int outIdx[5], outDist[5];
    int q, r;
    long long lastCmp = 0, lastMoves = 0, lastBytes = 0, lastRes = 0;

    if (!g_books || g_bookCount <= 0 || n > g_bookCount) return -1;
    if (algo < 0 || algo > 2) return -1;

    times = (double *)malloc((size_t)repeats * sizeof(double));
    if (!times) return -1;

    /* 1 isinma */
    for (q = 0; q < Q; q++) {
        edit_suggest_n(QUERIES[q], n, 5, algo, outIdx, outDist);
    }

    for (r = 0; r < repeats; r++) {
        long long sumRes = 0;
        stats_reset();
        timer_start();
        for (q = 0; q < Q; q++) {
            int cnt = edit_suggest_n(QUERIES[q], n, 5, algo, outIdx, outDist);
            if (cnt > 0) sumRes += outDist[0];
        }
        times[r] = timer_ms();
        lastCmp = g_cmp;
        lastMoves = g_moves;
        lastBytes = g_peakBytes;
        lastRes = sumRes;
    }

    out->ms = median_of(times, repeats) / (double)Q;
    out->comparisons = lastCmp;
    out->moves = lastMoves;
    out->extraBytes = lastBytes;
    out->result = lastRes;
    out->maxDepth = 0;
    out->pad = 0;

    free(times);
    return 0;
}

static int bench_schedule(int algo, int n, int repeats, Stats *out) {
    Request *reqs;
    int *accepted;
    double *times;
    int r;
    long long lastCmp = 0, lastMoves = 0, lastBytes = 0, lastRes = 0;
    int lastDepth = 0;

    if (algo != SCHED_GREEDY && algo != SCHED_DP && algo != SCHED_BRUTE) return -1;
    if (algo == SCHED_BRUTE && n > 20) return -1;

    reqs = (Request *)malloc((size_t)n * sizeof(Request));
    accepted = (int *)malloc((size_t)n * sizeof(int));
    times = (double *)malloc((size_t)repeats * sizeof(double));
    if (!reqs || !accepted || !times) {
        free(reqs); free(accepted); free(times);
        return -1;
    }

    gen_requests_impl(reqs, n, (unsigned int)n);

    /* 1 isinma */
    stats_reset();
    schedule_run(algo, reqs, n, accepted, NULL);

    for (r = 0; r < repeats; r++) {
        long long res;
        stats_reset();
        timer_start();
        res = schedule_run(algo, reqs, n, accepted, NULL);
        times[r] = timer_ms();
        lastCmp = g_cmp;
        lastMoves = g_moves;
        lastBytes = g_peakBytes;
        lastDepth = g_maxDepth;
        lastRes = res;
    }

    out->ms = median_of(times, repeats);
    out->comparisons = lastCmp;
    out->moves = lastMoves;
    out->extraBytes = lastBytes;
    out->result = lastRes;
    out->maxDepth = lastDepth;
    out->pad = 0;

    free(reqs);
    free(accepted);
    free(times);
    return 0;
}

int benchmark_run(int task, int algo, int n, int inputType,
                  int repeats, Stats *out) {
    int prevLog;
    int rc = -1;

    if (!out || n <= 0 || repeats <= 0) return -1;
    memset(out, 0, sizeof(*out));

    prevLog = step_suspend();

    switch (task) {
        case TASK_SEARCH:
            rc = bench_search(algo, n, inputType, repeats, out);
            break;
        case TASK_SORT:
            rc = bench_sort(algo, n, inputType, repeats, out);
            break;
        case TASK_SUGGEST:
            rc = bench_suggest(algo, n, repeats, out);
            break;
        case TASK_SCHEDULE:
            rc = bench_schedule(algo, n, repeats, out);
            break;
        default:
            rc = -1;
            break;
    }

    step_resume(prevLog);
    return rc;
}
