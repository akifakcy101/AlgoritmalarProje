using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

// Rezervasyon sekmesi. Iki problem var:
// - Tek salon: talepler 09:00-21:00 cizelgesinde; Greedy (Activity Selection), DP (Weighted Interval)
//   ve kaba kuvvet C'de calisir, secilen cozumun ACCEPT / REJECT adimlari tek tek oynatilir.
// - Cok salon: Interval Partitioning. Butun talepler en az salonla karsilanir; C'deki min-heap'in
//   COMPARE / ACCEPT / NEWROOM / SWAP adimlari salon cizelgesinde ve heap agacinda oynatilir.
public class SchedulePanel : PanelBase
{
    const int DayStart = 540, DayEnd = 1260;      // 09:00 - 21:00 (dakika)
    const int PART = AlgoNative.SCHED_PARTITION;
    static readonly int[] Counts = { 8, 14, 20 };
    static readonly string[] AlgoNames = { "Greedy", "DP", "Kaba kuvvet" };
    static readonly string[] AlgoLong = { "Activity Selection (Greedy)", "Weighted Interval (DP)", "Kaba kuvvet" };
    static readonly string[] AlgoCx = { "O(n log n)", "O(n log n)", "O(2^n · n)" };

    struct Run
    {
        public long points;          // cok salonda: salon sayisi
        public int accepted;
        public int[] acc;            // cok salonda: talebin salonu
        public AlgoNative.Step[] steps;
        public AlgoNative.Stats stats;
    }

    uint seed = 5;
    int countIdx = 1, algoIdx = 1;
    bool multi;
    float speed = 3f, acc;
    bool playing;

    AlgoNative.Request[] reqs = new AlgoNative.Request[0];
    readonly Run[] runs = new Run[4];
    int stepIdx;
    int lastEnd = -1;            // greedy animasyonu icin son kabul edilen bitis
    int currentBar = -1;
    readonly Dictionary<int, int> idToIndex = new Dictionary<int, int>();
    readonly int[] state = new int[64]; // 0 bekliyor, 1 kabul, 2 ret

    // en yogun an (cok salon icin alt sinir)
    int peakTime, peakCount;

    TextField seedField;
    Label speedText, info, caption, algoFixed;
    VisualElement segAlgo, legendSingle, legendMulti;
    VisualElement timeline, ticks, body, rows, results;
    readonly List<VisualElement> bars = new List<VisualElement>();

    // cok salon gorunumu
    VisualElement multiView, roomsCard, roomRows, sweep, peakLine, heapCanvas;
    Label roomInfo, roomCaption, heapNote, roomCount, peakText, multiStats, multiWhy;
    readonly List<VisualElement> roomBars = new List<VisualElement>();   // talep sirasiyla
    readonly List<Label> roomLabels = new List<Label>();
    int currentRoomBar = -1;

    // heap durumu (C'deki adimlardan yeniden kurulur)
    readonly int[] hEnd = new int[64], hRoom = new int[64];
    int hSize, swapA = -1, swapB = -1, changed = -1, openRooms;
    bool cmpTop;
    readonly List<Vector2> nodeTop = new List<Vector2>(), nodeBottom = new List<Vector2>();

