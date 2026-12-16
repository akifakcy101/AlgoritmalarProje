using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Siralama sekmesi: ayni kitaplarla Merge Sort ve Quick Sort yarisi.
// Siralamayi C yapar; Unity yalnizca kaydedilen adimlari oynatir.
public class SortPanel : PanelBase
{
    static readonly int[] Counts = { 16, 32, 64 };
    static readonly string[] KeyNames = { "Başlık", "Yazar", "Yıl", "ISBN" };
    static readonly string[] KeyLower = { "başlık", "yazar", "yıl", "ISBN" };
    static readonly string[] InputNames = { "Rastgele", "Sıralı", "Ters" };
    static readonly string[] InputLower = { "rastgele", "sıralı", "ters" };

    int countIdx = 1, keyIdx = 0, inputIdx = 0;
    int seed = 42;
    float speed = 40f;
    bool playing;
    float acc;

    RaceLane merge, quick;
    Label title, subtitle, hoverInfo, speedText;
    Button pauseBtn;

    public override void Build(VisualElement host)
    {
        host.Clear();
        Resources.Load<VisualTreeAsset>("UI/SortPanel").CloneTree(host);

        UIx.Segmented(host.Q("seg-count"), new[] { "16", "32", "64" }, countIdx, i => { countIdx = i; Prepare(); });
        UIx.Segmented(host.Q("seg-key"), KeyNames, keyIdx, i => { keyIdx = i; Prepare(); });
        UIx.Segmented(host.Q("seg-input"), InputNames, inputIdx, i => { inputIdx = i; Prepare(); });

        host.Q<Button>("btn-start").clicked += StartRace;
        pauseBtn = host.Q<Button>("btn-pause");
        pauseBtn.clicked += TogglePause;
        host.Q<Button>("btn-step").clicked += StepOnce;
        host.Q<Button>("btn-shuffle").clicked += () => { seed = UnityEngine.Random.Range(1, 100000); Prepare(); };

        speedText = host.Q<Label>("speed-text");
        var slider = host.Q<Slider>("speed");
        slider.value = speed;
        slider.RegisterValueChangedCallback(e => { speed = e.newValue; UpdateSpeedText(); });
        UpdateSpeedText();

        title = host.Q<Label>("title");
        subtitle = host.Q<Label>("subtitle");
        hoverInfo = host.Q<Label>("hover-info");

        merge = new RaceLane(host.Q("lane-merge"), "Merge Sort", "böl ve yönet", AlgoNative.SORT_MERGE, OnHover);
        quick = new RaceLane(host.Q("lane-quick"), "Quick Sort", "median-of-three", AlgoNative.SORT_QUICK, OnHover);

        Prepare();
    }

    // Ornek kitaplari secer, iki algoritmayi da C'de calistirip adimlarini alir.
    void Prepare()
    {
        if (!Bootstrap.Ready) return;
        playing = false;
        acc = 0f;
        UpdatePauseText();

        int n = Counts[countIdx];
        int key = keyIdx; // KEY_TITLE=0, KEY_AUTHOR=1, KEY_YEAR=2, KEY_ISBN=3
        var books = Bootstrap.Books;

        var rng = new System.Random(seed);
        var picked = new HashSet<int>();
        var sample = new int[n];
        int k = 0;
        while (k < n)
        {
            int b = rng.Next(books.Length);
            if (picked.Add(b)) sample[k++] = b;
        }

        if (inputIdx > 0)
        {
            AlgoNative.algo_set_logging(0, 0);
            AlgoNative.algo_sort(AlgoNative.SORT_MERGE, key, sample, n, out _);
            if (inputIdx == 2) Array.Reverse(sample);
        }

        var m = RunSort(AlgoNative.SORT_MERGE, key, sample);
        var q = RunSort(AlgoNative.SORT_QUICK, key, sample);
        var heights = HeightsByKey(m.final, key);

        merge.Setup(sample, m.steps, m.stats, heights);
        quick.Setup(sample, q.steps, q.stats, heights);

        title.text = "Aynı " + n + " kitap, iki algoritma";
        subtitle.text = "Anahtar: " + KeyLower[key] + " · " + InputLower[inputIdx] + " girdi · seed " + seed;
        UpdateFooter();
    }

    struct SortResult
    {
        public int[] final;
        public AlgoNative.Step[] steps;
        public AlgoNative.Stats stats;
    }

