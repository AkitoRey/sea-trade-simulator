using Godot;
using System.Collections.Generic;

namespace SeaTrade;

/// <summary>Кильватерный след: белые круги, которые растут и тают. Рисуется в мировых координатах.</summary>
public partial class Wake : Node2D
{
	private struct Puff
	{
		public Vector2 Pos;
		public float Age;
	}

	private const float Life = 2.6f;
	private readonly List<Puff> _puffs = new();

	public override void _Ready()
	{
		TopLevel = true; // не двигается и не поворачивается вместе с кораблём
	}

	public void Add(Vector2 worldPos)
	{
		_puffs.Add(new Puff { Pos = worldPos, Age = 0f });
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta;
		for (int i = _puffs.Count - 1; i >= 0; i--)
		{
			Puff p = _puffs[i];
			p.Age += dt;
			if (p.Age > Life) _puffs.RemoveAt(i);
			else _puffs[i] = p;
		}
		QueueRedraw();
	}

	public override void _Draw()
	{
		foreach (Puff p in _puffs)
		{
			float t = p.Age / Life;
			DrawCircle(p.Pos, 3f + 10f * t, new Color(1f, 1f, 1f, (1f - t) * 0.45f));
		}
	}
}
