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
	public Node3D Model { get; private set; }

	private GokuController _goku;
	private KidBuuController _buu;
	private MeshInstance3D _chargeOrb;
	private bool _charging;

	public void Bind(string id, Node3D model)
	{
		Id = id;
		Model = model;
		_goku = FindChildOfType<GokuController>(model);
		_buu = FindChildOfType<KidBuuController>(model);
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
		UpdateVisuals();
	}

	public void SetCharge(float charge)
	{
		Charge = Math.Clamp(charge, 0.0f, 1.0f);

		if (!_charging && Charge > 0.05f)
		{
			_charging = true;
			_goku?.StartCharging();
			_buu?.BeginGlow(0.2f);
		}
		else if (_charging && Charge <= 0.02f)
		{
			_charging = false;
			_goku?.StopAtChargingPose();
		}

		_buu?.SetDuelPose(Charge, false);
		UpdateVisuals();
	}

	public void Fire(float charge, Vector3 target)
	{
		Charge = 0.0f;
		_charging = false;

		if (_goku != null)
			_goku.PlayThrow(target);
		else
			_buu?.SetDuelPose(0.0f, true);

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

		_chargeOrb.Visible = Charge > 0.02f;
		float scale = 0.35f + Charge * 1.6f;
		_chargeOrb.Scale = new Vector3(scale, scale, scale);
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
