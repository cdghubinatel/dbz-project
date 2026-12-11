using Godot;
using System;

/// <summary>
/// Um lutador do duelo: HP, carga visual e origem do feixe. Envolve o modelo
/// existente (Goku ou Kid Buu) e reaproveita as animações/poses do personagem.
/// </summary>
public partial class Duelist : Node3D
{
	[Export] public string Id = "goku";
	[Export] public int MaxHp = DuelRules.MaxHp;

	public int Hp { get; private set; } = DuelRules.MaxHp;
	public float Charge { get; private set; }
	public Node3D BeamOrigin { get; private set; }
	public float ChestHeight { get; private set; } = 2.0f;
	public float Height { get; private set; } = 3.2f;
	public Label3D NameTag { get; private set; }
	public Node3D Model { get; private set; }

	private GokuController _goku;
	private KidBuuController _buu;
	private MeshInstance3D _chargeOrb;
	private bool _charging;
	private bool _chargeOrbVisible = true;
	private bool _fullPulse;
	private Tween _pulseTween;
	private Tween _lungeTween;
	private double _firePoseUntil;
	private float _targetHeight = 3.2f;

	// No duelo a carga para antes de a animação curvar o tronco: o Goku
	// fica ereto, com as mãos na altura do quadril. No disparo os braços
	// são empurrados à frente pela pose procedural do GokuController. A
	// cena do Genki Dama mantém o padrão de 1,4 s, em que a animação já
	// está com os braços erguidos.
	private const double DuelChargingPoseTime = 0.5;

	/// <summary>
	/// Calcula a caixa dos meshes do modelo e encosta os pés no chão do nó,
	/// independentemente da escala/origem do FBX.
	/// </summary>
	public void AlignToGround()
	{
		if (Model == null)
			return;

		Aabb bounds = ComputeBounds();

		if (bounds.Size.Y <= 0.0f)
			return;

		float scaleY = Math.Max(0.0001f, GlobalTransform.Basis.Scale.Y);
		Model.Position -= new Vector3(0.0f, bounds.Position.Y / scaleY, 0.0f);
		Height = bounds.Size.Y;
		ChestHeight = Math.Max(1.0f, bounds.Size.Y * 0.62f);
		BeamOrigin.Position = new Vector3(0.0f, ChestHeight, 0.0f);
		_chargeOrb.Position = Vector3.Zero;
		AlignNameTag();

		Aabb aligned = ComputeBounds();

		GD.Print(
			$"Duel: {Id} altura={aligned.Size.Y:0.00} peito={ChestHeight:0.00} base={aligned.Position.Y:0.00}."
		);
	}

	/// <summary>Escala o modelo para uma altura comum e reencosta no chão.</summary>
	/// <summary>
	/// Aplica escala e deslocamento medidos do modelo (o AABB de mesh com skin
	/// não é confiável no primeiro frame).
	/// </summary>
	public void Configure(float scale, float groundOffset, float height = 3.2f)
	{
		Scale = Vector3.One;

		if (Model != null)
		{
			// Multiplica a escala de importação (o Goku vem com 0.1 no nó raiz).
			Model.Scale *= Vector3.One * scale;
			Model.Position += new Vector3(0.0f, groundOffset, 0.0f);

		}

		GD.Print($"Duel: {Id} escala={Model?.Scale} offset={Model?.Position.Y:0.00}.");

		Height = height;
		ChestHeight = height * 0.62f;
		BeamOrigin.Position = new Vector3(0.0f, ChestHeight, 0.0f);
		AlignNameTag();
	}

	private void ApplyNormalization()
	{
		Aabb bounds = ComputeBounds();
		float height = bounds.Size.Y;

		if (height > 0.01f)
			Scale *= _targetHeight / height;

		AlignToGround();
	}

	public void SetNameTag(string text, Color color)
	{
		NameTag = new Label3D
		{
			Name = "NameTag",
			Text = text,
			FontSize = 64,
			OutlineSize = 18,
			Modulate = color,
			Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
			NoDepthTest = true,
			TopLevel = true,
			PixelSize = 0.006f,
		};

		AddChild(NameTag);
		AlignNameTag();
	}

	public override void _ExitTree()
	{
		StopFullPulse();
		_lungeTween?.Kill();
		_lungeTween = null;
	}

	public override void _Process(double delta)
	{
		AlignNameTag();
	}

	private void AlignNameTag()
	{
		if (NameTag == null)
			return;

		NameTag.GlobalPosition = GlobalPosition + Vector3.Up * (Height + 0.55f);
	}

	public Aabb ComputeBounds()
	{
		bool hasBounds = false;
		Aabb bounds = default;

		foreach (MeshInstance3D mesh in FindAll<MeshInstance3D>(Model))
		{
			// Efeitos com TopLevel (brilho no peito) não seguem o nó; ignorá-los
			// evita que eles travem a altura calculada.
			if (mesh.TopLevel)
				continue;

			Aabb world = mesh.GlobalTransform * mesh.GetAabb();

			if (!hasBounds)
			{
				bounds = world;
				hasBounds = true;
			}
			else
			{
				bounds = bounds.Merge(world);
			}
		}

		return bounds;
	}

