using Godot;
using SeaTradeSimulator;
using System;
using System.Collections.Generic;
using System.Text;

namespace SeaTrade;

/// <summary>
/// Карта мира: материки с городами-портами, морские маршруты, корабль, жизнь моря, панель, журнал, окно порта.
/// Правила берутся из GameEngine; шторм и пираты видны на пути корабля заранее.
/// </summary>
public partial class MapScreen : Node2D
{
	private enum CamMode { Follow, Overview, Free }

	private GameEngine _game;
	private Camera2D _camera;
	private Action _exitToMenu;

	private Ship _ship;
	private LandLayer _land;
	private SeaLife _life;
	private bool _sailing;
	private float _time;
	private int _hover = -1;

	private CamMode _mode = CamMode.Follow;
	private float _zoomTarget = 0.8f;
	private float _zoomMin = 0.2f;
	private float _zoomMax = 1.5f;
	private float _fit = 0.3f;

	// насколько вглубь суши отодвинута подпись порта: у близких портов разная, чтобы не наезжали друг на друга
	private static readonly float[] LabelDist = { 300f, 200f, 300f, 300f, 300f, 300f };
	// сдвиг подписи, чтобы Тихая Бухта не наезжала на Штормград
	private static readonly Vector2[] LabelShift = { Vector2.Zero, new(0f, -60f), Vector2.Zero, Vector2.Zero, new(0f, 150f), Vector2.Zero };

	private readonly Node2D[] _portTags = new Node2D[6];
	private readonly Node2D[] _routeTags = new Node2D[GameEngine.Links.Count];
	private readonly Label[] _routeLabels = new Label[GameEngine.Links.Count];

	private Vector2[] _currentRoute = Array.Empty<Vector2>();
	private Node2D _hazard;
	private float _hazardTrigger;
	private bool _eventShown;

	private CanvasLayer _ui;
	private Hud _hud;
	private RichTextLabel _journal;
	private Label _infoLabel;
	private VBoxContainer _toasts;
	private TownScene _town;
	private CanvasLayer _townLayer;
	private readonly System.Collections.Generic.List<Control> _mapOnlyUi = new();
	private Control _modal;
	private PanelContainer _journalPanel;
	private Button _journalButton;
	private bool _journalOpen;

	public void Setup(GameEngine game, Camera2D camera, Action exitToMenu)
	{
		_game = game;
		_camera = camera;
		_exitToMenu = exitToMenu;
	}

	private bool Blocked => _sailing || _modal != null || _town != null;

	public override void _Ready()
	{
		var banned = new bool[6];
		for (int i = 0; i < 6; i++) banned[i] = _game.Ports[i].Port.BansContraband;
		_land = new LandLayer();
		_land.Setup(banned);
		AddChild(_land);

		// корабль на якоре у пирса порта приписки, носом в море
		_ship = new Ship { Position = WorldData.PortDock[_game.PortIndex], Rotation = WorldData.PortNormal[_game.PortIndex].Angle() };
		_ship.SetKind(_game.Ship switch
		{
			TradeSloop => ShipKind.Sloop,
			NavyFrigate => ShipKind.Frigate,
			_ => ShipKind.Galleon,
		});

		_life = new SeaLife();
		_life.Setup(_camera, _ship);
		AddChild(_life);
		AddChild(_ship);

		BuildWorldLabels();
		BuildUi();

		Vector2 view = GetViewportRect().Size;
		Vector2 world = WorldData.Max - WorldData.Min;
		_fit = Mathf.Min(view.X / world.X, view.Y / world.Y) * 0.95f;
		_zoomMin = _fit * 0.85f;
		_zoomMax = 1.5f;
		_zoomTarget = 0.8f;
		_camera.PositionSmoothingEnabled = false;
		_camera.Position = _ship.Position;
		_camera.Zoom = new Vector2(_zoomTarget, _zoomTarget);

		RefreshAll();
		OpenPort();
	}

