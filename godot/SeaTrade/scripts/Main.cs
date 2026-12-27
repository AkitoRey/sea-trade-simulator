using Godot;
using SeaTradeSimulator;

namespace SeaTrade;

/// <summary>Корень игры: вода на заднем плане, камера, переключение «меню ↔ карта».</summary>
public partial class Main : Node2D
{
	private Camera2D _camera;
	private ShaderMaterial _water;
	private StartMenu _menu;
	private MapScreen _map;
	private float _time;

	public override void _Ready()
	{
		// вода на заднем плане (шейдер привязан к миру через камеру)
		CanvasLayer back = new() { Layer = -10 };
		AddChild(back);
		_water = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/water.gdshader") };
		ColorRect rect = new() { Color = Colors.White, MouseFilter = Control.MouseFilterEnum.Ignore };
		rect.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		rect.Material = _water;
		back.AddChild(rect);

		_camera = new Camera2D();
		AddChild(_camera);
		_camera.MakeCurrent();

		ShowMenu();
	}

	public override void _Process(double delta)
	{
		_time += (float)delta;

		// в меню камера медленно плывёт над морем
		if (_map == null)
		{
			_camera.Position = new Vector2(_time * 18f, Mathf.Sin(_time * 0.2f) * 60f);
		}

		_water.SetShaderParameter("cam_pos", _camera.GetScreenCenterPosition());
		_water.SetShaderParameter("zoom", _camera.Zoom.X);
		_water.SetShaderParameter("view_size", GetViewportRect().Size);
	}

	private void ShowMenu()
	{
		if (_map != null)
		{
			_map.QueueFree();
			_map = null;
		}
		_camera.Zoom = Vector2.One;
		_menu = new StartMenu();
		_menu.StartRequested += OnStartRequested;
		AddChild(_menu);
	}

	private void OnStartRequested(ShipKind kind, string shipName, string captainName, Difficulty level, bool tutorial)
	{
		_menu.QueueFree();
		_menu = null;

		var game = new GameEngine();
		game.StartNewGame(kind, shipName, captainName, level);
		if (tutorial) game.StartTutorial();

		_map = new MapScreen();
		_map.Setup(game, _camera, ShowMenu);
		AddChild(_map);
	}
}
