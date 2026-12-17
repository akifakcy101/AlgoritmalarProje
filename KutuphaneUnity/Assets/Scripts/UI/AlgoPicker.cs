using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

// "Tek algoritma / Karsilastir" secici. Tek modda bir algoritma secilir;
// karsilastirmada en az 2, en fazla 3 algoritma secilebilir.
public class AlgoPicker
{
    public const int MinCompare = 2, MaxCompare = 3;

    public bool Compare { get; private set; }
    public List<int> Selected => Compare ? new List<int>(multi) : new List<int> { single };

    readonly AlgoInfo.Def[] defs;
    readonly VisualElement chipsHost;
    readonly Label title, hint;
    readonly Action onChanged;
    readonly List<Button> chips = new List<Button>();
    readonly List<int> multi;
    int single;
    string warning = "";

    public AlgoPicker(VisualElement modeHost, VisualElement chipsHost, Label title, Label hint,
                      AlgoInfo.Def[] defs, int defaultSingle, int[] defaultCompare, Action onChanged)
    {
        this.defs = defs;
        this.chipsHost = chipsHost;
        this.title = title;
        this.hint = hint;
        this.onChanged = onChanged;
        single = defaultSingle;
        multi = new List<int>(defaultCompare);

        UIx.Segmented(modeHost, new[] { "Tek algoritma", "Karşılaştır" }, 0, i =>
        {
            Compare = i == 1;
            warning = "";
            Refresh();
            onChanged();
        });
        BuildChips();
        Refresh();
    }

    void BuildChips()
    {
        chipsHost.Clear();
        chips.Clear();
        for (int i = 0; i < defs.Length; i++)
        {
            int a = i;
            var b = new Button();
            b.AddToClassList("chip");
            var inner = UIx.Box("chip-inner");
            var dot = UIx.Box("chip-dot");
            dot.style.backgroundColor = AlgoInfo.Palette[a];
            inner.Add(dot);
            inner.Add(new Label(defs[a].name));
            b.Add(inner);
            b.clicked += () => Toggle(a);
            chips.Add(b);
            chipsHost.Add(b);
        }
    }

    void Toggle(int a)
    {
        warning = "";
        if (!Compare)
        {
            if (single == a) return;
            single = a;
        }
        else if (multi.Contains(a))
        {
            if (multi.Count <= MinCompare) { warning = "En az " + MinCompare + " algoritma"; Refresh(); return; }
            multi.Remove(a);
        }
        else
        {
            if (multi.Count >= MaxCompare) { warning = "En fazla " + MaxCompare + " algoritma"; Refresh(); return; }
            multi.Add(a);
            multi.Sort();
        }
        Refresh();
        onChanged();
    }

    void Refresh()
    {
        for (int i = 0; i < chips.Count; i++)
            chips[i].EnableInClassList("on", Compare ? multi.Contains(i) : i == single);
        title.text = Compare ? "ALGORİTMALAR" : "ALGORİTMA";
        hint.text = warning != "" ? warning : Compare ? multi.Count + " seçili · 2–3" : "";
        hint.EnableInClassList("warn", warning != "");
    }
}