	// ---------- подписи на карте ----------
	private void BuildWorldLabels()
	{
		for (int i = 0; i < 6; i++)
		{
			PortInfo info = _game.Ports[i];
			// подпись над городом, на суше; масштабируется вместе с отдалением камеры, чтобы читалась
			var tag = new Node2D { Position = WorldData.PortCoast[i] - WorldData.PortNormal[i] * LabelDist[i] + LabelShift[i] };

			Label name = Gui.Text(info.Port.Name, 46, Gui.Cream);
			Gui.Outline(name, 14);
			name.HorizontalAlignment = HorizontalAlignment.Center;
			name.Size = new Vector2(560, 56);
			name.Position = new Vector2(-280, -64);
			name.MouseFilter = Control.MouseFilterEnum.Ignore;
			tag.AddChild(name);

			string extra = $"глубина {info.Depth}" + (GameEngine.BannedGoods(i).Count > 0 ? $" · запрещено: {Gui.BanList(i)}" : "");
			Label sub = Gui.Text(extra, 24, info.Depth < 7 ? Color.FromHtml("ffd48a") : Color.FromHtml("e7eef5"));
			Gui.Outline(sub, 8);
			sub.HorizontalAlignment = HorizontalAlignment.Center;
			sub.Size = new Vector2(900, 32);
			sub.Position = new Vector2(-450, -6);
			sub.MouseFilter = Control.MouseFilterEnum.Ignore;
			tag.AddChild(sub);

			AddChild(tag);
			_portTags[i] = tag;
		}

		for (int i = 0; i < GameEngine.Links.Count; i++)
		{
			var link = GameEngine.Links[i];
			Vector2 mid = World.PointAlong(World.Routes[i], 0.5f, out _);
			var tag = new Node2D { Position = mid };
			Label days = Gui.Text($"{link.Days} сут.", 32, Gui.Gold);
			Gui.Outline(days, 10);
			days.HorizontalAlignment = HorizontalAlignment.Center;
			days.Size = new Vector2(140, 40);
			days.Position = new Vector2(-70, -20);
			days.MouseFilter = Control.MouseFilterEnum.Ignore;
			tag.AddChild(days);
			AddChild(tag);
			_routeTags[i] = tag;
			_routeLabels[i] = days;
		}
	}

	private void BuildUi()
	{
		_ui = new CanvasLayer { Layer = 10 };
		AddChild(_ui);

		_hud = new Hud();
		_hud.Setup(_game);
		_hud.OnReputation = ShowReputation;
		_hud.OnContracts = ShowContracts;
		_hud.OnHelp = ShowHelp;
		var guide = new TutorialOverlay();
		guide.Setup(_game, this);
		AddChild(guide);
		_ui.AddChild(_hud);

		// журнал внизу слева
		PanelContainer jp = Gui.Panel(new Color(0.06f, 0.14f, 0.23f, 0.9f), Color.FromHtml("34506b"), 10f);
		jp.AnchorLeft = 0f;
		jp.AnchorRight = 0f;
		jp.AnchorTop = 1f;
		jp.AnchorBottom = 1f;
		jp.OffsetLeft = 12;
		jp.OffsetRight = 560;
		jp.OffsetTop = 20;       // свёрнут: спрятан за нижним краем экрана
		jp.OffsetBottom = 186;
		jp.MouseFilter = Control.MouseFilterEnum.Ignore;
		_journalPanel = jp;
		_journal = new RichTextLabel
		{
			BbcodeEnabled = true,
			ScrollActive = false,
			CustomMinimumSize = new Vector2(520, 140),
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};
		_journal.AddThemeFontSizeOverride("normal_font_size", 15);
		_journal.AddThemeColorOverride("default_color", Gui.Cream);
		jp.AddChild(_journal);
		_ui.AddChild(jp);

		// кнопка выдвигает и убирает журнал
		_journalButton = Gui.Btn("Журнал ▲", ToggleJournal, 16, Gui.Sea);
		_journalButton.AnchorTop = 1f;
		_journalButton.AnchorBottom = 1f;
		_journalButton.OffsetLeft = 12;
		_journalButton.OffsetRight = 142;
		_journalButton.OffsetTop = -50;
		_journalButton.OffsetBottom = -10;
		_ui.AddChild(_journalButton);

		// кнопки камеры справа вверху
		Button follow = Gui.Btn("К кораблю (F)", () => SetMode(CamMode.Follow), 16, Gui.Sea);
		follow.AnchorLeft = 1f; follow.AnchorRight = 1f;
		follow.OffsetLeft = -214; follow.OffsetRight = -12; follow.OffsetTop = 108; follow.OffsetBottom = 148;
		_ui.AddChild(follow);
		_mapOnlyUi.Add(follow);
		Button overview = Gui.Btn("Вся карта (M)", () => SetMode(CamMode.Overview), 16, Gui.Sea);
		overview.AnchorLeft = 1f; overview.AnchorRight = 1f;
		overview.OffsetLeft = -214; overview.OffsetRight = -12; overview.OffsetTop = 154; overview.OffsetBottom = 194;
		_ui.AddChild(overview);
		_mapOnlyUi.Add(overview);

		// подсказка внизу справа
		Label hint = Gui.Text("ЛКМ по порту — плыть / открыть порт\nПКМ + движение — двигать карту · колесо — масштаб", 14, Gui.Muted);
		Gui.Outline(hint, 6);
		hint.HorizontalAlignment = HorizontalAlignment.Right;
		hint.AnchorLeft = 1f; hint.AnchorRight = 1f; hint.AnchorTop = 1f; hint.AnchorBottom = 1f;
		hint.OffsetLeft = -520; hint.OffsetRight = -14; hint.OffsetTop = -54; hint.OffsetBottom = -12;
		hint.MouseFilter = Control.MouseFilterEnum.Ignore;
		_ui.AddChild(hint);
		_mapOnlyUi.Add(hint);

		// строка с подсказкой по порту под курсором
		_infoLabel = Gui.Text("", 20, Gui.Gold);
		_infoLabel.AddThemeStyleboxOverride("normal", Gui.Box(new Color(0.06f, 0.14f, 0.23f, 0.92f), Gui.Gold, 10, 2, 10f));
		_infoLabel.HorizontalAlignment = HorizontalAlignment.Center;
		_infoLabel.AnchorLeft = 0.5f;
		_infoLabel.AnchorRight = 0.5f;
		_infoLabel.OffsetTop = 104;
		_infoLabel.GrowHorizontal = Control.GrowDirection.Both;
		_infoLabel.MouseFilter = Control.MouseFilterEnum.Ignore;
		_infoLabel.Visible = false;
		_ui.AddChild(_infoLabel);

		// всплывающие сообщения
		_toasts = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		_toasts.AddThemeConstantOverride("separation", 6);
		_toasts.AnchorLeft = 0.5f;
		_toasts.AnchorRight = 0.5f;
		_toasts.OffsetTop = 150;
		_toasts.GrowHorizontal = Control.GrowDirection.Both;
		_ui.AddChild(_toasts);
	}

