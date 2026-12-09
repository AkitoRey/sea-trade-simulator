using Godot;

namespace SeaTrade;

/// <summary>
/// Парусник, нарисованный кодом (вид сверху, нос смотрит вдоль +X).
/// Плывёт к точке, плавно поворачивает, оставляет кильватерный след.
/// Позже сюда подключится BaseShip из логики игры.
/// </summary>
public partial class Ship : Node2D
{
	public float MaxSpeed = 170f;
	public float TurnRate = 1.8f;   // рад/с
	public Vector2? Target { get; private set; }

	private static readonly Vector2[] Hull =
	{
		new(48, 0), new(36, -9), new(22, -14), new(-8, -17), new(-30, -15),
		new(-42, -9), new(-44, 0), new(-42, 9), new(-30, 15), new(-8, 17),
		new(22, 14), new(36, 9),
	};

	private static readonly Color HullColor = Color.FromHtml("6b3f1d");
	private static readonly Color HullEdge = Color.FromHtml("3e2410");
	private static readonly Color DeckColor = Color.FromHtml("b07c45");
	private static readonly Color DeckLine = Color.FromHtml("8a5d2f");
	private static readonly Color SailColor = Color.FromHtml("f4ecd6");
	private static readonly Color SailEdge = Color.FromHtml("c9b88f");
	private static readonly Color FlagColor = Color.FromHtml("c8322b");

	private Wake _wake;
	private float _speed;
	private float _time;
	private float _wakeTimer;
	private float _sailAngle;
	private readonly RandomNumberGenerator _rng = new();

	public override void _Ready()
	{
		_wake = new Wake { ShowBehindParent = true };
		AddChild(_wake);
		_rng.Randomize();
	}

	public void SailTo(Vector2 worldPoint) => Target = worldPoint;

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_time += dt;

		float wantedSpeed = 0f;
		float turn = 0f;

		if (Target is Vector2 target)
		{
			Vector2 to = target - GlobalPosition;
			float dist = to.Length();
			if (dist < 14f)
			{
				Target = null;
			}
			else
			{
				float diff = Mathf.Wrap(to.Angle() - Rotation, -Mathf.Pi, Mathf.Pi);
				float maxTurn = TurnRate * dt;
				Rotation += Mathf.Clamp(diff, -maxTurn, maxTurn);
				turn = Mathf.Clamp(diff, -1f, 1f);

				// на крутом повороте и у цели корабль замедляется
				float turnFactor = Mathf.Clamp(1.2f - Mathf.Abs(diff) / Mathf.Pi, 0.25f, 1f);
				float arriveFactor = Mathf.Clamp(dist / 90f, 0.3f, 1f);
				wantedSpeed = MaxSpeed * turnFactor * arriveFactor;
			}
		}

		_speed = Mathf.MoveToward(_speed, wantedSpeed, 110f * dt);
		Vector2 forward = Vector2.Right.Rotated(Rotation);
		GlobalPosition += forward * _speed * dt;

		_sailAngle = Mathf.Lerp(_sailAngle, turn * 0.35f, 1f - Mathf.Exp(-3f * dt));

		// лёгкая качка
		Scale = new Vector2(1f + 0.012f * Mathf.Sin(_time * 2.2f), 1f + 0.02f * Mathf.Sin(_time * 1.7f + 1f));

		// кильватерный след
		_wakeTimer += dt;
		if (_speed > 20f && _wakeTimer > 0.06f)
		{
			_wakeTimer = 0f;
			Vector2 side = forward.Orthogonal() * _rng.RandfRange(-5f, 5f);
			_wake.Add(GlobalPosition - forward * 40f + side);
		}

		QueueRedraw();
	}

	public override void _Draw()
	{
		float speedFrac = Mathf.Clamp(_speed / MaxSpeed, 0f, 1f);

		// тень (солнце сверху-слева, поэтому смещение считается в мировых координатах)
		Vector2 shadow = new Vector2(8f, 10f).Rotated(-Rotation);
		DrawColoredPolygon(Offset(Hull, shadow), new Color(0f, 0.08f, 0.18f, 0.30f));

		// корпус и палуба
		DrawColoredPolygon(Hull, HullColor);
		DrawPolyline(Closed(Hull), HullEdge, 2.5f, true);
		DrawColoredPolygon(Scaled(Hull, 0.80f, 0.70f), DeckColor);
		for (float x = -30f; x <= 26f; x += 8f)
			DrawLine(new Vector2(x, -9f), new Vector2(x, 9f), DeckLine, 1f, true);

		// бушприт
		DrawLine(new Vector2(46f, 0f), new Vector2(62f, 0f), HullEdge, 3f, true);

		// волна у носа
		if (speedFrac > 0.1f)
		{
			Color foam = new Color(1f, 1f, 1f, 0.55f * speedFrac);
			DrawLine(new Vector2(50f, 0f), new Vector2(30f, -20f), foam, 2f, true);
			DrawLine(new Vector2(50f, 0f), new Vector2(30f, 20f), foam, 2f, true);
		}

		// паруса на трёх мачтах
		float billow = 2f + 6f * speedFrac;
		DrawSail(20f, 15f, billow, _sailAngle);
		DrawSail(-1f, 17f, billow + 1f, _sailAngle);
		DrawSail(-22f, 13f, billow, _sailAngle);

		// флаг на корме
		float wave = Mathf.Sin(_time * 8f) * 2f;
		DrawColoredPolygon(new[]
		{
			new Vector2(-40f, 0f), new Vector2(-54f, -3f + wave), new Vector2(-52f, 3f + wave),
		}, FlagColor);
	}

	private void DrawSail(float mastX, float halfWidth, float billow, float angle)
	{
		const int n = 10;
		Vector2 pivot = new(mastX, 0f);
		Vector2[] pts = new Vector2[n * 2];
		for (int i = 0; i < n; i++)
		{
			float t = i / (float)(n - 1);
			Vector2 front = new(mastX + billow * Mathf.Sin(Mathf.Pi * t), Mathf.Lerp(-halfWidth, halfWidth, t));
			pts[i] = pivot + (front - pivot).Rotated(angle);
			float tb = 1f - t;
			Vector2 back = new(mastX - 4f, Mathf.Lerp(-halfWidth, halfWidth, tb));
			pts[n + i] = pivot + (back - pivot).Rotated(angle);
		}
		DrawColoredPolygon(pts, SailColor);
		DrawPolyline(pts[..n], SailEdge, 1.5f, true);
		DrawCircle(pivot, 3f, HullEdge);
	}

	private static Vector2[] Offset(Vector2[] src, Vector2 by)
	{
		Vector2[] r = new Vector2[src.Length];
		for (int i = 0; i < src.Length; i++) r[i] = src[i] + by;
		return r;
	}

	private static Vector2[] Scaled(Vector2[] src, float sx, float sy)
	{
		Vector2[] r = new Vector2[src.Length];
		for (int i = 0; i < src.Length; i++) r[i] = new Vector2(src[i].X * sx, src[i].Y * sy);
		return r;
	}

	private static Vector2[] Closed(Vector2[] src)
	{
		Vector2[] r = new Vector2[src.Length + 1];
		src.CopyTo(r, 0);
		r[src.Length] = src[0];
		return r;
	}
}
