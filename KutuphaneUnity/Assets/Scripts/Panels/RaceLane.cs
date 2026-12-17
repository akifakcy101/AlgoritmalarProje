using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Bir siralama algoritmasinin rafi: C'den gelen adimlari kitap kitap oynatir.
// COMPARE (a, b) = kitap indeksleri, SWAP (i, j) = konumlar, WRITE (konum, kitap).
public class RaceLane
{
    static readonly Color[] Palette =
    {
        Hex("#8C5A3C"), Hex("#3F6E8C"), Hex("#7A4E7E"),
        Hex("#4E7A55"), Hex("#A8833E"), Hex("#5E6573")
    };

    public readonly int Algo;
    public readonly string Name;
    public AlgoNative.Stats Stats;
    public int Total => steps.Length;
    public bool Done => idx >= steps.Length;

    readonly VisualElement card, shelf;
    readonly bool writes;
    float shelfH = 136f;
    Dictionary<int, float> frac = new Dictionary<int, float>();
    readonly Label countersLabel, captionLabel, doneChip;
    readonly VisualElement progressFill;
    readonly Action<int> onHover;

    AlgoNative.Step[] steps = new AlgoNative.Step[0];
    int idx;
    int[] slot;                                   // konum -> kitap indeksi
    readonly Dictionary<int, VisualElement> views = new Dictionary<int, VisualElement>();
    readonly Dictionary<int, float> curX = new Dictionary<int, float>();
    readonly Dictionary<int, float> targetX = new Dictionary<int, float>();
    readonly List<VisualElement> lit = new List<VisualElement>();
    int cmp, mov;
    float bookW = 20f, gap = 4f, offset;
    string caption = "";

    public RaceLane(VisualElement card, string title, string tag, int algo, bool writes, Action<int> onHover)
    {
        Algo = algo;
        Name = title;
        this.card = card;
        this.writes = writes;
        this.onHover = onHover;
        card.Clear();

        var head = UIx.Box("lane-head");
        head.Add(UIx.Label(title, "lane-title"));
        head.Add(UIx.Label(tag, "tag"));
        head.Add(UIx.Box("spacer"));
        countersLabel = UIx.Label("", "counters");
        head.Add(countersLabel);
        doneChip = UIx.Label("bitti", "chip-done");
        head.Add(doneChip);
        card.Add(head);

        var progress = UIx.Box("progress");
        progressFill = UIx.Box("progress-fill");
        progress.Add(progressFill);
        card.Add(progress);

        shelf = UIx.Box("shelf");
        shelf.RegisterCallback<GeometryChangedEvent>(_ => Relayout(true));
        card.Add(shelf);
        card.Add(UIx.Box("wood"));

        captionLabel = UIx.Label("", "caption");
        card.Add(captionLabel);
    }

    // Raf yuksekligi ve siki gorunum (3 raf ayni anda gosterilirken).
    public void SetLayout(float height, bool compact)
    {
        shelfH = height;
        shelf.style.height = height;
        card.EnableInClassList("lane-compact", compact);
        foreach (var kv in views)
            if (frac.TryGetValue(kv.Key, out float f)) kv.Value.style.height = BookHeight(f);
    }

    float BookHeight(float f) => 10f + f * (shelfH - 16f);

    // Yeni bir yaris: baslangic sirasi, C'nin adimlari, olcumler ve kitap boylari (0-1 arasi oran).
    public void Setup(int[] initial, AlgoNative.Step[] newSteps, AlgoNative.Stats stats, Dictionary<int, float> heightFrac)
    {
        frac = heightFrac;
        shelf.Clear();
        views.Clear();
        curX.Clear();
        targetX.Clear();
        lit.Clear();

        steps = newSteps;
        Stats = stats;
        idx = 0;
        cmp = 0;
        mov = 0;
        slot = (int[])initial.Clone();
        caption = "Başlamak için \"Yarışı başlat\"a bas.";

        foreach (int b in slot)
        {
            var v = UIx.Box("book");
            v.style.height = BookHeight(frac[b]);
            v.style.backgroundColor = Palette[Mathf.Abs(Bootstrap.Books[b].shelf) % Palette.Length];
            int book = b;
            v.RegisterCallback<PointerEnterEvent>(_ => onHover(book));
            shelf.Add(v);
            views[b] = v;
        }
        Relayout(true);
        RefreshTexts();
    }