	private void ToggleJournal()
	{
		_journalOpen = !_journalOpen;
		_journalButton.Text = _journalOpen ? "Журнал ▼" : "Журнал ▲";
		float panelTop = _journalOpen ? -178 : 20;
		float btnTop = _journalOpen ? -222 : -50;
		Tween t = CreateTween().SetParallel(true).SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		t.TweenProperty(_journalPanel, "offset_top", panelTop, 0.25);
		t.TweenProperty(_journalPanel, "offset_bottom", panelTop + 166, 0.25);
		t.TweenProperty(_journalButton, "offset_top", btnTop, 0.25);
		t.TweenProperty(_journalButton, "offset_bottom", btnTop + 40, 0.25);
	}

	// ---------- обновление ----------
	private void RefreshAll()
	{
		_hud.Refresh(_sailing);
		RefreshJournal();
		RefreshRouteLabels();
		_town?.Refresh();
		PumpStory();
	}

	// ---------- письма сюжета ----------
	private void PumpStory()
	{
		if (_modal != null || _sailing || _game.Pending != null || _game.IsOver || !_game.HasStory) return;
		StoryItem item = _game.TakeStory();
		if (item == null) return;
		ShowModal(Modal.Create(item.Title, item.Text, Gui.Gold,
			new[] { new Modal.Choice("Продолжить", () => { CloseModal(); PumpStory(); }) }, 700f));
	}

	private void RefreshJournal()
	{
		var sb = new StringBuilder();
		int from = Math.Max(0, _game.Journal.Count - 6);
		for (int i = from; i < _game.Journal.Count; i++)
		{
			JournalEntry n = _game.Journal[i];
			Color c = n.Kind switch
			{
				NoteKind.Good => Gui.Green,
				NoteKind.Bad => Gui.Red,
				NoteKind.Warn => Gui.Gold,
				_ => Gui.Cream,
			};
			string text = n.Text.Replace("[", "[lb]");
			sb.Append($"[color=#{Gui.Hex(c)}]день {n.Day}: {text}[/color]\n");
		}
		_journal.Text = sb.ToString();
	}

	private void RefreshRouteLabels()
	{
		for (int i = 0; i < GameEngine.Links.Count; i++)
		{
			bool active = IsActiveLink(GameEngine.Links[i]);
			_routeLabels[i].Text = $"{_game.TravelDays(GameEngine.Links[i].A, GameEngine.Links[i].B)} сут.";
			_routeLabels[i].AddThemeColorOverride("font_color", active ? Gui.Gold : new Color(1f, 1f, 1f, 0.5f));
		}
	}

	private bool IsActiveLink((int A, int B, int Days) link) =>
		!_sailing && (link.A == _game.PortIndex || link.B == _game.PortIndex);

	private void Toast(string text, Color? color = null)
	{
		Label l = Gui.Text(text, 19, color ?? Gui.Cream);
		l.AddThemeStyleboxOverride("normal", Gui.Box(new Color(0.06f, 0.14f, 0.23f, 0.95f), color ?? Gui.Gold, 10, 2, 10f));
		l.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
		l.MouseFilter = Control.MouseFilterEnum.Ignore;
		_toasts.AddChild(l);

		Tween tween = l.CreateTween();
		tween.TweenInterval(3.2);
		tween.TweenProperty(l, "modulate:a", 0.0f, 0.7);
		tween.TweenCallback(Callable.From(l.QueueFree));
	}

