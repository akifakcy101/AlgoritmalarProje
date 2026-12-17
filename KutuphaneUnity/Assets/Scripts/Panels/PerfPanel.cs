using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

// Performans sekmesi: algo_benchmark ile deneyleri arka planda calistirir,
// sonuclari tabloda ve grafikte gosterir, CSV olarak rapor klasorune yazar.
public class PerfPanel : PanelBase
{
    class TaskDef
    {
        public string name, csv, note;
        public string[] algos, algoCsv, inputs, inputCsv;
        public int[] inputVals, sizes;
    }

    static readonly int[] StdSizes = { 100, 1000, 5000, 10000, 50000 };
    static readonly TaskDef[] Tasks =
    {
        new TaskDef { name = "Arama", csv = "search",
            algos = Names(AlgoInfo.Search), algoCsv = new[] { "linear", "binary", "interp", "jump", "exp" },
            inputs = new[] { "Düzgün", "Çarpık" }, inputCsv = new[] { "uniform", "skewed" },
            inputVals = new[] { AlgoNative.INPUT_RANDOM, AlgoNative.INPUT_SKEWED }, sizes = StdSizes,
            note = "Süre ve karşılaştırma sorgu başına ortalama · 1.000 sorgu, yarısı dizide yok" },
        new TaskDef { name = "Sıralama", csv = "sort",
            algos = Names(AlgoInfo.Sort), algoCsv = new[] { "merge", "quick", "bubble", "selection", "insertion", "shell", "heap" },
            inputs = new[] { "Rastgele", "Sıralı", "Ters", "Tekrarlı" }, inputCsv = new[] { "random", "sorted", "reversed", "duplicates" },
            inputVals = new[] { AlgoNative.INPUT_RANDOM, AlgoNative.INPUT_SORTED, AlgoNative.INPUT_REVERSED, AlgoNative.INPUT_DUPLICATES }, sizes = StdSizes,
            note = "n adet tam sayı anahtar · Bubble, Selection ve Insertion 50.000'de tek ölçümde 1–8 sn sürer, bu boyut varsayılan kapalı" },
        new TaskDef { name = "Öneri", csv = "suggest",
            algos = new[] { "ED iki satır", "ED budamalı", "ED tam tablo", "LCS" }, algoCsv = new[] { "tworow", "pruned", "full", "lcs" },
            inputs = new string[0], inputCsv = new[] { "none" }, inputVals = new[] { 0 }, sizes = StdSizes,
            note = "ED = Edit Distance · LCS iki satır ve budamalı · süre sorgu başına (20 hatalı sorgu) · karşılaştırma 20 sorgunun toplamı" },
        new TaskDef { name = "Salon", csv = "schedule",
            algos = new[] { "Greedy", "DP", "Kaba kuvvet", "Çok salon" }, algoCsv = new[] { "greedy", "dp", "brute", "partition" },
            inputs = new string[0], inputCsv = new[] { "none" }, inputVals = new[] { 0 }, sizes = new[] { 10, 15, 20, 1000, 50000 },
            note = "Kaba kuvvet en fazla 20 talepte çalışır · Çok salon = Interval Partitioning (min-heap), sonucu salon sayısı" }
    };
    static readonly Color[] AlgoColors = AlgoInfo.Palette;

    static string[] Names(AlgoInfo.Def[] defs)
    {
        var n = new string[defs.Length];
        for (int i = 0; i < defs.Length; i++) n[i] = defs[i].name;
        return n;
    }
    static readonly int[] Repeats = { 1, 3, 5 };
    static readonly string[] MetricNames = { "Süre", "Karşılaştırma", "Ek bellek" };

    struct Cell
    {
        public bool done;
        public int rc;
        public AlgoNative.Stats st;
    }

    int taskIdx = 1, inputIdx, repeatIdx = 2, metricIdx;
    bool logScale;
    readonly bool[] algoOn = { true, true, true, true, true, true, true };
    readonly bool[] sizeOn = { true, true, true, true, true };

