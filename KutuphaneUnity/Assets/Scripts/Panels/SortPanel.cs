using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Siralama sekmesi. Tek modda bir algoritma buyuk rafta ve bilgi kartiyla izlenir;
// karsilastirmada 2-3 algoritma ayni kitaplarla yarisir. Siralamayi C yapar,
// Unity yalnizca kaydedilen adimlari oynatir.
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

    AlgoPicker picker;
    readonly List<RaceLane> lanes = new List<RaceLane>();
    readonly VisualElement[] laneHosts = new VisualElement[3];
    VisualElement info;
    Label title, subtitle, hoverInfo, speedText;
    Button pauseBtn;

    public override void Build(VisualElement host)
    {
        host.Clear();
        Resources.Load<VisualTreeAsset>("UI/SortPanel").CloneTree(host);

        for (int i = 0; i < 3; i++) laneHosts[i] = host.Q("lane-" + i);
        info = host.Q("info");
        title = host.Q<Label>("title");
        subtitle = host.Q<Label>("subtitle");
        hoverInfo = host.Q<Label>("hover-info");

        picker = new AlgoPicker(host.Q("seg-mode"), host.Q("algos"), host.Q<Label>("algo-lbl"), host.Q<Label>("algo-hint"),
            AlgoInfo.Sort, AlgoNative.SORT_MERGE, new[] { AlgoNative.SORT_MERGE, AlgoNative.SORT_QUICK },
            () => { RebuildLanes(); Prepare(); });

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

        RebuildLanes();
        Prepare();
    }

    // Secime gore 1-3 raf kurar ve yukseklikleri ekrana sigacak sekilde ayarlar.
    void RebuildLanes()
    {
        lanes.Clear();
        var sel = picker.Selected;
        int count = sel.Count;
        float shelfH = count == 1 ? 180f : count == 2 ? 118f : 56f;

        for (int i = 0; i < 3; i++)
        {
            bool used = i < count;
            laneHosts[i].style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
            if (!used) { laneHosts[i].Clear(); continue; }
            var d = AlgoInfo.Sort[sel[i]];
            var lane = new RaceLane(laneHosts[i], d.name + " Sort", d.tag, sel[i], d.writes, OnHover);
            lane.SetLayout(shelfH, count == 3);
            lanes.Add(lane);
        }

        info.style.display = picker.Compare ? DisplayStyle.None : DisplayStyle.Flex;
        if (!picker.Compare)
            AlgoInfo.BuildCard(info, AlgoInfo.Sort[sel[0]], AlgoInfo.Palette[sel[0]], " Sort");
    }

    // Ornek kitaplari secer, secili algoritmalari C'de calistirip adimlarini alir.
    void Prepare()
    {
        if (!Bootstrap.Ready || lanes.Count == 0) return;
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

        AlgoNative.algo_set_logging(0, 0);
        var sorted = (int[])sample.Clone();
        AlgoNative.algo_sort(AlgoNative.SORT_MERGE, key, sorted, n, out _);
        if (inputIdx == 1) sample = (int[])sorted.Clone();
        else if (inputIdx == 2) { sample = (int[])sorted.Clone(); Array.Reverse(sample); }

        var frac = HeightFractions(sorted, key);
        foreach (var lane in lanes)
        {
            var order = (int[])sample.Clone();
            AlgoNative.algo_set_logging(1, AlgoNative.MAX_STEPS);
            AlgoNative.algo_sort(lane.Algo, key, order, n, out var st);
            var steps = AlgoNative.GetSteps();
            AlgoNative.algo_set_logging(0, 0);
            if (steps.Length >= AlgoNative.MAX_STEPS)
                Debug.LogWarning(lane.Name + ": adim tamponu doldu, animasyon eksik olabilir");
            lane.Setup(sample, steps, st, frac);
        }

        title.text = picker.Compare ? "Aynı " + n + " kitap, " + lanes.Count + " algoritma" : lanes[0].Name + " · " + n + " kitap";
        subtitle.text = "Anahtar: " + KeyLower[key] + " · " + InputLower[inputIdx] + " girdi · seed " + seed;
        UpdateFooter();
    }

    // Kitap boyu (0-1) = siralama anahtarindaki sirasi. Ayni anahtarli kitaplar ayni boyda olur,
    // boylece siralama bitince raf soldan saga yukselen bir merdiven gibi gorunur.
    static Dictionary<int, float> HeightFractions(int[] sorted, int key)
    {
        var rank = new Dictionary<int, int>();
        int r = 0;
        for (int i = 0; i < sorted.Length; i++)
        {
            if (i > 0 && !SameKey(sorted[i - 1], sorted[i], key)) r++;
            rank[sorted[i]] = r;
        }
        var f = new Dictionary<int, float>();
        foreach (var kv in rank) f[kv.Key] = r == 0 ? 0.6f : (float)kv.Value / r;
        return f;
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

    bool AllDone
    {
        get
        {
            foreach (var l in lanes) if (!l.Done) return false;
            return true;
        }
    }

    void StartRace()
    {
        if (AllDone) Prepare();
        playing = true;
        UpdatePauseText();
    }

    void TogglePause()
    {
        if (AllDone) return;
        playing = !playing;
        UpdatePauseText();
    }

    void StepOnce()
    {
        playing = false;
        UpdatePauseText();
        foreach (var l in lanes) l.StepOnce();
        AfterSteps();
    }

    void UpdatePauseText() => pauseBtn.text = playing ? "Duraklat" : "Devam";
    void UpdateSpeedText() => speedText.text = Mathf.RoundToInt(speed) + " adım/sn";

    public override void Tick(float dt)
    {
        if (lanes.Count == 0) return;
        if (playing)
        {
            acc += dt * speed;
            int n = (int)acc;
            acc -= n;
            for (int i = 0; i < n; i++)
                foreach (var l in lanes) l.StepOnce();
            if (n > 0) AfterSteps();
            if (AllDone)
            {
                playing = false;
                UpdatePauseText();
            }
        }
        bool snap = speed > 60f;
        foreach (var l in lanes) l.Animate(dt, snap);
    }

    void AfterSteps()
    {
        foreach (var l in lanes) l.RefreshTexts();
        if (AllDone) UpdateFooter();
    }

    public override void OnShow() => UpdateFooter();

    void UpdateFooter()
    {
        var ui = MainUI.Instance;
        if (ui == null || ui.CurrentTab != "sort" || lanes.Count == 0) return;
        var items = new List<(string, string)>();

        if (AllDone && lanes.Count == 1)
        {
            var l = lanes[0];
            items.Add(("Süre", Ms(l.Stats.ms)));
            items.Add(("Karşılaştırma", MainUI.Fmt(l.Stats.comparisons)));
            items.Add((l.MoveName == "swap" ? "Swap" : "Yazma", MainUI.Fmt(l.Stats.moves)));
            items.Add(("Ek bellek", MainUI.Fmt(l.Stats.extraBytes) + " B"));
            items.Add(("Derinlik", l.Stats.maxDepth.ToString()));
            ui.SetFooter(items, "Süreler C tarafında ölçüldü");
        }
        else if (AllDone)
        {
            foreach (var l in lanes)
                items.Add((l.Name, Ms(l.Stats.ms) + " · " + MainUI.Fmt(l.Stats.comparisons) + " karş."));
            ui.SetFooter(items, "Süreler C tarafında ölçüldü");
        }
        else
        {
            items.Add(("Kitap", Counts[countIdx].ToString()));
            items.Add(("Anahtar", KeyNames[keyIdx]));
            foreach (var l in lanes) items.Add((l.Name + " adım", MainUI.Fmt(l.Total)));
            ui.SetFooter(items, "Görsel mod · adım kaydı açık");
        }
    }

    static string Ms(double ms) => ms.ToString("0.000", MainUI.TR) + " ms";

    void OnHover(int book)
    {
        var b = Bootstrap.Books[book];
        hoverInfo.text = b.title + " · " + b.author + " · " + b.year;
    }
}
