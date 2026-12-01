using Godot;
using System.Collections.Generic;
using System.Linq;

public partial class FlameAura : MeshInstance3D
{
	[Export] public Skeleton3D TargetSkeleton;
	[Export] public float FlameWidth = 0.5f;     // Aumentado para chamas mais encorpadas
	[Export] public float FlameHeight = 0.5f;    // Aumentado para chamas mais altas
	[Export] public float AnimationSpeed = 3.5f;  // Acelerado para movimento mais natural de fogo
	[Export] public int Slices = 40;
	[Export] public float BodyPadding = 0.10f;
	[Export] public float TonguesPerSide = 20f;   // Mais chamas ao longo do corpo
	[Export] public float Smoothing = 14f;
	[Export] public Color CoreColor = new Color(0.65f, 0.9f, 1.0f, 0.7f); // Base mais opaca
	[Export] public Color TipColor = new Color(0.1f, 0.45f, 1.0f, 0.25f);  // Alpha ajustado para visibilidade
	[Export] public Color InnerColor = new Color(0.9f, 0.98f, 1.0f, 1.0f);
	[Export] public float BodyAlpha = 0.0f;   // opacidade do preenchimento do corpo
	[Export] public float FlameScale = 10.0f;
	
	private readonly string[] BoneNames =
	{
		"mixamorig_LeftFoot", "mixamorig_LeftLeg", "mixamorig_LeftUpLeg",
		"mixamorig_Hips", "mixamorig_Spine", "mixamorig_Spine1", "mixamorig_Spine2",
		"mixamorig_Neck", "mixamorig_Head", "mixamorig_HeadTop_End",
		"mixamorig_LeftShoulder", "mixamorig_LeftArm", "mixamorig_LeftForeArm", "mixamorig_LeftHand",
		"mixamorig_RightShoulder", "mixamorig_RightArm", "mixamorig_RightForeArm", "mixamorig_RightHand",
		"mixamorig_RightUpLeg", "mixamorig_RightLeg", "mixamorig_RightFoot"
	};

	private readonly List<int> _boneIds = new();
	private readonly List<Vector2> _points = new();
	private readonly ArrayMesh _mesh = new();
	private StandardMaterial3D _material;
	private float _time;
	private float[] _smL, _smR;
	private float _energy = 0f;
	private float _externalEnergy = 0f;
	private bool _useExternalEnergy = false;
	private int _leftShoulderId = -1;
	private int _leftHandId = -1;
	private int _rightShoulderId = -1;
	private int _rightHandId = -1;
	private int _hipsId = -1;
	private int _headId = -1;

	public float Energy => _energy;
	public bool UseExternalEnergy
	{
		get => _useExternalEnergy;
		set => _useExternalEnergy = value;
	}

	public override void _Ready()
	{
		Mesh = _mesh;

		if (TargetSkeleton == null)
		{
			TargetSkeleton = GetNodeOrNull<Skeleton3D>("../../Skeleton3D");
			if (TargetSkeleton == null)
				TargetSkeleton = GetNodeOrNull<Skeleton3D>("../Skeleton3D");
			if (TargetSkeleton == null)
				TargetSkeleton = GetTree().Root.FindChild("Skeleton3D", true, false) as Skeleton3D;
		}

		if (TargetSkeleton == null)
		{
			GD.PrintErr("FlameAura: associe o Target Skeleton no Inspector.");
			return;
		}

		foreach (string boneName in BoneNames)
		{
			int id = TargetSkeleton.FindBone(boneName);
			if (id >= 0) _boneIds.Add(id);
			else GD.PrintErr($"FlameAura: osso não encontrado: {boneName}");
		}

		_leftShoulderId = TargetSkeleton.FindBone("mixamorig_LeftShoulder");
		_leftHandId = TargetSkeleton.FindBone("mixamorig_LeftHand");
		_rightShoulderId = TargetSkeleton.FindBone("mixamorig_RightShoulder");
		_rightHandId = TargetSkeleton.FindBone("mixamorig_RightHand");
		_hipsId = TargetSkeleton.FindBone("mixamorig_Hips");
		_headId = TargetSkeleton.FindBone("mixamorig_Head");

		_material = new StandardMaterial3D
		{
			AlbedoColor = Colors.White,
			VertexColorUseAsAlbedo = true,
			Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			BlendMode = BaseMaterial3D.BlendModeEnum.Add,
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
			CullMode = BaseMaterial3D.CullModeEnum.Disabled,
			NoDepthTest = false
		};

		MaterialOverride = _material;
	}

	public void SetExternalEnergy(float energy)
	{
		_externalEnergy = Mathf.Clamp(energy, 0f, 1f);
		_useExternalEnergy = true;
	}

