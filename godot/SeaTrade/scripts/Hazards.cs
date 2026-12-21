using Godot;

namespace SeaTrade;

/// <summary>Водяной смерч: воронка, грозовая туча, брызги, дождь и молнии. Виден заранее на пути корабля.</summary>
public partial class Tornado : Node2D
{
	private float _time;
	private float _flash;
	private float _nextFlash = 1.5f;
	private readonly RandomNumberGenerator _rng = new();
	private Vector2[] _bolt = System.Array.Empty<Vector2>();

	public override void _Ready() => _rng.Randomize();

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_time += dt;
		_nextFlash -= dt;
		_flash = Mathf.Max(0f, _flash - dt * 3f);
		if (_nextFlash <= 0f)
		{
			_nextFlash = _rng.RandfRange(1.2f, 3.5f);
			_flash = 1f;
			var pts = new Vector2[7];
			Vector2 p = new(_rng.RandfRange(-60f, 60f), -230f);
			for (int i = 0; i < pts.Length; i++)
			{
				pts[i] = p;
				p += new Vector2(_rng.RandfRange(-26f, 26f), 38f);
			}
			_bolt = pts;
		}
		QueueRedraw();
	}

	public override void _Draw()
	{
		// возмущённая вода у основания
		DrawSetTransform(Vector2.Zero, 0f, new Vector2(1f, 0.55f));
		DrawCircle(Vector2.Zero, 120f, new Color(0f, 0.08f, 0.16f, 0.22f));
		DrawCircle(Vector2.Zero, 80f, new Color(1f, 1f, 1f, 0.12f));
		for (int i = 0; i < 3; i++)
		{
			float a = _time * 3f + i * 2.1f;
			DrawArc(Vector2.Zero, 55f + i * 22f, a, a + 2.4f, 24, new Color(1f, 1f, 1f, 0.55f - i * 0.12f), 5f, true);
		}

		// воронка из эллипсов, снизу узкая, сверху широкая
		for (int i = 0; i <= 18; i++)
		{
			float t = i / 18f;
			DrawSetTransform(new Vector2(Mathf.Sin(_time * 2.6f + t * 5f) * 16f * t, -t * 250f), 0f, new Vector2(1f, 0.28f));
			float width = Mathf.Lerp(12f, 120f, Mathf.Pow(t, 1.5f));
			Color col = Color.FromHtml("d3d8de").Lerp(Color.FromHtml("4a525c"), t);
			DrawCircle(Vector2.Zero, width * 0.5f, new Color(col.R, col.G, col.B, 0.92f));
			float streak = Mathf.PosMod(_time * 2f + t * 3f, 1f);
			DrawArc(Vector2.Zero, width * 0.5f * (0.4f + 0.5f * streak), 0f, Mathf.Pi, 12, new Color(1f, 1f, 1f, 0.25f), 3f, true);
		}

		// грозовая туча
		DrawSetTransform(new Vector2(0f, -255f), 0f, new Vector2(1f, 0.5f));
		Color cloud = Color.FromHtml("39404a").Lerp(Colors.White, _flash * 0.5f);
		for (int i = 0; i < 9; i++)
		{
			float a = i / 9f * Mathf.Tau;
			DrawCircle(new Vector2(Mathf.Cos(a) * 78f, Mathf.Sin(a) * 40f), 56f + 12f * Mathf.Sin(i * 2.3f + _time * 0.6f), cloud);
		}
		DrawCircle(Vector2.Zero, 90f, cloud.Darkened(0.15f));

		// мусор и брызги вокруг воронки
		DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
		for (int i = 0; i < 12; i++)
		{
			float a = _time * (2.2f + i * 0.13f) + i * 1.7f;
			float h = (i * 0.083f + _time * 0.15f) % 1f;
			Vector2 p = new Vector2(Mathf.Cos(a) * (30f + 60f * h), -h * 220f + Mathf.Sin(a) * 10f);
			DrawRect(new Rect2(p, new Vector2(5f, 3f)), new Color(0.1f, 0.1f, 0.12f, 0.8f));
		}

		// дождь под тучей
		for (int i = 0; i < 28; i++)
		{
			float x = ((i * 53) % 220) - 110f;
			float y = -230f + ((i * 97 + _time * 380f) % 230f);
			DrawLine(new Vector2(x, y), new Vector2(x - 5f, y + 14f), new Color(0.8f, 0.9f, 1f, 0.35f), 1.5f);
		}

		// молния
		if (_flash > 0.2f && _bolt.Length > 1)
		{
			DrawPolyline(_bolt, new Color(1f, 1f, 0.85f, _flash), 4f, true);
		}
	}
}

/// <summary>Пиратский бриг: идёт навстречу кораблю игрока и останавливается на расстоянии залпа.</summary>
public partial class PirateShip : Node2D
{
	public Node2D Target;
	public float Speed = 100f;
	public float StopDistance = 250f;

	private Wake _wake;
	private float _time;
	private float _speed;
	private float _wakeTimer;

	public override void _Ready()
	{
		_wake = new Wake { ShowBehindParent = true };
		AddChild(_wake);
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_time += dt;
		float wanted = 0f;
		if (Target != null)
		{
			Vector2 to = Target.GlobalPosition - GlobalPosition;
			float diff = Mathf.Wrap(to.Angle() - Rotation, -Mathf.Pi, Mathf.Pi);
			Rotation += Mathf.Clamp(diff, -1.4f * dt, 1.4f * dt);
			if (to.Length() > StopDistance) wanted = Speed;
		}
		_speed = Mathf.MoveToward(_speed, wanted, 90f * dt);
		Vector2 forward = Vector2.Right.Rotated(Rotation);
		GlobalPosition += forward * _speed * dt;

		_wakeTimer += dt;
		if (_speed > 20f && _wakeTimer > 0.07f)
		{
			_wakeTimer = 0f;
			_wake.Add(GlobalPosition - forward * 42f);
		}
		QueueRedraw();
	}

	public override void _Draw()
	{
		ShipArt.Draw(this, ShipArt.Pirate, Mathf.Clamp(_speed / Speed, 0f, 1f), _time, 0.15f, new Vector2(8f, 10f).Rotated(-Rotation));
	}
}