	// ---------- кадр ----------
	public override void _Process(double delta)
	{
		if (_hud != null) _hud.Visible = _town == null || !_town.Talking;
		float dt = (float)delta;
		_time += dt;

		// камера: следит за кораблём, показывает всю карту или двигается рукой
		float z = Mathf.Lerp(_camera.Zoom.X, _zoomTarget, 1f - Mathf.Exp(-9f * dt));
		_camera.Zoom = new Vector2(z, z);
		Vector2 goal = _camera.Position;
		if (_mode == CamMode.Follow) goal = _ship.GlobalPosition;
		else if (_mode == CamMode.Overview) goal = (WorldData.Min + WorldData.Max) / 2f;
		if (_mode != CamMode.Free)
		{
			_camera.Position = _camera.Position.Lerp(goal, 1f - Mathf.Exp(-5f * dt));
		}
		_camera.Position = new Vector2(
			Mathf.Clamp(_camera.Position.X, WorldData.Min.X, WorldData.Max.X),
			Mathf.Clamp(_camera.Position.Y, WorldData.Min.Y, WorldData.Max.Y));

		// подписи не уменьшаются до нечитаемых при отдалении
		float s = Mathf.Clamp(0.75f / z, 1f, 3.2f);
		var scale = new Vector2(s, s);
		foreach (Node2D tag in _portTags) tag.Scale = scale;
		foreach (Node2D tag in _routeTags) tag.Scale = scale;

		// событие в пути: шторм или пираты настигают корабль
		if (_sailing && _hazard != null && !_eventShown && _modal == null
			&& _ship.GlobalPosition.DistanceTo(_hazard.GlobalPosition) < _hazardTrigger)
		{
			TriggerEvent();
		}

		// прибытие
		if (_sailing && _ship.Target == null)
		{
			_sailing = false;
			AfterVoyage();
		}

		UpdateHover();
		QueueRedraw();
	}

	private int PortAt(Vector2 world)
	{
		for (int i = 0; i < 6; i++)
		{
			if (world.DistanceTo(WorldData.PortDock[i]) < 110f
				|| world.DistanceTo(WorldData.PortCoast[i] - WorldData.PortNormal[i] * 90f) < 170f)
			{
				return i;
			}
		}
		return -1;
	}

	private void UpdateHover()
	{
		_hover = Blocked ? -1 : PortAt(GetGlobalMousePosition());
		if (_hover < 0)
		{
			_infoLabel.Visible = false;
			return;
		}

		string text;
		string name = _game.Ports[_hover].Port.Name;
		if (_hover == _game.PortIndex)
		{
			text = $"Открыть порт {name}";
		}
		else
		{
			int days = _game.TravelDays(_game.PortIndex, _hover);
			if (days == 0)
			{
				text = $"{name}: прямого маршрута нет";
			}
			else
			{
				text = $"Плыть в {name}: {days} сут., провизии {_game.Provisions}";
				if (_game.Damaged) text += " (корпус разбит: +1 сутки)";
				string tip = _game.TradeTip(_hover);
				if (tip.Length > 0) text += "\n" + tip;
				if (_game.Provisions < days) text += " — не хватит!";
				else if (_game.NeedsLighters(_hover)) text += $" — рейд, шлюпки {GameEngine.LighterFee} золота";

				int duty = _game.DutyDue(_hover);
				text += duty > 0 ? $"\nПошлина за ваш груз: {duty}" : $"\nПошлина: {_game.DutyPerTon(_hover):0.#} за т честного товара";

				text += $"\nВ порту {_game.GuardName(_hover)}";

				CustomsRisk risk = _game.RiskAt(_hover);
				if (risk.BannedInHold + risk.BannedInStash > 0)
				{
					text += $"\nОбыск {risk.SearchPercent}%: запрещённого в трюме {risk.BannedInHold} т, в тайнике {risk.BannedInStash} т";
				}
			}
		}
		_infoLabel.Text = text;
		_infoLabel.Visible = true;
	}

	// ---------- ввод ----------
	private void SetMode(CamMode mode)
	{
		_mode = mode;
		if (mode == CamMode.Overview) _zoomTarget = _fit;
		else if (mode == CamMode.Follow) _zoomTarget = 0.8f;
	}

	public override void _UnhandledInput(InputEvent e)
	{
		if (e is InputEventMouseButton { Pressed: true } mb)
		{
			if (mb.ButtonIndex == MouseButton.WheelUp)
			{
				_zoomTarget = Mathf.Clamp(_zoomTarget * 1.1f, _zoomMin, _zoomMax);
			}
			else if (mb.ButtonIndex == MouseButton.WheelDown)
			{
				_zoomTarget = Mathf.Clamp(_zoomTarget / 1.1f, _zoomMin, _zoomMax);
			}
			else if (mb.ButtonIndex == MouseButton.Left && !Blocked)
			{
				OnMapClick(PortAt(GetGlobalMousePosition()));
			}
		}
		else if (e is InputEventMouseMotion mm && (mm.ButtonMask & MouseButtonMask.Right) != 0)
		{
			_mode = CamMode.Free;
			_camera.Position -= mm.Relative / _camera.Zoom.X;
		}
		else if (e is InputEventKey { Pressed: true, Echo: false } key)
		{
			if (key.Keycode == Key.M) SetMode(CamMode.Overview);
			else if (key.Keycode == Key.F || key.Keycode == Key.Space) SetMode(CamMode.Follow);
		}
	}