	public override void _Process(double delta)
	{
		if (TargetSkeleton == null || _boneIds.Count < 3)
			return;

		float targetEnergy;
		if (_useExternalEnergy)
		{
			targetEnergy = _externalEnergy;
		}
		else
		{
			targetEnergy = CalculateTargetEnergy();
		}

		// Carrega mais rapidamente e descarrega de forma suave.
		float speed = targetEnergy > _energy ? 6.0f : 1.3f;
		float blend = 1f - Mathf.Exp(-speed * (float)delta);

		_energy = Mathf.Lerp(_energy, targetEnergy, blend);

		if (_energy <= 0.005f)
		{
			if (_mesh.GetSurfaceCount() > 0)
				_mesh.ClearSurfaces();

			return;
		}

		_time += (float)delta * AnimationSpeed;
		BuildFlameMesh((float)delta);
	}

	private Vector2 BonePos(int id)
	{
		Vector3 local = ToLocal(TargetSkeleton.ToGlobal(TargetSkeleton.GetBoneGlobalPose(id).Origin));
		return new Vector2(local.X, local.Y);
	}

	private void CollectPoints()
	{
		_points.Clear();
		foreach (int id in _boneIds)
		{
			Vector2 p = BonePos(id);
			_points.Add(p);

			int parent = TargetSkeleton.GetBoneParent(id);
			if (parent >= 0 && _boneIds.Contains(parent))
			{
				Vector2 pp = BonePos(parent);
				for (int k = 1; k < 4; k++) _points.Add(p.Lerp(pp, k / 4f));
			}
		}
	}

	private static float Hash(float n)
	{
		float s = Mathf.Sin(n * 12.9898f) * 43758.5453f;
		return s - Mathf.Floor(s);
	}

	private static void Blur(float[] a)
	{
		float prev = a[0];
		for (int i = 1; i < a.Length - 1; i++)
		{
			float cur = a[i];
			a[i] = (prev + cur * 2f + a[i + 1]) * 0.25f;
			prev = cur;
		}
	}

	private void BuildFlameMesh(float delta)
	{
		CollectPoints();
		if (_points.Count < 3) return;

		int S = Mathf.Max(Slices, 12);
		float minY = _points.Min(p => p.Y);
		float maxY = _points.Max(p => p.Y);
		float height = Mathf.Max(maxY - minY, 0.5f);

		float[] xl = new float[S + 1];
		float[] xr = new float[S + 1];

		float lastL = _points.Min(p => p.X) - BodyPadding;
		float lastR = _points.Max(p => p.X) + BodyPadding;

		for (int i = 0; i <= S; i++)
		{
			float y = Mathf.Lerp(minY, maxY, i / (float)S);
			float band = height / S * 1.5f;
			bool found = false;
			float l = float.MaxValue;
			float r = float.MinValue;

			foreach (Vector2 p in _points)
			{
				if (Mathf.Abs(p.Y - y) > band) continue;
				found = true;
				l = Mathf.Min(l, p.X);
				r = Mathf.Max(r, p.X);
			}

			if (found)
			{
				lastL = l - BodyPadding;
				lastR = r + BodyPadding;
			}
			xl[i] = lastL;
			xr[i] = lastR;
		}

		Blur(xl); Blur(xl);
		Blur(xr); Blur(xr);

		if (_smL == null || _smL.Length != S + 1)
		{
			_smL = (float[])xl.Clone();
			_smR = (float[])xr.Clone();
		}
		else
		{
			float k = 1f - Mathf.Exp(-Smoothing * delta);
			for (int i = 0; i <= S; i++)
			{
				_smL[i] = Mathf.Lerp(_smL[i], xl[i], k);
				_smR[i] = Mathf.Lerp(_smR[i], xr[i], k);
			}
		}

		var vertices = new List<Vector3>();
		var colors = new List<Color>();
		var indices = new List<int>();

		int M = 2 * (S + 1) + 1;
		var inner = new Vector2[M];
		int idx = 0;

		for (int i = 0; i <= S; i++)
		{
			float y = Mathf.Lerp(minY, maxY, i / (float)S);
			inner[idx++] = new Vector2(_smR[i], y);
		}

		inner[idx++] = new Vector2((_smL[S] + _smR[S]) * 0.5f, maxY + 0.05f);

		for (int i = S; i >= 0; i--)
		{
			float y = Mathf.Lerp(minY, maxY, i / (float)S);
			inner[idx++] = new Vector2(_smL[i], y);
		}

		int coreStart = vertices.Count;
		foreach (Vector2 p in inner)
		{
			vertices.Add(new Vector3(p.X, p.Y, 0f));
			float yn = Mathf.Clamp((p.Y - minY) / height, 0f, 1f);
			Color c = CoreColor;
			c.A *= BodyAlpha * (0.6f + 0.4f * yn);
			colors.Add(c);
		}

		int[] fill = Geometry2D.TriangulatePolygon(inner);
		foreach (int triangleIndex in fill)
			indices.Add(coreStart + triangleIndex);

		int tongueCount = Mathf.Max(4, Mathf.RoundToInt(TonguesPerSide));
		float power = Mathf.SmoothStep(0f, 1f, _energy);

		if (power < 0.01f)
			tongueCount = 0;

		for (int side = 0; side < 2; side++)
{
	float outward = side == 0 ? -1f : 1f;

	for (int j = 0; j < tongueCount; j++)
	{
		float seed = j * 17.13f + side * 83.7f;
		float variation = Hash(seed);

		// Ciclo de vida: nasce embaixo, sobe e some no topo
		float speed = 0.10f + 0.07f * Hash(seed + 3.1f);
		float life = Mathf.PosMod(_time * speed + Hash(seed + 7.7f), 1f);
		float env = Mathf.Sin(life * Mathf.Pi);
		if (env < 0.05f) continue;

		float y = Mathf.Lerp(minY + height * 0.02f, maxY - height * 0.1f, life);
		float x = SampleBoundary(side == 0 ? _smL : _smR, y, minY, maxY) - outward * 0.04f;

		float phase = _time * (2f + variation) + seed;
		float h = FlameHeight * FlameScale * (1.0f + 1.2f * variation) * (0.6f + 0.4f * env) * power;
		float w = FlameWidth * FlameScale * 0.25f * (0.7f + 0.6f * Hash(seed + 11.3f)) * power;
		float lean = outward * h * (0.15f + 0.25f * variation);
		float sway = w * 1.6f;

		var basePos = new Vector2(x, y);

		// Chama externa (cor da aura) e interna (miolo claro)
		AddFlame(basePos, h, w, lean, sway, phase, env * power, CoreColor, vertices, colors, indices);
		AddFlame(basePos, h * 0.6f, w * 0.55f, lean * 0.6f, sway * 0.6f, phase, env * power * 0.9f, InnerColor, vertices, colors, indices);
	}
}

		var arrays = new Godot.Collections.Array();
		arrays.Resize((int)Mesh.ArrayType.Max);
		arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
		arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
		arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();

		_mesh.ClearSurfaces();
		_mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
	}