    // son calistirmanin ayarlari (tablo ve CSV bunlara gore)
    TaskDef runTask;
    int runTaskIdx, runInput, runRepeats;
    readonly List<int> runAlgos = new List<int>();
    readonly List<int> runSizes = new List<int>();
    Cell[,] cells;

    readonly object sync = new object();
    Task worker;
    int jobsDone, jobsTotal, shownDone = -1;
    string lastFile = "—";

    VisualElement root, aside, algosBox, sizesBox, segInput, tableBox, legendBox, progressBar, progressFill;
    Label inputLbl, headline, subline;
    Button runBtn;
    LineChart chart;

    public override void Build(VisualElement host)
    {
        host.Clear();
        Resources.Load<VisualTreeAsset>("UI/PerfPanel").CloneTree(host);
        root = host;
        aside = host.Q(className: "aside");

        algosBox = host.Q("algos");
        sizesBox = host.Q("sizes");
        segInput = host.Q("seg-input");
        inputLbl = host.Q<Label>("input-lbl");
        tableBox = host.Q("table");
        legendBox = host.Q("legend");
        progressBar = host.Q("progress");
        progressFill = host.Q("progress-fill");
        headline = host.Q<Label>("headline");
        subline = host.Q<Label>("subline");

        chart = new LineChart();
        host.Q("chart-host").Add(chart);

        UIx.Segmented(host.Q("seg-task"), new[] { "Arama", "Sıralama", "Öneri", "Salon" }, taskIdx, i => { taskIdx = i; OnTaskChanged(); });
        UIx.Segmented(host.Q("seg-repeat"), new[] { "1", "3", "5" }, repeatIdx, i => repeatIdx = i);
        UIx.Segmented(host.Q("seg-metric"), MetricNames, metricIdx, i => { metricIdx = i; RefreshResults(); });
        UIx.Segmented(host.Q("seg-scale"), new[] { "Doğrusal", "Log" }, 0, i => { logScale = i == 1; RefreshResults(); });

        runBtn = host.Q<Button>("btn-run");
        runBtn.clicked += StartRun;
        host.Q<Button>("btn-csv").clicked += ExportCsv;

        OnTaskChanged();
    }

    TaskDef Def => Tasks[taskIdx];

    void OnTaskChanged()
    {
        if (Running) return;
        inputIdx = 0;
        for (int i = 0; i < algoOn.Length; i++) algoOn[i] = true;
        for (int i = 0; i < sizeOn.Length; i++) sizeOn[i] = true;
        if (Def.csv == "sort") sizeOn[4] = false;   // O(n^2) algoritmalar 50.000'de cok uzun surer

        bool hasInput = Def.inputs.Length > 0;
        inputLbl.style.display = hasInput ? DisplayStyle.Flex : DisplayStyle.None;
        segInput.style.display = hasInput ? DisplayStyle.Flex : DisplayStyle.None;
        if (hasInput) UIx.Segmented(segInput, Def.inputs, 0, i => inputIdx = i);

        BuildAlgoChips();
        BuildSizeChips();
        cells = null;
        RefreshResults();
    }

    void BuildAlgoChips()
    {
        algosBox.Clear();
        for (int i = 0; i < Def.algos.Length; i++)
        {
            int a = i;
            var b = new Button();
            b.AddToClassList("chip");
            b.EnableInClassList("on", algoOn[a]);
            var inner = UIx.Box("chip-inner");
            var dot = UIx.Box("chip-dot");
            dot.style.backgroundColor = AlgoColors[a];
            inner.Add(dot);
            inner.Add(new Label(Def.algos[a]));
            b.Add(inner);
            b.clicked += () => { algoOn[a] = !algoOn[a]; b.EnableInClassList("on", algoOn[a]); };
            algosBox.Add(b);
        }
    }

    void BuildSizeChips()
    {
        sizesBox.Clear();
        for (int i = 0; i < Def.sizes.Length; i++)
        {
            int s = i;
            var b = new Button { text = MainUI.Fmt(Def.sizes[s]) };
            b.AddToClassList("chip");
            b.EnableInClassList("on", sizeOn[s]);
            b.clicked += () => { sizeOn[s] = !sizeOn[s]; b.EnableInClassList("on", sizeOn[s]); };
            sizesBox.Add(b);
        }
    }

