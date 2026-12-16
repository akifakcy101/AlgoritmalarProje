using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Rezervasyon sekmesi: tek bir calisma salonuna gelen talepler 09:00-21:00 cizelgesinde.
// Greedy (Activity Selection), DP (Weighted Interval) ve kaba kuvvet C'de calisir;
// secilen cozumun ACCEPT / REJECT adimlari cizelgede tek tek oynatilir.
public class SchedulePanel : PanelBase
{
    const int DayStart = 540, DayEnd = 1260;      // 09:00 - 21:00 (dakika)
    static readonly int[] Counts = { 8, 14, 20 };
    static readonly string[] AlgoNames = { "Greedy", "DP", "Kaba kuvvet" };
    static readonly string[] AlgoLong = { "Activity Selection (Greedy)", "Weighted Interval (DP)", "Kaba kuvvet" };
    static readonly string[] AlgoCx = { "O(n log n)", "O(n log n)", "O(2^n · n)" };

    struct Run
    {
        public long points;
        public int accepted;
        public int[] acc;
        public AlgoNative.Step[] steps;
        public AlgoNative.Stats stats;
    }

    uint seed = 5;
    int countIdx = 1, algoIdx = 1;
    float speed = 3f, acc;
    bool playing;

    AlgoNative.Request[] reqs = new AlgoNative.Request[0];
    readonly Run[] runs = new Run[3];
    int stepIdx;
    int lastEnd = -1;            // greedy animasyonu icin son kabul edilen bitis
    int currentBar = -1;
    readonly Dictionary<int, int> idToIndex = new Dictionary<int, int>();
    readonly int[] state = new int[64]; // 0 bekliyor, 1 kabul, 2 ret

    TextField seedField;
    Label speedText, info, caption;
    VisualElement timeline, ticks, body, rows, results;
    readonly List<VisualElement> bars = new List<VisualElement>();

    public override void Build(VisualElement host)
    {
        host.Clear();
        Resources.Load<VisualTreeAsset>("UI/SchedulePanel").CloneTree(host);

        seedField = host.Q<TextField>("seed");
        seedField.SetValueWithoutNotify(seed.ToString());
        host.Q<Button>("btn-seed").clicked += () =>
        {
            seed = (uint)UnityEngine.Random.Range(1, 100000);
            seedField.SetValueWithoutNotify(seed.ToString());
            Generate();
        };
        host.Q<Button>("btn-gen").clicked += Generate;
        UIx.Segmented(host.Q("seg-count"), new[] { "8", "14", "20" }, countIdx, i => { countIdx = i; Generate(); });
        UIx.Segmented(host.Q("seg-algo"), AlgoNames, algoIdx, i => { algoIdx = i; ResetAnimation(); });
        host.Q<Button>("btn-play").clicked += () => { ResetAnimation(); playing = true; };
        host.Q<Button>("btn-instant").clicked += () => { ResetAnimation(); while (stepIdx < StepCount) ApplyStep(); FinishAnimation(); };

        speedText = host.Q<Label>("speed-text");
        var slider = host.Q<Slider>("speed");
        slider.value = speed;
        slider.RegisterValueChangedCallback(e => { speed = e.newValue; UpdateSpeedText(); });
        UpdateSpeedText();

        timeline = host.Q("timeline");
        results = host.Q("results");
        BuildTimelineFrame();
        Generate();
    }

    void UpdateSpeedText() => speedText.text = Mathf.RoundToInt(speed) + " adım/sn";

    static string HHMM(int t) => (t / 60).ToString("00") + ":" + (t % 60).ToString("00");
    static Color PriColor(int p) => p == 5 ? (Color)new Color32(0xF0, 0xB2, 0x4A, 0xFF) : p == 3 ? (Color)new Color32(0x6E, 0xA0, 0xFF, 0xFF) : (Color)new Color32(0xA9, 0xAF, 0xBA, 0xFF);
    static string PriName(int p) => p == 5 ? "Tez öğrencisi" : p == 3 ? "Grup çalışması" : "Bireysel";
    static float Pct(int t) => (t - DayStart) * 100f / (DayEnd - DayStart);

    void BuildTimelineFrame()
    {
        timeline.Clear();
        var head = UIx.Box("lane-head");
        head.Add(UIx.Label("Çalışma salonu A · 09:00–21:00", "lane-title"));
        head.Add(UIx.Box("spacer"));
        info = UIx.Label("", "counters");
        head.Add(info);
        timeline.Add(head);

        ticks = UIx.Box("tl-ticks");
        for (int h = 9; h <= 21; h++)
        {
            var t = UIx.Label(h.ToString("00"), "tl-tick");
            t.style.left = Length.Percent(Pct(h * 60));
            ticks.Add(t);
        }
        timeline.Add(ticks);

        body = UIx.Box("tl-body");
        var gridLayer = UIx.Box("tl-grid");
        for (int h = 9; h <= 21; h++)
        {
            var line = UIx.Box("tl-line");
            line.style.left = Length.Percent(Pct(h * 60));
            gridLayer.Add(line);
        }
        body.Add(gridLayer);
        rows = new VisualElement();
        body.Add(rows);
        timeline.Add(body);

        caption = UIx.Label("", "caption");
        timeline.Add(caption);
    }

