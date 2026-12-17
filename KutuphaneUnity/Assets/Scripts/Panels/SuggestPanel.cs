using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

// Oneri sekmesi: yazilan kitap adina en yakin 5 basligi C bulur.
// Iki algoritma var: Edit Distance (ekleme, silme, degistirme) ve LCS (en uzun ortak alt dizi).
// Tek modda secilen algoritmanin DP tablosu hucre hucre doldurulur ve geri izlenir;
// karsilastir modunda iki algoritmanin onerileri yan yana gosterilir.
public class SuggestPanel : PanelBase
{
    const int K = 5;
    const int MaxQueryShown = 20;   // tabloda gosterilen en fazla karakter (satir)
    const int MaxTitleShown = 24;   // tabloda gosterilen en fazla karakter (sutun)
    const int ED = 0, LCS = 1;

    static readonly string[] AlgoNames = { "Edit Distance", "LCS" };
    static readonly string[] AlgoTags = { "ekleme · silme · değiştirme", "ekleme · silme" };
    static readonly string[] Formulas =
    {
        "D[i][j] = min(\n   D[i-1][j] + 1       silme\n   D[i][j-1] + 1       ekleme\n   D[i-1][j-1] + 0/1   değiştirme\n)",
        "harfler aynıysa:\n   D[i][j] = D[i-1][j-1] + 1\nfarklıysa:\n   D[i][j] = max(D[i-1][j], D[i][j-1])"
    };

    class Result
    {
        public readonly int[] idx = new int[K];
        public readonly int[] val = new int[K];   // ED: mesafe, LCS: ortak harf sayisi
        public int count;
        public AlgoNative.Stats st;
    }

    readonly System.Random rng = new System.Random(11);
    readonly Result[] res = { new Result(), new Result() };

    TextField queryField;
    Label speedText, distLabel, pairLabel, tableTitle, opsTitle, formula, lgMid, lgFinal, listLbl, cmpHint;
    VisualElement segAlgo, suggList, gridHost, grid, opsBox, swMid, tableControls;
    VisualElement singleView, compareView, cmpCols, cmpSummary;

    bool compare;
    int algo = ED;          // tek modda gosterilen algoritma (tablo da bunun)
    int selected;
    string query = "";
    bool pending;
    float lastChange;

    // tablo
    string a = "", b = "";          // kucuk harfli, kisaltilmis metinler
    int[] table = new int[0];
    AlgoNative.Step[] cellSteps = new AlgoNative.Step[0];
    int stepIdx;
    float speed = 80f, acc;
    bool playing;
    Label[,] cells;
    int lastCur = -1;

    public override void Build(VisualElement host)
    {
        host.Clear();
        Resources.Load<VisualTreeAsset>("UI/SuggestPanel").CloneTree(host);

        queryField = host.Q<TextField>("query");
        segAlgo = host.Q("seg-algo");
        listLbl = host.Q<Label>("list-lbl");
        suggList = host.Q("sugg-list");
        cmpHint = host.Q<Label>("cmp-hint");
        tableControls = host.Q("table-controls");
        gridHost = host.Q("grid-host");
        grid = host.Q("grid");
        opsBox = host.Q("ops");
        opsTitle = host.Q<Label>("ops-title");
        distLabel = host.Q<Label>("dist");
        pairLabel = host.Q<Label>("pair");
        speedText = host.Q<Label>("speed-text");
        tableTitle = host.Q<Label>("table-title");
        formula = host.Q<Label>("formula");
        lgMid = host.Q<Label>("lg-mid");
        lgFinal = host.Q<Label>("lg-final");
        swMid = host.Q("sw-mid");
        singleView = host.Q("single-view");
        compareView = host.Q("compare-view");
        cmpCols = host.Q("cmp-cols");
        cmpSummary = host.Q("cmp-summary");

        queryField.RegisterValueChangedCallback(e => { pending = true; lastChange = Time.unscaledTime; });
        host.Q<Button>("btn-typo").clicked += () => { queryField.SetValueWithoutNotify(TypoFromRandomBook()); RunSuggest(0); };
        host.Q<Button>("btn-replay").clicked += () => { ResetTable(); playing = true; };
        host.Q<Button>("btn-instant").clicked += () => { playing = false; while (stepIdx < cellSteps.Length) ApplyStep(); Finish(); };

        var slider = host.Q<Slider>("speed");
        slider.value = speed;
        slider.RegisterValueChangedCallback(e => { speed = e.newValue; UpdateSpeedText(); });
        UpdateSpeedText();

        gridHost.RegisterCallback<GeometryChangedEvent>(_ => SizeCells());

        BuildAlgoSegment();
        ApplyMode();
        queryField.SetValueWithoutNotify(TypoFromRandomBook());
        RunSuggest(0);
    }

