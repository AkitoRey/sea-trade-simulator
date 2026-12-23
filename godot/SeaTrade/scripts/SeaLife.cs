using Godot;
using System.Collections.Generic;

namespace SeaTrade;

/// <summary>
/// Жизнь моря: тени китов, которые всплывают и пускают фонтаны, прыгающие дельфины,
/// косяки рыб и чайки над кораблём у берега. Появляется вокруг области, которую видит камера.
/// </summary>
public partial class SeaLife : Node2D
{
	private sealed class Whale
	{
		public Vector2 Pos;
		public float Angle;
		public float Age;
		public const float Life = 16f;
	}

	private sealed class Pack
	{
		public Vector2 Origin;
		public Vector2 Dir;
		public float Age;
		public float Life = 14f;
		public float Speed = 150f;
		public List<(Vector2 Offset, float Phase)> Members = new();
	}

	private sealed class School
	{
		public Vector2 Pos;
		public Vector2 Dir;
		public float Age;
		public float Life = 30f;
	}

	private Camera2D _camera;
	private Ship _ship;
	private readonly RandomNumberGenerator _rng = new();
	private readonly List<Whale> _whales = new();
	private readonly List<Pack> _packs = new();
	private readonly List<School> _schools = new();
	private float _time;
	private float _whaleTimer = 4f;
	private float _packTimer = 7f;
	private float _schoolTimer = 2f;
	private float _gullAlpha;

	public void Setup(Camera2D camera, Ship ship)
	{
		_camera = camera;
		_ship = ship;
	}

	public override void _Ready() => _rng.Randomize();

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		_time += dt;

		Vector2 view = GetViewportRect().Size / _camera.Zoom.X;
		Vector2 center = _camera.GetScreenCenterPosition();

		_whaleTimer -= dt;
		if (_whaleTimer <= 0f)
		{
			_whaleTimer = _rng.RandfRange(9f, 18f);
			if (_whales.Count < 2) TrySpawnWhale(center, view);
		}
		_packTimer -= dt;
		if (_packTimer <= 0f)
		{
			_packTimer = _rng.RandfRange(14f, 30f);
			if (_packs.Count < 2) TrySpawnPack();
		}
		_schoolTimer -= dt;
		if (_schoolTimer <= 0f)
		{
			_schoolTimer = _rng.RandfRange(8f, 16f);
			if (_schools.Count < 3) TrySpawnSchool(center, view);
		}

		for (int i = _whales.Count - 1; i >= 0; i--)
		{
			Whale w = _whales[i];
			w.Age += dt;
			w.Pos += Vector2.Right.Rotated(w.Angle) * 22f * dt;
			if (w.Age > Whale.Life) _whales.RemoveAt(i);
		}
		for (int i = _packs.Count - 1; i >= 0; i--)
		{
			_packs[i].Age += dt;
			if (_packs[i].Age > _packs[i].Life) _packs.RemoveAt(i);
		}
		for (int i = _schools.Count - 1; i >= 0; i--)
		{
			School s = _schools[i];
			s.Age += dt;
			s.Pos += s.Dir * 30f * dt;
			if (s.Age > s.Life) _schools.RemoveAt(i);
		}

		// чайки провожают корабль у берега
		bool nearCoast = World.IsLand(_ship.GlobalPosition, 450f);
		_gullAlpha = Mathf.MoveToward(_gullAlpha, nearCoast ? 1f : 0f, dt * 0.6f);

