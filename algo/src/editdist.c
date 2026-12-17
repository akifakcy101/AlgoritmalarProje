/*
 * editdist.c - Levenshtein Edit Distance (tam tablo ve iki satirli surum) ile kitap adi onerisi.
 *
 * Zaman / Bellek Karmasikligi:
 * - Tam tablo: En iyi / Ortalama / En kotu O(m * n) zaman, O(m * n) bellek
 * - Iki satir: En iyi / Ortalama / En kotu O(m * n) zaman, O(min(m, n)) veya O(n) bellek
 * - Oneri (N kitap): O(N * m * L) zaman; uzunluk farki budamasiyla pratikte cok daha hizli
 *
 * LCS (Longest Common Subsequence, En Uzun Ortak Alt Dizi):
 * - Tam tablo: O(m * n) zaman, O(m * n) bellek
 * - Iki satir: O(m * n) zaman, O(n) bellek
 * - Oneride siralama olcusu: m + n - 2 * LCS (yalnizca ekleme/silme ile duzeltme sayisi).
 *   Bu deger en az |m - n| oldugu icin ayni uzunluk farki budamasi LCS'de de gecerlidir.
 */
#include <ctype.h>
#include <stdlib.h>
#include <string.h>
#include "internal.h"

static int min3_int(int a, int b, int c) {
    int m = (a < b) ? a : b;
    return (m < c) ? m : c;
}

static void to_lower_copy(const char *src, char *dst, int cap) {
    int i = 0;
    while (i + 1 < cap && src[i] != '\0') {
        dst[i] = (char)tolower((unsigned char)src[i]);
        i++;
    }
    dst[i] = '\0';
}

int edit_distance_table(const char *a, const char *b, int *outTable, int maxCells) {
    int m, n, i, j;
    char *la, *lb;

    if (!a || !b || !outTable || maxCells <= 0) return -1;

    m = (int)strlen(a);
    n = (int)strlen(b);
    if ((long long)(m + 1) * (long long)(n + 1) > (long long)maxCells) {
        return -1;
    }

    la = (char *)cmalloc((size_t)(m + 1));
    lb = (char *)cmalloc((size_t)(n + 1));
    if (!la || !lb) {
        cfree(la);
        cfree(lb);
        return -1;
    }
    to_lower_copy(a, la, m + 1);
    to_lower_copy(b, lb, n + 1);

    for (i = 0; i <= m; i++) {
        outTable[i * (n + 1) + 0] = i;
        g_moves++;
        log_step(STEP_CELL, i, 0);
    }
    for (j = 1; j <= n; j++) {
        outTable[j] = j;
        g_moves++;
        log_step(STEP_CELL, 0, j);
    }

    for (i = 1; i <= m; i++) {
        for (j = 1; j <= n; j++) {
            int cost = (la[i - 1] != lb[j - 1]) ? 1 : 0;
            int del = outTable[(i - 1) * (n + 1) + j] + 1;
            int ins = outTable[i * (n + 1) + (j - 1)] + 1;
            int sub = outTable[(i - 1) * (n + 1) + (j - 1)] + cost;
            g_cmp++;
            outTable[i * (n + 1) + j] = min3_int(del, ins, sub);
            g_moves++;
            log_step(STEP_CELL, i, j);
        }
    }

    {
        int ans = outTable[m * (n + 1) + n];
        cfree(la);
        cfree(lb);
        return ans;
    }
}

static int max2_int(int a, int b) {
    return (a > b) ? a : b;
}

