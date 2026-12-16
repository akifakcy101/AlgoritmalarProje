/*
 * common.c - Zamanlayici, xorshift32 RNG, sayaclar, sayan malloc ve adim kaydi.
 * Zaman/bellek karmasikligi: Tum yardimci islemler O(1) zaman ve O(maxSteps) tampon bellek.
 */
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdlib.h>
#include <string.h>
#include "internal.h"

typedef struct {
    size_t size;
    size_t alignPad;
} AllocHeader;

long long g_cmp = 0;
long long g_moves = 0;
long long g_curBytes = 0;
long long g_peakBytes = 0;
int g_depth = 0;
int g_maxDepth = 0;

static LARGE_INTEGER g_freq;
static LARGE_INTEGER g_t0;
static int g_freqReady = 0;

static unsigned int g_rngState = 2026u;

static Step *g_steps = NULL;
static int g_stepCap = 0;
static int g_stepCount = 0;
static int g_logOn = 0;

void timer_start(void) {
    if (!g_freqReady) {
        QueryPerformanceFrequency(&g_freq);
        g_freqReady = 1;
    }
    QueryPerformanceCounter(&g_t0);
}

double timer_ms(void) {
    LARGE_INTEGER t1;
    QueryPerformanceCounter(&t1);
    if (g_freq.QuadPart <= 0) return 0.0;
    return (double)(t1.QuadPart - g_t0.QuadPart) * 1000.0 / (double)g_freq.QuadPart;
}

void rng_seed(unsigned int seed) {
    g_rngState = (seed == 0u) ? 1u : seed;
}

unsigned int rng_next(void) {
    unsigned int x = g_rngState;
    x ^= x << 13;
    x ^= x >> 17;
    x ^= x << 5;
    g_rngState = x;
    return x;
}

void *cmalloc(size_t size) {
    size_t allocBytes = sizeof(AllocHeader) + (size > 0 ? size : 1);
    AllocHeader *hdr = (AllocHeader *)malloc(allocBytes);
    if (!hdr) return NULL;
    hdr->size = size;
    hdr->alignPad = 0;
    g_curBytes += (long long)size;
    if (g_curBytes > g_peakBytes) {
        g_peakBytes = g_curBytes;
    }
    return (void *)(hdr + 1);
}

void cfree(void *ptr) {
    AllocHeader *hdr;
    if (!ptr) return;
    hdr = ((AllocHeader *)ptr) - 1;
    g_curBytes -= (long long)hdr->size;
    if (g_curBytes < 0) g_curBytes = 0;
    free(hdr);
}

void depth_enter(void) {
    g_depth++;
    if (g_depth > g_maxDepth) {
        g_maxDepth = g_depth;
    }
}

void depth_leave(void) {
    if (g_depth > 0) {
        g_depth--;
    }
}

void stats_reset(void) {
    g_cmp = 0;
    g_moves = 0;
    g_curBytes = 0;
    g_peakBytes = 0;
    g_depth = 0;
    g_maxDepth = 0;
}

void stats_fill(Stats *st, double ms, long long result) {
    if (!st) return;
    st->ms = ms;
    st->comparisons = g_cmp;
    st->moves = g_moves;
    st->extraBytes = g_peakBytes;
    st->result = result;
    st->maxDepth = g_maxDepth;
    st->pad = 0;
}

void step_set_logging(int on, int maxSteps) {
    free(g_steps);
    g_steps = NULL;
    g_stepCap = 0;
    g_stepCount = 0;
    g_logOn = 0;

    if (on && maxSteps > 0) {
        g_steps = (Step *)malloc((size_t)maxSteps * sizeof(Step));
        if (g_steps) {
            g_stepCap = maxSteps;
            g_logOn = 1;
        }
    }
}

void step_clear(void) {
    g_stepCount = 0;
}

int step_count(void) {
    return g_stepCount;
}

int step_copy(Step *out, int max) {
    int count;
    if (!out || max <= 0 || !g_steps || g_stepCount <= 0) return 0;
    count = (g_stepCount < max) ? g_stepCount : max;
    memcpy(out, g_steps, (size_t)count * sizeof(Step));
    return count;
}

void log_step(int type, int a, int b) {
    if (!g_logOn || !g_steps || g_stepCount >= g_stepCap) return;
    g_steps[g_stepCount].type = type;
    g_steps[g_stepCount].a = a;
    g_steps[g_stepCount].b = b;
    g_stepCount++;
}

int step_suspend(void) {
    int prev = g_logOn;
    g_logOn = 0;
    return prev;
}

void step_resume(int prev) {
    g_logOn = (prev && g_steps && g_stepCap > 0) ? 1 : 0;
}

void step_cleanup(void) {
    free(g_steps);
    g_steps = NULL;
    g_stepCap = 0;
    g_stepCount = 0;
    g_logOn = 0;
}