    // Secili algoritma x boyut icin isleri arka planda sirayla calistirir.
    void StartRun()
    {
        if (worker != null && !worker.IsCompleted) return;

        runTaskIdx = taskIdx;
        runTask = Def;
        runInput = runTask.inputVals[Mathf.Min(inputIdx, runTask.inputVals.Length - 1)];
        runRepeats = Repeats[repeatIdx];
        runAlgos.Clear();
        runSizes.Clear();
        for (int i = 0; i < runTask.algos.Length; i++) if (algoOn[i]) runAlgos.Add(i);
        for (int i = 0; i < runTask.sizes.Length; i++) if (sizeOn[i]) runSizes.Add(runTask.sizes[i]);
        if (runAlgos.Count == 0 || runSizes.Count == 0) { subline.text = "En az bir algoritma ve bir boyut seç"; return; }

        cells = new Cell[runAlgos.Count, runSizes.Count];
        jobsTotal = runAlgos.Count * runSizes.Count;
        jobsDone = 0;
        shownDone = -1;

        MainUI.Instance.SetBusy(true);
        Bootstrap.BackgroundWork = true;
        aside.SetEnabled(false);          // deney surerken ayarlar degistirilemesin
        runBtn.text = "Çalışıyor...";
        AlgoNative.algo_set_logging(0, 0);

        int task = runTaskIdx, input = runInput, reps = runRepeats;
        var algos = runAlgos.ToArray();
        var sizes = runSizes.ToArray();
        var grid = cells;                 // is, sonuclari kendi tablosuna yazar
        worker = Task.Run(() =>
        {
            // Kucuk boyutlar once: tablo yukaridan asagi dolar.
            for (int s = 0; s < sizes.Length; s++)
                for (int a = 0; a < algos.Length; a++)
                {
                    int rc = AlgoNative.algo_benchmark(task, algos[a], sizes[s], input, reps, out var st);
                    lock (sync) grid[a, s] = new Cell { done = true, rc = rc, st = st };
                    Interlocked.Increment(ref jobsDone);
                }
        });
        RefreshResults();
    }

    public override void Tick(float dt)
    {
        if (worker == null) return;
        int done = Volatile.Read(ref jobsDone);
        if (done != shownDone)
        {
            shownDone = done;
            RefreshResults();
        }
        if (worker.IsCompleted)
        {
            if (worker.IsFaulted) Debug.LogError(worker.Exception);
            worker = null;
            Bootstrap.BackgroundWork = false;
            MainUI.Instance.SetBusy(false);
            aside.SetEnabled(true);
            runBtn.text = "Çalıştır";
            RefreshResults();
        }
    }

    bool Running => worker != null && !worker.IsCompleted;

    double Metric(Cell c, int m)
    {
        if (!c.done || c.rc != 0) return double.NaN;
        switch (m)
        {
            case 0: return c.st.ms;
            case 1: return c.st.comparisons;
            default: return c.st.extraBytes;
        }
    }

    // Sure: 1 ms ustu "12,34 ms", altinda mikrosaniye "56,7 µs".
    static string FmtTime(double ms)
    {
        if (ms <= 0) return "0";
        if (ms >= 100) return ms.ToString("0", MainUI.TR) + " ms";
        if (ms >= 1) return ms.ToString("0.00", MainUI.TR) + " ms";
        double us = ms * 1000.0;
        if (us >= 10) return us.ToString("0.0", MainUI.TR) + " µs";
        return us.ToString("0.00", MainUI.TR) + " µs";
    }

    static string FmtAxis(double v, int m)
    {
        if (m == 0) return FmtTime(v);
        if (v >= 1e6) return (v / 1e6).ToString("0.#", MainUI.TR) + " M";
        if (v >= 1e3) return (v / 1e3).ToString("0.#", MainUI.TR) + " bin";
        return v.ToString("0.#", MainUI.TR);
    }