	private float SampleBoundary(float[] boundary, float y, float minY, float maxY)
	{
		float t = Mathf.Clamp((y - minY) / Mathf.Max(maxY - minY, 0.001f), 0f, 1f);
		float position = t * (boundary.Length - 1);
		int i0 = Mathf.Clamp((int)Mathf.Floor(position), 0, boundary.Length - 1);
		int i1 = Mathf.Min(i0 + 1, boundary.Length - 1);
		return Mathf.Lerp(boundary[i0], boundary[i1], position - i0);
	}

	
private void AddFlame(
	Vector2 basePos,
	float h,
	float w,
	float lean,
	float sway,
	float phase,
	float alpha,
	Color baseColor,
	List<Vector3> vertices,
	List<Color> colors,
	List<int> indices)
{
	const int N = 10;
	int start = vertices.Count;

	for (int i = 0; i <= N; i++)
	{
		float t = i / (float)N;

		// Base encorpada que afina progressivamente até uma ponta.
		float profile = Mathf.Pow(1f - t, 0.8f)
					  * (0.35f + 0.65f * Mathf.Sin(Mathf.Pi * t));

		float halfWidth = w * profile;

		// A chama se inclina e oscila durante a subida.
		float cx = basePos.X
				 + lean * t * t
				 + Mathf.Sin(phase + t * 3.5f) * sway * t;

		float cy = basePos.Y + h * t;

		Color color = baseColor.Lerp(TipColor, t);
		color.A = baseColor.A * Mathf.Pow(1f - t, 0.7f) * alpha;

		vertices.Add(new Vector3(cx - halfWidth, cy, 0f));
		vertices.Add(new Vector3(cx + halfWidth, cy, 0f));

		colors.Add(color);
		colors.Add(color);
	}

	for (int i = 0; i < N; i++)
	{
		int a = start + i * 2;
		int b = a + 1;
		int c = a + 2;
		int d = a + 3;

		indices.Add(a);
		indices.Add(c);
		indices.Add(b);

		indices.Add(b);
		indices.Add(c);
		indices.Add(d);
	}
}
private float CalculateTargetEnergy()
{
	if (_leftShoulderId < 0 || _leftHandId < 0 ||
		_rightShoulderId < 0 || _rightHandId < 0)
		return 0f;

	Vector2 leftShoulder = BonePos(_leftShoulderId);
	Vector2 leftHand = BonePos(_leftHandId);
	Vector2 rightShoulder = BonePos(_rightShoulderId);
	Vector2 rightHand = BonePos(_rightHandId);

	int hipsId = _hipsId;
	int headId = _headId;

	if (hipsId < 0 || headId < 0)
		return 0f;

	float torsoHeight = Mathf.Max(
		BonePos(headId).Y - BonePos(hipsId).Y, 0.1f);

	// A energia começa a crescer quando as mãos se aproximam
	// da altura dos ombros e aumenta conforme sobem.
	float threshold = torsoHeight * 0.20f;
	float range = torsoHeight * 0.85f;

	float leftRaise = (leftHand.Y - leftShoulder.Y + threshold) / range;
	float rightRaise = (rightHand.Y - rightShoulder.Y + threshold) / range;

	leftRaise = Mathf.Clamp(leftRaise, 0f, 1f);
	rightRaise = Mathf.Clamp(rightRaise, 0f, 1f);

	// A elevação dos dois braços contribui para a energia.
	return (leftRaise + rightRaise) * 0.5f;
}
}