		QueueRedraw();
	}

	// ---------- появление ----------
	private void TrySpawnWhale(Vector2 center, Vector2 view)
	{
		for (int attempt = 0; attempt < 12; attempt++)
		{
			Vector2 p = center + new Vector2(_rng.RandfRange(-0.6f, 0.6f) * view.X, _rng.RandfRange(-0.6f, 0.6f) * view.Y);
			if (World.IsLand(p, 200f) || p.DistanceTo(_ship.GlobalPosition) < 220f) continue;
			_whales.Add(new Whale { Pos = p, Angle = _rng.RandfRange(0f, Mathf.Tau) });
			return;
		}
	}

	private void TrySpawnPack()
	{
		for (int attempt = 0; attempt < 12; attempt++)
		{
			float a = _rng.RandfRange(0f, Mathf.Tau);
			Vector2 origin = _ship.GlobalPosition + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * _rng.RandfRange(380f, 620f);
			Vector2 toShip = (_ship.GlobalPosition - origin).Normalized().Rotated(_rng.RandfRange(-0.5f, 0.5f));
			var pack = new Pack { Origin = origin, Dir = toShip, Speed = _rng.RandfRange(120f, 170f) };

			bool clear = true;
			for (float t = 0f; t <= pack.Life; t += 2f)
			{
				if (World.IsLand(origin + toShip * pack.Speed * t, 90f)) { clear = false; break; }
			}
			if (!clear) continue;

			int n = _rng.RandiRange(3, 5);
			Vector2 side = toShip.Orthogonal();
			for (int i = 0; i < n; i++)
			{
				Vector2 off = side * _rng.RandfRange(-70f, 70f) + toShip * _rng.RandfRange(-50f, 50f);
				pack.Members.Add((off, _rng.RandfRange(0f, 2.4f)));
			}
			_packs.Add(pack);
			return;
		}
	}

	private void TrySpawnSchool(Vector2 center, Vector2 view)
	{
		for (int attempt = 0; attempt < 12; attempt++)
		{
			Vector2 p = center + new Vector2(_rng.RandfRange(-0.6f, 0.6f) * view.X, _rng.RandfRange(-0.6f, 0.6f) * view.Y);
			if (World.IsLand(p, 120f)) continue;
			_schools.Add(new School { Pos = p, Dir = Vector2.Right.Rotated(_rng.RandfRange(0f, Mathf.Tau)) });
			return;
		}
	}

	// ---------- рисование ----------
	public override void _Draw()
	{
		foreach (School s in _schools) DrawSchool(s);
		foreach (Whale w in _whales) DrawWhale(w);
		foreach (Pack p in _packs) DrawPack(p);
		if (_gullAlpha > 0.02f) DrawGulls();
	}

	private static float Smooth(float a, float b, float x)
	{
		float t = Mathf.Clamp((x - a) / (b - a), 0f, 1f);
		return t * t * (3f - 2f * t);
	}

	private void DrawSchool(School s)
	{
		float fade = Smooth(0f, 3f, s.Age) * (1f - Smooth(s.Life - 4f, s.Life, s.Age));
		for (int i = 0; i < 26; i++)
		{
			float a = i * 2.4f;
			Vector2 p = s.Pos + new Vector2(Mathf.Cos(a + _time * 0.5f), Mathf.Sin(a * 1.3f + _time * 0.4f)) * (14f + (i * 7) % 44);
			DrawCircle(p, 3.2f, new Color(0f, 0.08f, 0.18f, 0.25f * fade));
		}
	}

	private void DrawWhale(Whale w)
	{
		float t = w.Age;
		float shadow = Smooth(0f, 3f, t) * (1f - Smooth(13f, 16f, t));
		float surf = Smooth(5f, 6.5f, t) * (1f - Smooth(11f, 12.2f, t));

		DrawSetTransform(w.Pos, w.Angle, Vector2.One);

		// тёмная тень под водой
		DrawColoredPolygon(Body(95f, 26f, 22), new Color(0.0f, 0.1f, 0.2f, 0.30f * shadow * (1f - surf * 0.6f)));

		if (surf > 0.01f)
		{
			// пена вокруг тела и само тело
			DrawPolyline(Closed(Body(108f, 36f, 22)), new Color(1f, 1f, 1f, 0.45f * surf), 3f, true);
			DrawColoredPolygon(Body(86f, 23f, 22), new Color(0.15f, 0.23f, 0.30f, surf));
			DrawColoredPolygon(Body(78f, 14f, 22), new Color(0.24f, 0.35f, 0.44f, surf * 0.9f));
			DrawCircle(new Vector2(28f, 0f), 3f, new Color(0.04f, 0.08f, 0.12f, surf));   // дыхало

			// два фонтана
			for (int k = 0; k < 2; k++)
			{
				float s = (t - (7f + k * 2.2f)) / 1.2f;
				if (s < 0f || s > 1f) continue;
				for (int j = 0; j < 7; j++)
				{
					float a = j / 7f * Mathf.Tau;
					float r = 6f + 34f * s;
					DrawCircle(new Vector2(28f, 0f) + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * (0.5f + 0.5f * (j % 2)), 4f * (1f - s * 0.5f), new Color(1f, 1f, 1f, 0.8f * (1f - s)));
				}
				DrawCircle(new Vector2(28f, 0f), 12f + 18f * s, new Color(1f, 1f, 1f, 0.35f * (1f - s)));
			}

			// хвост поднимается перед нырком
			float fl = Smooth(11.2f, 11.8f, t) * (1f - Smooth(12.4f, 13.2f, t));
			if (fl > 0.01f)
			{
				float span = 38f * fl;
				DrawColoredPolygon(new[]
				{
					new Vector2(-88f, 0f), new Vector2(-112f, -span), new Vector2(-100f, -span * 0.2f),
					new Vector2(-100f, span * 0.2f), new Vector2(-112f, span),
				}, new Color(0.13f, 0.2f, 0.27f, 1f));
			}
		}
		DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
	}

	private void DrawPack(Pack pack)
	{
		float fade = Smooth(0f, 1.5f, pack.Age) * (1f - Smooth(pack.Life - 2f, pack.Life, pack.Age));
		Vector2 center = pack.Origin + pack.Dir * pack.Speed * pack.Age;
		float heading = pack.Dir.Angle();

		foreach (var (offset, phase) in pack.Members)
		{
			const float period = 2.4f;
			const float air = 1.0f;
			float cycle = Mathf.PosMod(pack.Age + phase, period);
			Vector2 pos = center + offset;

			// всплеск при входе в воду и при прыжке
			float sinceExit = cycle;                       // с начала прыжка
			float sinceEntry = cycle - air;                // с возвращения в воду
			if (sinceExit >= 0f && sinceExit < 0.5f) Splash(pos, sinceExit / 0.5f, fade);
			if (sinceEntry >= 0f && sinceEntry < 0.6f) Splash(pos + pack.Dir * pack.Speed * air, sinceEntry / 0.6f, fade);

			if (cycle < air)
			{
				float u = cycle / air;
				float h = Mathf.Sin(Mathf.Pi * u);
				Vector2 air_pos = pos + pack.Dir * pack.Speed * cycle;
				float scale = 1f + 0.55f * h;
				DrawCircle(air_pos + new Vector2(5f, 8f), 7f * scale * 0.8f, new Color(0f, 0.08f, 0.18f, 0.18f * fade * (1f - h * 0.5f)));
				DrawSetTransform(air_pos - new Vector2(0f, 18f * h), heading + (u - 0.5f) * 0.3f, new Vector2(scale, scale));
				DrawColoredPolygon(new[]
				{
					new Vector2(16f, 0f), new Vector2(9f, -4f), new Vector2(-4f, -4.5f), new Vector2(-13f, -2f),
					new Vector2(-19f, -6f), new Vector2(-17f, 0f), new Vector2(-19f, 6f), new Vector2(-13f, 2f),
					new Vector2(-4f, 4.5f), new Vector2(9f, 4f),
				}, new Color(0.24f, 0.35f, 0.45f, fade));
				DrawColoredPolygon(new[] { new Vector2(2f, -3f), new Vector2(-6f, -9f), new Vector2(-6f, -3f) }, new Color(0.18f, 0.28f, 0.37f, fade));
				DrawColoredPolygon(new[] { new Vector2(12f, 1f), new Vector2(-8f, 1f), new Vector2(-12f, 3f), new Vector2(8f, 4f) }, new Color(0.85f, 0.9f, 0.95f, 0.8f * fade));
				DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
			}
		}
	}

	private void Splash(Vector2 p, float s, float fade)
	{
		DrawArc(p, 5f + 30f * s, 0f, Mathf.Tau, 20, new Color(1f, 1f, 1f, 0.7f * (1f - s) * fade), 3f, true);
		DrawCircle(p, 4f + 8f * s, new Color(1f, 1f, 1f, 0.5f * (1f - s) * fade));
	}

	private void DrawGulls()
	{
		for (int i = 0; i < 6; i++)
		{
			float a = _time * (0.5f + 0.07f * i) + i * 1.05f;
			float r = 95f + 40f * Mathf.Sin(_time * 0.7f + i);
			Vector2 p = _ship.GlobalPosition + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.7f) * r;
			float flap = Mathf.Sin(_time * 9f + i * 2f);
			float tangent = a + Mathf.Pi / 2f;
			DrawSetTransform(p, tangent, Vector2.One);
			var wing = new[] { new Vector2(-2f, -11f + flap * 3f), new Vector2(0f, 0f), new Vector2(-2f, 11f - flap * 3f) };
			DrawPolyline(wing, new Color(1f, 1f, 1f, _gullAlpha), 2.5f, true);
			DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
		}
	}

	// ---------- вспомогательное ----------
	// вытянутый эллипс-«тело»: от хвоста (-half) к голове (+half)
	private static Vector2[] Body(float half, float width, int count)
	{
		var pts = new Vector2[count * 2];
		for (int i = 0; i < count; i++)
		{
			float t = i / (float)(count - 1);
			float x = Mathf.Lerp(-half, half, t);
			float w = width * Mathf.Pow(Mathf.Max(0f, 1f - (x / half) * (x / half)), 0.6f);
			pts[i] = new Vector2(x, -w);
			pts[count * 2 - 1 - i] = new Vector2(x, w);
		}
		return pts;
	}

	private static Vector2[] Closed(Vector2[] src)
	{
		var r = new Vector2[src.Length + 1];
		src.CopyTo(r, 0);
		r[src.Length] = src[0];
		return r;
	}
}