    void RefreshResults()
    {
        Cell[,] snap = null;
        if (cells != null) lock (sync) snap = (Cell[,])cells.Clone();

        progressBar.style.display = Running ? DisplayStyle.Flex : DisplayStyle.None;
        progressFill.style.width = Length.Percent(jobsTotal == 0 || snap == null ? 0 : 100f * Volatile.Read(ref jobsDone) / jobsTotal);

        var t = snap != null ? runTask : Def;
        subline.text = (Running ? "Çalışıyor " + Volatile.Read(ref jobsDone) + "/" + jobsTotal + " · " : "") + t.note;

        BuildLegend(snap);
        BuildTable(snap);
        BuildChart(snap);
        UpdateHeadline(snap);
        UpdateFooter();
    }

    void BuildLegend(Cell[,] snap)
    {
        legendBox.Clear();
        if (snap == null) return;
        foreach (int a in runAlgos)
        {
            var pill = UIx.Box("legend-pill");
            var line = UIx.Box("legend-line");
            line.style.backgroundColor = AlgoColors[a];
            pill.Add(line);
            pill.Add(UIx.Label(runTask.algos[a], "muted", "small"));
            legendBox.Add(pill);
        }
    }

    void BuildChart(Cell[,] snap)
    {
        var data = new List<LineChart.Series>();
        string[] xs = new string[0];
        if (snap != null)
        {
            xs = new string[runSizes.Count];
            for (int s = 0; s < runSizes.Count; s++) xs[s] = MainUI.Fmt(runSizes[s]);
            for (int a = 0; a < runAlgos.Count; a++)
            {
                var vals = new double[runSizes.Count];
                for (int s = 0; s < runSizes.Count; s++) vals[s] = Metric(snap[a, s], metricIdx);
                data.Add(new LineChart.Series { name = runTask.algos[runAlgos[a]], color = AlgoColors[runAlgos[a]], values = vals });
            }
        }
        int m = metricIdx;
        chart.SetData(data, xs, logScale, v => FmtAxis(v, m));
    }

    void BuildTable(Cell[,] snap)
    {
        tableBox.Clear();
        if (snap == null)
        {
            tableBox.Add(UIx.Label("Henüz deney yok. Soldan görev, algoritma ve boyutları seçip \"Çalıştır\"a bas.", "muted", "small"));
            return;
        }

        float w = 88f / runAlgos.Count;
        var head = new List<string> { "n" };
        foreach (int a in runAlgos) head.Add(runTask.algos[a]);
        tableBox.Add(TableRow(head.ToArray(), w, true, false));

        for (int s = 0; s < runSizes.Count; s++)
        {
            var row = new List<string> { MainUI.Fmt(runSizes[s]) };
            for (int a = 0; a < runAlgos.Count; a++)
            {
                var c = snap[a, s];
                if (!c.done) row.Add(Running ? "…" : "—");
                else if (c.rc != 0) row.Add("—");
                else if (metricIdx == 0) row.Add(FmtTime(c.st.ms));
                else if (metricIdx == 1) row.Add(MainUI.Fmt(c.st.comparisons));
                else row.Add(MainUI.Fmt(c.st.extraBytes) + " B");
            }
            tableBox.Add(TableRow(row.ToArray(), w, false, s == runSizes.Count - 1));
        }
    }

    VisualElement TableRow(string[] texts, float w, bool head, bool last)
    {
        var row = UIx.Box("res-row");
        if (last) row.AddToClassList("last");
        for (int i = 0; i < texts.Length; i++)
        {
            var cell = UIx.Label(texts[i], "res-cell");
            if (head) cell.AddToClassList("res-head");
            if (i > 0) cell.AddToClassList("res-num");
            cell.style.width = Length.Percent(i == 0 ? 12f : w);
            row.Add(cell);
        }
        return row;
    }

