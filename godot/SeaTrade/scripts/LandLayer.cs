using Godot;

namespace SeaTrade;

/// <summary>
/// Материки, острова и порты-города. Рисуется один раз (суша неподвижна), поэтому не нагружает кадр.
/// </summary>
public partial class LandLayer : Node2D
{
	private static readonly Color Sand = Color.FromHtml("e6d29a");
	private static readonly Color Wood = Color.FromHtml("8a5d2f");
	private bool[] _banned = new bool[6];

	public void Setup(bool[] bannedContraband) => _banned = bannedContraband;

	public override void _Ready()
	{
		ZIndex = -5;
		QueueRedraw();
	}

	public override void _Draw()
	{
		for (int i = 0; i < World.Land.Length; i++)
		{
			DrawLandmass(i);
		}
		for (int k = 0; k < WorldData.PortCoast.Length; k++)
		{
			DrawTown(k);
		}
	}

	// ---------- суша ----------
	private void DrawLandmass(int index)
	{
		Landmass land = World.Land[index];
		Vector2 c = land.Center;
		Vector2[] o = land.Outline;
		var rng = new RandomNumberGenerator { Seed = (ulong)(9000 + index * 131) };

		// мелководье вокруг берега, от тусклого к яркому
		DrawColoredPolygon(Grow(o, c, 1.20f), new Color(0.5f, 0.95f, 1f, 0.07f));
		DrawColoredPolygon(Grow(o, c, 1.12f), new Color(0.5f, 0.95f, 1f, 0.10f));
		DrawColoredPolygon(Grow(o, c, 1.06f), new Color(0.5f, 0.95f, 1f, 0.15f));
		DrawColoredPolygon(Grow(o, c, 1.025f), new Color(0.6f, 1f, 1f, 0.22f));
		DrawPolyline(Closed(Grow(o, c, 1.012f)), new Color(1f, 1f, 1f, 0.6f), 6f, true);

		DrawColoredPolygon(o, Sand);

		if (!land.IsContinent)
		{
			DrawColoredPolygon(Grow(o, c, 0.78f), Color.FromHtml("5fae5b"));
			for (int t = 0; t < 7; t++) DrawTree(c, land, rng, 0.1f, 0.6f);
			return;
		}

		DrawColoredPolygon(Grow(o, c, 0.93f), Color.FromHtml("5fae5b"));
		DrawColoredPolygon(Grow(o, c, 0.78f), Color.FromHtml("46955a"));
		DrawColoredPolygon(Grow(o, c, 0.56f), Color.FromHtml("7b9150"));
		DrawColoredPolygon(Grow(o, c, 0.32f), Color.FromHtml("8a8579"));

		// реки: от гор к морю, извиваются
		for (int r = 0; r < 2; r++)
		{
			float a = rng.RandfRange(0f, Mathf.Tau);
			Vector2 dir = new(Mathf.Cos(a), Mathf.Sin(a));
			Vector2 side = dir.Orthogonal();
			float shore = World.ShoreRadius(land, a);
			Vector2? prev = null;
			for (int s = 0; s <= 16; s++)
			{
				float f = Mathf.Lerp(0.22f, 0.985f, s / 16f);
				Vector2 p = c + dir * shore * f + side * Mathf.Sin(s * 0.9f + r * 2f) * 34f * f;
				if (prev is Vector2 q)
				{
					DrawLine(q, p, Color.FromHtml("5cb8e0"), 5f + 7f * f, true);
				}
				prev = p;
			}
		}

		// деревья
		for (int t = 0; t < 230; t++) DrawTree(c, land, rng, 0.34f, 0.90f);

		// горы: дальние рисуются раньше
		var peaks = new Vector2[16];
		for (int m = 0; m < peaks.Length; m++)
		{
			float a = rng.RandfRange(0f, Mathf.Tau);
			float f = rng.RandfRange(0.02f, 0.48f);
			peaks[m] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * World.ShoreRadius(land, a) * f;
		}
		System.Array.Sort(peaks, (p, q) => p.Y.CompareTo(q.Y));
		foreach (Vector2 p in peaks)
		{
			float w = rng.RandfRange(60f, 100f);
			float h = w * 0.85f;
			Vector2 top = p + new Vector2(0f, -h * 0.66f);
			DrawColoredPolygon(new[] { p + new Vector2(-w / 2f, h / 3f), top, p + new Vector2(w / 2f, h / 3f) }, Color.FromHtml("7c776b"));
			DrawColoredPolygon(new[] { top, p + new Vector2(w / 2f, h / 3f), p + new Vector2(w * 0.04f, h / 3f) }, Color.FromHtml("5f5b52"));
			DrawColoredPolygon(new[] { top, top + new Vector2(-w * 0.15f, h * 0.27f), top + new Vector2(w * 0.15f, h * 0.27f) }, new Color(0.96f, 0.98f, 1f, 0.95f));
		}
	}

