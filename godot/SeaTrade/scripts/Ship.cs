using Godot;
using SeaTradeSimulator;
using System.Collections.Generic;

namespace SeaTrade;

/// <summary>
/// Парусник на карте. Плывёт по цепочке точек (морской маршрут), плавно поворачивает, оставляет кильватерный след.
/// Внешний вид зависит от типа судна (ShipArt). Paused = true останавливает корабль (например, перед боем).
/// </summary>
public partial class Ship : Node2D
{
	public float MaxSpeed = 170f;
	public float TurnRate = 1.8f;   // рад/с
	public bool Paused;

	private readonly List<Vector2> _path = new();
	private int _index;

	/// <summary>Текущая точка маршрута; null, если путь пройден.</summary>
	public Vector2? Target => _index < _path.Count ? _path[_index] : null;

	private ShipArt.Look _look = ShipArt.For(ShipKind.Frigate);
	private Wake _wake;
	private float _speed;
	private float _time;
	private float _wakeTimer;
	private float _sailAngle;
	private readonly RandomNumberGenerator _rng = new();

	public void SetKind(ShipKind kind)
	{
		_look = ShipArt.For(kind);
		switch (kind)
		{
			case ShipKind.Sloop:
				MaxSpeed = 210f;
				TurnRate = 2.3f;
				break;
			case ShipKind.Frigate:
				MaxSpeed = 180f;
				TurnRate = 1.8f;
				break;
			default:
				MaxSpeed = 150f;
				TurnRate = 1.3f;
				break;
		}
	}

	public override void _Ready()
	{
		_wake = new Wake { ShowBehindParent = true };
		AddChild(_wake);
		_rng.Randomize();
	}

	public void SailPath(IEnumerable<Vector2> points)
	{
		_path.Clear();
		_path.AddRange(points);
		_index = 0;
		Paused = false;
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_time += dt;

		float wantedSpeed = 0f;
		float turn = 0f;

		if (Target is Vector2 target)
		{
			bool last = _index == _path.Count - 1;
			Vector2 to = target - GlobalPosition;
			float dist = to.Length();
			if (dist < (last ? 20f : 70f))
			{
				_index++;   // следующая точка маршрута (или конец пути)
			}
			else if (!Paused)
			{
				float diff = Mathf.Wrap(to.Angle() - Rotation, -Mathf.Pi, Mathf.Pi);
				float maxTurn = TurnRate * dt;
				Rotation += Mathf.Clamp(diff, -maxTurn, maxTurn);
				turn = Mathf.Clamp(diff, -1f, 1f);

				// на крутом повороте корабль замедляется, у пристани тормозит плавно
				float turnFactor = Mathf.Clamp(1.2f - Mathf.Abs(diff) / Mathf.Pi, 0.25f, 1f);
				float arriveFactor = last ? Mathf.Clamp(dist / 110f, 0.3f, 1f) : 1f;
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
			_wake.Add(GlobalPosition - forward * 40f * _look.Len + side);
		}

		QueueRedraw();
	}

	public override void _Draw()
	{
		float speedFrac = Mathf.Clamp(_speed / MaxSpeed, 0f, 1f);
		// солнце сверху-слева: смещение тени считается в мировых координатах
		Vector2 shadow = new Vector2(8f, 10f).Rotated(-Rotation);
		ShipArt.Draw(this, _look, speedFrac, _time, _sailAngle, shadow);
	}
}