    // Grafigin basligi: en buyuk boyutta en iyi ve en kotu algoritma ile aralarindaki fark.
    void UpdateHeadline(Cell[,] snap)
    {
        if (snap == null) { headline.text = Def.name + " deneyi"; return; }
        string metricText = MetricNames[metricIdx];
        for (int s = runSizes.Count - 1; s >= 0; s--)
        {
            int best = -1, worst = -1;
            double bv = double.MaxValue, wv = double.MinValue;
            int valid = 0;
            for (int a = 0; a < runAlgos.Count; a++)
            {
                double v = Metric(snap[a, s], metricIdx);
                if (double.IsNaN(v)) continue;
                valid++;
                if (v < bv) { bv = v; best = a; }
                if (v > wv) { wv = v; worst = a; }
            }
            if (valid < 2) continue;
            string[] words = metricIdx == 0 ? new[] { "en hızlı", "en yavaş" }
                           : metricIdx == 1 ? new[] { "en az karşılaştırma", "en çok" }
                           : new[] { "en az bellek", "en çok" };
            string ratio = bv > 0 ? " · fark " + (wv / bv).ToString(wv / bv >= 10 ? "N0" : "0.0", MainUI.TR) + " kat" : "";
            headline.text = MainUI.Fmt(runSizes[s]) + " kayıtta " + words[0] + ": " + runTask.algos[runAlgos[best]]
                            + ", " + words[1] + ": " + runTask.algos[runAlgos[worst]] + ratio;
            return;
        }
        headline.text = runTask.name + " · " + metricText;
    }

    // Son calistirmanin sonuclarini rapor klasorune CSV olarak yazar.
    void ExportCsv()
    {
        if (cells == null || Running) { subline.text = "Önce bir deney çalıştır"; return; }
        Cell[,] snap;
        lock (sync) snap = (Cell[,])cells.Clone();

        var inv = CultureInfo.InvariantCulture;
        int inputPos = Array.IndexOf(runTask.inputVals, runInput);
        string inputName = runTask.inputCsv[Mathf.Max(0, inputPos)];
        var sb = new StringBuilder();
        sb.AppendLine("task,algo,input,n,ms_median,comparisons,moves,extra_bytes,max_depth,result");
        for (int s = 0; s < runSizes.Count; s++)
            for (int a = 0; a < runAlgos.Count; a++)
            {
                var c = snap[a, s];
                if (!c.done || c.rc != 0) continue;
                sb.Append(runTask.csv).Append(',')
                  .Append(runTask.algoCsv[runAlgos[a]]).Append(',')
                  .Append(inputName).Append(',')
                  .Append(runSizes[s].ToString(inv)).Append(',')
                  .Append(c.st.ms.ToString("0.######", inv)).Append(',')
                  .Append(c.st.comparisons.ToString(inv)).Append(',')
                  .Append(c.st.moves.ToString(inv)).Append(',')
                  .Append(c.st.extraBytes.ToString(inv)).Append(',')
                  .Append(c.st.maxDepth.ToString(inv)).Append(',')
                  .Append(c.st.result.ToString(inv)).AppendLine();
            }

#if UNITY_EDITOR
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "rapor"));
#else
        string dir = Path.Combine(Application.persistentDataPath, "rapor");
#endif
        Directory.CreateDirectory(dir);
        string file = runTask.csv + "_" + inputName + "_r" + runRepeats + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv";
        File.WriteAllText(Path.Combine(dir, file), sb.ToString());
        lastFile = file;
        Debug.Log("CSV yazildi: " + Path.Combine(dir, file));
        UpdateFooter();
    }

    public override void OnShow() => UpdateFooter();

    void UpdateFooter()
    {
        var ui = MainUI.Instance;
        if (ui == null || ui.CurrentTab != "perf") return;
        ui.SetFooter(new List<(string, string)>
        {
            ("Görev", cells != null ? runTask.name : Def.name),
            ("Ölçüm", cells != null ? jobsTotal + " iş × " + runRepeats + " tekrar" : "—"),
            ("Son CSV", lastFile)
        }, "Süreler C tarafında QueryPerformanceCounter ile ölçülür · medyan değer");
    }
}