	private void OnMapClick(int port)
	{
		if (port < 0) return;
		if (port == _game.PortIndex)
		{
			OpenPort();
			return;
		}
		if (_game.TravelDays(_game.PortIndex, port) == 0)
		{
			Toast($"Из порта {_game.CurrentPort.Port.Name} нет прямого маршрута в {_game.Ports[port].Port.Name}", Gui.Red);
			return;
		}

		if (_modal != null) return;
		VoyagePlan plan = _game.PlanVoyage(port);
		ShowModal(Modal.Create($"Курс на {_game.Ports[port].Port.Name}", string.Join("\n", _game.PlanLines(plan)), Gui.Sea,
			new[]
			{
				new Modal.Choice("Отплыть", () => { CloseModal(); SetSail(port); }, _game.Provisions >= plan.Days),
				new Modal.Choice("Остаться", CloseModal),
			}, 640f));
	}

	private void SetSail(int port)
	{
		int from = _game.PortIndex;
		ActionResult result = _game.Sail(port);
		if (!result.Ok)
		{
			Toast(result.Message, Gui.Red);   // мелко или не хватило провизии
			RefreshAll();
			return;
		}

		_currentRoute = RouteBetween(from, port);
		var waypoints = new List<Vector2>(_currentRoute);
		waypoints.RemoveAt(0);   // корабль уже стоит у первой точки
		_ship.SailPath(waypoints);
		_sailing = true;
		_eventShown = false;
		if (_mode == CamMode.Free || _mode == CamMode.Overview) SetMode(CamMode.Follow);
		SpawnHazard();
		RefreshAll();
	}

	private static Vector2[] RouteBetween(int from, int to)
	{
		for (int i = 0; i < GameEngine.Links.Count; i++)
		{
			var link = GameEngine.Links[i];
			if (link.A == from && link.B == to) return World.Routes[i];
			if (link.A == to && link.B == from)
			{
				var reversed = (Vector2[])World.Routes[i].Clone();
				Array.Reverse(reversed);
				return reversed;
			}
		}
		return new[] { WorldData.PortDock[from], WorldData.PortDock[to] };
	}

	// ---------- события в пути ----------
	private void SpawnHazard()
	{
		float frac = 0.42f + GD.Randf() * 0.2f;
		Vector2 p = World.PointAlong(_currentRoute, frac, out Vector2 dir);

		if (_game.Pending is StormEvent)
		{
			var tornado = new Tornado { Position = p };
			AddChild(tornado);
			_hazard = tornado;
			_hazardTrigger = 200f;
		}
		else if (_game.Pending is PirateEvent)
		{
			Vector2 side = dir.Orthogonal();
			Vector2 q = p + side * 520f;
			if (World.IsLand(q, 120f)) q = p - side * 520f;
			if (World.IsLand(q, 120f)) q = p + dir * 420f;
			var pirate = new PirateShip { Position = q, Rotation = (p - q).Angle(), Target = _ship };
			AddChild(pirate);
			_hazard = pirate;
			_hazardTrigger = 300f;
		}
	}

	private void RemoveHazard()
	{
		if (_hazard == null) return;
		Node2D h = _hazard;
		_hazard = null;
		Tween tween = h.CreateTween();
		tween.TweenProperty(h, "modulate:a", 0.0f, 1.6);
		tween.TweenCallback(Callable.From(h.QueueFree));
	}

	private void TriggerEvent()
	{
		_eventShown = true;
		_ship.Paused = true;
		if (_game.Pending is StormEvent storm) ShowStorm(storm);
		else if (_game.Pending is PirateEvent pirates) ShowPirates(pirates);
		else _ship.Paused = false;
	}

	// ---------- прибытие и итоги событий ----------
	private void AfterVoyage()
	{
		RefreshAll();
		// событие, до которого корабль не дошёл, настигает в порту
		if (_game.Pending is StormEvent storm) ShowStorm(storm);
		else if (_game.Pending is PirateEvent pirates) ShowPirates(pirates);
		else if (_game.Pending is SeaEvent sea) ShowSea(sea);
		else if (_game.Pending is CustomsEvent customs) ShowCustoms(customs);
		else if (_game.IsOver) ShowGameOver();
		else OpenPort();
	}

