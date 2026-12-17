using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Arama ve siralama algoritmalarinin ortak bilgileri: ad, etiket, renk, aciklama,
// karmasiklik. Siralari C'deki SEARCH_* ve SORT_* sabitleriyle aynidir.
public static class AlgoInfo
{
    public class Def
    {
        public string name, tag, desc;
        public string best, avg, worst, mem;
        public string extraLabel, extraValue;
        public bool writes;          // true: eleman kaydirarak yazar (WRITE), false: swap yapar
        public bool quadratic;       // O(n^2): buyuk n'de yavas
    }

    public static readonly Color[] Palette =
    {
        Hex("#6EA0FF"), Hex("#F0B24A"), Hex("#5CC98F"), Hex("#E07AB8"),
        Hex("#A98BFF"), Hex("#4FC6D8"), Hex("#F08C66")
    };

    public static readonly Def[] Search =
    {
        new Def { name = "Linear", tag = "kaba kuvvet",
            desc = "Baştan sona kitaplara tek tek bakar. Dizinin sıralı olması gerekmez ama büyük katalogda çok yavaştır.",
            best = "O(1)", avg = "O(n)", worst = "O(n)", mem = "O(1)", extraLabel = "Ön koşul", extraValue = "yok" },
        new Def { name = "Binary", tag = "böl ve yönet",
            desc = "Ortadaki kitaba bakar; aranan ISBN küçükse sol yarıda, büyükse sağ yarıda devam eder. Her adımda aralık yarıya iner.",
            best = "O(1)", avg = "O(log n)", worst = "O(log n)", mem = "O(1)", extraLabel = "Ön koşul", extraValue = "sıralı dizi" },
        new Def { name = "Interpolation", tag = "değerden tahmin",
            desc = "ISBN değerine bakarak kitabın konumunu tahmin eder. ISBN'ler düzgün dağılmışsa birkaç bakışta bulur, çarpık dağılımda yavaşlar.",
            best = "O(1)", avg = "O(log log n)", worst = "O(n)", mem = "O(1)", extraLabel = "Ön koşul", extraValue = "sıralı dizi" },
        new Def { name = "Jump", tag = "blok atlama",
            desc = "√n büyüklüğünde bloklarla ileri atlar. Aranan ISBN'i geçen bloğu bulunca o bloğun içinde tek tek bakar.",
            best = "O(1)", avg = "O(√n)", worst = "O(√n)", mem = "O(1)", extraLabel = "Ön koşul", extraValue = "sıralı dizi" },
        new Def { name = "Exponential", tag = "üstel aralık",
            desc = "1, 2, 4, 8… konumlarına bakarak aranan ISBN'i içeren aralığı bulur, sonra o aralıkta Binary Search yapar. Aranan başa yakınsa çok hızlıdır.",
            best = "O(1)", avg = "O(log i)", worst = "O(log n)", mem = "O(1)", extraLabel = "Ön koşul", extraValue = "sıralı dizi" }
    };

    public static readonly Def[] Sort =
    {
        new Def { name = "Merge", tag = "böl ve yönet", writes = true,
            desc = "Rafı ikiye böler, her yarıyı ayrı sıralar, sonra sıralı yarıları tek rafta birleştirir. Birleştirmede yardımcı bir dizi kullanır.",
            best = "O(n log n)", avg = "O(n log n)", worst = "O(n log n)", mem = "O(n)", extraLabel = "Kararlı", extraValue = "evet" },
        new Def { name = "Quick", tag = "median-of-three",
            desc = "Pivot seçer (ilk, orta ve son kitabın ortancası); küçükleri sola, büyükleri sağa atar ve iki tarafı ayrı sıralar.",
            best = "O(n log n)", avg = "O(n log n)", worst = "O(n²)", mem = "O(log n)", extraLabel = "Kararlı", extraValue = "hayır" },
        new Def { name = "Bubble", tag = "komşu değişimi", quadratic = true,
            desc = "Yan yana iki kitabı karşılaştırır, büyüğü sağa taşır. Bir turda hiç yer değiştirme olmazsa sıralama biter.",
            best = "O(n)", avg = "O(n²)", worst = "O(n²)", mem = "O(1)", extraLabel = "Kararlı", extraValue = "evet" },
        new Def { name = "Selection", tag = "en küçüğü seç", quadratic = true,
            desc = "Her turda kalan kitapların en küçüğünü bulup başa koyar. Çok karşılaştırma yapar ama en fazla n-1 swap yapar.",
            best = "O(n²)", avg = "O(n²)", worst = "O(n²)", mem = "O(1)", extraLabel = "Kararlı", extraValue = "hayır" },
        new Def { name = "Insertion", tag = "yerine kaydır", writes = true, quadratic = true,
            desc = "Her kitabı soldaki sıralı kısımda yerine kaydırarak yerleştirir. Neredeyse sıralı rafta çok hızlıdır.",
            best = "O(n)", avg = "O(n²)", worst = "O(n²)", mem = "O(1)", extraLabel = "Kararlı", extraValue = "evet" },
        new Def { name = "Shell", tag = "aralıklı insertion", writes = true,
            desc = "Insertion Sort'u önce uzak aralıklarla (… 13, 4, 1) uygular. Kitaplar yerlerine daha az adımda yaklaşır.",
            best = "O(n log n)", avg = "~ O(n^1.25)", worst = "O(n^1.5)", mem = "O(1)", extraLabel = "Kararlı", extraValue = "hayır" },
        new Def { name = "Heap", tag = "yığın", 
            desc = "Kitaplardan bir max-heap kurar; en büyüğü rafın sonuna taşıyıp heap'i küçültür. Ek dizi kullanmaz.",
            best = "O(n log n)", avg = "O(n log n)", worst = "O(n log n)", mem = "O(1)", extraLabel = "Kararlı", extraValue = "hayır" }
    };

    // Tek algoritma modundaki bilgi karti.
    public static void BuildCard(VisualElement host, Def d, Color color, string suffix)
    {
        host.Clear();
        var row = UIx.Box("info-row");

        var left = UIx.Box("info-left");
        var title = UIx.Box("lane-head");
        var dot = UIx.Box("info-dot");
        dot.style.backgroundColor = color;
        title.Add(dot);
        title.Add(UIx.Label(d.name + suffix, "lane-title"));
        title.Add(UIx.Label(d.tag, "tag"));
        left.Add(title);
        left.Add(UIx.Label(d.desc, "info-desc"));
        row.Add(left);

        var right = UIx.Box("info-right");
        var items = new List<(string, string)>
        {
            ("En iyi", d.best), ("Ortalama", d.avg), ("En kötü", d.worst),
            ("Ek bellek", d.mem), (d.extraLabel, d.extraValue)
        };
        foreach (var (k, v) in items)
        {
            var r = UIx.Box("info-item");
            r.Add(UIx.Label(k, "muted", "small", "info-key"));
            r.Add(UIx.Label(v, "info-val"));
            right.Add(r);
        }
        row.Add(right);
        host.Add(row);
    }

    static Color Hex(string h)
    {
        ColorUtility.TryParseHtmlString(h, out var c);
        return c;
    }
}
