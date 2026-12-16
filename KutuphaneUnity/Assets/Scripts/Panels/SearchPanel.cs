using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Arama sekmesi: ISBN'e gore sirali 64 kitapta Linear, Binary ve Interpolation Search
// ayni ISBN'i birlikte arar. Ayrica 50.000 kitaplik katalogun tamaminda gercek arama yapilir.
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
    (int probes, double ms)[] catalogResults;

    SearchLane[] lanes;
    TextField isbnField;
    Label title, subtitle, hoverInfo, speedText, resultHead, resultTitle, resultMeta;
    Button pauseBtn;

    public override void Build(VisualElement host)
    {
        host.Clear();
        Resources.Load<VisualTreeAsset>("UI/SearchPanel").CloneTree(host);

        isbnField = host.Q<TextField>("isbn");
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

        title = host.Q<Label>("title");
        subtitle = host.Q<Label>("subtitle");
        hoverInfo = host.Q<Label>("hover-info");
        resultHead = host.Q<Label>("result-head");
        resultTitle = host.Q<Label>("result-title");
        resultMeta = host.Q<Label>("result-meta");

        lanes = new[]
        {
            new SearchLane(host.Q("lane-linear"), "Linear Search", "kaba kuvvet", AlgoNative.SEARCH_LINEAR, OnHover),
            new SearchLane(host.Q("lane-binary"), "Binary Search", "böl ve yönet", AlgoNative.SEARCH_BINARY, OnHover),
            new SearchLane(host.Q("lane-interp"), "Interpolation Search", "değerden tahmin", AlgoNative.SEARCH_INTERP, OnHover)
        };

        order = new int[ShelfSize];
        AlgoNative.algo_get_isbn_order(order, ShelfSize);
        keys = new long[ShelfSize];
        for (int i = 0; i < ShelfSize; i++) keys[i] = Bootstrap.Books[order[i]].isbn;

        fullOrder = new int[Bootstrap.Books.Length];
        AlgoNative.algo_get_isbn_order(fullOrder, fullOrder.Length);

        resultTitle.text = "Henüz arama yapılmadı";
        resultMeta.text = "\"Tüm katalogda ara\" ile seçili ISBN 50.000 kitapta aranır.";

        PickRandom();
        Prepare();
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

    // Uc algoritmayi C'de calistirip adimlarini alir.
    void Prepare()
    {
        if (!Bootstrap.Ready) return;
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
            if (lane.Algo == AlgoNative.SEARCH_LINEAR) pos = r;
        }

        title.text = ShelfSize + " kitap, ISBN'e göre sıralı";
        subtitle.text = pos >= 0 ? "aranan: " + (pos + 1) + ". kitap" : "aranan ISBN rafta yok";
        UpdateFooter();
    }

    void StartRace()
    {
        long before = key;
        ReadField();
        bool allDone = true;
        foreach (var l in lanes) allDone &= l.Done;
        if (allDone || before != key) Prepare();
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
        if (lanes == null || !playing) return;
        acc += dt * speed;
        int n = (int)acc;
        acc -= n;
        for (int i = 0; i < n; i++)
            foreach (var l in lanes) l.StepOnce();
        if (n > 0) AfterSteps();

        bool allDone = true;
        foreach (var l in lanes) allDone &= l.Done;
        if (allDone)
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

    // Ayni ISBN'i 50.000 kitaplik katalogun tamaminda, adim kaydi kapali olarak arar.
    void CatalogSearch()
    {
        if (!Bootstrap.Ready) return;
        ReadField();
        AlgoNative.algo_set_logging(0, 0);

        int n = Bootstrap.Books.Length;
        catalogResults = new (int, double)[3];
        int pos = -1;
        for (int a = 0; a < 3; a++)
        {
            int r = AlgoNative.algo_search(a, key, n, out var st);
            catalogResults[a] = ((int)st.comparisons, st.ms);
            if (a == AlgoNative.SEARCH_LINEAR) pos = r;
        }

        resultHead.text = "KATALOG ARAMASI · " + MainUI.Fmt(n) + " KİTAP";
        if (pos >= 0)
        {
            var b = Bootstrap.Books[fullOrder[pos]];
            resultTitle.text = b.title;
            resultMeta.text = b.author + " · " + b.year + " · Raf " + b.shelf
                              + "\nKatalogdaki sırası: " + MainUI.Fmt(pos + 1) + " / " + MainUI.Fmt(n);
        }
        else
        {
            resultTitle.text = "Bulunamadı";
            resultMeta.text = FormatIsbn(key) + " katalogda yok";
        }

        showingCatalog = true;
        UpdateFooter();
    }

    public override void OnShow() => UpdateFooter();

    void UpdateFooter()
    {
        var ui = MainUI.Instance;
        if (ui == null || ui.CurrentTab != "search" || lanes == null) return;

        if (showingCatalog && catalogResults != null)
        {
            string[] names = { "Linear", "Binary", "Interpolation" };
            var items = new List<(string, string)> { ("Katalog", MainUI.Fmt(Bootstrap.Books.Length)) };
            for (int a = 0; a < 3; a++)
                items.Add((names[a], MainUI.Fmt(catalogResults[a].probes) + " bakış · " + Ms(catalogResults[a].ms)));
            ui.SetFooter(items, "Süreler C tarafında ölçüldü");
            return;
        }

        bool allDone = true;
        foreach (var l in lanes) allDone &= l.Done;
        if (allDone && lanes[0].Probes > 0)
        {
            ui.SetFooter(new List<(string, string)>
            {
                ("Linear bakış", lanes[0].Probes.ToString()),
                ("Binary bakış", lanes[1].Probes.ToString()),
                ("Interpolation bakış", lanes[2].Probes.ToString()),
                ("Konum", lanes[0].Result >= 0 ? (lanes[0].Result + 1) + " / " + ShelfSize : "yok")
            }, "Raf ISBN'e göre sıralı " + ShelfSize + " kitaplık örnek · katalog araması 50.000 kayıtta");
        }
        else
        {
            ui.SetFooter(new List<(string, string)>
            {
                ("Raf", ShelfSize + " kitap"),
                ("Aranan", FormatIsbn(key))
            }, "Görsel mod · adım kaydı açık");
        }
    }

    static string Ms(double ms) => ms.ToString("0.0000", MainUI.TR) + " ms";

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
