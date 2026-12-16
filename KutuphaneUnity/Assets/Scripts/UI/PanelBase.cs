using UnityEngine.UIElements;

// Her sekme paneli bundan turer. MainUI panelleri olusturur, gorunur oldugunda
// OnShow'u, her karede de gorunen panelin Tick'ini cagirir.
public abstract class PanelBase
{
    public abstract void Build(VisualElement host);
    public virtual void OnShow() { }
    public virtual void Tick(float dt) { }
}
