using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

// Ana arayuz: UXML ve USS'i yukler, sekmeleri yonetir, ust durum yazisini
// ve alt bilgi cubugunu gunceller. Paneller ileride TabChanged olayini dinleyecek.
[RequireComponent(typeof(UIDocument))]
public class MainUI : MonoBehaviour
{
    public static MainUI Instance { get; private set; }
    public static readonly CultureInfo TR = new CultureInfo("tr-TR");

    static readonly string[] TabIds = { "search", "sort", "suggest", "schedule", "perf" };

    public string CurrentTab { get; private set; }
    public event Action<string> TabChanged;
    public VisualElement Root { get; private set; }

    Label statusText;
    VisualElement statusDot;
    VisualElement footerStats;
    Label footerNote;
    readonly Dictionary<string, Button> tabs = new Dictionary<string, Button>();
    readonly Dictionary<string, VisualElement> panels = new Dictionary<string, VisualElement>();
    readonly Dictionary<string, PanelBase> panelImpls = new Dictionary<string, PanelBase>();

    void Awake()
    {
        Instance = this;
    }

    void OnEnable()
    {
        var doc = GetComponent<UIDocument>();

        // Tasarim 1280x720'ye gore yapildi; her ekran boyutunda ayni oranda olceklenir.
        if (doc.panelSettings != null)
        {
            doc.panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            doc.panelSettings.referenceResolution = new Vector2Int(1280, 720);
            doc.panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            doc.panelSettings.match = 0.5f;
        }

        Root = doc.rootVisualElement;
        Root.Clear();

        var tree = Resources.Load<VisualTreeAsset>("UI/Main");
        var sheet = Resources.Load<StyleSheet>("UI/Theme");
        if (tree == null || sheet == null)
        {
            Debug.LogError("Resources/UI/Main.uxml ya da Resources/UI/Theme.uss bulunamadi");
            return;
        }
        tree.CloneTree(Root);
        Root.styleSheets.Add(sheet);

        statusText = Root.Q<Label>("status-text");
        statusDot = Root.Q("status-dot");
        footerStats = Root.Q("footer-stats");
        footerNote = Root.Q<Label>("footer-note");

        tabs.Clear();
        panels.Clear();
        foreach (var id in TabIds)
        {
            string tabId = id;
            tabs[tabId] = Root.Q<Button>("tab-" + tabId);
            panels[tabId] = Root.Q("panel-" + tabId);
            tabs[tabId].clicked += () => ShowTab(tabId);
        }

        Root.Q<Button>("btn-quit").clicked += Quit;

        ShowTab("search");
    }

    // Uygulamayi kapatir; Unity icinde calisirken Play modunu durdurur.
    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // Paneller Start'ta kurulur: bu noktada Bootstrap kitaplari yuklemis olur.
    void Start()
    {
        RefreshStatus();
        if (Root == null || !Bootstrap.Ready) return;

        panelImpls["search"] = new SearchPanel();
        panelImpls["sort"] = new SortPanel();
        panelImpls["suggest"] = new SuggestPanel();
        panelImpls["schedule"] = new SchedulePanel();
        panelImpls["perf"] = new PerfPanel();

        foreach (var kv in panelImpls) kv.Value.Build(panels[kv.Key]);
        ShowTab(CurrentTab);
    }

    void Update()
    {
        if (CurrentTab != null && panelImpls.TryGetValue(CurrentTab, out var p))
            p.Tick(Time.unscaledDeltaTime);
    }

    public void RefreshStatus()
    {
        if (statusText == null) return;
        if (Bootstrap.Ready)
            statusText.text = "algo.dll · " + Fmt(Bootstrap.Books.Length) + " kitap yüklendi";
        else
            statusText.text = Bootstrap.Status;
        statusDot.EnableInClassList("err", !Bootstrap.Ready);
    }

    public void ShowTab(string id)
    {
        foreach (var tabId in TabIds)
        {
            bool on = tabId == id;
            panels[tabId].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            tabs[tabId].EnableInClassList("on", on);
        }
        CurrentTab = id;
        SetFooter(null, "Bu panel hazırlanıyor");
        if (panelImpls.TryGetValue(id, out var p)) p.OnShow();
        TabChanged?.Invoke(id);
    }

    // Deney calisirken diger sekmelere gecisi kapatir: C tarafi ayni anda tek cagri kabul eder.
    public void SetBusy(bool busy)
    {
        foreach (var kv in tabs) kv.Value.SetEnabled(!busy || kv.Key == CurrentTab);
    }

    // Alt cubuk: (baslik, deger) ciftleri soldan saga, not en sagda.
    public void SetFooter(IList<(string label, string value)> stats, string note)
    {
        if (footerStats == null) return;
        footerStats.Clear();
        if (stats != null)
        {
            foreach (var (label, value) in stats)
            {
                var box = new VisualElement();
                box.AddToClassList("stat");
                var l = new Label(label);
                l.AddToClassList("stat-label");
                var v = new Label(value);
                v.AddToClassList("stat-value");
                box.Add(l);
                box.Add(v);
                footerStats.Add(box);
            }
        }
        footerNote.text = note ?? "";
    }

    // Sayilari Turkce bicimde yazar: 50000 -> "50.000"
    public static string Fmt(long n) => n.ToString("N0", TR);
}