    // Seed ve talep sayisina gore talepleri uretir, uc yontemi de C'de calistirir.
    void Generate()
    {
        if (uint.TryParse(seedField.value, out uint s) && s > 0) seed = s;
        seedField.SetValueWithoutNotify(seed.ToString());

        int n = Counts[countIdx];
        reqs = new AlgoNative.Request[n];
        AlgoNative.algo_gen_requests(reqs, n, seed);

        idToIndex.Clear();
        for (int i = 0; i < n; i++) idToIndex[reqs[i].id] = i;

        for (int a = 0; a < 3; a++)
        {
            var accArr = new int[n];
            AlgoNative.algo_set_logging(1, AlgoNative.MAX_STEPS);
            long pts = AlgoNative.algo_schedule(a, reqs, n, accArr, out var st);
            var steps = AlgoNative.GetSteps();
            AlgoNative.algo_set_logging(0, 0);
            int cnt = 0;
            foreach (int x in accArr) cnt += x;
            runs[a] = new Run { points = pts, accepted = cnt, acc = accArr, steps = steps, stats = st };
        }

        BuildRows();
        BuildResults();
        ResetAnimation();
    }

    void BuildRows()
    {
        rows.Clear();
        bars.Clear();
        int n = reqs.Length;
        float rowH = n <= 8 ? 24f : n <= 14 ? 18f : 12f;
        float gap = n <= 14 ? 3f : 2f;

        for (int i = 0; i < n; i++)
        {
            var r = reqs[i];
            var row = UIx.Box("tl-row");
            row.style.height = rowH;
            row.style.marginBottom = gap;

            var label = UIx.Box("tl-label");
            label.Add(UIx.Label("#" + r.id, "tl-id"));
            label.Add(UIx.Label(HHMM(r.start) + "–" + HHMM(r.end), "tl-time"));
            row.Add(label);

            var track = UIx.Box("tl-track");
            var bar = UIx.Label(rowH >= 16f ? r.priority + "p" : "", "tl-bar");
            bar.style.left = Length.Percent(Pct(r.start));
            bar.style.width = Length.Percent((r.end - r.start) * 100f / (DayEnd - DayStart));
            int idx = i;
            bar.RegisterCallback<PointerEnterEvent>(_ => ShowInfo(idx));
            track.Add(bar);
            row.Add(track);

            rows.Add(row);
            bars.Add(bar);
        }
    }

    void ShowInfo(int i)
    {
        var r = reqs[i];
        info.text = "#" + r.id + " · " + HHMM(r.start) + "–" + HHMM(r.end) + " · " + PriName(r.priority) + " (" + r.priority + " puan)";
    }

    // 0 bekliyor, 1 kabul, 2 ret
    void SetBarState(int i, int st)
    {
        state[i] = st;
        var bar = bars[i];
        Color c = PriColor(reqs[i].priority);
        if (st == 1)
        {
            bar.style.backgroundColor = c;
            bar.style.borderTopColor = bar.style.borderBottomColor = bar.style.borderLeftColor = bar.style.borderRightColor = c;
            bar.style.color = (Color)new Color32(0x11, 0x13, 0x18, 0xFF);
        }
        else
        {
            var fill = c; fill.a = st == 0 ? 0.25f : 0.06f;
            var edge = c; edge.a = st == 0 ? 0.6f : 0.3f;
            bar.style.backgroundColor = fill;
            bar.style.borderTopColor = bar.style.borderBottomColor = bar.style.borderLeftColor = bar.style.borderRightColor = edge;
            bar.style.color = st == 0 ? (Color)new Color32(0xEC, 0xEA, 0xE4, 0xFF) : (Color)new Color32(0x6B, 0x70, 0x7A, 0xFF);
        }
    }

    int StepCount => runs[algoIdx].steps == null ? 0 : runs[algoIdx].steps.Length;

    void ResetAnimation()
    {
        playing = false;
        acc = 0f;
        stepIdx = 0;
        lastEnd = -1;
        SetCurrent(-1);
        for (int i = 0; i < bars.Count; i++) SetBarState(i, 0);
        info.text = AlgoLong[algoIdx];
        caption.text = algoIdx == 2
            ? "Kaba kuvvet adım üretmez: tüm alt kümeleri dener, sonucu bir anda gösterilir."
            : "\"Çöz ve oynat\" ile " + AlgoNames[algoIdx] + " çözümünü adım adım izle.";
        UpdateFooter();
    }

