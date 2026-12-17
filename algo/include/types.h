#ifndef TYPES_H
#define TYPES_H

typedef struct {            /* 128 bayt */
    long long isbn;
    char title[64];
    char author[48];
    int year;
    int shelf;
} Book;

typedef struct {            /* 16 bayt */
    int id;
    int start;              /* dakika, 540 = 09:00 */
    int end;                /* dakika, yari acik aralik [start, end) */
    int priority;           /* 5, 3 ya da 1 */
} Request;

typedef struct {            /* 48 bayt */
    double ms;              /* gecen sure (milisaniye) */
    long long comparisons;
    long long moves;        /* swap + diziye yazma */
    long long extraBytes;   /* algoritmanin ayirdigi en yuksek ek bellek */
    long long result;       /* bulunan konum, mesafe, toplam puan vb. */
    int maxDepth;           /* en derin ozyineleme */
    int pad;                /* C# hizalamasi icin, hep 0 */
} Stats;

typedef struct { int type, a, b; } Step;   /* 12 bayt */

enum { STEP_COMPARE, STEP_SWAP, STEP_WRITE, STEP_PROBE,
       STEP_RANGE, STEP_CELL, STEP_ACCEPT, STEP_REJECT, STEP_NEWROOM };

enum { SEARCH_LINEAR = 0, SEARCH_BINARY = 1, SEARCH_INTERP = 2,
       SEARCH_JUMP = 3, SEARCH_EXP = 4, SEARCH_COUNT = 5 };
enum { SORT_MERGE = 0, SORT_QUICK = 1, SORT_BUBBLE = 2, SORT_SELECTION = 3,
       SORT_INSERTION = 4, SORT_SHELL = 5, SORT_HEAP = 6, SORT_COUNT = 7 };
enum { KEY_TITLE = 0, KEY_AUTHOR = 1, KEY_YEAR = 2, KEY_ISBN = 3 };
enum { SCHED_GREEDY = 0, SCHED_DP = 1, SCHED_BRUTE = 2, SCHED_PARTITION = 3 };
enum { TASK_SEARCH = 0, TASK_SORT = 1, TASK_SUGGEST = 2, TASK_SCHEDULE = 3 };
enum { INPUT_RANDOM = 0, INPUT_SORTED = 1, INPUT_REVERSED = 2,
       INPUT_SKEWED = 3, INPUT_DUPLICATES = 4 };

#endif
