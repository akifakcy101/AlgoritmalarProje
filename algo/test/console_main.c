/*
 * console_main.c - Bolum 8 dogrulama listesinin tamami.
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "algo_api.h"

static int check_sorted(const int *order, int n, int key) {
    int i;
    Book a, b;
    for (i = 0; i < n - 1; i++) {
        if (algo_get_book(order[i], &a) != 0) return 0;
        if (algo_get_book(order[i + 1], &b) != 0) return 0;
        switch (key) {
            case KEY_TITLE:
                if (strcmp(a.title, b.title) > 0) return 0;
                break;
            case KEY_AUTHOR:
                if (strcmp(a.author, b.author) > 0) return 0;
                break;
            case KEY_YEAR:
                if (a.year > b.year) return 0;
                break;
            case KEY_ISBN:
                if (a.isbn > b.isbn) return 0;
                break;
            default:
                return 0;
        }
    }
    return 1;
}

int main(int argc, char **argv) {
    const char *csvPath = (argc > 1) ? argv[1] : "books.csv";
    int fail = 0;
    int nBooks, i;

    printf("=== BMT317 Akilli Kutuphane C Dogrulama ===\n\n");

    /* 1. Yapi boyutlari */
    printf("[1] Yapi boyutlari: Book=%zu, Stats=%zu, Step=%zu, Request=%zu\n",
           sizeof(Book), sizeof(Stats), sizeof(Step), sizeof(Request));
    if (sizeof(Book) != 128 || sizeof(Stats) != 48 ||
        sizeof(Step) != 12 || sizeof(Request) != 16) {
        printf("    FAIL: Yapi boyutlari beklenenle eslesmiyor!\n");
        fail = 1;
    } else {
        printf("    PASS\n");
    }

    /* 2. algo_ping() */
    {
        int p = algo_ping();
        printf("[2] algo_ping() = %d\n", p);
        if (p != 42) {
            printf("    FAIL: 42 bekleniyordu!\n");
            fail = 1;
        } else {
            printf("    PASS\n");
        }
    }

    /* 3. books.csv yukleme */
    nBooks = algo_load_books(csvPath);
    printf("[3] algo_load_books(\"%s\") = %d\n", csvPath, nBooks);
    if (nBooks != 50000) {
        printf("    FAIL: 50000 kayit bekleniyordu!\n");
        algo_unload();
        return 1;
    }
    for (i = 0; i < 3; i++) {
        Book b;
        algo_get_book(i, &b);
        printf("    Kitap[%d]: isbn=%lld | title=\"%s\" | author=\"%s\" | year=%d | shelf=%d\n",
               i, b.isbn, b.title, b.author, b.year, b.shelf);
    }
    printf("    PASS\n");

    /* 4. Arama: rastgele 1000 ISBN icin 5 algoritma ayni sonucu verir */
    {
        int *isbnOrder = (int *)malloc((size_t)nBooks * sizeof(int));
        int searchOk = 1;
        unsigned int s = 999u;
        algo_get_isbn_order(isbnOrder, nBooks);

        for (i = 0; i < 1000; i++) {
            long long key;
            int r[SEARCH_COUNT];
            int a;
            Stats st;

            s ^= s << 13; s ^= s >> 17; s ^= s << 5;
            if (i % 2 == 0) {
                Book b;
                int idx = isbnOrder[(int)(s % (unsigned int)nBooks)];
                algo_get_book(idx, &b);
                key = b.isbn;
            } else {
                key = 9780000000000LL + (long long)(s % 1000000000u) + 1LL;
            }

            for (a = 0; a < SEARCH_COUNT; a++) r[a] = algo_search(a, key, nBooks, &st);
            for (a = 1; a < SEARCH_COUNT; a++) {
                if (r[a] != r[0]) {
                    printf("    FAIL: i=%d key=%lld algo0=%d algo%d=%d\n", i, key, r[0], a, r[a]);
                    searchOk = 0;
                }
            }
            if (!searchOk) break;
        }
        free(isbnOrder);
        printf("[4] Arama (1000 ISBN, 5 algoritma): %s\n", searchOk ? "PASS" : "FAIL");
        if (!searchOk) fail = 1;
    }

    /* 5. Siralama: 4 anahtar x 7 algoritma (O(n^2) olanlar 5000 kitapta) */
    {
        int *order = (int *)malloc((size_t)nBooks * sizeof(int));
        int sortOk = 1;
        int keys[4] = { KEY_TITLE, KEY_AUTHOR, KEY_YEAR, KEY_ISBN };
        const char *kNames[4] = { "TITLE", "AUTHOR", "YEAR", "ISBN" };
        int algos[SORT_COUNT] = { SORT_MERGE, SORT_QUICK, SORT_BUBBLE, SORT_SELECTION,
                                  SORT_INSERTION, SORT_SHELL, SORT_HEAP };
        const char *aNames[SORT_COUNT] = { "MERGE", "QUICK", "BUBBLE", "SELECT",
                                           "INSERT", "SHELL", "HEAP" };
        int ki, ai;

        printf("[5] Siralama (n log n: 50000 kitap, n^2: 5000 kitap):\n");
        for (ki = 0; ki < 4; ki++) {
            for (ai = 0; ai < SORT_COUNT; ai++) {
                Stats st;
                int quad = algos[ai] == SORT_BUBBLE || algos[ai] == SORT_SELECTION ||
                           algos[ai] == SORT_INSERTION;
                int n = quad ? 5000 : nBooks;
                for (i = 0; i < n; i++) order[i] = i;
                if (algo_sort(algos[ai], keys[ki], order, n, &st) != 0 ||
                    !check_sorted(order, n, keys[ki])) {
                    printf("    FAIL: %s - %s sirali degil!\n", kNames[ki], aNames[ai]);
                    sortOk = 0;
                } else {
                    printf("    %-6s %-6s n=%-5d -> %.3f ms, cmp=%lld, moves=%lld, bytes=%lld, depth=%d\n",
                           kNames[ki], aNames[ai], n, st.ms, st.comparisons,
                           st.moves, st.extraBytes, st.maxDepth);
                }
                if (algos[ai] == SORT_QUICK && st.maxDepth > 32) {
                    printf("    FAIL: Quick Sort derinligi cok yuksek: %d\n", st.maxDepth);
                    sortOk = 0;
                }
            }
        }
        free(order);
        printf("    %s\n", sortOk ? "PASS" : "FAIL");
        if (!sortOk) fail = 1;
    }

    /* 6. Edit Distance ve Oneri */
    {
        int tbl[65 * 65];
        int d1 = algo_edit_table("kitten", "sitting", tbl, 65 * 65);
        int d2 = algo_edit_table("", "abc", tbl, 65 * 65);
        int d3 = algo_edit_table("Kutuphane", "kutuphane", tbl, 65 * 65);
        int outIdx[5], outDist[5];
        Stats st;
        Book b0;
        int sugCnt;
        int edOk = (d1 == 3 && d2 == 3 && d3 == 0);

        algo_get_book(0, &b0);
        sugCnt = algo_suggest(b0.title, 5, outIdx, outDist, &st);
        if (sugCnt <= 0 || outDist[0] != 0) {
            edOk = 0;
        }
        /* Tam tablo ve iki satir ayni mesafeyi vermeli */
        if (sugCnt > 0) {
            Book bs;
            int dFull;
            algo_get_book(outIdx[0], &bs);
            dFull = algo_edit_table(b0.title, bs.title, tbl, 65 * 65);
            if (dFull != outDist[0]) edOk = 0;
        }

        printf("[6] Edit Distance: kitten-sitting=%d, empty-abc=%d, same=%d, suggest[0]=%d -> %s\n",
               d1, d2, d3, (sugCnt > 0 ? outDist[0] : -1), edOk ? "PASS" : "FAIL");
        if (!edOk) fail = 1;
    }

    /* 7. Rezervasyon */
    {
        Request req14[14];
        int acc[14];
        Stats stG, stD;
        long long gScore, dScore;
        int gCnt = 0, dCnt = 0;
        int schedOk = 1;
        unsigned int seed;

        algo_gen_requests(req14, 14, 5u);
        gScore = algo_schedule(SCHED_GREEDY, req14, 14, acc, &stG);
        for (i = 0; i < 14; i++) gCnt += acc[i];

        dScore = algo_schedule(SCHED_DP, req14, 14, acc, &stD);
        for (i = 0; i < 14; i++) dCnt += acc[i];

        printf("[7] Rezervasyon (seed=5, n=14): Greedy=%d/%lld, DP=%d/%lld\n",
               gCnt, gScore, dCnt, dScore);
        if (gCnt != 6 || gScore != 10 || dCnt != 5 || dScore != 15) {
            printf("    FAIL: Beklenen Greedy 6/10, DP 5/15!\n");
            schedOk = 0;
        }

        for (seed = 1u; seed <= 100u; seed++) {
            int n = 5 + (int)(seed % 11u); /* n = 5..15 */
            Request req[15];
            int accD[15], accB[15];
            Stats sD, sB;
            long long vD, vB;

            algo_gen_requests(req, n, seed);
            vD = algo_schedule(SCHED_DP, req, n, accD, &sD);
            vB = algo_schedule(SCHED_BRUTE, req, n, accB, &sB);
            if (vD != vB) {
                printf("    FAIL: seed=%u n=%d DP=%lld != Brute=%lld\n",
                       seed, n, vD, vB);
                schedOk = 0;
                break;
            }
        }
        printf("    100 seed DP == Brute: %s\n", schedOk ? "PASS" : "FAIL");
        if (!schedOk) fail = 1;
    }

    /* 8. Adim kaydi */
    {
        int order[32];
        Step steps[256];
        Stats st;
        int sc, copied;
        int stepOk = 1;

        for (i = 0; i < 32; i++) order[i] = i;
        algo_set_logging(1, 256);
        algo_sort(SORT_QUICK, KEY_ISBN, order, 32, &st);
        sc = algo_step_count();
        copied = algo_get_steps(steps, 256);
        algo_set_logging(0, 0);

        if (sc <= 0 || copied <= 0) stepOk = 0;
        printf("[8] Adim kaydi (32 kitap Quick Sort): count=%d, copied=%d -> %s\n",
               sc, copied, stepOk ? "PASS" : "FAIL");
        if (!stepOk) fail = 1;
    }

    /* 9. Benchmark tablosu (TASK_SORT, 100..50000) */
    {
        int sizes[6] = { 100, 500, 1000, 5000, 10000, 50000 };
        int si;
        printf("[9] Benchmark (TASK_SORT, INPUT_RANDOM):\n");
        printf("    %-8s | %-24s | %-24s\n",
               "N", "Merge (ms / cmp / B)", "Quick (ms / cmp / depth)");
        printf("    ---------+--------------------------+-------------------------\n");
        for (si = 0; si < 6; si++) {
            Stats sM, sQ;
            if (algo_benchmark(TASK_SORT, SORT_MERGE, sizes[si], INPUT_RANDOM, 5, &sM) != 0 ||
                algo_benchmark(TASK_SORT, SORT_QUICK, sizes[si], INPUT_RANDOM, 5, &sQ) != 0) {
                printf("    FAIL: benchmark n=%d\n", sizes[si]);
                fail = 1;
            } else {
                printf("    %-8d | %7.3f / %8lld / %6lld | %7.3f / %8lld / %2d\n",
                       sizes[si], sM.ms, sM.comparisons, sM.extraBytes,
                       sQ.ms, sQ.comparisons, sQ.maxDepth);
            }
        }
    }

    /* 10. LCS: bilinen ornekler, tablo ve oneri */
    {
        int tbl[65 * 65];
        int l1 = algo_lcs_table("ABCBDAB", "BDCABA", tbl, 65 * 65);
        int l2 = algo_lcs_table("", "abc", tbl, 65 * 65);
        int l3 = algo_lcs_table("Kutuphane", "kutuphane", tbl, 65 * 65);
        int outIdx[5], outLcs[5];
        Stats st;
        Book b0;
        int cnt, lcsOk;
        algo_get_book(0, &b0);
        cnt = algo_suggest_lcs(b0.title, 5, outIdx, outLcs, &st);
        lcsOk = (l1 == 4 && l2 == 0 && l3 == 9 && cnt > 0 && outLcs[0] == (int)strlen(b0.title));
        printf("[10] LCS: ABCBDAB-BDCABA=%d, empty-abc=%d, same=%d, suggest_lcs[0]=%d/%d -> %s\n",
               l1, l2, l3, cnt > 0 ? outLcs[0] : -1, (int)strlen(b0.title), lcsOk ? "PASS" : "FAIL");
        if (!lcsOk) fail = 1;
    }

    /* 11. Interval Partitioning: salon sayisi = ayni anda cakisan en fazla talep,
     *     ayni salondaki talepler cakismaz (100 seed, n = 20 ve n = 1000) */
    {
        static Request rq[1000];
        static int room[1000];
        int partOk = 1, seed, sizes[2] = { 20, 1000 }, si;
        for (si = 0; si < 2 && partOk; si++) {
            int n = sizes[si];
            for (seed = 1; seed <= 100 && partOk; seed++) {
                Stats st;
                int rooms, depth = 0, a, b2, t;
                algo_gen_requests(rq, n, (unsigned int)seed);
                rooms = (int)algo_schedule(SCHED_PARTITION, rq, n, room, &st);
                for (t = 540; t < 1260; t++) {
                    int cur = 0;
                    for (a = 0; a < n; a++) if (rq[a].start <= t && t < rq[a].end) cur++;
                    if (cur > depth) depth = cur;
                }
                if (rooms != depth) partOk = 0;
                for (a = 0; a < n && partOk; a++)
                    for (b2 = a + 1; b2 < n; b2++)
                        if (room[a] == room[b2] && rq[a].start < rq[b2].end && rq[b2].start < rq[a].end) {
                            partOk = 0;
                            break;
                        }
                if (!partOk) printf("     FAIL: n=%d seed=%d rooms=%d depth=%d\n", n, seed, rooms, depth);
            }
        }
        algo_gen_requests(rq, 14, 5u);
        {
            Stats st;
            int r14 = (int)algo_schedule(SCHED_PARTITION, rq, 14, room, &st);
            printf("[11] Interval Partitioning: seed=5 n=14 -> %d salon; 200 testte salon = en yogun an -> %s\n",
                   r14, partOk ? "PASS" : "FAIL");
        }
        if (!partOk) fail = 1;
    }

    algo_unload();
    printf("\nGenel sonuc: %s\n", fail ? "BASARISIZ" : "TUM KONTROLLER GECTI");
    return fail ? 1 : 0;
}