    void Relayout(bool snap)
    {
        if (slot == null) return;
        float w = shelf.resolvedStyle.width;
        if (float.IsNaN(w) || w <= 0f) return;

        int n = slot.Length;
        gap = n > 40 ? 3f : 4f;
        bookW = Mathf.Min(24f, (w - gap * (n - 1)) / n);
        offset = (w - (n * bookW + (n - 1) * gap)) / 2f;

        // Merge sirasinda ayni kitap iki konumda gorunebilir; son konumunu esas al.
        var seen = new HashSet<int>();
        for (int i = n - 1; i >= 0; i--)
        {
            int b = slot[i];
            if (!seen.Add(b)) continue;
            targetX[b] = SlotX(i);
        }
        foreach (var kv in views)
        {
            kv.Value.style.width = bookW;
            if (snap || !curX.ContainsKey(kv.Key))
            {
                curX[kv.Key] = targetX[kv.Key];
                kv.Value.style.left = curX[kv.Key];
            }
        }
    }

    float SlotX(int i) => offset + i * (bookW + gap);

    public void StepOnce()
    {
        if (Done) return;
        ClearLit();
        var s = steps[idx++];
        switch (s.type)
        {
            case AlgoNative.STEP_COMPARE:
                cmp++;
                Light(s.a, "cmp");
                Light(s.b, "cmp");
                caption = (Pos(s.a) + 1) + ". ve " + (Pos(s.b) + 1) + ". kitap karşılaştırılıyor";
                break;
            case AlgoNative.STEP_SWAP:
                mov++;
                (slot[s.a], slot[s.b]) = (slot[s.b], slot[s.a]);
                targetX[slot[s.a]] = SlotX(s.a);
                targetX[slot[s.b]] = SlotX(s.b);
                Light(slot[s.a], "swap");
                Light(slot[s.b], "swap");
                caption = (s.a + 1) + ". ve " + (s.b + 1) + ". konumdaki kitaplar yer değiştirdi";
                break;
            case AlgoNative.STEP_WRITE:
                mov++;
                slot[s.a] = s.b;
                targetX[s.b] = SlotX(s.a);
                Light(s.b, "write");
                caption = "Kitap " + (s.a + 1) + ". konuma yazıldı";
                break;
        }
        if (Done)
        {
            ClearLit();
            caption = "Bitti: " + MainUI.Fmt(cmp) + " karşılaştırma, " + MainUI.Fmt(mov) + " " + MoveName;
        }
    }

    public string MoveName => writes ? "yazma" : "swap";
    public int Comparisons => cmp;
    public int Moves => mov;

    int Pos(int book)
    {
        for (int i = 0; i < slot.Length; i++)
            if (slot[i] == book) return i;
        return -1;
    }

    void Light(int book, string cls)
    {
        if (views.TryGetValue(book, out var v))
        {
            v.AddToClassList(cls);
            lit.Add(v);
        }
    }

    void ClearLit()
    {
        foreach (var v in lit)
        {
            v.RemoveFromClassList("cmp");
            v.RemoveFromClassList("swap");
            v.RemoveFromClassList("write");
        }
        lit.Clear();
    }

    // Kitaplari hedef konumlarina dogru kaydirir; hiz yuksekse dogrudan yerine koyar.
    public void Animate(float dt, bool snap)
    {
        float t = snap ? 1f : Mathf.Min(1f, dt * 18f);
        foreach (var kv in targetX)
        {
            if (!curX.TryGetValue(kv.Key, out float x)) continue;
            float nx = x + (kv.Value - x) * t;
            if (Mathf.Abs(nx - kv.Value) < 0.3f) nx = kv.Value;
            if (!Mathf.Approximately(nx, x))
            {
                curX[kv.Key] = nx;
                views[kv.Key].style.left = nx;
            }
        }
    }

    public void RefreshTexts()
    {
        countersLabel.text = "karşılaştırma " + MainUI.Fmt(cmp) + " · " + MoveName + " " + MainUI.Fmt(mov)
                             + " · adım " + MainUI.Fmt(idx) + "/" + MainUI.Fmt(steps.Length);
        float pct = steps.Length == 0 ? 100f : 100f * idx / steps.Length;
        progressFill.style.width = Length.Percent(pct);
        captionLabel.text = caption;
        doneChip.style.display = (Done && idx > 0) ? DisplayStyle.Flex : DisplayStyle.None;
    }

    static Color Hex(string h)
    {
        ColorUtility.TryParseHtmlString(h, out var c);
        return c;
    }
}