/* LCS tam tablo: D[i][j] = a[i-1] == b[j-1] ? D[i-1][j-1] + 1 : max(D[i-1][j], D[i][j-1]) */
int lcs_table(const char *a, const char *b, int *outTable, int maxCells) {
    int m, n, i, j;
    char *la, *lb;

    if (!a || !b || !outTable || maxCells <= 0) return -1;

    m = (int)strlen(a);
    n = (int)strlen(b);
    if ((long long)(m + 1) * (long long)(n + 1) > (long long)maxCells) {
        return -1;
    }

    la = (char *)cmalloc((size_t)(m + 1));
    lb = (char *)cmalloc((size_t)(n + 1));
    if (!la || !lb) {
        cfree(la);
        cfree(lb);
        return -1;
    }
    to_lower_copy(a, la, m + 1);
    to_lower_copy(b, lb, n + 1);

    for (i = 0; i <= m; i++) {
        outTable[i * (n + 1) + 0] = 0;
        g_moves++;
        log_step(STEP_CELL, i, 0);
    }
    for (j = 1; j <= n; j++) {
        outTable[j] = 0;
        g_moves++;
        log_step(STEP_CELL, 0, j);
    }

    for (i = 1; i <= m; i++) {
        for (j = 1; j <= n; j++) {
            g_cmp++;
            if (la[i - 1] == lb[j - 1]) {
                outTable[i * (n + 1) + j] = outTable[(i - 1) * (n + 1) + (j - 1)] + 1;
            } else {
                outTable[i * (n + 1) + j] = max2_int(outTable[(i - 1) * (n + 1) + j],
                                                     outTable[i * (n + 1) + (j - 1)]);
            }
            g_moves++;
            log_step(STEP_CELL, i, j);
        }
    }

    {
        int ans = outTable[m * (n + 1) + n];
        cfree(la);
        cfree(lb);
        return ans;
    }
}

/* LCS iki satirli surum: yalnizca onceki ve simdiki satir tutulur. */
static int lcs_two_row_lower(const char *la, int m, const char *lb, int n,
                             int *prev, int *curr) {
    int i, j;
    for (j = 0; j <= n; j++) {
        prev[j] = 0;
        g_moves++;
    }
    for (i = 1; i <= m; i++) {
        curr[0] = 0;
        g_moves++;
        for (j = 1; j <= n; j++) {
            g_cmp++;
            if (la[i - 1] == lb[j - 1]) curr[j] = prev[j - 1] + 1;
            else curr[j] = max2_int(prev[j], curr[j - 1]);
            g_moves++;
        }
        for (j = 0; j <= n; j++) {
            prev[j] = curr[j];
        }
    }
    return prev[n];
}

static int edit_two_row_lower(const char *la, int m, const char *lb, int n,
                              int *prev, int *curr) {
    int i, j;
    for (j = 0; j <= n; j++) {
        prev[j] = j;
        g_moves++;
    }

    for (i = 1; i <= m; i++) {
        curr[0] = i;
        g_moves++;
        for (j = 1; j <= n; j++) {
            int cost = (la[i - 1] != lb[j - 1]) ? 1 : 0;
            int del = prev[j] + 1;
            int ins = curr[j - 1] + 1;
            int sub = prev[j - 1] + cost;
            g_cmp++;
            curr[j] = min3_int(del, ins, sub);
            g_moves++;
        }
        for (j = 0; j <= n; j++) {
            prev[j] = curr[j];
        }
    }
    return prev[n];
}

static int edit_full_table_lower(const char *la, int m, const char *lb, int n, int *tbl) {
    int i, j;
    for (i = 0; i <= m; i++) {
        tbl[i * (n + 1) + 0] = i;
        g_moves++;
    }
    for (j = 1; j <= n; j++) {
        tbl[j] = j;
        g_moves++;
    }
    for (i = 1; i <= m; i++) {
        for (j = 1; j <= n; j++) {
            int cost = (la[i - 1] != lb[j - 1]) ? 1 : 0;
            int del = tbl[(i - 1) * (n + 1) + j] + 1;
            int ins = tbl[i * (n + 1) + (j - 1)] + 1;
            int sub = tbl[(i - 1) * (n + 1) + (j - 1)] + cost;
            g_cmp++;
            tbl[i * (n + 1) + j] = min3_int(del, ins, sub);
            g_moves++;
        }
    }
    return tbl[m * (n + 1) + n];
}