	private void AfterEvent()
	{
		RemoveHazard();
		RefreshAll();
		if (_game.IsOver)
		{
			_ship.Paused = true;
			ShowGameOver();
		}
		else if (_sailing)
		{
			_ship.Paused = false;
		}
		else if (_game.Pending is CustomsEvent customs)
		{
			ShowCustoms(customs);
		}
		else if (_game.Pending is PirateEvent ambush)
		{
			ShowPirates(ambush);   // ложный сигнал бедствия оказался засадой
		}
		else
		{
			OpenPort();
		}
	}

	private void ShowModal(Control modal)
	{
		CloseModal();
		_modal = modal;
		_ui.AddChild(modal);
	}

	private void CloseModal()
	{
		if (_modal != null)
		{
			_modal.QueueFree();
			_modal = null;
		}
	}

	private void ShowStorm(StormEvent storm)
	{
		var choices = new List<Modal.Choice>();
		foreach (StormOption option in _game.StormOptions())
		{
			int index = option.Index;
			choices.Add(new Modal.Choice(
				$"{option.TacticName}\n{option.Hint}",
				() =>
				{
					ActionResult r = _game.ResolveStorm(index);
					CloseModal();
					Toast(r.Message, Gui.Gold);
					AfterEvent();
				}));
		}
		ShowModal(Modal.Create("Смерч!",
			$"Впереди водяной смерч, сила {storm.Power}, осадка судна {_game.Ship.Draft}. Чем больше осадка, тем меньше потери.\n" +
			$"Что прикажет капитан {_game.Captain.Name}?",
			Gui.Red, choices));
	}

	private void ShowPirates(PirateEvent pirates)
	{
		IArmed armed = _game.Armed;
		var choices = new List<Modal.Choice>();
		if (armed != null)
		{
			choices.Add(new Modal.Choice(
				$"Открыть огонь  —  мощь {_game.EffectiveFirepower}, залпов {armed.VolleysLeft}",
				() => Respond(PirateAction.Fire, pirates),
				armed.HasAmmunition));
		}
		choices.Add(new Modal.Choice(
			$"Уйти от боя  —  шанс {(int)(pirates.EscapeChance * 100)}%",
			() => Respond(PirateAction.Flee, pirates)));
		choices.Add(new Modal.Choice(
			$"Откупиться  —  {pirates.Ransom} золота" + (_game.Gold < pirates.Ransom ? " (не хватает!)" : ""),
			() => Respond(PirateAction.Pay, pirates), _game.Gold >= pirates.Ransom));
		choices.Add(new Modal.Choice(
			$"Отдать груз вместо золота  —  ваш груз для них стоит {_game.BarterValue()}" + (_game.BarterValue() < pirates.Ransom ? " (мало!)" : ""),
			() => Respond(PirateAction.Barter, pirates), _game.BarterValue() >= pirates.Ransom));
		if (_game.CanParley(pirates))
		{
			choices.Add(new Modal.Choice("Договориться: это люди «Чёрной Вдовы», вас знают",
				() => Respond(PirateAction.Parley, pirates)));
		}

		ShowModal(Modal.Create("Пираты по курсу!",
			$"{(pirates.Widow ? "Чёрный бриг «Чёрной Вдовы»" : "Пиратский бриг")}, сила {pirates.Strength}. " + (armed != null ? "Орудия заряжены." : "Орудий на борту нет."),
			Gui.Red, choices));
	}

	private void Respond(PirateAction action, PirateEvent pirates)
	{
		ActionResult r = _game.ResolvePirates(action);
		CloseModal();
		if (!r.Ok)
		{
			Toast(r.Message, Gui.Red);   // например, кончился боезапас: выбираем заново
			RefreshAll();
			ShowPirates(pirates);
			return;
		}
		Toast(r.Message, Gui.Gold);
		AfterEvent();
	}

	// ---------- встречи в море ----------
	private void ShowSea(SeaEvent sea)
	{
		var choices = new List<Modal.Choice>();
		for (int i = 0; i < sea.Options.Count; i++)
		{
			int index = i;
			SeaOption o = sea.Options[i];
			choices.Add(new Modal.Choice(o.Label + (o.Hint.Length > 0 ? "  —  " + o.Hint : ""), () =>
			{
				ActionResult r = _game.ResolveSea(index);
				CloseModal();
				if (!r.Ok) { Toast(r.Message, Gui.Red); ShowSea(sea); return; }
				Toast(r.Message, Gui.Gold);
				AfterEvent();
			}, o.Enabled));
		}
		ShowModal(Modal.Create(sea.Title, "По пути к порту назначения. " + sea.Text, Gui.Sea, choices, 640f));
	}

