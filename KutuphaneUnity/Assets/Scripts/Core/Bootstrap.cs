using System;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;

// Acilista DLL baglantisini test eder, books.csv'yi C tarafina yukletir
// ve kitaplari diger scriptler icin bir kez C# dizisine alir.
public class Bootstrap : MonoBehaviour
{
    public static Bootstrap Instance { get; private set; }
    public static AlgoNative.Book[] Books { get; private set; }
    public static bool Ready { get; private set; }
    public static string Status { get; private set; } = "Yukleniyor...";

    void Awake()
    {
        if (Instance != null) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        Load();
    }

    void Load()
    {
        try
        {
            int sb = Marshal.SizeOf(typeof(AlgoNative.Book));
            int ss = Marshal.SizeOf(typeof(AlgoNative.Stats));
            int sp = Marshal.SizeOf(typeof(AlgoNative.Step));
            int sr = Marshal.SizeOf(typeof(AlgoNative.Request));
            if (sb != 128 || ss != 48 || sp != 12 || sr != 16)
            {
                Fail($"Yapi boyutlari uyusmuyor: Book={sb} Stats={ss} Step={sp} Request={sr}");
                return;
            }

            int ping = AlgoNative.algo_ping();
            if (ping != 42) { Fail("algo_ping() 42 yerine " + ping + " dondu"); return; }

            string path = Path.Combine(Application.streamingAssetsPath, "books.csv");
            if (!File.Exists(path)) { Fail("books.csv bulunamadi: " + path); return; }

            var sw = System.Diagnostics.Stopwatch.StartNew();
            int n = AlgoNative.algo_load_books(path);
            if (n <= 0) { Fail("algo_load_books -1 dondu. Yol: " + path); return; }

            Books = new AlgoNative.Book[n];
            for (int i = 0; i < n; i++) AlgoNative.algo_get_book(i, out Books[i]);
            sw.Stop();

            Ready = true;
            Status = $"algo.dll baglandi · {n} kitap yuklendi ({sw.ElapsedMilliseconds} ms)";
            Debug.Log(Status + "\nIlk kitap: " + Books[0].title + " / " + Books[0].author + " / " + Books[0].year);
        }
        catch (DllNotFoundException e) { Fail("algo.dll bulunamadi: " + e.Message); }
        catch (EntryPointNotFoundException e) { Fail("DLL'de fonksiyon bulunamadi: " + e.Message); }
    }

    void Fail(string message)
    {
        Status = "HATA: " + message;
        Debug.LogError(Status);
    }

    void OnApplicationQuit()
    {
        if (Ready) AlgoNative.algo_unload();
    }

    // Gecici test gostergesi; arayuz kurulunca ust cubuga tasinacak.
    void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 22 };
        style.normal.textColor = Ready ? Color.green : Color.red;
        GUI.Label(new Rect(20, 20, 1400, 40), Status, style);
    }
}
