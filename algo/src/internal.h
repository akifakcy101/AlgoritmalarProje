#ifndef INTERNAL_H
#define INTERNAL_H

#include <stddef.h>
#include "types.h"

/* Kuresel sayaclar (common.c) */
extern long long g_cmp;
extern long long g_moves;
extern long long g_curBytes;
extern long long g_peakBytes;
extern int g_depth;
extern int g_maxDepth;

/* Katalog durumu (catalog.c) */
extern Book *g_books;
extern int g_bookCount;
extern int *g_isbnOrder;
extern long long *g_isbnSortedKeys;

/* Zamanlayici (common.c) */
void   timer_start(void);
double timer_ms(void);

/* Genel xorshift32 (common.c) */
void         rng_seed(unsigned int seed);
unsigned int rng_next(void);

/* Sayan bellek ayirici (common.c) */
void *cmalloc(size_t size);
void  cfree(void *ptr);

/* Ozyineleme derinligi ve Stats yardimcilari (common.c) */
void depth_enter(void);
void depth_leave(void);
void stats_reset(void);
void stats_fill(Stats *st, double ms, long long result);

/* Adim kaydi (common.c) */
void step_set_logging(int on, int maxSteps);
void step_clear(void);
int  step_count(void);
int  step_copy(Step *out, int max);
void log_step(int type, int a, int b);
int  step_suspend(void);
void step_resume(int prev);
void step_cleanup(void);

/* Katalog (catalog.c) */
int  catalog_load(const char *path);
void catalog_unload(void);

/* Arama (search.c) */
int search_linear(const long long *keys, int n, long long key);
int search_binary(const long long *keys, int n, long long key);
int search_interp(const long long *keys, int n, long long key);
int search_jump(const long long *keys, int n, long long key);
int search_exp(const long long *keys, int n, long long key);
int search_run(int algo, const long long *keys, int n, long long key);
int upper_bound_le(const int *arr, int n, int target);

/* Siralama (sort.c) */
typedef struct {
    int id;
    int start;
    int end;
    int priority;
    int origIdx;
} SchedItem;

int  sort_merge_books(int key, int *order, int n);
int  sort_quick_books(int key, int *order, int n);
int  sort_merge_ints(int *arr, int n);
int  sort_quick_ints(int *arr, int n);
int  sort_merge_requests_by_end(SchedItem *items, int n);
int  sort_merge_requests_by_start(SchedItem *items, int n);
int  sort_books(int algo, int key, int *order, int n);
int  sort_ints(int algo, int *arr, int n);

/* Edit Distance ve Oneri (editdist.c) */
int edit_distance_table(const char *a, const char *b, int *outTable, int maxCells);
int edit_distance_two_row(const char *a, const char *b);
int edit_suggest_n(const char *query, int limitN, int k, int mode,
                   int *outIdx, int *outDist);
int lcs_table(const char *a, const char *b, int *outTable, int maxCells);

/* Rezervasyon (schedule.c) */
void      gen_requests_impl(Request *out, int n, unsigned int seed);
long long schedule_run(int algo, const Request *req, int n,
                       int *outAccepted, Stats *st);

/* Benchmark (benchmark.c) */
int benchmark_run(int task, int algo, int n, int inputType,
                  int repeats, Stats *out);

#endif