	// ---------- таможня ----------
	private void ShowCustoms(CustomsEvent c)
	{
		var found = new StringBuilder();
		foreach (SeizedItem item in c.Items)
		{
			found.Append($"  • {GameEngine.Goods[item.Good].Name}: {item.Tons} т{(item.FromStash ? " (нашли в тайнике)" : "")}\n");
		}
		string place = _game.CurrentPort.Port.Name;
		string body =
			$"Стража порта {place} поднялась на борт и вскрыла груз. Найдено запрещённого на {c.Value} золота:\n" +
			found +
			$"\nПровал взятки или схватки обойдётся дороже. Что прикажет капитан {_game.Captain.Name}?";

		string fineNote = _game.Gold < c.Fine ? $"отдадите всё золото ({_game.Gold})" : $"{c.Fine} золота";
		var choices = new List<Modal.Choice>
		{
			new($"Заплатить штраф  —  {fineNote}, груз конфискуют, подозрение +20",
				() => ResolveCustomsChoice(CustomsAction.PayFine, c)),
			new($"Дать взятку  —  {c.BribeCost} золота, шанс {(int)Math.Round(c.BribeChance * 100)}%" + (_game.Gold < c.BribeCost ? " (не хватает!)" : ""),
				() => ResolveCustomsChoice(CustomsAction.Bribe, c), _game.Gold >= c.BribeCost),
			new($"Вырваться силой  —  шанс {(int)Math.Round(c.ResistChance * 100)}%" + (c.CanFire ? ", будет залп" : "") + ", репутация торговца −10",
				() => ResolveCustomsChoice(CustomsAction.Resist, c)),
		};
		ShowModal(Modal.Create("Таможенный досмотр!", body, Gui.Red, choices, 680f));
	}

	private void ResolveCustomsChoice(CustomsAction action, CustomsEvent c)
	{
		ActionResult r = _game.ResolveCustoms(action);
		CloseModal();
		if (!r.Ok)
		{
			Toast(r.Message, Gui.Red);
			RefreshAll();
			ShowCustoms(c);
			return;
		}
		Toast(r.Message, Gui.Gold);
		RefreshAll();
		if (_game.IsOver) ShowGameOver();
		else OpenPort();
	}

	// ---------- репутация ----------
	private string TrustLines()
	{
		var sb = new StringBuilder();
		for (int i = 0; i < GameEngine.KeyNpcs.Count; i++)
		{
			sb.Append($"    {GameEngine.KeyNpcs[i].Name}: {_game.Trust(i)} / 100\n");
		}
		return sb.ToString().TrimEnd();
	}

	private static string RepWord(int v) =>
		v <= -50 ? "позорная" : v < -10 ? "дурная" : v <= 10 ? "обычная" : v < 50 ? "хорошая" : "отличная";

	private void ShowContracts()
	{
		if (_modal != null) return;
		var win = new ContractWindow();
		win.Setup(_game, ContractWindow.Mode.Log, "Мои контракты", RefreshAllExceptWindow,
			(msg, ok) => { Toast(msg, ok ? Gui.Green : Gui.Red); if (_game.IsOver) { CloseModal(); ShowGameOver(); } },
			() => { CloseModal(); RefreshAll(); });
		ShowModal(win);
	}

	private void ShowHelp()
	{
		if (_modal != null) return;
		ShowModal(Modal.Create("Как играть", GameEngine.HowToPlay, Gui.Sea,
			new[] { new Modal.Choice("Понятно", CloseModal) }, 760f));
	}

	// ---------- для обучения ----------
	public bool WindowOpen => _modal != null || (_town?.Talking ?? false);
	public bool Sailing => _sailing;

	public Rect2? TutorialRect(string key)
	{
		if (_town != null) return _town.TutorialRect(key);
		if (_modal != null || _sailing || !key.StartsWith("port")) return null;
		Vector2 at = GetViewport().GetCanvasTransform() * WorldData.PortCoast[int.Parse(key[4..])];
		return new Rect2(at - new Vector2(55f, 55f), new Vector2(110f, 110f));
	}

