using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Arama sekmesi. ISBN'e gore sirali 64 kitaplik rafta tek bir algoritma ya da
// 2-3 algoritma ayni ISBN'i birlikte arar. "Katalogda ara" secili algoritmalarla
// 50.000 kitaplik katalogun tamaminda gercek arama yapar.
public class SearchPanel : PanelBase
{
    const int ShelfSize = 64;

    readonly System.Random rng = new System.Random(7);
    int[] order;            // rafta gosterilen kitaplar (ISBN'e gore sirali ilk 64)
    long[] keys;
    int[] fullOrder;        // tum katalogun ISBN sirasi (katalog aramasi icin)
    long key;
    bool targetOnShelf = true;
    float speed = 2f;
    bool playing;
    float acc;
    bool showingCatalog;
    readonly List<(string name, int probes, double ms)> catalogResults = new List<(string, int, double)>();

    AlgoPicker picker;
    readonly List<SearchLane> lanes = new List<SearchLane>();
    readonly VisualElement[] laneHosts = new VisualElement[3];
    VisualElement info;
    TextField isbnField;
    Label title, subtitle, hoverInfo, speedText;
    Button pauseBtn;

    public override void Build(VisualElement host)
    {
        host.Clear();
        Resources.Load<VisualTreeAsset>("UI/SearchPanel").CloneTree(host);

        for (int i = 0; i < 3; i++) laneHosts[i] = host.Q("lane-" + i);
        info = host.Q("info");
        isbnField = host.Q<TextField>("isbn");
        title = host.Q<Label>("title");
        subtitle = host.Q<Label>("subtitle");
        hoverInfo = host.Q<Label>("hover-info");

        order = new int[ShelfSize];
        AlgoNative.algo_get_isbn_order(order, ShelfSize);
        keys = new long[ShelfSize];
        for (int i = 0; i < ShelfSize; i++) keys[i] = Bootstrap.Books[order[i]].isbn;
        fullOrder = new int[Bootstrap.Books.Length];
        AlgoNative.algo_get_isbn_order(fullOrder, fullOrder.Length);

        picker = new AlgoPicker(host.Q("seg-mode"), host.Q("algos"), host.Q<Label>("algo-lbl"), host.Q<Label>("algo-hint"),
            AlgoInfo.Search, AlgoNative.SEARCH_BINARY,
            new[] { AlgoNative.SEARCH_LINEAR, AlgoNative.SEARCH_BINARY, AlgoNative.SEARCH_INTERP },
            () => { RebuildLanes(); Prepare(); });

        UIx.Segmented(host.Q("seg-target"), new[] { "Rafta olan", "Rafta olmayan" }, 0,
            i => { targetOnShelf = i == 0; PickRandom(); Prepare(); });

        host.Q<Button>("btn-start").clicked += StartRace;
        pauseBtn = host.Q<Button>("btn-pause");
        pauseBtn.clicked += TogglePause;
        host.Q<Button>("btn-step").clicked += StepOnce;
        host.Q<Button>("btn-random").clicked += () => { PickRandom(); Prepare(); };
        host.Q<Button>("btn-catalog").clicked += CatalogSearch;

        speedText = host.Q<Label>("speed-text");
        var slider = host.Q<Slider>("speed");
        slider.value = speed;
        slider.RegisterValueChangedCallback(e => { speed = e.newValue; UpdateSpeedText(); });
        UpdateSpeedText();

        PickRandom();
        RebuildLanes();
        Prepare();
    }

    // Secime gore 1-3 raf kurar ve yukseklikleri ekrana sigacak sekilde ayarlar.
    void RebuildLanes()
    {
        lanes.Clear();
        var sel = picker.Selected;
        int count = sel.Count;
        float shelfH = count == 1 ? 170f : count == 2 ? 120f : 70f;

        for (int i = 0; i < 3; i++)
        {
            bool used = i < count;
            laneHosts[i].style.display = used ? DisplayStyle.Flex : DisplayStyle.None;
            if (!used) { laneHosts[i].Clear(); continue; }
            var d = AlgoInfo.Search[sel[i]];
            var lane = new SearchLane(laneHosts[i], d.name + " Search", d.tag, sel[i], OnHover);
            lane.SetLayout(shelfH, count == 3);
            lanes.Add(lane);
        }

        info.style.display = picker.Compare ? DisplayStyle.None : DisplayStyle.Flex;
        if (!picker.Compare)
            AlgoInfo.BuildCard(info, AlgoInfo.Search[sel[0]], AlgoInfo.Palette[sel[0]], " Search");
    }

    // Rafta olan ya da olmayan rastgele bir ISBN secer ve kutuya yazar.
    void PickRandom()
    {
        if (targetOnShelf)
        {
            key = keys[rng.Next(ShelfSize)];
        }
        else
        {
            int i = rng.Next(ShelfSize - 1);
            key = keys[i] + 1;
            if (key == keys[i + 1]) key = keys[ShelfSize - 1] + 1;
        }
        isbnField.SetValueWithoutNotify(FormatIsbn(key));
    }