    SortResult RunSort(int algo, int key, int[] sample)
    {
        var order = (int[])sample.Clone();
        AlgoNative.algo_set_logging(1, AlgoNative.MAX_STEPS);
        AlgoNative.algo_sort(algo, key, order, order.Length, out var st);
        var steps = AlgoNative.GetSteps();
        AlgoNative.algo_set_logging(0, 0);
        if (steps.Length >= AlgoNative.MAX_STEPS)
            Debug.LogWarning("Adim tamponu doldu, animasyon eksik olabilir");
        return new SortResult { final = order, steps = steps, stats = st };
    }

    // Kitap boyu = siralama anahtarindaki sirasi. Ayni anahtarli kitaplar ayni boyda olur,
    // boylece siralama bitince raf soldan saga yukselen bir merdiven gibi gorunur.
    Dictionary<int, float> HeightsByKey(int[] sorted, int key)
    {
        var rank = new Dictionary<int, int>();
        int r = 0;
        for (int i = 0; i < sorted.Length; i++)
        {
            if (i > 0 && !SameKey(sorted[i - 1], sorted[i], key)) r++;
            rank[sorted[i]] = r;
        }
        var h = new Dictionary<int, float>();
        foreach (var kv in rank)
            h[kv.Key] = r == 0 ? 80f : 30f + kv.Value * 96f / r;
        return h;
    }

    static bool SameKey(int a, int b, int key)
    {
        var A = Bootstrap.Books[a];
        var B = Bootstrap.Books[b];
        switch (key)
        {
            case 0: return A.title == B.title;
            case 1: return A.author == B.author;
            case 2: return A.year == B.year;
            default: return A.isbn == B.isbn;
        }
    }

    void StartRace()
    {
        if (merge.Done && quick.Done) Prepare();
        playing = true;
        UpdatePauseText();
    }

    void TogglePause()
    {
        if (merge.Done && quick.Done) return;
        playing = !playing;
        UpdatePauseText();
    }

    void StepOnce()
    {
        playing = false;
        UpdatePauseText();
        merge.StepOnce();
        quick.StepOnce();
        AfterSteps();
    }

    void UpdatePauseText() => pauseBtn.text = playing ? "Duraklat" : "Devam";
    void UpdateSpeedText() => speedText.text = Mathf.RoundToInt(speed) + " adım/sn";

    public override void Tick(float dt)
    {
        if (merge == null) return;
        if (playing)
        {
            acc += dt * speed;
            int n = (int)acc;
            acc -= n;
            for (int i = 0; i < n; i++)
            {
                merge.StepOnce();
                quick.StepOnce();
            }
            if (n > 0) AfterSteps();
            if (merge.Done && quick.Done)
            {
                playing = false;
                UpdatePauseText();
            }
        }
        bool snap = speed > 60f;
        merge.Animate(dt, snap);
        quick.Animate(dt, snap);
    }

    void AfterSteps()
    {
        merge.RefreshTexts();
        quick.RefreshTexts();
        if (merge.Done && quick.Done) UpdateFooter();
    }

    public override void OnShow() => UpdateFooter();

    void UpdateFooter()
    {
        var ui = MainUI.Instance;
        if (ui == null || ui.CurrentTab != "sort" || merge == null) return;

        if (merge.Done && quick.Done)
        {
            ui.SetFooter(new List<(string, string)>
            {
                ("Merge süre", Ms(merge.Stats.ms)),
                ("Merge karş.", MainUI.Fmt(merge.Stats.comparisons)),
                ("Merge ek bellek", MainUI.Fmt(merge.Stats.extraBytes) + " B"),
                ("Quick süre", Ms(quick.Stats.ms)),
                ("Quick karş.", MainUI.Fmt(quick.Stats.comparisons)),
                ("Quick derinlik", quick.Stats.maxDepth.ToString())
            }, "Süreler C tarafında ölçüldü");
        }
        else
        {
            ui.SetFooter(new List<(string, string)>
            {
                ("Kitap", Counts[countIdx].ToString()),
                ("Anahtar", KeyNames[keyIdx]),
                ("Merge adım", MainUI.Fmt(merge.Total)),
                ("Quick adım", MainUI.Fmt(quick.Total))
            }, "Görsel mod · adım kaydı açık · gerçek süreler Performans sekmesinde");
        }
    }

    static string Ms(double ms) => ms.ToString("0.000", MainUI.TR) + " ms";

    void OnHover(int book)
    {
        var b = Bootstrap.Books[book];
        hoverInfo.text = b.title + " · " + b.author + " · " + b.year;
    }
}
