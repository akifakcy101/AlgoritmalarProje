#ifndef ALGO_API_H
#define ALGO_API_H
#include "types.h"

#define API __declspec(dllexport)

/* baglanti testi */
API int  algo_ping(void);                                   /* her zaman 42 */

/* katalog */
API int  algo_load_books(const char *path);                 /* kayit sayisi ya da -1 */
API int  algo_book_count(void);
API int  algo_get_book(int index, Book *out);               /* 0 ya da -1 */
API int  algo_get_isbn_order(int *out, int n);              /* ISBN'e gore sirali ilk n kitap indeksi; n ya da -1 */
API void algo_unload(void);                                 /* tum bellegi serbest birakir */

/* adim kaydi */
API void algo_set_logging(int on, int maxSteps);
API int  algo_step_count(void);                             /* son cagrida kaydedilen adim sayisi */
API int  algo_get_steps(Step *out, int max);                /* kopyalanan adim sayisi */

/* algoritmalar */
API int  algo_search(int algo, long long key, int n, Stats *st);
API int  algo_sort(int algo, int key, int *order, int n, Stats *st);
API int  algo_suggest(const char *query, int k, int *outIdx, int *outDist, Stats *st);
API int  algo_edit_table(const char *a, const char *b, int *outTable, int maxCells);
API int  algo_lcs_table(const char *a, const char *b, int *outTable, int maxCells);   /* LCS uzunlugu ya da -1 */
API int  algo_suggest_lcs(const char *query, int k, int *outIdx, int *outLcs, Stats *st);
API int  algo_gen_requests(Request *out, int n, unsigned int seed);
API long long algo_schedule(int algo, const Request *req, int n,
                            int *outAccepted, Stats *st);
/* SCHED_PARTITION icin outAccepted[i] = talebin salonu (0'dan baslar), donus = salon sayisi */

/* deney */
API int  algo_benchmark(int task, int algo, int n, int inputType,
                        int repeats, Stats *out);

#endif
