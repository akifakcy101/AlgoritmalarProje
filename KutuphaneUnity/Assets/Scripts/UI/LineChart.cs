using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Basit cizgi grafigi: her algoritma bir seri, x ekseni veri boyutlari.
// Cizim UI Toolkit'in Painter2D'si ile yapilir; eksen yazilari Label olarak eklenir.
public class LineChart : VisualElement
{
    public struct Series
    {
        public string name;
        public Color color;
        public double[] values;   // NaN = olculmedi
    }

    const float PadL = 74f, PadR = 18f, PadT = 10f, PadB = 26f;
    static readonly Color GridColor = new Color(0.145f, 0.165f, 0.204f);
    static readonly Color AxisColor = new Color(0.165f, 0.184f, 0.227f);

    readonly List<Series> series = new List<Series>();
    string[] xLabels = new string[0];
    bool logScale;
    Func<double, string> format = v => v.ToString("0.###");
    readonly VisualElement labelLayer;
    readonly List<double> ticks = new List<double>();
    double yMin, yMax;

    public LineChart()
    {
        style.flexGrow = 1;
        generateVisualContent += Draw;
        labelLayer = new VisualElement { pickingMode = PickingMode.Ignore };
        labelLayer.style.position = Position.Absolute;
        labelLayer.style.left = 0;
        labelLayer.style.top = 0;
        labelLayer.style.right = 0;
        labelLayer.style.bottom = 0;
        Add(labelLayer);
        RegisterCallback<GeometryChangedEvent>(_ => Rebuild());
    }

    public void SetData(List<Series> data, string[] xs, bool log, Func<double, string> fmt)
    {
        series.Clear();
        series.AddRange(data);
        xLabels = xs;
        logScale = log;
        format = fmt;
        Rebuild();
    }

    float W => contentRect.width;
    float H => contentRect.height;
    float PlotH => H - PadT - PadB;

    float X(int i)
    {
        int n = xLabels.Length;
        float w = W - PadL - PadR;
        return n <= 1 ? PadL + w / 2f : PadL + w * i / (n - 1f);
    }

    float Y(double v)
    {
        double t = logScale
            ? (Math.Log10(v) - yMin) / (yMax - yMin)
            : (v - yMin) / (yMax - yMin);
        return PadT + PlotH * (1f - (float)t);
    }

    bool Usable(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && (!logScale || v > 0);

    // Eksen araligini ve cizgileri hesaplar, eksen yazilarini yeniden yerlestirir.
    void Rebuild()
    {
        labelLayer.Clear();
        ticks.Clear();
        if (float.IsNaN(W) || W <= 0 || H <= 0) return;

        double max = 0, minPos = double.MaxValue;
        foreach (var s in series)
            foreach (var v in s.values)
            {
                if (!Usable(v)) continue;
                if (v > max) max = v;
                if (v > 0 && v < minPos) minPos = v;
            }

        if (logScale)
        {
            if (max <= 0) { yMin = 0; yMax = 1; }
            else
            {
                yMin = Math.Floor(Math.Log10(minPos));
                yMax = Math.Ceiling(Math.Log10(max));
                if (yMax <= yMin) yMax = yMin + 1;
            }
            for (double e = yMin; e <= yMax + 1e-9; e++) ticks.Add(Math.Pow(10, e));
        }
        else
        {
            yMin = 0;
            yMax = max > 0 ? NiceCeil(max) : 1;
            for (int k = 0; k <= 4; k++) ticks.Add(yMax * k / 4.0);
        }

        foreach (var t in ticks)
        {
            var l = new Label(format(t));
            l.AddToClassList("chart-axis");
            l.style.left = 0;
            l.style.width = PadL - 10;
            l.style.unityTextAlign = TextAnchor.MiddleRight;
            l.style.top = Y(t) - 8;
            labelLayer.Add(l);
        }
        for (int i = 0; i < xLabels.Length; i++)
        {
            var l = new Label(xLabels[i]);
            l.AddToClassList("chart-axis");
            l.style.left = X(i) - 40;
            l.style.width = 80;
            l.style.unityTextAlign = TextAnchor.MiddleCenter;
            l.style.top = PadT + PlotH + 6;
            labelLayer.Add(l);
        }
        MarkDirtyRepaint();
    }

    static double NiceCeil(double v)
    {
        double e = Math.Pow(10, Math.Floor(Math.Log10(v)));
        double f = v / e;
        double nf = f <= 1 ? 1 : f <= 2 ? 2 : f <= 2.5 ? 2.5 : f <= 5 ? 5 : 10;
        return nf * e;
    }

    void Draw(MeshGenerationContext mgc)
    {
        if (ticks.Count == 0 || W <= 0 || H <= 0) return;
        var p = mgc.painter2D;

        p.lineWidth = 1f;
        foreach (var t in ticks)
        {
            float y = Y(t);
            p.strokeColor = t == ticks[0] ? AxisColor : GridColor;
            p.BeginPath();
            p.MoveTo(new Vector2(PadL, y));
            p.LineTo(new Vector2(W - PadR, y));
            p.Stroke();
        }

        foreach (var s in series)
        {
            p.strokeColor = s.color;
            p.lineWidth = 2.5f;
            p.lineJoin = LineJoin.Round;
            bool open = false;
            for (int i = 0; i < s.values.Length && i < xLabels.Length; i++)
            {
                if (!Usable(s.values[i])) { if (open) { p.Stroke(); open = false; } continue; }
                var pt = new Vector2(X(i), Y(s.values[i]));
                if (!open) { p.BeginPath(); p.MoveTo(pt); open = true; }
                else p.LineTo(pt);
            }
            if (open) p.Stroke();

            p.fillColor = s.color;
            for (int i = 0; i < s.values.Length && i < xLabels.Length; i++)
            {
                if (!Usable(s.values[i])) continue;
                p.BeginPath();
                p.Arc(new Vector2(X(i), Y(s.values[i])), 4f, Angle.Degrees(0f), Angle.Degrees(360f));
                p.Fill();
            }
        }
    }
}