    void SetCurrent(int i)
    {
        if (currentBar >= 0 && currentBar < bars.Count) bars[currentBar].RemoveFromClassList("current");
        currentBar = i;
        if (i >= 0) bars[i].AddToClassList("current");
    }

    void ApplyStep()
    {
        var s = runs[algoIdx].steps[stepIdx++];
        if (!idToIndex.TryGetValue(s.a, out int i)) return;
        var r = reqs[i];
        SetCurrent(i);

        if (s.type == AlgoNative.STEP_ACCEPT)
        {
            SetBarState(i, 1);
            if (algoIdx == 0)
            {
                caption.text = "#" + r.id + " kabul: " + HHMM(r.start) + "'te başlıyor, önceki kabul "
                               + (lastEnd < 0 ? "yok" : HHMM(lastEnd) + "'te bitmişti");
                lastEnd = r.end;
            }
            else
            {
                caption.text = "#" + r.id + " seçildi: DP tablosundan geri izlenerek bulunan en iyi çözümde var (" + r.priority + " puan)";
            }
        }
        else if (s.type == AlgoNative.STEP_REJECT)
        {
            SetBarState(i, 2);
            caption.text = algoIdx == 0
                ? "#" + r.id + " ret: son kabul edilen talep " + HHMM(lastEnd) + "'e kadar sürüyor, çakışıyor"
                : "#" + r.id + " seçilmedi: en iyi çözümde yer almıyor";
        }
    }

    void FinishAnimation()
    {
        playing = false;
        SetCurrent(-1);
        var run = runs[algoIdx];
        for (int i = 0; i < bars.Count; i++) SetBarState(i, run.acc[i] == 1 ? 1 : 2);
        caption.text = AlgoLong[algoIdx] + ": " + run.accepted + " talep kabul edildi, toplam " + run.points + " puan";
        info.text = AlgoLong[algoIdx] + " sonucu";
        UpdateFooter();
    }

    public override void Tick(float dt)
    {
        if (!playing) return;
        if (StepCount == 0) { FinishAnimation(); return; }
        acc += dt * speed;
        int n = (int)acc;
        acc -= n;
        for (int i = 0; i < n && stepIdx < StepCount; i++) ApplyStep();
        if (stepIdx >= StepCount) FinishAnimation();
    }

    void BuildResults()
    {
        results.Clear();
        long best = runs[2].points > 0 ? runs[2].points : runs[1].points;
        float[] widths = { 34f, 14f, 14f, 14f, 12f, 12f };

        results.Add(ResultRow(widths, false, true, "Yöntem", "Kabul", "Toplam puan", "Optimale oran", "Süre", "Karmaşıklık"));
        for (int a = 0; a < 3; a++)
        {
            var run = runs[a];
            string ratio = best > 0 ? "%" + Mathf.RoundToInt(run.points * 100f / best) : "-";
            var row = ResultRow(widths, a == 2, false,
                AlgoLong[a],
                run.accepted + " / " + reqs.Length,
                run.points.ToString(),
                ratio,
                run.stats.ms.ToString("0.000", MainUI.TR) + " ms",
                AlgoCx[a]);
            if (run.points == best) row.ElementAt(2).AddToClassList("res-best");
            results.Add(row);
        }

        bool ok = runs[1].points == runs[2].points;
        var note = UIx.Label(ok
            ? "DP sonucu kaba kuvvetle doğrulandı: ikisi de " + runs[1].points + " puan buldu."
            : "Uyarı: DP (" + runs[1].points + ") ile kaba kuvvet (" + runs[2].points + ") farklı!", "res-note", ok ? "res-ok" : "res-bad");
        results.Add(note);
    }

    VisualElement ResultRow(float[] widths, bool last, bool head, params string[] texts)
    {
        var row = UIx.Box("res-row");
        if (last) row.AddToClassList("last");
        for (int i = 0; i < texts.Length; i++)
        {
            var cell = UIx.Label(texts[i], "res-cell");
            if (head) cell.AddToClassList("res-head");
            if (i > 0 && i < 5) cell.AddToClassList("res-num");
            cell.style.width = Length.Percent(widths[i]);
            row.Add(cell);
        }
        return row;
    }

    public override void OnShow() => UpdateFooter();

    void UpdateFooter()
    {
        var ui = MainUI.Instance;
        if (ui == null || ui.CurrentTab != "schedule" || reqs.Length == 0) return;
        var run = runs[algoIdx];
        bool ok = runs[1].points == runs[2].points;
        ui.SetFooter(new List<(string, string)>
        {
            ("Gösterilen", AlgoNames[algoIdx]),
            ("Kabul", run.accepted + " / " + reqs.Length),
            ("Toplam puan", run.points.ToString()),
            ("Ek bellek", MainUI.Fmt(run.stats.extraBytes) + " B"),
            ("Seed", seed.ToString())
        }, ok ? "DP sonucu kaba kuvvetle doğrulandı" : "DP ile kaba kuvvet farklı sonuç verdi");
    }
}