int edit_distance_two_row(const char *a, const char *b) {
    int m, n, ans;
    char *la, *lb;
    int *prev, *curr;

    if (!a || !b) return -1;
    m = (int)strlen(a);
    n = (int)strlen(b);

    la = (char *)cmalloc((size_t)(m + 1));
    lb = (char *)cmalloc((size_t)(n + 1));
    prev = (int *)cmalloc((size_t)(n + 1) * sizeof(int));
    curr = (int *)cmalloc((size_t)(n + 1) * sizeof(int));
    if (!la || !lb || !prev || !curr) {
        cfree(la);
        cfree(lb);
        cfree(prev);
        cfree(curr);
        return -1;
    }

    to_lower_copy(a, la, m + 1);
    to_lower_copy(b, lb, n + 1);
    ans = edit_two_row_lower(la, m, lb, n, prev, curr);

    cfree(la);
    cfree(lb);
    cfree(prev);
    cfree(curr);
    return ans;
}

/* mode: 0 = iki satir budamasiz, 1 = iki satir budamali, 2 = tam tablo,
 *       3 = LCS iki satir budamali (mesafe = m + n - 2 * LCS) */
int edit_suggest_n(const char *query, int limitN, int k, int mode,
                   int *outIdx, int *outDist) {
    int qlen;
    int maxTitleLen = 64;
    int count = 0;
    int topIdx[10];
    int topDist[10];
    char *lq = NULL;
    char lt[64];
    int *prev = NULL;
    int *curr = NULL;
    int *fullTbl = NULL;
    int i;

    if (!query || !outIdx || !outDist || !g_books || g_bookCount <= 0) return -1;
    if (k < 1 || k > 10 || limitN <= 0 || limitN > g_bookCount) return -1;
    if (mode < 0 || mode > 3) return -1;

    qlen = (int)strlen(query);
    lq = (char *)cmalloc((size_t)(qlen + 1));
    if (!lq) return -1;
    to_lower_copy(query, lq, qlen + 1);

    if (mode == 2) {
        fullTbl = (int *)cmalloc((size_t)(qlen + 1) * (size_t)(maxTitleLen + 1) * sizeof(int));
        if (!fullTbl) {
            cfree(lq);
            return -1;
        }
    } else {
        prev = (int *)cmalloc((size_t)(maxTitleLen + 1) * sizeof(int));
        curr = (int *)cmalloc((size_t)(maxTitleLen + 1) * sizeof(int));
        if (!prev || !curr) {
            cfree(lq);
            cfree(prev);
            cfree(curr);
            return -1;
        }
    }

    for (i = 0; i < limitN; i++) {
        int tlen = (int)strlen(g_books[i].title);
        int dist;
        int pos;

        if ((mode == 1 || mode == 3) && count == k) {
            int diff = qlen - tlen;
            if (diff < 0) diff = -diff;
            if (diff > topDist[k - 1]) {
                continue;
            }
        }

        to_lower_copy(g_books[i].title, lt, sizeof(lt));
        if (mode == 2) {
            dist = edit_full_table_lower(lq, qlen, lt, tlen, fullTbl);
        } else if (mode == 3) {
            dist = qlen + tlen - 2 * lcs_two_row_lower(lq, qlen, lt, tlen, prev, curr);
        } else {
            dist = edit_two_row_lower(lq, qlen, lt, tlen, prev, curr);
        }

        /* Insertion ile en kucuk k mesafeyi sirali tut (esitlikte kucuk indeks once) */
        if (count < k || dist < topDist[count - 1] ||
            (dist == topDist[count - 1] && i < topIdx[count - 1])) {
            pos = (count < k) ? count : count - 1;
            if (count < k) count++;

            while (pos > 0 &&
                   (dist < topDist[pos - 1] ||
                    (dist == topDist[pos - 1] && i < topIdx[pos - 1]))) {
                topDist[pos] = topDist[pos - 1];
                topIdx[pos] = topIdx[pos - 1];
                pos--;
            }
            topDist[pos] = dist;
            topIdx[pos] = i;
        }
    }

    for (i = 0; i < count; i++) {
        outIdx[i] = topIdx[i];
        outDist[i] = topDist[i];
    }

    cfree(lq);
    cfree(prev);
    cfree(curr);
    cfree(fullTbl);
    return count;
}