    // "Edit Distance | LCS | Karsilastir"
    void BuildAlgoSegment()
    {
        int sel = compare ? 2 : algo;
        UIx.Segmented(segAlgo, new[] { "Edit Distance", "LCS", "Karşılaştır" }, sel, i =>
        {
            compare = i == 2;
            if (!compare) algo = i;
            ApplyMode();
            RunSuggest(0);
        });
    }

    void ApplyMode()
    {
        DisplayStyle on = DisplayStyle.Flex, off = DisplayStyle.None;
        singleView.style.display = compare ? off : on;
        compareView.style.display = compare ? on : off;
        listLbl.style.display = compare ? off : on;
        suggList.style.display = compare ? off : on;
        tableControls.style.display = compare ? off : on;
        cmpHint.style.display = compare ? on : off;
        if (compare) playing = false;

        tableTitle.text = AlgoNames[algo] + " tablosu";
        formula.text = Formulas[algo];
        lgMid.text = algo == ED ? "Maliyetli adım" : "Eşleşen harf";
        swMid.EnableInClassList("sw-cmp", algo == ED);
        swMid.EnableInClassList("sw-match", algo == LCS);
        lgFinal.text = algo == ED ? "Sonuç = mesafe" : "Sonuç = LCS uzunluğu";
        opsTitle.text = algo == ED ? "YOL ÜZERİNDEKİ İŞLEMLER" : "ORTAK ALT DİZİ";
    }

    void UpdateSpeedText() => speedText.text = Mathf.RoundToInt(speed) + " hücre/sn";

    // Rastgele bir kitabin adini alip iki harfini siler: gercekci bir yazim hatasi.
    string TypoFromRandomBook()
    {
        string t = Bootstrap.Books[rng.Next(Bootstrap.Books.Length)].title.ToLowerInvariant();
        var sb = new StringBuilder(t);
        for (int k = 0; k < 2 && sb.Length > 4; k++)
        {
            int p = 1 + rng.Next(sb.Length - 2);
            if (sb[p] == ' ') p = Mathf.Max(1, p - 1);
            sb.Remove(p, 1);
        }
        return sb.ToString();
    }