	public void Bind(string id, Node3D model)
	{
		Id = id;
		Model = model;
		_goku = FindChildOfType<GokuController>(model);
		_buu = FindChildOfType<KidBuuController>(model);

		if (_goku != null)
		{
			_goku.ChargingPoseTime = DuelChargingPoseTime;
			// A carga do duelo dura ~2 s; em velocidade 1 a pose de mãos no
			// quadril aparece em 0,6 s, acompanhando o gesto do jogador.
			_goku.ChargingPlaybackSpeed = 1.0f;
		}

		Hp = MaxHp;

		BeamOrigin = new Node3D
		{
			Name = "BeamOrigin",
			Position = new Vector3(0.0f, 2.2f, 0.6f),
		};

		AddChild(BeamOrigin);
		CreateChargeOrb();
		ResetForRound();
	}

	public void ResetForRound()
	{
		Hp = MaxHp;
		Charge = 0.0f;
		_charging = false;
		StopFullPulse();
		UpdateVisuals();
	}

	public void ShowChargeOrb(bool visible)
	{
		_chargeOrbVisible = visible;

		if (_chargeOrb != null && !visible)
			_chargeOrb.Visible = false;
	}

	public void SetCharge(float charge)
	{
		Charge = Math.Clamp(charge, 0.0f, 1.0f);

		if (!_charging && Charge > 0.05f)
		{
			_charging = true;
			_goku?.StartCharging(DuelChargingPoseTime);
		}
		else if (_charging && Charge <= 0.02f)
		{
			_charging = false;
			_goku?.StopAtChargingPose();
		}

		if (DuelAssist.IsFullCharge(Charge) && !_fullPulse)
			StartFullPulse();
		else if (!DuelAssist.IsFullCharge(Charge) && _fullPulse)
			StopFullPulse();

		if (Time.GetTicksMsec() / 1000.0 >= _firePoseUntil)
			_buu?.SetDuelPose(Charge, false);

		UpdateVisuals();
	}

	public void Fire(float charge, Vector3 target)
	{
		Charge = 0.0f;
		_charging = false;
		StopFullPulse();

		Vector3 direction = target - GlobalPosition;
		direction.Y = 0.0f;

		if (direction.LengthSquared() > 0.001f)
		{
			direction = direction.Normalized();
			Vector3 rest = Position;
			_lungeTween?.Kill();
			_lungeTween = CreateTween();
			_lungeTween
				.TweenProperty(this, "position", rest + direction * 0.45f, 0.12f)
				.SetTrans(Tween.TransitionType.Quad)
				.SetEase(Tween.EaseType.Out);
			_lungeTween
				.TweenProperty(this, "position", rest, 0.30f)
				.SetTrans(Tween.TransitionType.Quad)
				.SetEase(Tween.EaseType.InOut);
		}

		if (_goku != null)
			_goku.PlayDuelAttack();
		else
		{
			_buu?.SetDuelPose(0.0f, true);
			_firePoseUntil = Time.GetTicksMsec() / 1000.0 + 0.6;
		}

		UpdateVisuals();
	}

	public void SetHp(int hp)
	{
		Hp = Math.Clamp(hp, 0, MaxHp);
	}

	public void ApplyDamage(int amount)
	{
		Hp = Math.Max(0, Hp - Math.Max(0, amount));
		_buu?.ReactToGenkiDama();
	}

	public bool OutOfFrame { get; private set; }

	public void SetOutOfFrame(bool outOfFrame)
	{
		OutOfFrame = outOfFrame;
	}

	private void CreateChargeOrb()
	{
		SphereMesh mesh = new()
		{
			Radius = 0.18f,
			Height = 0.36f,
			RadialSegments = 16,
			Rings = 8,
		};

		StandardMaterial3D material = new()
		{
			AlbedoColor = new Color(0.45f, 0.85f, 1.0f),
			EmissionEnabled = true,
			Emission = new Color(0.35f, 0.8f, 1.0f),
			EmissionEnergyMultiplier = 2.0f,
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
		};

		mesh.Material = material;

		_chargeOrb = new MeshInstance3D
		{
			Name = "ChargeOrb",
			Mesh = mesh,
			Visible = false,
		};

		BeamOrigin.AddChild(_chargeOrb);
	}

	private void UpdateVisuals()
	{
		if (_chargeOrb == null)
			return;

		_chargeOrb.Visible = _chargeOrbVisible && Charge > 0.02f;

		if (_fullPulse)
			return;

		float scale = 0.35f + Charge * 1.6f;
		_chargeOrb.Scale = new Vector3(scale, scale, scale);
	}

	private void StartFullPulse()
	{
		if (_chargeOrb == null)
			return;

		_fullPulse = true;
		float scale = 0.35f + Charge * 1.6f;
		_pulseTween = CreateTween().SetLoops();
		_pulseTween.TweenProperty(
			_chargeOrb,
			"scale",
			Vector3.One * scale * 1.25f,
			0.20f
		);
		_pulseTween.TweenProperty(_chargeOrb, "scale", Vector3.One * scale, 0.20f);
	}

	private void StopFullPulse()
	{
		_fullPulse = false;
		_pulseTween?.Kill();
		_pulseTween = null;
	}

	private static System.Collections.Generic.IEnumerable<T> FindAll<T>(Node root)
		where T : Node
	{
		if (root is T match)
			yield return match;

		foreach (Node child in root.GetChildren())
		{
			foreach (T found in FindAll<T>(child))
				yield return found;
		}
	}

	private static T FindChildOfType<T>(Node root)
		where T : Node
	{
		if (root is T match)
			return match;

		foreach (Node child in root.GetChildren())
		{
			T found = FindChildOfType<T>(child);
			if (found != null)
				return found;
		}

		return null;
	}
}
