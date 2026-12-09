using Godot;

namespace SeaTrade;

/// <summary>Главная сцена: вода, корабль, камера, подсказка. Всё собирается кодом.</summary>
public partial class Main : Node2D
{
	private Ship _ship;
	private Camera2D _camera;
	private ShaderMaterial _water;
	private float _zoomTarget = 1f;

	public override void _Ready()
	{
		// вода на заднем плане
		CanvasLayer back = new() { Layer = -10 };
		AddChild(back);
		_water = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/water.gdshader") };
		ColorRect rect = new() { Color = Colors.White, MouseFilter = Control.MouseFilterEnum.Ignore };
		rect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		rect.Material = _water;
		back.AddChild(rect);

		// корабль и камера
		_ship = new Ship();
		AddChild(_ship);

		_camera = new Camera2D { PositionSmoothingEnabled = true, PositionSmoothingSpeed = 5f };
		AddChild(_camera);
		_camera.MakeCurrent();

		// подсказка
		CanvasLayer hud = new() { Layer = 10 };
		AddChild(hud);
		Label hint = new() { Text = "ЛКМ — плыть в точку    Колесо мыши — масштаб", Position = new Vector2(16f, 12f) };
		hint.AddThemeFontSizeOverride("font_size", 18);
		hint.AddThemeColorOverride("font_shadow_color", new Color(0f, 0f, 0f, 0.7f));
		hint.AddThemeConstantOverride("shadow_offset_x", 2);
		hint.AddThemeConstantOverride("shadow_offset_y", 2);
		hud.AddChild(hint);
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_camera.GlobalPosition = _ship.GlobalPosition;

		Vector2 z = new(_zoomTarget, _zoomTarget);
		_camera.Zoom = _camera.Zoom.Lerp(z, 1f - Mathf.Exp(-8f * dt));

		_water.SetShaderParameter("cam_pos", _camera.GetScreenCenterPosition());
		_water.SetShaderParameter("zoom", _camera.Zoom.X);
		_water.SetShaderParameter("view_size", GetViewportRect().Size);

		QueueRedraw();
	}

	public override void _UnhandledInput(InputEvent e)
	{
		if (e is InputEventMouseButton { Pressed: true } mb)
		{
			if (mb.ButtonIndex == MouseButton.Left)
				_ship.SailTo(GetGlobalMousePosition());
			else if (mb.ButtonIndex == MouseButton.WheelUp)
				_zoomTarget = Mathf.Clamp(_zoomTarget * 1.1f, 0.5f, 2.5f);
			else if (mb.ButtonIndex == MouseButton.WheelDown)
				_zoomTarget = Mathf.Clamp(_zoomTarget / 1.1f, 0.5f, 2.5f);
		}
	}

	// маркер цели: пульсирующее кольцо на воде
	public override void _Draw()
	{
		if (_ship?.Target is Vector2 t)
		{
			float pulse = 0.5f + 0.5f * Mathf.Sin(Time.GetTicksMsec() / 1000f * 5f);
			DrawArc(t, 12f + 4f * pulse, 0f, Mathf.Tau, 32, new Color(1f, 0.9f, 0.4f, 0.9f), 2.5f, true);
			DrawCircle(t, 3f, new Color(1f, 0.9f, 0.4f, 0.9f));
		}
	}
}
