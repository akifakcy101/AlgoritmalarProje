using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

// Oneri sekmesi: yazilan kitap adina en yakin 5 basligi C bulur (iki satirli Edit Distance).
// Secilen oneri icin tam DP tablosu hucre hucre doldurulur ve duzeltme yolu gosterilir.
public class SuggestPanel : PanelBase
{
    const int K = 5;
    const int MaxQueryShown = 20;   // tabloda gosterilen en fazla karakter (satir)
    const int MaxTitleShown = 24;   // tabloda gosterilen en fazla karakter (sutun)

    readonly System.Random rng = new System.Random(11);

    TextField queryField;
    Label queryHint, speedText, distLabel, pairLabel;
    VisualElement suggList, gridHost, grid, opsBox;

    // oneriler
    readonly int[] sIdx = new int[K];
    readonly int[] sDist = new int[K];
    int sCount;
    int selected;
    string query = "";
    bool pending;
    float lastChange;
    AlgoNative.Stats suggestStats;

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
        queryHint = host.Q<Label>("query-hint");
        suggList = host.Q("sugg-list");
        gridHost = host.Q("grid-host");
        grid = host.Q("grid");
        opsBox = host.Q("ops");
        distLabel = host.Q<Label>("dist");
        pairLabel = host.Q<Label>("pair");
        speedText = host.Q<Label>("speed-text");

        queryField.RegisterValueChangedCallback(e => { pending = true; lastChange = Time.unscaledTime; });
        host.Q<Button>("btn-typo").clicked += () => { queryField.value = TypoFromRandomBook(); RunSuggest(); };
        host.Q<Button>("btn-replay").clicked += () => { ResetTable(); playing = true; };
        host.Q<Button>("btn-instant").clicked += () => { playing = false; while (stepIdx < cellSteps.Length) ApplyStep(); Finish(); };

        var slider = host.Q<Slider>("speed");
        slider.value = speed;
        slider.RegisterValueChangedCallback(e => { speed = e.newValue; UpdateSpeedText(); });
        UpdateSpeedText();

        gridHost.RegisterCallback<GeometryChangedEvent>(_ => SizeCells());

        queryField.SetValueWithoutNotify(TypoFromRandomBook());
        RunSuggest();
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

    void RunSuggest()
    {
        pending = false;
        query = ToAscii(queryField.value ?? "").Trim();
        if (query.Length == 0)
        {
            sCount = 0;
            BuildSuggestions();
            queryHint.text = "Bir kitap adı yaz";
            return;
        }

        AlgoNative.algo_set_logging(0, 0);
        sCount = AlgoNative.algo_suggest(query, K, sIdx, sDist, out suggestStats);
        if (sCount < 0) sCount = 0;
        queryHint.text = "Yazdıkça aranır · " + MainUI.Fmt(Bootstrap.Books.Length) + " başlık tarandı · "
                         + suggestStats.ms.ToString("0.0", MainUI.TR) + " ms";
        selected = 0;
        BuildSuggestions();
        if (sCount > 0) SelectSuggestion(0);
    }

    void BuildSuggestions()
    {
        suggList.Clear();
        for (int i = 0; i < sCount; i++)
        {
            var book = Bootstrap.Books[sIdx[i]];
            int maxLen = Mathf.Max(query.Length, book.title.Length);
            int pct = maxLen == 0 ? 100 : Mathf.RoundToInt((1f - (float)sDist[i] / maxLen) * 100f);

            var btn = new Button();
            btn.AddToClassList("sugg");
            btn.EnableInClassList("on", i == selected);

            var top = UIx.Box("sugg-top");
            top.Add(UIx.Label(book.title, "sugg-title"));
            top.Add(UIx.Label("%" + pct, "sugg-pct"));
            btn.Add(top);

            var bottom = UIx.Box("sugg-bottom");
            var bar = UIx.Box("sugg-bar");
            var fill = UIx.Box("sugg-fill");
            fill.style.width = Length.Percent(Mathf.Clamp(pct, 0, 100));
            bar.Add(fill);
            bottom.Add(bar);
            bottom.Add(UIx.Label("mesafe " + sDist[i], "sugg-dist"));
            btn.Add(bottom);

            int index = i;
            btn.clicked += () => SelectSuggestion(index);
            suggList.Add(btn);
        }
        if (sCount == 0) suggList.Add(UIx.Label("Sonuç yok", "muted", "small"));
    }

    void SelectSuggestion(int i)
    {
        selected = i;
        int k = 0;
        foreach (var child in suggList.Children()) child.EnableInClassList("on", k++ == i);

        string title = Bootstrap.Books[sIdx[i]].title;
        a = Lower(query.Length > MaxQueryShown ? query.Substring(0, MaxQueryShown) : query);
        b = Lower(title.Length > MaxTitleShown ? title.Substring(0, MaxTitleShown) : title);
        bool cut = query.Length > MaxQueryShown || title.Length > MaxTitleShown;

        int cellsCount = (a.Length + 1) * (b.Length + 1);
        table = new int[cellsCount];
        AlgoNative.algo_set_logging(1, AlgoNative.MAX_STEPS);
        int d = AlgoNative.algo_edit_table(a, b, table, cellsCount);
        cellSteps = AlgoNative.GetSteps();
        AlgoNative.algo_set_logging(0, 0);

        distLabel.text = "—";
        pairLabel.text = "“" + a + "” → “" + b + "”"
                         + (cut ? "\n(tabloda ilk " + MaxQueryShown + " / " + MaxTitleShown + " karakter gösteriliyor; tam başlıkta mesafe " + sDist[i] + ")" : "");
        opsBox.Clear();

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
        if (cells == null) return;
        for (int r = 1; r < cells.GetLength(0); r++)
            for (int c = 1; c < cells.GetLength(1); c++)
            {
                var cell = cells[r, c];
                cell.text = "";
                foreach (var cls in new[] { "cur", "path", "cost", "final" }) cell.RemoveFromClassList(cls);
                cell.AddToClassList("empty");
            }
        distLabel.text = "—";
        opsBox.Clear();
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

    // Tablo dolunca duzeltme yolunu geri izler ve islemleri listeler.
    void Finish()
    {
        if (cells == null) return;
        if (lastCur >= 0) cells[lastCur / 1000, lastCur % 1000].RemoveFromClassList("cur");
        lastCur = -1;

        int m = a.Length, n = b.Length;
        int D(int i, int j) => table[i * (n + 1) + j];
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
        var last = cells[m + 1, n + 1];
        last.RemoveFromClassList("cost");
        last.AddToClassList("final");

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

    void Mark(int i, int j, string cls)
    {
        var cell = cells[i + 1, j + 1];
        cell.RemoveFromClassList("empty");
        cell.AddToClassList(cls);
    }

    public override void Tick(float dt)
    {
        if (pending && Time.unscaledTime - lastChange > 0.3f) RunSuggest();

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
        int m = a.Length, n = b.Length;
        int cellsCount = (m + 1) * (n + 1);
        ui.SetFooter(new List<(string, string)>
        {
            ("Taranan başlık", MainUI.Fmt(Bootstrap.Books.Length)),
            ("Öneri süresi", suggestStats.ms.ToString("0.00", MainUI.TR) + " ms"),
            ("Tablo", (m + 1) + "×" + (n + 1) + " = " + cellsCount),
            ("Ek bellek (tam)", MainUI.Fmt(cellsCount * 4) + " B"),
            ("Ek bellek (iki satır)", MainUI.Fmt(2 * (n + 1) * 4) + " B")
        }, "Öneri araması iki satırlı DP ile yapılır; tablo yalnızca gösterim içindir");
    }
}
