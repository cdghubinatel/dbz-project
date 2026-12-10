using Godot;

/// <summary>HUD do duelo: HP, carga, placar de rounds e avisos centrais.</summary>
public partial class DuelHud : CanvasLayer
{
	private ProgressBar _hpA;
	private ProgressBar _hpB;
	private ProgressBar _chargeA;
	private ProgressBar _chargeB;
	private Label _score;
	private Label _statusA;
	private Label _statusB;
	private Label _center;
	private Label _hint;
	private Label _assistA;
	private Label _assistB;
	private Label _attractLabel;
	private Label _nameA;
	private Label _nameB;
	private PosePreview _preview;
	private readonly FullChargeLatch _fullA = new();
	private readonly FullChargeLatch _fullB = new();
	private Tween _pulseA;
	private Tween _pulseB;

	public override void _ExitTree()
	{
		_pulseA?.Kill();
		_pulseB?.Kill();
	}

	public override void _Ready()
	{
		Control root = new()
		{
			Name = "HudRoot",
			MouseFilter = Control.MouseFilterEnum.Ignore,
		};

		AddChild(root);
		root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		_hpA = BuildBar(root, new Vector2(48, 40), "GOKU", new Color(0.35f, 0.8f, 1.0f));
		_chargeA = BuildBar(root, new Vector2(48, 78), "", new Color(1.0f, 0.7f, 0.2f), 18);
		_statusA = BuildLabel(root, new Vector2(48, 100), 14, new Color(0.86f, 0.92f, 0.97f));

		_hpB = BuildBar(
			root,
			new Vector2(48, 40),
			"KID BUU",
			new Color(1.0f, 0.35f, 0.35f),
			right: true
		);
		_chargeB = BuildBar(
			root,
			new Vector2(48, 78),
			"",
			new Color(1.0f, 0.55f, 0.2f),
			18,
			right: true
		);
		_statusB = BuildLabel(root, new Vector2(48, 100), 14, new Color(0.86f, 0.92f, 0.97f), true);

		_score = BuildLabel(root, new Vector2(0, 30), 34, new Color(1.0f, 0.75f, 0.25f), false, true);
		_center = BuildLabel(root, new Vector2(0, 0), 44, new Color(1.0f, 1.0f, 1.0f), false, true);
		_center.VerticalAlignment = VerticalAlignment.Center;
		_center.AnchorTop = 0.5f;
		_center.AnchorBottom = 0.5f;
		_center.OffsetLeft = 0;
		_center.OffsetRight = 0;
		_center.OffsetTop = -60;
		_center.OffsetBottom = 60;

		_hint = BuildLabel(root, new Vector2(0, 0), 20, new Color(0.86f, 0.92f, 0.97f), false, true);
		_hint.VerticalAlignment = VerticalAlignment.Center;
		_hint.AnchorTop = 0.5f;
		_hint.AnchorBottom = 0.5f;
		_hint.OffsetTop = 64;
		_hint.OffsetBottom = 110;

		_chargeA.Value = 0;
		_chargeB.Value = 0;

		_attractLabel = BuildLabel(
			root,
			Vector2.Zero,
			26,
			new Color(1.0f, 0.78f, 0.30f),
			false,
			true
		);
		_attractLabel.Text = "MODO ATRAÇÃO  //  PRESSIONE QUALQUER TECLA";
		_attractLabel.Visible = false;
		_attractLabel.VerticalAlignment = VerticalAlignment.Center;
		_attractLabel.AnchorTop = 1.0f;
		_attractLabel.AnchorBottom = 1.0f;
		_attractLabel.OffsetTop = -80.0f;
		_attractLabel.OffsetBottom = -36.0f;

		_assistA = BuildAssist(root, false);
		_assistB = BuildAssist(root, true);

		_preview = new PosePreview
		{
			Name = "PosePreview",
			AnchorLeft = 1.0f,
			AnchorRight = 1.0f,
			AnchorTop = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = -296.0f,
			OffsetRight = -24.0f,
			OffsetTop = -196.0f,
			OffsetBottom = -64.0f,
		};

		root.AddChild(_preview);
	}