    // C tarafi bayt bayt calistigi icin Turkce harfleri ASCII karsiliklarina cevirir.
    static string ToAscii(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            switch (c)
            {
                case 'ç': sb.Append('c'); break;
                case 'Ç': sb.Append('C'); break;
                case 'ğ': sb.Append('g'); break;
                case 'Ğ': sb.Append('G'); break;
                case 'ı': sb.Append('i'); break;
                case 'İ': sb.Append('I'); break;
                case 'ö': sb.Append('o'); break;
                case 'Ö': sb.Append('O'); break;
                case 'ş': sb.Append('s'); break;
                case 'Ş': sb.Append('S'); break;
                case 'ü': sb.Append('u'); break;
                case 'Ü': sb.Append('U'); break;
                default: if (c < 128) sb.Append(c); break;
            }
        }
        return sb.ToString();
    }

    static string Lower(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (char c in s) sb.Append(c >= 'A' && c <= 'Z' ? (char)(c + 32) : c);
        return sb.ToString();
    }

    void Suggest(int which)
    {
        var r = res[which];
        AlgoNative.algo_set_logging(0, 0);
        r.count = which == ED
            ? AlgoNative.algo_suggest(query, K, r.idx, r.val, out r.st)
            : AlgoNative.algo_suggest_lcs(query, K, r.idx, r.val, out r.st);
        if (r.count < 0) r.count = 0;
    }

    // Yazilan metne gore onerileri yeniler. Tek modda yalnizca secili algoritma calisir.
    void RunSuggest(int select)
    {
        pending = false;
        query = ToAscii(queryField.value ?? "").Trim();
        if (query.Length == 0)
        {
            res[ED].count = res[LCS].count = 0;
            BuildSuggestions();
            BuildCompare();
            UpdateFooter();
            return;
        }

        if (compare) { Suggest(ED); Suggest(LCS); }
        else Suggest(algo);

        if (compare)
        {
            BuildCompare();
            UpdateFooter();
            return;
        }

        selected = Mathf.Clamp(select, 0, Mathf.Max(0, res[algo].count - 1));
        BuildSuggestions();
        if (res[algo].count > 0) SelectSuggestion(selected);
        else UpdateFooter();
    }

    // Oneri ne kadar benziyor (yuzde): ED icin 1 - d / max(m, n), LCS icin 2L / (m + n).
    int Similarity(int which, int value, int titleLen)
    {
        int m = query.Length;
        if (which == ED)
        {
            int maxLen = Mathf.Max(m, titleLen);
            return maxLen == 0 ? 100 : Mathf.RoundToInt((1f - (float)value / maxLen) * 100f);
        }
        return m + titleLen == 0 ? 100 : Mathf.RoundToInt(200f * value / (m + titleLen));
    }

    static string MetricText(int which, int value) => which == ED ? "mesafe " + value : "ortak " + value + " harf";

    // Bir oneri satiri (sol liste ve karsilastirma kolonlari ayni gorunumu kullanir).
    Button SuggestionItem(int which, int i, Color barColor)
    {
        var r = res[which];
        var book = Bootstrap.Books[r.idx[i]];
        int pct = Mathf.Clamp(Similarity(which, r.val[i], book.title.Length), 0, 100);

        var btn = new Button();
        btn.AddToClassList("sugg");

        var top = UIx.Box("sugg-top");
        top.Add(UIx.Label(book.title, "sugg-title"));
        top.Add(UIx.Label("%" + pct, "sugg-pct"));
        btn.Add(top);

        var bottom = UIx.Box("sugg-bottom");
        var bar = UIx.Box("sugg-bar");
        var fill = UIx.Box("sugg-fill");
        fill.style.width = Length.Percent(pct);
        fill.style.backgroundColor = barColor;
        bar.Add(fill);
        bottom.Add(bar);
        bottom.Add(UIx.Label(MetricText(which, r.val[i]), "sugg-dist"));
        btn.Add(bottom);
        return btn;
    }

    void BuildSuggestions()
    {
        suggList.Clear();
        var r = res[algo];
        for (int i = 0; i < r.count; i++)
        {
            var btn = SuggestionItem(algo, i, AlgoInfo.Palette[1]);
            btn.EnableInClassList("on", i == selected);
            int index = i;
            btn.clicked += () => SelectSuggestion(index);
            suggList.Add(btn);
        }
        if (r.count == 0) suggList.Add(UIx.Label(query.Length == 0 ? "Bir kitap adı yaz" : "Sonuç yok", "muted", "small"));
    }

    void SelectSuggestion(int i)
    {
        selected = i;
        int k = 0;
        foreach (var child in suggList.Children()) child.EnableInClassList("on", k++ == i);

        var r = res[algo];
        string title = Bootstrap.Books[r.idx[i]].title;
        a = Lower(query.Length > MaxQueryShown ? query.Substring(0, MaxQueryShown) : query);
        b = Lower(title.Length > MaxTitleShown ? title.Substring(0, MaxTitleShown) : title);
        bool cut = query.Length > MaxQueryShown || title.Length > MaxTitleShown;

        int cellsCount = (a.Length + 1) * (b.Length + 1);
        table = new int[cellsCount];
        AlgoNative.algo_set_logging(1, AlgoNative.MAX_STEPS);
        if (algo == ED) AlgoNative.algo_edit_table(a, b, table, cellsCount);
        else AlgoNative.algo_lcs_table(a, b, table, cellsCount);
        cellSteps = AlgoNative.GetSteps();
        AlgoNative.algo_set_logging(0, 0);

        pairLabel.text = "“" + a + "” → “" + b + "”"
                         + (cut ? "\n(tabloda ilk " + MaxQueryShown + " / " + MaxTitleShown + " karakter gösteriliyor; tam başlıkta "
                                  + MetricText(algo, r.val[i]) + ")" : "");

        BuildGrid();
        ResetTable();
        playing = true;
        UpdateFooter();
    }

    static string Show(char c) => c == ' ' ? "_" : c.ToString();

    void BuildGrid()
    {
        grid.Clear();
        int rows = a.Length + 2, cols = b.Length + 2;
        cells = new Label[rows, cols];
        for (int r = 0; r < rows; r++)
        {
            var row = UIx.Box("ed-row");
            for (int c = 0; c < cols; c++)
            {
                var cell = UIx.Label("", "ed-cell");
                if (r == 0 || c == 0)
                {
                    cell.AddToClassList("head");
                    if (r == 0 && c == 1) cell.text = "ε";
                    else if (c == 0 && r == 1) cell.text = "ε";
                    else if (r == 0 && c >= 2) cell.text = Show(b[c - 2]);
                    else if (c == 0 && r >= 2) cell.text = Show(a[r - 2]);
                }
                row.Add(cell);
                cells[r, c] = cell;
            }
            grid.Add(row);
        }
        SizeCells();
    }

    // Hucre boyutunu tablonun sigacagi sekilde ayarlar.
    void SizeCells()
    {
        if (cells == null) return;
        float w = gridHost.resolvedStyle.width, h = gridHost.resolvedStyle.height;
        if (float.IsNaN(w) || float.IsNaN(h) || w <= 0 || h <= 0) return;
        int rows = cells.GetLength(0), cols = cells.GetLength(1);
        float size = Mathf.Floor(Mathf.Min(w / cols, h / rows)) - 2f;
        size = Mathf.Clamp(size, 12f, 30f);
        float font = Mathf.Max(9f, Mathf.Round(size * 0.45f));
        foreach (var cell in cells)
        {
            cell.style.width = size;
            cell.style.height = size;
            cell.style.fontSize = font;
        }
    }

    // Tabloyu bos hale getirir (sadece basliklar kalir).
    void ResetTable()
    {
        stepIdx = 0;
        acc = 0f;
        lastCur = -1;
        distLabel.text = "—";
        opsBox.Clear();
        if (cells == null) return;
        for (int r = 1; r < cells.GetLength(0); r++)
            for (int c = 1; c < cells.GetLength(1); c++)
            {
                var cell = cells[r, c];
                cell.text = "";
                foreach (var cls in new[] { "cur", "path", "cost", "match", "final" }) cell.RemoveFromClassList(cls);
                cell.AddToClassList("empty");
            }
    }

    // Bir CELL (i, j) adimini uygular: hucrenin degerini yazar ve vurgular.
    void ApplyStep()
    {
        var s = cellSteps[stepIdx++];
        if (s.type != AlgoNative.STEP_CELL) return;
        if (lastCur >= 0) cells[lastCur / 1000, lastCur % 1000].RemoveFromClassList("cur");
        var cell = cells[s.a + 1, s.b + 1];
        cell.RemoveFromClassList("empty");
        cell.text = table[s.a * (b.Length + 1) + s.b].ToString();
        cell.AddToClassList("cur");
        lastCur = (s.a + 1) * 1000 + (s.b + 1);
    }

    int D(int i, int j) => table[i * (b.Length + 1) + j];

    // Tablo dolunca geri izler: ED'de duzeltme islemleri, LCS'de ortak alt dizi.
    void Finish()
    {
        if (cells == null) return;
        if (lastCur >= 0) cells[lastCur / 1000, lastCur % 1000].RemoveFromClassList("cur");
        lastCur = -1;
        if (algo == ED) FinishEdit();
        else FinishLcs();
    }

    void FinishEdit()
    {
        int m = a.Length, n = b.Length;
        var ops = new List<(string kind, string text)>();
        int x = m, y = n;
        Mark(x, y, "path");
        while (x > 0 || y > 0)
        {
            if (x > 0 && y > 0 && a[x - 1] == b[y - 1] && D(x, y) == D(x - 1, y - 1)) { x--; y--; }
            else if (x > 0 && y > 0 && D(x, y) == D(x - 1, y - 1) + 1)
            {
                Mark(x, y, "cost");
                ops.Insert(0, ("Değiştir", "“" + Show(a[x - 1]) + "” yerine “" + Show(b[y - 1]) + "”"));
                x--; y--;
            }
            else if (y > 0 && D(x, y) == D(x, y - 1) + 1)
            {
                Mark(x, y, "cost");
                ops.Insert(0, ("Ekle", "“" + Show(b[y - 1]) + "” harfi, " + y + ". konuma"));
                y--;
            }
            else
            {
                Mark(x, y, "cost");
                ops.Insert(0, ("Sil", "“" + Show(a[x - 1]) + "” harfi"));
                x--;
            }
            Mark(x, y, "path");
        }
        MarkFinal(m, n);

        distLabel.text = D(m, n) + " düzeltme";
        opsBox.Clear();
        if (ops.Count == 0) opsBox.Add(UIx.Label("Metinler aynı, işlem yok", "muted", "small"));
        int shown = Mathf.Min(ops.Count, 8);
        for (int i = 0; i < shown; i++)
        {
            var row = UIx.Box("op-row");
            row.Add(UIx.Label(ops[i].kind, "op-kind"));
            row.Add(UIx.Label(ops[i].text, "op-text"));
            opsBox.Add(row);
        }
        if (ops.Count > shown) opsBox.Add(UIx.Label("… ve " + (ops.Count - shown) + " işlem daha", "muted", "small"));
    }

    void FinishLcs()
    {
        int m = a.Length, n = b.Length;
        var inA = new bool[m];
        var inB = new bool[n];
        var common = new StringBuilder();
        int x = m, y = n;
        Mark(x, y, "path");
        while (x > 0 && y > 0)
        {
            if (a[x - 1] == b[y - 1])
            {
                Mark(x, y, "match");
                inA[x - 1] = inB[y - 1] = true;
                common.Insert(0, a[x - 1]);
                x--; y--;
            }
            else if (D(x - 1, y) >= D(x, y - 1)) x--;
            else y--;
            Mark(x, y, "path");
        }
        MarkFinal(m, n);

        int L = D(m, n);
        distLabel.text = L + " ortak harf";
        opsBox.Clear();
        opsBox.Add(ColoredLine("yazılan", a, inA));
        opsBox.Add(ColoredLine("başlık", b, inB));
        var lcsRow = UIx.Box("op-row");
        lcsRow.Add(UIx.Label("LCS", "op-kind"));
        lcsRow.Add(UIx.Label(L == 0 ? "ortak harf yok" : "“" + common.ToString().Replace(' ', '_') + "”", "op-text"));
        opsBox.Add(lcsRow);
        opsBox.Add(UIx.Label("Sadece ekleme/silme ile: " + m + " + " + n + " − 2·" + L + " = " + (m + n - 2 * L) + " işlem",
                             "muted", "small", "wrap", "mt-s"));
    }

    // Ortak alt diziye giren harfleri yesil, digerlerini soluk yazar (zengin metin).
    static VisualElement ColoredLine(string name, string s, bool[] used)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            string ch = Show(s[i] == '<' ? '‹' : s[i]);
            sb.Append(used[i] ? "<color=#5CC98F><b>" + ch + "</b></color>" : "<color=#6B707A>" + ch + "</color>");
        }
        var row = UIx.Box("op-row");
        row.Add(UIx.Label(name, "muted", "small", "lcs-name"));
        var text = UIx.Label(sb.ToString(), "op-text", "lcs-text");
        text.enableRichText = true;
        row.Add(text);
        return row;
    }

    void Mark(int i, int j, string cls)
    {
        var cell = cells[i + 1, j + 1];
        cell.RemoveFromClassList("empty");
        cell.AddToClassList(cls);
    }

    void MarkFinal(int m, int n)
    {
        var last = cells[m + 1, n + 1];
        last.RemoveFromClassList("cost");
        last.RemoveFromClassList("match");
        last.AddToClassList("final");
    }

    // ---------- Karsilastir modu ----------

    void BuildCompare()
    {
        cmpCols.Clear();
        cmpSummary.Clear();
        if (!compare) return;
        if (query.Length == 0)
        {
            cmpSummary.Add(UIx.Label("Bir kitap adı yaz.", "muted", "small"));
            return;
        }

        for (int w = 0; w < 2; w++)
        {
            var r = res[w];
            var other = res[1 - w];
            var col = UIx.Box("card", "cmp-col");
            if (w == 1) col.AddToClassList("ml-col");

            var head = UIx.Box("lane-head");
            var dot = UIx.Box("info-dot");
            dot.style.backgroundColor = AlgoInfo.Palette[w];
            head.Add(dot);
            head.Add(UIx.Label(AlgoNames[w], "lane-title"));
            head.Add(UIx.Label(AlgoTags[w], "tag"));
            col.Add(head);
            col.Add(UIx.Label(FmtMs(r.st.ms) + " · " + MainUI.Fmt(r.st.comparisons) + " karşılaştırma", "muted", "small", "mt-s"));

            for (int i = 0; i < r.count; i++)
            {
                var item = SuggestionItem(w, i, AlgoInfo.Palette[w]);
                if (Contains(other, r.idx[i])) item.Add(UIx.Label("iki listede de var", "both-tag"));
                int which = w, index = i;
                item.clicked += () => OpenInSingle(which, index);
                col.Add(item);
            }
            if (r.count == 0) col.Add(UIx.Label("Sonuç yok", "muted", "small", "mt-s"));
            cmpCols.Add(col);
        }

        // Ozet: ilk oneriler ayni mi, kac ortak oneri var, hangisi hizli
        var e = res[ED];
        var l = res[LCS];
        cmpSummary.Add(UIx.Label("SONUÇ", "lbl"));
        if (e.count > 0 && l.count > 0)
        {
            string first = e.idx[0] == l.idx[0]
                ? "İki algoritma da aynı ilk öneriyi buldu: “" + Bootstrap.Books[e.idx[0]].title + "”"
                : "İlk öneriler farklı: Edit Distance → “" + Bootstrap.Books[e.idx[0]].title + "”, LCS → “" + Bootstrap.Books[l.idx[0]].title + "”";
            int shared = 0;
            for (int i = 0; i < e.count; i++) if (Contains(l, e.idx[i])) shared++;
            cmpSummary.Add(UIx.Label(first, "small", "wrap"));
            cmpSummary.Add(UIx.Label("Ortak öneri: " + shared + " / " + Mathf.Min(e.count, l.count)
                                     + " · Süre: Edit Distance " + FmtMs(e.st.ms) + ", LCS " + FmtMs(l.st.ms), "small", "wrap", "mt-s"));
        }
        cmpSummary.Add(UIx.Label("Fark: Edit Distance bir harfin yanlış yazılmasını 1 işlem (değiştirme) sayar. LCS'de değiştirme yoktur; "
                                 + "yanlış harf 1 silme + 1 ekleme yani 2 işlem olur. Bu yüzden harf eksik ya da fazla olan yazımlarda "
                                 + "ikisi benzer sonuç verir, harf değişen yazımlarda sıralama farklılaşabilir.", "muted", "small", "wrap", "mt-s"));
    }

    static bool Contains(Result r, int bookIdx)
    {
        for (int i = 0; i < r.count; i++) if (r.idx[i] == bookIdx) return true;
        return false;
    }

    static string FmtMs(double ms) => ms.ToString("0.0", MainUI.TR) + " ms";

    // Karsilastirma listesinde bir basliga basinca o algoritmanin tablosunu acar.
    void OpenInSingle(int which, int index)
    {
        compare = false;
        algo = which;
        BuildAlgoSegment();
        ApplyMode();
        RunSuggest(index);
    }

    public override void Tick(float dt)
    {
        if (pending && Time.unscaledTime - lastChange > 0.3f) RunSuggest(0);

        if (!playing || cells == null) return;
        acc += dt * speed;
        int n = (int)acc;
        acc -= n;
        for (int i = 0; i < n && stepIdx < cellSteps.Length; i++) ApplyStep();
        if (stepIdx >= cellSteps.Length)
        {
            playing = false;
            Finish();
        }
    }

    public override void OnShow() => UpdateFooter();

    void UpdateFooter()
    {
        var ui = MainUI.Instance;
        if (ui == null || ui.CurrentTab != "suggest") return;
        if (compare)
        {
            ui.SetFooter(new List<(string, string)>
            {
                ("Taranan başlık", MainUI.Fmt(Bootstrap.Books.Length)),
                ("Edit Distance", FmtMs(res[ED].st.ms)),
                ("LCS", FmtMs(res[LCS].st.ms)),
                ("Ek bellek (iki satır)", "O(n)")
            }, "İki algoritma da iki satırlı DP ve uzunluk farkı budaması ile tüm kataloğu tarar");
            return;
        }
        int m = a.Length, n = b.Length;
        int cellsCount = (m + 1) * (n + 1);
        ui.SetFooter(new List<(string, string)>
        {
            ("Taranan başlık", MainUI.Fmt(Bootstrap.Books.Length)),
            ("Öneri süresi", res[algo].st.ms.ToString("0.00", MainUI.TR) + " ms"),
            ("Tablo", (m + 1) + "×" + (n + 1) + " = " + cellsCount),
            ("Ek bellek (tam)", MainUI.Fmt(cellsCount * 4) + " B"),
            ("Ek bellek (iki satır)", MainUI.Fmt(2 * (n + 1) * 4) + " B")
        }, AlgoNames[algo] + " · öneri araması iki satırlı DP ile yapılır; tablo yalnızca gösterim içindir");
    }
}
