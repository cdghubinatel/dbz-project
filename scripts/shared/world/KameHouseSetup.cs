using Godot;
using System.Collections.Generic;

public partial class KameHouseSetup : Node
{
	private const string TextureDir = "res://assets/environments/kame-house/textures/";

	private sealed class MaterialSpec
	{
		public string BaseColor;
		public string Normal;
		public string Roughness;
		public string Emissive;
		public float Metallic;
		public float RoughnessValue = 0.8f;
	}

	private static readonly Dictionary<string, MaterialSpec> Specs = new()
	{
		["sand"] = new MaterialSpec
		{
			BaseColor = "kame_house3_sand_BaseColor.png",
			Normal = "kame_house3_sand_Normal.png",
			Roughness = "kame_house3_sand_Roughness.png",
			RoughnessValue = 0.95f
		},
		["grass"] = new MaterialSpec
		{
			BaseColor = "kame_house3_grass_BaseColor.png",
			Normal = "kame_house3_grass_Normal.png",
			Roughness = "kame_house3_grass_Roughness.png",
			RoughnessValue = 0.9f
		},
		["water"] = new MaterialSpec
		{
			BaseColor = "kame_house3_water_BaseColor.png",
			Normal = "kame_house3_water_Normal.png",
			Roughness = "kame_house3_water_Roughness.png",
			Metallic = 0.15f,
			RoughnessValue = 0.2f
		},
		["rock"] = new MaterialSpec
		{
			BaseColor = "kame_house3_rock_BaseColor.png",
			Normal = "kame_house3_rock_Normal.png",
			Roughness = "kame_house3_rock_Roughness.png",
			RoughnessValue = 0.9f
		},
		["hause"] = new MaterialSpec
		{
			BaseColor = "kame_house3_hause_BaseColor.png",
			Normal = "kame_house3_hause_Normal.png",
			Roughness = "kame_house3_hause_Roughness.png",
			RoughnessValue = 0.8f
		},
		["roof"] = new MaterialSpec
		{
			BaseColor = "kame_house3_roof_BaseColor.png",
			Normal = "kame_house3_roof_Normal.png",
			Roughness = "kame_house3_roof_Roughness.png",
			RoughnessValue = 0.75f
		},
		["wood"] = new MaterialSpec
		{
			BaseColor = "kame_house3_wood_BaseColor.png",
			Normal = "kame_house3_wood_Normal.png",
			Roughness = "kame_house3_wood_Roughness.png",
			RoughnessValue = 0.8f
		},
		["windows"] = new MaterialSpec
		{
			BaseColor = "kame_house3_windows_BaseColor.png",
			Normal = "kame_house3_windows_Normal.png",
			Roughness = "kame_house3_windows_Roughness.png",
			Metallic = 0.25f,
			RoughnessValue = 0.25f
		},
		["white window wood"] = new MaterialSpec
		{
			BaseColor = "kame_house3_white_window_wood_BaseColor.png",
			Roughness = "kame_house3_white_window_wood_Roughness.png",
			RoughnessValue = 0.8f
		},
		["door"] = new MaterialSpec
		{
			BaseColor = "kame_house3_door_BaseColor.png",
			Normal = "kame_house3_door_Normal.png",
			Roughness = "kame_house3_door_Roughness.png",
			RoughnessValue = 0.8f
		},
		["door inside"] = new MaterialSpec
		{
			BaseColor = "kame_house3_door_inside_BaseColor.png",
			Normal = "kame_house3_door_inside_Normal.png",
			Roughness = "kame_house3_door_inside_Roughness.png",
			RoughnessValue = 0.8f
		},
		["metal"] = new MaterialSpec
		{
			BaseColor = "kame_house3_metal_BaseColor.png",
			Normal = "kame_house3_metal_Normal.png",
			Roughness = "kame_house3_metal_Roughness.png",
			Metallic = 0.7f,
			RoughnessValue = 0.45f
		},
		["dragon balls"] = new MaterialSpec
		{
			BaseColor = "kame_house3_dragon_balls_BaseColor.png",
			Normal = "kame_house3_dragon_balls_Normal.png",
			Roughness = "kame_house3_dragon_balls_Roughness.png",
			Emissive = "kame_house3_dragon_balls_Emissive.png",
			RoughnessValue = 0.35f
		},
		["star"] = new MaterialSpec
		{
			BaseColor = "kame_house3_star_BaseColor.png",
			Emissive = "kame_house3_star_BaseColor.png",
			RoughnessValue = 0.5f
		}
	};

	[Export]
	public Node3D Model;

	public override void _Ready()
	{
		if (Model == null)
			Model = GetParent().GetNodeOrNull<Node3D>("Model");

		if (Model == null)
		{
			GD.PrintErr("KameHouseSetup: modelo não encontrado.");
			return;
		}

		var cache = new Dictionary<string, StandardMaterial3D>();

		foreach (MeshInstance3D meshInstance in
			Model.FindChildren("*", "MeshInstance3D", true, false))
		{
			Mesh mesh = meshInstance.Mesh;
			if (mesh == null)
				continue;

			for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
			{
				Material source = meshInstance.GetActiveMaterial(surface);
				string materialName = source?.ResourceName ?? string.Empty;

				if (!Specs.TryGetValue(materialName, out MaterialSpec spec))
					continue;

				if (!cache.TryGetValue(materialName, out StandardMaterial3D material))
				{
					material = BuildMaterial(materialName, spec);
					cache[materialName] = material;
				}

				meshInstance.SetSurfaceOverrideMaterial(surface, material);
			}
		}

		GD.Print($"KameHouseSetup: {cache.Count} materiais remapeados.");
	}

	private static StandardMaterial3D BuildMaterial(
		string name,
		MaterialSpec spec)
	{
		var material = new StandardMaterial3D
		{
			ResourceName = name,
			AlbedoColor = Colors.White,
			Roughness = spec.RoughnessValue,
			Metallic = spec.Metallic
		};

		material.AlbedoTexture = LoadTexture(spec.BaseColor);

		if (!string.IsNullOrEmpty(spec.Normal))
		{
			material.NormalEnabled = true;
			material.NormalTexture = LoadTexture(spec.Normal);
		}

		if (!string.IsNullOrEmpty(spec.Roughness))
			material.RoughnessTexture = LoadTexture(spec.Roughness);

		if (!string.IsNullOrEmpty(spec.Emissive))
		{
			material.EmissionEnabled = true;
			material.EmissionTexture = LoadTexture(spec.Emissive);
			material.EmissionEnergyMultiplier = 1.6f;
		}

		return material;
	}

	private static Texture2D LoadTexture(string fileName)
	{
		return GD.Load<Texture2D>(TextureDir + fileName);
	}
}
