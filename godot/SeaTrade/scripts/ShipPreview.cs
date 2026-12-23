using Godot;
using SeaTradeSimulator;

namespace SeaTrade;

/// <summary>Покачивающийся кораблик в карточке выбора судна.</summary>
public partial class ShipPreview : Control
{
    public ShipKind Kind = ShipKind.Frigate;
    public float PreviewScale = 1.5f;

    private ShipArt.Look _look;
    private float _time;

    public override void _Ready()
    {
        _look = ShipArt.For(Kind);
        CustomMinimumSize = new Vector2(240, 120);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Process(double delta)
    {
        _time += (float)delta;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_look == null) return;
        Vector2 center = Size / 2f + new Vector2(0f, Mathf.Sin(_time * 1.5f) * 3f);
        DrawSetTransform(center, -0.25f + Mathf.Sin(_time) * 0.03f, new Vector2(PreviewScale, PreviewScale));
        ShipArt.Draw(this, _look, 0.3f, _time, 0.1f, new Vector2(6f, 9f));
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
}