	public void SetPreviewEnabled(bool enabled) => _preview?.SetEnabled(enabled);

	public void SetPlayerNames(string playerA, string playerB)
	{
		if (_nameA != null)
			_nameA.Text = playerA;
		if (_nameB != null)
			_nameB.Text = playerB;
	}

	public void SetAttract(bool visible)
	{
		if (_attractLabel != null)
			_attractLabel.Visible = visible;

		// O aviso de atração ocupa a mesma faixa da assistência.
		if (_assistA != null)
			_assistA.Visible = !visible;
		if (_assistB != null)
			_assistB.Visible = !visible;

		if (_preview != null)
			_preview.Visible = !visible;
	}

	public void UpdatePreview(DuelPoseFrame frame, bool twoPlayers)
	{
		_preview?.SetFrame(frame, twoPlayers);
	}

	private Label BuildAssist(Control root, bool right)
	{
		Font font = GD.Load<FontFile>("res://assets/fonts/Rajdhani-Bold.ttf");

		Label label = new()
		{
			Text = "",
			MouseFilter = Control.MouseFilterEnum.Ignore,
			HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left,
			AnchorTop = 1.0f,
			AnchorBottom = 1.0f,
			OffsetLeft = right ? 24.0f : 48.0f,
			OffsetRight = right ? -48.0f : -24.0f,
			OffsetTop = -70.0f,
			OffsetBottom = -34.0f,
		};

		if (right)
		{
			label.AnchorLeft = 0.0f;
			label.AnchorRight = 1.0f;
		}
		else
		{
			label.AnchorLeft = 0.0f;
			label.AnchorRight = 1.0f;
		}

		if (font != null)
			label.AddThemeFontOverride("font", font);

		label.AddThemeFontSizeOverride("font_size", 19);
		label.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.9f));
		label.AddThemeConstantOverride("outline_size", 6);
		root.AddChild(label);
		return label;
	}

	public void SetAssist(int index, string text, Color color)
	{
		Label label = index == 0 ? _assistA : _assistB;

		if (label == null)
			return;

		label.Text = text;
		label.AddThemeColorOverride("font_color", color);
	}

	public void Update(
		DuelFlow flow,
		float chargeA,
		float chargeB,
		bool outA,
		bool outB
	)
	{
		_hpA.Value = flow.HpA;
		_hpB.Value = flow.HpB;
		_chargeA.Value = chargeA * 100.0f;
		_chargeB.Value = chargeB * 100.0f;
		UpdateFullCharge(0, chargeA);
		UpdateFullCharge(1, chargeB);
		_score.Text = $"{flow.WinsA}  —  {flow.WinsB}";

		_statusA.Text = outA
			? "PROCURE A CÂMERA"
			: chargeA >= DuelRules.MinCharge
				? $"CARGA {chargeA * 100.0f:0}%"
				: "CARREGUE!";
		_statusB.Text = outB
			? "PROCURE A CÂMERA"
			: chargeB >= DuelRules.MinCharge
				? $"CARGA {chargeB * 100.0f:0}%"
				: "CARREGUE!";
	}

	private void UpdateFullCharge(int index, float charge)
	{
		if (index == 0)
		{
			bool wasFull = _fullA.Active;
			bool full = _fullA.Update(charge);

			if (full == wasFull)
				return;

			_pulseA?.Kill();
			_pulseA = null;

			if (full)
			{
				_pulseA = CreateTween().SetLoops();
				_pulseA.TweenProperty(_chargeA, "modulate", new Color(1.5f, 1.35f, 0.6f), 0.25f);
				_pulseA.TweenProperty(_chargeA, "modulate", new Color(1.0f, 1.0f, 1.0f), 0.25f);
			}
			else
			{
				_chargeA.Modulate = new Color(1.0f, 1.0f, 1.0f);
			}

			return;
		}

		bool wasFullB = _fullB.Active;
		bool fullB = _fullB.Update(charge);

		if (fullB == wasFullB)
			return;

		_pulseB?.Kill();
		_pulseB = null;

		if (fullB)
		{
			_pulseB = CreateTween().SetLoops();
			_pulseB.TweenProperty(_chargeB, "modulate", new Color(1.5f, 1.35f, 0.6f), 0.25f);
			_pulseB.TweenProperty(_chargeB, "modulate", new Color(1.0f, 1.0f, 1.0f), 0.25f);
		}
		else
		{
			_chargeB.Modulate = new Color(1.0f, 1.0f, 1.0f);
		}
	}

	public void SetCenter(string text) => _center.Text = text;

	public void SetHint(string text) => _hint.Text = text;

	public void ShowTutorial(bool visible)
	{
		_hint.Text = visible
			? "MÃOS NO QUADRIL = CARREGAR   //   BRAÇOS ESTENDIDOS = DISPARAR"
			: "";
	}

	private ProgressBar BuildBar(
		Control root,
		Vector2 position,
		string title,
		Color color,
		float height = 28,
		bool right = false
	)
	{
		ProgressBar bar = new()
		{
			Name = $"Bar{position.X:0}_{position.Y:0}_{height:0}_{(right ? "R" : "L")}",
			MinValue = 0,
			MaxValue = 100,
			Value = 100,
			ShowPercentage = false,
			CustomMinimumSize = new Vector2(320, height),
			AnchorLeft = right ? 1.0f : 0.0f,
			AnchorRight = right ? 1.0f : 0.0f,
			OffsetLeft = right ? -position.X - 320 : position.X,
			OffsetRight = right ? -position.X : position.X + 320,
			OffsetTop = position.Y,
			OffsetBottom = position.Y + height,
		};

		StyleBoxFlat fill = new()
		{
			BgColor = color,
			CornerRadiusTopLeft = 3,
			CornerRadiusTopRight = 3,
			CornerRadiusBottomLeft = 3,
			CornerRadiusBottomRight = 3,
		};

		StyleBoxFlat background = new() { BgColor = new Color(0.05f, 0.07f, 0.1f, 0.85f) };

		bar.AddThemeStyleboxOverride("fill", fill);
		bar.AddThemeStyleboxOverride("background", background);
		root.AddChild(bar);

		if (!string.IsNullOrEmpty(title))
		{
			Label label = BuildLabel(
				root,
				new Vector2(position.X, position.Y + height + 2),
				14,
				color,
				right
			);
			label.Text = title;

			if (right)
				_nameB = label;
			else
				_nameA = label;
		}

		return bar;
	}

	private Label BuildLabel(
		Control root,
		Vector2 position,
		int size,
		Color color,
		bool right = false,
		bool centered = false
	)
	{
		Font font = GD.Load<FontFile>("res://assets/fonts/Rajdhani-Bold.ttf");

		Label label = new()
		{
			Text = "",
			MouseFilter = Control.MouseFilterEnum.Ignore,
			HorizontalAlignment = centered
				? HorizontalAlignment.Center
				: right
					? HorizontalAlignment.Right
					: HorizontalAlignment.Left,
			AnchorLeft = right ? 1.0f : 0.0f,
			AnchorRight = right ? 1.0f : 0.0f,
			OffsetLeft = right ? -position.X - 320 : position.X,
			OffsetRight = right ? -position.X : position.X + 320,
			OffsetTop = position.Y,
			OffsetBottom = position.Y + 24,
		};

		if (centered)
		{
			label.AnchorLeft = 0.0f;
			label.AnchorRight = 1.0f;
			label.OffsetLeft = 0;
			label.OffsetRight = 0;
		}

		if (font != null)
			label.AddThemeFontOverride("font", font);

		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);
		root.AddChild(label);
		return label;
	}
}
