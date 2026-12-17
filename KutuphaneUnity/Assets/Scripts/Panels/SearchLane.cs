using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Bir arama algoritmasinin rafi. Kitaplar ISBN'e gore sirali ve yerinden oynamaz;
// RANGE (lo, hi) adimi aralik disini soldurur, PROBE (konum) bakilan kitabi isaretler.
public class SearchLane
{
    static readonly Color[] Palette =
    {
        Hex("#8C5A3C"), Hex("#3F6E8C"), Hex("#7A4E7E"),
        Hex("#4E7A55"), Hex("#A8833E"), Hex("#5E6573")
    };

    public readonly int Algo;
    public readonly string Name;
    public AlgoNative.Stats Stats;
    public int Result { get; private set; } = -1;
    public int Probes { get; private set; }
    public bool Done => idx >= steps.Length;

    readonly VisualElement card, shelf;
    float shelfH = 70f;
    readonly Label probesLabel, chip, captionLabel;
    readonly Action<int> onHover;
    readonly List<VisualElement> books = new List<VisualElement>();

    AlgoNative.Step[] steps = new AlgoNative.Step[0];
    int idx, lo, hi, current = -1;
    string caption = "";

    public SearchLane(VisualElement card, string title, string tag, int algo, Action<int> onHover)
    {
        Algo = algo;
        Name = title;
        this.card = card;
        this.onHover = onHover;
        card.Clear();

        var head = UIx.Box("lane-head");
        head.Add(UIx.Label(title, "lane-title"));
        head.Add(UIx.Label(tag, "tag"));
        head.Add(UIx.Box("spacer"));
        probesLabel = UIx.Label("", "counters");
        head.Add(probesLabel);
        chip = UIx.Label("", "chip-run");
        head.Add(chip);
        card.Add(head);

        shelf = UIx.Box("search-shelf");
        shelf.RegisterCallback<GeometryChangedEvent>(_ => Layout());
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
        for (int i = 0; i < books.Count; i++) books[i].style.height = BookHeight(i, books.Count);
    }

    float BookHeight(int i, int n) => 12f + i * (shelfH - 20f) / Mathf.Max(1, n - 1);

    public void Setup(int[] order, AlgoNative.Step[] newSteps, int result, AlgoNative.Stats stats)
    {
        shelf.Clear();
        books.Clear();
        int n = order.Length;
        for (int i = 0; i < n; i++)
        {
            var v = UIx.Box("sbook");
            v.style.height = BookHeight(i, n);
            v.style.backgroundColor = Palette[Mathf.Abs(Bootstrap.Books[order[i]].shelf) % Palette.Length];
            int book = order[i];
            v.RegisterCallback<PointerEnterEvent>(_ => onHover(book));
            shelf.Add(v);
            books.Add(v);
        }

        steps = newSteps;
        Stats = stats;
        Result = result;
        idx = 0;
        Probes = 0;
        lo = 0;
        hi = n - 1;
        current = -1;
        caption = "Başlamak için \"Üçünü birlikte başlat\"a bas.";
        Layout();
        ApplyVisuals();
        RefreshTexts();
    }

    void Layout()
    {
        int n = books.Count;
        float w = shelf.resolvedStyle.width;
        if (n == 0 || float.IsNaN(w) || w <= 0f) return;
        float gap = 3f;
        float bw = Mathf.Min(14f, (w - gap * (n - 1)) / n);
        for (int i = 0; i < n; i++)
        {
            books[i].style.width = bw;
            books[i].style.marginRight = i == n - 1 ? 0f : gap;
        }
    }

    public void StepOnce()
    {
        if (Done) return;
        var s = steps[idx++];
        if (s.type == AlgoNative.STEP_RANGE)
        {
            lo = s.a;
            hi = s.b;
        }
        else if (s.type == AlgoNative.STEP_PROBE)
        {
            Probes++;
            current = s.a;
            caption = Algo == AlgoNative.SEARCH_LINEAR
                ? "Baştan sırayla bakıyor: " + (current + 1) + ". kitap kontrol ediliyor"
                : Algo == AlgoNative.SEARCH_JUMP && hi < books.Count - 1
                ? "Blok içinde tek tek bakıyor: " + (current + 1) + ". kitap"
                : Algo == AlgoNative.SEARCH_JUMP
                ? "Blok sonuna atladı: " + (current + 1) + ". kitap"
                : Algo == AlgoNative.SEARCH_EXP && hi == books.Count - 1
                ? "Aralığı ikiye katlıyor: " + (current + 1) + ". kitaba bakılıyor"
                : "Aralık " + (lo + 1) + "–" + (hi + 1) + ", " + (current + 1) + ". kitaba bakılıyor";
        }

        if (Done)
        {
            caption = Result >= 0
                ? Probes + " bakışta " + (Result + 1) + ". kitap bulundu"
                : Probes + " bakış sonunda bulunamadı";
        }
        ApplyVisuals();
    }

    void ApplyVisuals()
    {
        bool linear = Algo == AlgoNative.SEARCH_LINEAR;
        for (int i = 0; i < books.Count; i++)
        {
            bool dim = idx > 0 && (linear ? i < current : (i < lo || i > hi));
            bool found = Done && idx > 0 && i == Result;
            bool probe = !found && i == current && !(Done && Result < 0 && !linear);
            books[i].EnableInClassList("dim", dim && !found && !probe);
            books[i].EnableInClassList("probe", probe);
            books[i].EnableInClassList("found", found);
        }
    }

    public void RefreshTexts()
    {
        probesLabel.text = "bakış " + Probes;
        captionLabel.text = caption;

        chip.RemoveFromClassList("chip-run");
        chip.RemoveFromClassList("chip-done");
        chip.RemoveFromClassList("chip-miss");
        if (idx == 0)
        {
            chip.style.display = DisplayStyle.None;
            return;
        }
        chip.style.display = DisplayStyle.Flex;
        if (!Done) { chip.text = "aranıyor"; chip.AddToClassList("chip-run"); }
        else if (Result >= 0) { chip.text = "bulundu"; chip.AddToClassList("chip-done"); }
        else { chip.text = "bulunamadı"; chip.AddToClassList("chip-miss"); }
    }

    static Color Hex(string h)
    {
        ColorUtility.TryParseHtmlString(h, out var c);
        return c;
    }
}
