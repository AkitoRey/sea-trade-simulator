using Godot;
using System.Collections.Generic;

namespace SeaTrade;

public sealed class Landmass
{
	public Vector2 Center;
	public Vector2[] Outline;
	public float[] Radii;      // расстояние от центра до каждой точки контура
	public float MaxRadius;
	public bool IsContinent;
}

/// <summary>Мир: материки и острова (звёздчатые контуры вокруг центра), морские маршруты, запросы «это суша?».</summary>
public static class World
{
	public static readonly Landmass[] Land;
	public static readonly Vector2[][] Routes;   // полный путь от причала A до причала B (порядок GameEngine.Links)

	static World()
	{
		int count = WorldData.Outlines.Length;
		Land = new Landmass[count];
		for (int i = 0; i < count; i++)
		{
			float[] f = WorldData.Outlines[i];
			var pts = new Vector2[f.Length / 2];
			var radii = new float[pts.Length];
			Vector2 c = WorldData.Centers[i];
			float max = 0f;
			for (int k = 0; k < pts.Length; k++)
			{
				pts[k] = new Vector2(f[2 * k], f[2 * k + 1]);
				radii[k] = pts[k].DistanceTo(c);
				if (radii[k] > max) max = radii[k];
			}
			Land[i] = new Landmass { Center = c, Outline = pts, Radii = radii, MaxRadius = max, IsContinent = i < 3 };
		}

		Routes = new Vector2[WorldData.Routes.Length][];
		for (int i = 0; i < Routes.Length; i++)
		{
			float[] f = WorldData.Routes[i];
			var pts = new Vector2[f.Length / 2];
			for (int k = 0; k < pts.Length; k++) pts[k] = new Vector2(f[2 * k], f[2 * k + 1]);
			Routes[i] = pts;
		}
	}

	/// <summary>Радиус берега материка в направлении angle (радианы), с интерполяцией между точками контура.</summary>
	public static float ShoreRadius(Landmass land, float angle)
	{
		int n = land.Radii.Length;
		float a = Mathf.PosMod(angle, Mathf.Tau);
		float fi = a / Mathf.Tau * n;
		int i0 = (int)fi % n;
		int i1 = (i0 + 1) % n;
		return Mathf.Lerp(land.Radii[i0], land.Radii[i1], fi - Mathf.Floor(fi));
	}

	/// <summary>Суша ли в этой точке (margin расширяет сушу: «ближе чем margin до берега»).</summary>
	public static bool IsLand(Vector2 p, float margin = 0f)
	{
		foreach (Landmass land in Land)
		{
			Vector2 d = p - land.Center;
			float len = d.Length();
			if (len > land.MaxRadius + margin) continue;
			if (len < ShoreRadius(land, Mathf.Atan2(d.Y, d.X)) + margin) return true;
		}
		return false;
	}

	public static float Length(IReadOnlyList<Vector2> path)
	{
		float sum = 0f;
		for (int i = 0; i + 1 < path.Count; i++) sum += path[i].DistanceTo(path[i + 1]);
		return sum;
	}

	/// <summary>Точка на доле frac (0..1) длины пути и направление движения в ней.</summary>
	public static Vector2 PointAlong(IReadOnlyList<Vector2> path, float frac, out Vector2 dir)
	{
		float target = Length(path) * Mathf.Clamp(frac, 0f, 1f);
		for (int i = 0; i + 1 < path.Count; i++)
		{
			float seg = path[i].DistanceTo(path[i + 1]);
			if (target <= seg || i + 2 == path.Count)
			{
				dir = (path[i + 1] - path[i]).Normalized();
				return path[i].Lerp(path[i + 1], seg > 0f ? Mathf.Clamp(target / seg, 0f, 1f) : 0f);
			}
			target -= seg;
		}
		dir = Vector2.Right;
		return path[0];
	}
}
