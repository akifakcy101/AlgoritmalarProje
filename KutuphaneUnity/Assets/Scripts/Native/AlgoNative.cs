using System;
using System.Runtime.InteropServices;

// algo.dll ile C# arasindaki sozlesme. Alan siralari ve boyutlari C'deki types.h ile birebir ayni.
public static class AlgoNative
{
    private const string DLL = "algo";

    public const int STEP_COMPARE = 0;
    public const int STEP_SWAP    = 1;
    public const int STEP_WRITE   = 2;
    public const int STEP_PROBE   = 3;
    public const int STEP_RANGE   = 4;
    public const int STEP_CELL    = 5;
    public const int STEP_ACCEPT  = 6;
    public const int STEP_REJECT  = 7;
    public const int STEP_NEWROOM = 8;   // Interval Partitioning: yeni salon acildi (a = talep id, b = salon)

    public const int SEARCH_LINEAR = 0;
    public const int SEARCH_BINARY = 1;
    public const int SEARCH_INTERP = 2;
    public const int SEARCH_JUMP   = 3;
    public const int SEARCH_EXP    = 4;

    public const int SORT_MERGE     = 0;
    public const int SORT_QUICK     = 1;
    public const int SORT_BUBBLE    = 2;
    public const int SORT_SELECTION = 3;
    public const int SORT_INSERTION = 4;
    public const int SORT_SHELL     = 5;
    public const int SORT_HEAP      = 6;

    public const int KEY_TITLE  = 0;
    public const int KEY_AUTHOR = 1;
    public const int KEY_YEAR   = 2;
    public const int KEY_ISBN   = 3;

    public const int SCHED_GREEDY = 0;
    public const int SCHED_DP     = 1;
    public const int SCHED_BRUTE  = 2;
    public const int SCHED_PARTITION = 3; // cok salon: outAccepted[i] = salon, donus = salon sayisi

    public const int TASK_SEARCH   = 0;
    public const int TASK_SORT     = 1;
    public const int TASK_SUGGEST  = 2;
    public const int TASK_SCHEDULE = 3;

    public const int INPUT_RANDOM     = 0;
    public const int INPUT_SORTED     = 1;
    public const int INPUT_REVERSED   = 2;
    public const int INPUT_SKEWED     = 3;
    public const int INPUT_DUPLICATES = 4;

    // Adim tamponu: kucuk kalirsa C adimlari sessizce keser, o yuzden genis tutuyoruz.
    public const int MAX_STEPS = 50000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct Book // 128 bayt
    {
        public long isbn;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)]
        public string title;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 48)]
        public string author;
        public int year;
        public int shelf;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Request // 16 bayt
    {
        public int id;
        public int start;    // dakika, 540 = 09:00
        public int end;      // dakika, yari acik aralik [start, end)
        public int priority; // 5, 3 ya da 1
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Stats // 48 bayt
    {
        public double ms;
        public long comparisons;
        public long moves;
        public long extraBytes;
        public long result;
        public int maxDepth;
        public int pad;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Step // 12 bayt
    {
        public int type;
        public int a;
        public int b;
    }

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern int algo_ping();

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern int algo_load_books(string path);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern int algo_book_count();

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern int algo_get_book(int index, out Book outBook);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern int algo_get_isbn_order([Out] int[] outOrder, int n);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern void algo_unload();

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern void algo_set_logging(int on, int maxSteps);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern int algo_step_count();

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern int algo_get_steps([Out] Step[] outSteps, int max);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern int algo_search(int algo, long key, int n, out Stats st);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern int algo_sort(int algo, int key, [In, Out] int[] order, int n, out Stats st);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern int algo_suggest(string query, int k, [Out] int[] outIdx, [Out] int[] outDist, out Stats st);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern int algo_edit_table(string a, string b, [Out] int[] outTable, int maxCells);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern int algo_lcs_table(string a, string b, [Out] int[] outTable, int maxCells);

    // outLcs[i] = sorgu ile i. basligin en uzun ortak alt dizi uzunlugu
    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern int algo_suggest_lcs(string query, int k, [Out] int[] outIdx, [Out] int[] outLcs, out Stats st);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern int algo_gen_requests([Out] Request[] outReq, int n, uint seed);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern long algo_schedule(int algo, [In] Request[] req, int n, [Out] int[] outAccepted, out Stats st);

    [DllImport(DLL, CallingConvention = CallingConvention.Cdecl)]
    public static extern int algo_benchmark(int task, int algo, int n, int inputType, int repeats, out Stats outStats);

    // Son algoritma cagrisinin adimlarini dizi olarak verir (kayit acik olmalidir).
    public static Step[] GetSteps()
    {
        int count = algo_step_count();
        if (count <= 0) return new Step[0];
        Step[] steps = new Step[count];
        int copied = algo_get_steps(steps, count);
        if (copied < count) Array.Resize(ref steps, Math.Max(copied, 0));
        return steps;
    }
}