    public override void Build(VisualElement host)
    {
        host.Clear();
        Resources.Load<VisualTreeAsset>("UI/SchedulePanel").CloneTree(host);

        seedField = host.Q<TextField>("seed");
        seedField.SetValueWithoutNotify(seed.ToString());
        seedField.RegisterCallback<KeyDownEvent>(e =>
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) Generate();
        });
        seedField.RegisterCallback<FocusOutEvent>(_ => { if (seedField.value != seed.ToString()) Generate(); });
        host.Q<Button>("btn-seed").clicked += () =>
        {
            seed = (uint)UnityEngine.Random.Range(1, 100000);
            seedField.SetValueWithoutNotify(seed.ToString());
            Generate();
        };
        UIx.Segmented(host.Q("seg-count"), new[] { "8", "14", "20" }, countIdx, i => { countIdx = i; Generate(); });
        UIx.Segmented(host.Q("seg-problem"), new[] { "Tek salon", "Çok salon" }, 0, i => { multi = i == 1; ApplyProblem(); });
        segAlgo = host.Q("seg-algo");
        UIx.Segmented(segAlgo, AlgoNames, algoIdx, i => { algoIdx = i; ResetAnimation(); });
        algoFixed = host.Q<Label>("algo-fixed");
        legendSingle = host.Q("legend-single");
        legendMulti = host.Q("legend-multi");

        host.Q<Button>("btn-play").clicked += () => { ResetAnimation(); playing = true; };
        host.Q<Button>("btn-instant").clicked += () => { ResetAnimation(); while (stepIdx < StepCount) ApplyStep(); FinishAnimation(); };

        speedText = host.Q<Label>("speed-text");
        var slider = host.Q<Slider>("speed");
        slider.value = speed;
        slider.RegisterValueChangedCallback(e => { speed = e.newValue; UpdateSpeedText(); });
        UpdateSpeedText();

        timeline = host.Q("timeline");
        results = host.Q("results");
        multiView = host.Q("multi-view");
        roomsCard = host.Q("rooms");
        heapCanvas = host.Q("heap-canvas");
        heapNote = host.Q<Label>("heap-note");
        roomCount = host.Q<Label>("room-count");
        peakText = host.Q<Label>("peak-text");
        multiStats = host.Q<Label>("multi-stats");
        multiWhy = host.Q<Label>("multi-why");
        heapCanvas.generateVisualContent += DrawHeapEdges;
        heapCanvas.RegisterCallback<GeometryChangedEvent>(_ => DrawHeap());

        BuildTimelineFrame();
        BuildRoomsFrame();
        Generate();
        ApplyProblem();
    }

    void UpdateSpeedText() => speedText.text = Mathf.RoundToInt(speed) + " adım/sn";

    static string HHMM(int t) => (t / 60).ToString("00") + ":" + (t % 60).ToString("00");
    static Color PriColor(int p) => p == 5 ? (Color)new Color32(0xF0, 0xB2, 0x4A, 0xFF) : p == 3 ? (Color)new Color32(0x6E, 0xA0, 0xFF, 0xFF) : (Color)new Color32(0xA9, 0xAF, 0xBA, 0xFF);
    static string PriName(int p) => p == 5 ? "Tez öğrencisi" : p == 3 ? "Grup çalışması" : "Bireysel";
    static float Pct(int t) => (t - DayStart) * 100f / (DayEnd - DayStart);
    static Color RoomColor(int room) => AlgoInfo.Palette[room % AlgoInfo.Palette.Length];

    int ShownAlgo => multi ? PART : algoIdx;

    // Tek salon / cok salon gecisi
    void ApplyProblem()
    {
        DisplayStyle on = DisplayStyle.Flex, off = DisplayStyle.None;
        timeline.style.display = multi ? off : on;
        results.style.display = multi ? off : on;
        multiView.style.display = multi ? on : off;
        segAlgo.style.display = multi ? off : on;
        algoFixed.style.display = multi ? on : off;
        legendSingle.style.display = multi ? off : on;
        legendMulti.style.display = multi ? on : off;
        ResetAnimation();
    }

    void BuildTimelineFrame()
    {
        timeline.Clear();
        var head = UIx.Box("lane-head");
        head.Add(UIx.Label("Çalışma salonu A · 09:00–21:00", "lane-title"));
        head.Add(UIx.Box("spacer"));
        info = UIx.Label("", "counters");
        head.Add(info);
        timeline.Add(head);

        ticks = HourTicks();
        timeline.Add(ticks);

        body = UIx.Box("tl-body");
        body.Add(HourGrid());
        rows = new VisualElement();
        body.Add(rows);
        timeline.Add(body);

        caption = UIx.Label("", "caption");
        timeline.Add(caption);
    }

    static VisualElement HourTicks()
    {
        var t = UIx.Box("tl-ticks");
        for (int h = 9; h <= 21; h++)
        {
            var l = UIx.Label(h.ToString("00"), "tl-tick");
            l.style.left = Length.Percent(Pct(h * 60));
            t.Add(l);
        }
        return t;
    }

    static VisualElement HourGrid()
    {
        var g = UIx.Box("tl-grid");
        for (int h = 9; h <= 21; h++)
        {
            var line = UIx.Box("tl-line");
            line.style.left = Length.Percent(Pct(h * 60));
            g.Add(line);
        }
        return g;
    }

    void BuildRoomsFrame()
    {
        roomsCard.Clear();
        var head = UIx.Box("lane-head");
        head.Add(UIx.Label("Salonlar · 09:00–21:00", "lane-title"));
        head.Add(UIx.Box("spacer"));
        roomInfo = UIx.Label("", "counters");
        head.Add(roomInfo);
        roomsCard.Add(head);

        roomsCard.Add(HourTicks());

        var rbody = UIx.Box("tl-body");
        rbody.Add(HourGrid());
        roomRows = new VisualElement();
        rbody.Add(roomRows);
        // cizgiler cubuklarin ustunde kalsin diye ayri katman
        var overlay = UIx.Box("tl-grid");
        overlay.pickingMode = PickingMode.Ignore;
        sweep = UIx.Box("tl-sweep");
        peakLine = UIx.Box("tl-sweep", "peak");
        overlay.Add(sweep);
        overlay.Add(peakLine);
        rbody.Add(overlay);
        roomsCard.Add(rbody);

        roomCaption = UIx.Label("", "caption", "wrap");
        roomsCard.Add(roomCaption);
    }

    // Seed ve talep sayisina gore talepleri uretir, dort yontemi de C'de calistirir.
    void Generate()
    {
        if (uint.TryParse(seedField.value, out uint s) && s > 0) seed = s;
        seedField.SetValueWithoutNotify(seed.ToString());

        int n = Counts[countIdx];
        reqs = new AlgoNative.Request[n];
        AlgoNative.algo_gen_requests(reqs, n, seed);

        idToIndex.Clear();
        for (int i = 0; i < n; i++) idToIndex[reqs[i].id] = i;

        for (int a = 0; a < 4; a++)
        {
            var accArr = new int[n];
            AlgoNative.algo_set_logging(1, AlgoNative.MAX_STEPS);
            long pts = AlgoNative.algo_schedule(a, reqs, n, accArr, out var st);
            var steps = AlgoNative.GetSteps();
            AlgoNative.algo_set_logging(0, 0);
            int cnt = 0;
            if (a == PART) cnt = n;               // cok salonda hepsi yerlesir
            else foreach (int x in accArr) cnt += x;
            runs[a] = new Run { points = pts, accepted = cnt, acc = accArr, steps = steps, stats = st };
        }

        FindPeak();
        BuildRows();
        BuildResults();
        BuildRooms();
        ResetAnimation();
    }

    // Ayni anda en cok talebin surdugu ilk dakika.
    void FindPeak()
    {
        peakCount = 0;
        peakTime = DayStart;
        for (int t = DayStart; t < DayEnd; t++)
        {
            int c = 0;
            foreach (var r in reqs) if (r.start <= t && t < r.end) c++;
            if (c > peakCount) { peakCount = c; peakTime = t; }
        }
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

    // Cok salon: her salon bir satir; talepler kendi salonunun satirinda, yerlesince gorunur.
    void BuildRooms()
    {
        roomRows.Clear();
        roomBars.Clear();
        roomLabels.Clear();
        currentRoomBar = -1;
        var run = runs[PART];
        int k = (int)System.Math.Max(0L, run.points);
        float rowH = k <= 6 ? 26f : k <= 9 ? 20f : 14f;

        var tracks = new List<VisualElement>();
        for (int room = 0; room < k; room++)
        {
            var row = UIx.Box("tl-row");
            row.style.height = rowH;
            row.style.marginBottom = 3f;

            var label = UIx.Box("tl-label");
            var name = UIx.Label("Salon " + (room + 1), "tl-room");
            label.Add(name);
            row.Add(label);
            roomLabels.Add(name);

            var track = UIx.Box("tl-track");
            row.Add(track);
            tracks.Add(track);
            roomRows.Add(row);
        }

        for (int i = 0; i < reqs.Length; i++)
        {
            var r = reqs[i];
            int room = run.acc[i];
            var bar = UIx.Label(rowH >= 16f ? "#" + r.id : "", "tl-bar", "room-bar");
            bar.style.left = Length.Percent(Pct(r.start));
            bar.style.width = Length.Percent((r.end - r.start) * 100f / (DayEnd - DayStart));
            var fill = RoomColor(room); fill.a = 0.85f;
            bar.style.backgroundColor = fill;
            bar.style.color = (Color)new Color32(0x11, 0x13, 0x18, 0xFF);
            int idx = i;
            bar.RegisterCallback<PointerEnterEvent>(_ =>
                roomInfo.text = "#" + reqs[idx].id + " · " + HHMM(reqs[idx].start) + "–" + HHMM(reqs[idx].end) + " · Salon " + (runs[PART].acc[idx] + 1));
            if (room >= 0 && room < tracks.Count) tracks[room].Add(bar);
            roomBars.Add(bar);
        }

        peakLine.style.left = Length.Percent(Pct(peakTime));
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

    int StepCount => runs[ShownAlgo].steps == null ? 0 : runs[ShownAlgo].steps.Length;

    void ResetAnimation()
    {
        playing = false;
        acc = 0f;
        stepIdx = 0;
        lastEnd = -1;
        if (multi) ResetMulti();
        else
        {
            SetCurrent(-1);
            for (int i = 0; i < bars.Count; i++) SetBarState(i, 0);
            info.text = AlgoLong[algoIdx];
            caption.text = algoIdx == 2
                ? "Kaba kuvvet adım üretmez: tüm alt kümeleri dener, sonucu bir anda gösterilir."
                : "\"Çöz ve oynat\" ile " + AlgoNames[algoIdx] + " çözümünü adım adım izle.";
        }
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
        if (multi) { ApplyMultiStep(); return; }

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
        if (multi) { FinishMulti(); return; }

        SetCurrent(-1);
        var run = runs[algoIdx];
        for (int i = 0; i < bars.Count; i++) SetBarState(i, run.acc[i] == 1 ? 1 : 2);
        caption.text = AlgoLong[algoIdx] + ": " + run.accepted + " talep kabul edildi, toplam " + run.points + " puan";
        info.text = AlgoLong[algoIdx] + " sonucu";
        UpdateFooter();
    }

    // ---------- Cok salon (Interval Partitioning) ----------

    void ResetMulti()
    {
        hSize = 0;
        openRooms = 0;
        swapA = swapB = changed = -1;
        cmpTop = false;
        SetRoomCurrent(-1);
        foreach (var bar in roomBars) bar.style.display = DisplayStyle.None;
        foreach (var l in roomLabels) l.RemoveFromClassList("open");
        sweep.style.display = DisplayStyle.None;
        peakLine.style.display = DisplayStyle.None;
        roomInfo.text = "Interval Partitioning";
        roomCaption.text = "Talepler başlangıç saatine göre sıralanır. \"Çöz ve oynat\" ile her talebin hangi salona gittiğini izle.";
        roomCount.text = "—";
        peakText.text = "";
        multiStats.text = "";
        multiWhy.text = "";
        DrawHeap();
    }

    void SetRoomCurrent(int i)
    {
        if (currentRoomBar >= 0 && currentRoomBar < roomBars.Count) roomBars[currentRoomBar].RemoveFromClassList("current");
        currentRoomBar = i;
        if (i >= 0) roomBars[i].AddToClassList("current");
    }

    void SetSweep(int t)
    {
        sweep.style.display = DisplayStyle.Flex;
        sweep.style.left = Length.Percent(Pct(t));
    }

    string Req(int i) => "#" + reqs[i].id + " (" + HHMM(reqs[i].start) + "–" + HHMM(reqs[i].end) + ")";

    void ApplyMultiStep()
    {
        var s = runs[PART].steps[stepIdx++];
        swapA = swapB = changed = -1;
        cmpTop = false;

        if (s.type == AlgoNative.STEP_SWAP)
        {
            int ra = hRoom[s.a], rb = hRoom[s.b];
            int t = hEnd[s.a]; hEnd[s.a] = hEnd[s.b]; hEnd[s.b] = t;
            t = hRoom[s.a]; hRoom[s.a] = hRoom[s.b]; hRoom[s.b] = t;
            swapA = s.a;
            swapB = s.b;
            roomCaption.text = "Heap düzeltiliyor: Salon " + (ra + 1) + " ↔ Salon " + (rb + 1) + " (erken boşalan yukarı çıkar)";
            DrawHeap();
            return;
        }

        if (!idToIndex.TryGetValue(s.a, out int i)) return;
        var r = reqs[i];

        if (s.type == AlgoNative.STEP_COMPARE)
        {
            cmpTop = true;
            SetSweep(r.start);
            SetRoomCurrent(-1);
            roomCaption.text = Req(i) + " geldi. En erken boşalan Salon " + (hRoom[0] + 1) + ", " + HHMM(hEnd[0]) + "'de boşalıyor.";
        }
        else if (s.type == AlgoNative.STEP_ACCEPT)
        {
            int prevEnd = hEnd[0];
            hEnd[0] = r.end;
            changed = 0;
            ShowRoomBar(i);
            roomCaption.text = HHMM(prevEnd) + " ≤ " + HHMM(r.start) + ": " + Req(i) + " Salon " + (s.b + 1)
                               + "'e yerleşti, salon artık " + HHMM(r.end) + "'de boşalıyor.";
        }
        else if (s.type == AlgoNative.STEP_NEWROOM)
        {
            SetSweep(r.start);
            roomCaption.text = hSize == 0
                ? Req(i) + " ilk talep: Salon 1 açıldı."
                : "Salon " + (hRoom[0] + 1) + " " + HHMM(hEnd[0]) + "'e kadar dolu, " + Req(i) + " çakışıyor: yeni Salon " + (s.b + 1) + " açıldı.";
            hEnd[hSize] = r.end;
            hRoom[hSize] = s.b;
            changed = hSize;
            hSize++;
            openRooms++;
            if (s.b >= 0 && s.b < roomLabels.Count) roomLabels[s.b].AddToClassList("open");
            ShowRoomBar(i);
        }
        roomCount.text = openRooms + " açık";
        DrawHeap();
    }

    void ShowRoomBar(int i)
    {
        roomBars[i].style.display = DisplayStyle.Flex;
        SetRoomCurrent(i);
    }

    void FinishMulti()
    {
        var run = runs[PART];
        swapA = swapB = changed = -1;
        cmpTop = false;
        SetRoomCurrent(-1);
        foreach (var bar in roomBars) bar.style.display = DisplayStyle.Flex;
        foreach (var l in roomLabels) l.AddToClassList("open");
        sweep.style.display = DisplayStyle.None;
        peakLine.style.display = DisplayStyle.Flex;
        openRooms = (int)run.points;

        roomCount.text = run.points + " salon";
        roomCaption.text = reqs.Length + " talebin hepsi " + run.points + " salona yerleşti. Kırmızı çizgi en yoğun an.";
        roomInfo.text = "Interval Partitioning sonucu";
        peakText.text = "En yoğun an " + HHMM(peakTime) + ": aynı anda " + peakCount + " talep sürüyor.";
        multiStats.text = MainUI.Fmt(run.stats.comparisons) + " karşılaştırma · " + run.stats.ms.ToString("0.000", MainUI.TR) + " ms"
                          + " · tek salonda en fazla " + runs[0].accepted + " talep alınabiliyordu";
        multiWhy.text = run.points == peakCount
            ? "Neden en az? O anda " + peakCount + " talep çakıştığı için hiçbir plan daha az salonla yetmez; algoritma tam bu kadar salon açtı."
            : "Uyarı: salon sayısı (" + run.points + ") en yoğun andaki talep sayısından (" + peakCount + ") farklı!";
        DrawHeap();
        UpdateFooter();
    }

    // Heap agacini cizer: dugumler etiket, kenarlar Painter2D ile.
    void DrawHeap()
    {
        if (heapCanvas == null) return;
        heapCanvas.Clear();
        nodeTop.Clear();
        nodeBottom.Clear();
        float w = heapCanvas.resolvedStyle.width;
        if (float.IsNaN(w) || w <= 0) w = 420f;
        const float NodeH = 34f, LevelH = 48f;

        for (int i = 0; i < hSize; i++)
        {
            int level = 0;
            while ((1 << (level + 1)) - 1 <= i) level++;
            int slots = 1 << level;
            int pos = i - (slots - 1);
            float slotW = w / slots;
            float nodeW = Mathf.Min(70f, slotW - 6f);
            float x = (pos + 0.5f) * slotW;
            float y = 4f + level * LevelH;

            var node = UIx.Label("Salon " + (hRoom[i] + 1) + "\n" + HHMM(hEnd[i]), "hp-node");
            node.style.left = x - nodeW / 2f;
            node.style.top = y;
            node.style.width = nodeW;
            node.style.height = NodeH;
            node.style.borderLeftColor = RoomColor(hRoom[i]);
            if (i == 0 && cmpTop) node.AddToClassList("hp-cmp");
            if (i == swapA || i == swapB) node.AddToClassList("hp-swap");
            if (i == changed) node.AddToClassList("hp-new");
            heapCanvas.Add(node);
            nodeTop.Add(new Vector2(x, y));
            nodeBottom.Add(new Vector2(x, y + NodeH));
        }
        heapCanvas.MarkDirtyRepaint();

        if (hSize == 0)
        {
            heapNote.text = "Heap boş · ilk talep gelince Salon 1 açılır";
            return;
        }
        var sb = new StringBuilder("Dizi: ");
        for (int i = 0; i < hSize; i++)
        {
            if (i > 0) sb.Append(" | ");
            sb.Append("S").Append(hRoom[i] + 1).Append(' ').Append(HHMM(hEnd[i]));
        }
        heapNote.text = sb.ToString();
    }

    void DrawHeapEdges(MeshGenerationContext ctx)
    {
        if (nodeTop.Count < 2) return;
        var p = ctx.painter2D;
        p.strokeColor = new Color32(0x3A, 0x40, 0x4D, 0xFF);
        p.lineWidth = 2f;
        for (int i = 1; i < nodeTop.Count; i++)
        {
            int parent = (i - 1) / 2;
            p.BeginPath();
            p.MoveTo(nodeBottom[parent]);
            p.LineTo(nodeTop[i]);
            p.Stroke();
        }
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
        if (multi)
        {
            var pr = runs[PART];
            ui.SetFooter(new List<(string, string)>
            {
                ("Problem", "Çok salon"),
                ("Talep", reqs.Length.ToString()),
                ("Gereken salon", pr.points.ToString()),
                ("En yoğun an", HHMM(peakTime) + " · " + peakCount + " talep"),
                ("Seed", seed.ToString())
            }, pr.points == peakCount ? "Salon sayısı en yoğun andaki talep sayısına eşit: daha azı mümkün değil"
                                      : "Salon sayısı en yoğun an ile tutmuyor");
            return;
        }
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