	private void ShowReputation()
	{
		if (_modal != null) return;
		int m = _game.MerchantRep, f = _game.SmugglerFame, s = _game.Suspicion;
		double discount = m * 0.05;
		string body =
			$"Репутация торговца: {m}  ({RepWord(m)})\n" +
			(discount >= 0 ? $"    скидка на покупки {discount:0.#}%\n" : $"    наценка на покупки {-discount:0.#}%\n") +
			$"    с {GameEngine.BigOrderRep} крупные заказы, с {GameEngine.TwoOrdersRep} два заказа сразу; меньше пошлина и реже обыски\n" +
			"    растёт от честных сделок, падает, если поймали с контрабандой\n\n" +
			$"Слава контрабандиста: {f}  ({RepWord(f)})\n" +
			$"    цена запрещённого из-под полы {(f >= 0 ? "+" : "−")}{Math.Abs(f * 0.05):0.#}%, взятки удаются чаще\n" +
			$"    выше плата за тёмные заказы; с {GameEngine.WaryFame} честные купцы сторонятся вас\n" +
			"    растёт от продажи запрещённого и от находок на досмотре\n\n" +
			$"Подозрение стражи: {s} / 100\n" +
			$"    шанс обыска в портах +{(int)Math.Round(0.3 * s)}%, шанс найти тайник {_game.StashFindPercent()}%\n" +
			"    спадает на 1 за сутки; можно «подмазать» стражу в порт-конторе\n\n" +
			"Доверие ключевых людей:\n" + TrustLines() + "\n\n" +
			$"{GameEngine.ChapterName(_game.Chapter)}. Долг: собрано {_game.Progress} из {_game.Goal}" +
			$"\nРозыск: {_game.WantedName} · сложность: {GameEngine.LevelName(_game.Level)}" +
			(_game.HasInstallment ? $"\nСледующий взнос: {_game.NextPayment} до {_game.NextPaymentDay}-х суток" : "") +
			$"\nЖалованье команде: {_game.DailyWage} за сутки в море" + "\n" +
			$"Выбранный путь: {(_game.Pledge switch { StoryPath.Honest => "честный капитан", StoryPath.Widow => "«Чёрная Вдова»", StoryPath.Deal => "сделка со стражей", _ => "пока не выбран" })}";
		ShowModal(Modal.Create("Репутация", body, Gui.Sea,
			new[] { new Modal.Choice("Закрыть", CloseModal) }, 640f));
	}

	private void ShowGameOver()
	{
		ShowModal(Modal.Create(
			_game.Won ? (_game.EndingTitle.Length > 0 ? _game.EndingTitle : "Конец истории") : "Плавание окончено",
			_game.EndText,
			_game.Won ? Gui.Green : Gui.Red,
			new[] { new Modal.Choice("В главное меню", () => _exitToMenu()) }, 760f));
	}

	// ---------- город ----------
	private void OpenPort()
	{
		if (_town != null || _modal != null || _sailing) return;
		// город лежит на слое ниже интерфейса: верхняя панель, журнал и всплывающие сообщения остаются поверх
		_townLayer = new CanvasLayer { Layer = 9 };
		AddChild(_townLayer);
		_town = new TownScene();
		_town.Setup(_game, RefreshAllExceptWindow, (msg, ok) => Toast(msg, ok ? Gui.Green : Gui.Red), ClosePort);
		_townLayer.AddChild(_town);
		foreach (Control c in _mapOnlyUi) c.Visible = false;
	}

	private void RefreshAllExceptWindow()
	{
		_hud.Refresh(_sailing);
		RefreshJournal();
	}

	private void ClosePort()
	{
		if (_town == null) return;
		_townLayer.QueueFree();
		_townLayer = null;
		_town = null;
		foreach (Control c in _mapOnlyUi) c.Visible = true;
		if (_game.TutorialActive) SetMode(CamMode.Overview);   // чтобы нужный порт был на экране
		RefreshAll();
		if (_game.IsOver)
		{
			ShowGameOver();
		}
		else
		{
			Toast("Выберите порт назначения на карте", Gui.Cream);
		}
	}

	// ---------- рисование ----------
	public override void _Draw()
	{
		DrawRoutes();

		for (int i = 0; i < 6; i++)
		{
			if (i == _hover || (i == _game.PortIndex && !_sailing))
			{
				float pulse = 0.5f + 0.5f * Mathf.Sin(_time * 4f);
				Color c = i == _game.PortIndex ? Gui.Gold : Gui.Cream;
				DrawArc(WorldData.PortDock[i], 62f + 4f * pulse, 0f, Mathf.Tau, 48, new Color(c.R, c.G, c.B, 0.9f), 4f, true);
			}
		}
	}

	private void DrawRoutes()
	{
		for (int i = 0; i < GameEngine.Links.Count; i++)
		{
			var link = GameEngine.Links[i];
			bool active = IsActiveLink(link);
			bool hovered = active && _hover >= 0 && (link.A == _hover || link.B == _hover);
			Color color;
			float width;
			float dash;
			if (hovered)
			{
				color = new Color(1f, 0.95f, 0.6f, 1f);
				width = 9f;
				dash = 22f;
			}
			else if (active)
			{
				color = new Color(Gui.Gold.R, Gui.Gold.G, Gui.Gold.B, 0.85f);
				width = 6f;
				dash = 18f;
			}
			else
			{
				color = new Color(1f, 1f, 1f, 0.2f);
				width = 3f;
				dash = 10f;
			}

			Vector2[] path = World.Routes[i];
			for (int k = 0; k + 1 < path.Length; k++)
			{
				DrawDashedLine(path[k], path[k + 1], color, width, dash, true, true);
			}
		}
	}
}