    // Kutudaki ISBN'i okur; okunamazsa son gecerli ISBN'e geri doner.
    void ReadField()
    {
        string digits = isbnField.value.Replace("-", "").Replace(" ", "");
        if (long.TryParse(digits, out long parsed)) key = parsed;
        isbnField.SetValueWithoutNotify(FormatIsbn(key));
    }

    // Secili algoritmalari C'de calistirip adimlarini alir.
    void Prepare()
    {
        if (!Bootstrap.Ready || lanes.Count == 0) return;
        playing = false;
        acc = 0f;
        showingCatalog = false;
        UpdatePauseText();
        ReadField();

        int pos = -1;
        foreach (var lane in lanes)
        {
            AlgoNative.algo_set_logging(1, AlgoNative.MAX_STEPS);
            int r = AlgoNative.algo_search(lane.Algo, key, ShelfSize, out var st);
            var steps = AlgoNative.GetSteps();
            AlgoNative.algo_set_logging(0, 0);
            lane.Setup(order, steps, r, st);
            if (r >= 0) pos = r;
        }

        title.text = picker.Compare ? ShelfSize + " kitap, " + lanes.Count + " algoritma" : lanes[0].Name + " · " + ShelfSize + " kitap";
        subtitle.text = pos >= 0 ? "ISBN'e göre sıralı · aranan: " + (pos + 1) + ". kitap" : "ISBN'e göre sıralı · aranan ISBN rafta yok";
        UpdateFooter();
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
        long before = key;
        ReadField();
        if (AllDone || before != key) Prepare();
        playing = true;
        UpdatePauseText();
    }

    void TogglePause()
    {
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
        if (lanes.Count == 0 || !playing) return;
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

    void AfterSteps()
    {
        foreach (var l in lanes) l.RefreshTexts();
        UpdateFooter();
    }

    // Ayni ISBN'i secili algoritmalarla 50.000 kitaplik katalogun tamaminda arar (adim kaydi kapali).
    void CatalogSearch()
    {
        if (!Bootstrap.Ready) return;
        ReadField();
        AlgoNative.algo_set_logging(0, 0);

        int n = Bootstrap.Books.Length;
        catalogResults.Clear();
        int pos = -1;
        foreach (int a in picker.Selected)
        {
            int r = AlgoNative.algo_search(a, key, n, out var st);
            catalogResults.Add((AlgoInfo.Search[a].name, (int)st.comparisons, st.ms));
            if (r >= 0) pos = r;
        }

        if (pos >= 0)
        {
            var b = Bootstrap.Books[fullOrder[pos]];
            subtitle.text = "Katalogda bulundu: " + b.title + " · " + b.author + " · sıra " + MainUI.Fmt(pos + 1) + " / " + MainUI.Fmt(n);
        }
        else
        {
            subtitle.text = "Katalogda yok: " + FormatIsbn(key);
        }
        showingCatalog = true;
        UpdateFooter();
    }

    public override void OnShow() => UpdateFooter();

    void UpdateFooter()
    {
        var ui = MainUI.Instance;
        if (ui == null || ui.CurrentTab != "search" || lanes.Count == 0) return;
        var items = new List<(string, string)>();

        if (showingCatalog)
        {
            items.Add(("Katalog", MainUI.Fmt(Bootstrap.Books.Length)));
            foreach (var r in catalogResults)
                items.Add((r.name, MainUI.Fmt(r.probes) + " bakış · " + FmtTime(r.ms)));
            ui.SetFooter(items, "Süreler C tarafında ölçüldü");
            return;
        }

        if (AllDone && lanes[0].Probes > 0)
        {
            foreach (var l in lanes) items.Add((l.Name, l.Probes + " bakış"));
            items.Add(("Konum", lanes[0].Result >= 0 ? (lanes[0].Result + 1) + " / " + ShelfSize : "yok"));
            ui.SetFooter(items, "Raf ISBN'e göre sıralı " + ShelfSize + " kitaplık örnek");
        }
        else
        {
            items.Add(("Raf", ShelfSize + " kitap"));
            items.Add(("Aranan", FormatIsbn(key)));
            ui.SetFooter(items, "Görsel mod · adım kaydı açık");
        }
    }

    // 1 ms altindaki sureler mikrosaniye olarak.
    static string FmtTime(double ms) => ms >= 1 ? ms.ToString("0.00", MainUI.TR) + " ms" : (ms * 1000).ToString("0.0", MainUI.TR) + " µs";

    static string FormatIsbn(long k)
    {
        string s = k.ToString();
        if (s.Length != 13) return s;
        return s.Substring(0, 3) + "-" + s.Substring(3, 1) + "-" + s.Substring(4, 4) + "-" + s.Substring(8, 4) + "-" + s.Substring(12);
    }

    void OnHover(int book)
    {
        var b = Bootstrap.Books[book];
        hoverInfo.text = b.title + " · ISBN " + FormatIsbn(b.isbn);
    }
}