	private void DrawTree(Vector2 c, Landmass land, RandomNumberGenerator rng, float fMin, float fMax)
	{
		float a = rng.RandfRange(0f, Mathf.Tau);
		float f = rng.RandfRange(fMin, fMax);
		Vector2 p = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * World.ShoreRadius(land, a) * f;
		float r = rng.RandfRange(7f, 12f);
		DrawCircle(p + new Vector2(3f, 4f), r, new Color(0f, 0.12f, 0.05f, 0.30f));
		DrawCircle(p, r, rng.Randf() < 0.5f ? Color.FromHtml("2f7a3a") : Color.FromHtml("3a8a43"));
		DrawCircle(p + new Vector2(-r * 0.25f, -r * 0.25f), r * 0.5f, Color.FromHtml("57ad58"));
	}

	// ---------- город-порт ----------
	private void DrawTown(int k)
	{
		Vector2 coast = WorldData.PortCoast[k];
		float angle = WorldData.PortNormal[k].Angle();   // локальная ось X смотрит в море
		var rng = new RandomNumberGenerator { Seed = (ulong)(500 + k * 37) };
		DrawSetTransform(coast, angle, Vector2.One);

		// дорога и каменная набережная
		DrawLine(new Vector2(-260f, 0f), new Vector2(-12f, 0f), Color.FromHtml("c9a66b"), 16f, true);
		DrawRect(new Rect2(-16f, -80f, 20f, 160f), Color.FromHtml("9a9a9a"));
		DrawRect(new Rect2(-16f, -80f, 6f, 160f), Color.FromHtml("7c7c7c"));

		// дома
		Color[] roofs = { Color.FromHtml("b5483c"), Color.FromHtml("a0522d"), Color.FromHtml("3f6fa0"), Color.FromHtml("c97b3a") };
		for (int i = 0; i < 16; i++)
		{
			float x = rng.RandfRange(-230f, -45f);
			float y = rng.RandfRange(-110f, 110f);
			if (Mathf.Abs(y) < 18f) y += y < 0 ? -22f : 22f;
			Vector2 size = new(rng.RandfRange(24f, 36f), rng.RandfRange(18f, 28f));
			Vector2 pos = new(x, y);
			DrawRect(new Rect2(pos + new Vector2(4f, 5f), size), new Color(0f, 0.1f, 0.05f, 0.28f));
			DrawRect(new Rect2(pos, size), Gui.Cream);
			Color roof = roofs[rng.RandiRange(0, roofs.Length - 1)];
			DrawRect(new Rect2(pos + new Vector2(-2f, -2f), size + new Vector2(4f, 4f)), roof);
			DrawLine(pos + new Vector2(-2f, size.Y / 2f), pos + new Vector2(size.X + 2f, size.Y / 2f), roof.Darkened(0.3f), 2f, true);
		}

		// маяк, бочки и ящики
		DrawCircle(new Vector2(-4f, -105f), 36f, new Color(1f, 0.9f, 0.4f, 0.20f));
		DrawCircle(new Vector2(-4f, -105f), 13f, Colors.White);
		DrawCircle(new Vector2(-4f, -105f), 7f, Color.FromHtml("c8322b"));
		for (int i = 0; i < 5; i++)
		{
			Vector2 p = new(rng.RandfRange(-30f, -8f), rng.RandfRange(-60f, 60f));
			DrawRect(new Rect2(p, new Vector2(9f, 9f)), Color.FromHtml("a0703a"));
		}

		// пирсы
		DrawRect(new Rect2(0f, -10f, 100f, 20f), Wood);
		for (float x = 8f; x < 100f; x += 10f) DrawLine(new Vector2(x, -10f), new Vector2(x, 10f), Color.FromHtml("6b4423"), 1.5f, true);
		DrawRect(new Rect2(0f, 42f, 60f, 13f), Wood);
		DrawRect(new Rect2(0f, -55f, 52f, 13f), Wood);
		foreach (Vector2 post in new[] { new Vector2(100f, -10f), new Vector2(100f, 10f), new Vector2(60f, 42f), new Vector2(60f, 55f), new Vector2(52f, -55f), new Vector2(52f, -42f) })
		{
			DrawCircle(post, 3.5f, Color.FromHtml("4a2e16"));
		}

		// флаг: красный там, где запрещена контрабанда
		Color flag = _banned[k] ? Gui.Red : Color.FromHtml("2fb5a8");
		DrawLine(new Vector2(-40f, 120f), new Vector2(-40f, 160f), Wood, 3f, true);
		DrawColoredPolygon(new[] { new Vector2(-40f, 160f), new Vector2(-8f, 150f), new Vector2(-40f, 140f) }, flag);

		DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
	}

	private static Vector2[] Grow(Vector2[] src, Vector2 center, float k)
	{
		var r = new Vector2[src.Length];
		for (int i = 0; i < src.Length; i++) r[i] = center + (src[i] - center) * k;
		return r;
	}

	private static Vector2[] Closed(Vector2[] src)
	{
		var r = new Vector2[src.Length + 1];
		src.CopyTo(r, 0);
		r[src.Length] = src[0];
		return r;
	}
}
