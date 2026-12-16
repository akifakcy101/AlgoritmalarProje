using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

// Kucuk arayuz yardimcilari.
public static class UIx
{
    // host icine yan yana dugmeler koyar; secili olani "on" sinifiyla isaretler.
    public static void Segmented(VisualElement host, string[] labels, int selected, Action<int> onChange)
    {
        host.Clear();
        var buttons = new List<Button>();
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            var b = new Button { text = labels[i] };
            b.AddToClassList("seg-btn");
            b.EnableInClassList("on", i == selected);
            b.clicked += () =>
            {
                foreach (var x in buttons) x.EnableInClassList("on", x == b);
                onChange(index);
            };
            buttons.Add(b);
            host.Add(b);
        }
    }

    public static Label Label(string text, params string[] classes)
    {
        var l = new Label(text);
        foreach (var c in classes) l.AddToClassList(c);
        return l;
    }

    public static VisualElement Box(params string[] classes)
    {
        var v = new VisualElement();
        foreach (var c in classes) v.AddToClassList(c);
        return v;
    }
}
