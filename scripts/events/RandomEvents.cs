using Godot;
using System;

/// <summary>
/// Eventos aleatórios durante o carregamento da Genki Dama.
/// A cada marco de 25% de energia (25%, 50%, 75%), há chance de disparar
/// um evento surpresa: explosão de ki (bônus de energia) ou voz do Kaioh (áudio exclusivo).
/// </summary>
public partial class RandomEvents : Node3D
{
	[Export] public EnergyManager EnergyManager;
	[Export] public GokuVoiceController GokuVoice;
	[Export] public EnergyVignette EnergyVignette;

	[ExportGroup("Probabilidade")]
	[Export] public float EventChance = 0.35f; // 35% de chance por marco
	[Export] public float KiExplosionEnergyBonus = 0.05f; // +5% de energia
	[Export] public float KiExplosionFlashStrength = 0.6f;

	// Marcos de energia já processados (para não disparar duas vezes)
	private bool _milestone25;
	private bool _milestone50;
	private bool _milestone75;

	private float _lastEnergy = 0.0f;

	public override void _Ready()
	{
		if (EnergyManager == null)
		{
			EnergyManager = GetNodeOrNull<EnergyManager>("../EnergyManager");
			if (EnergyManager == null)
				EnergyManager = GetTree().Root.FindChild("EnergyManager", true, false) as EnergyManager;
		}

		if (GokuVoice == null)
		{
			GokuVoice = GetNodeOrNull<GokuVoiceController>("../GokuVoice");
			if (GokuVoice == null)
				GokuVoice = GetTree().Root.FindChild("GokuVoice", true, false) as GokuVoiceController;
		}

		if (EnergyVignette == null)
		{
			EnergyVignette = GetNodeOrNull<EnergyVignette>("../EnergyVignette");
			if (EnergyVignette == null)
				EnergyVignette = GetTree().Root.FindChild("EnergyVignette", true, false) as EnergyVignette;
		}
	}

	public override void _Process(double delta)
	{
		if (EnergyManager == null)
			return;

		float energy = EnergyManager.GetCurrentEnergy();

		// Só processa durante carregamento
		if (!EnergyManager.CollectEnabled)
			return;

		// Verificar marcos de 25%
		CheckMilestone(0.25f, ref _milestone25, energy);
		CheckMilestone(0.50f, ref _milestone50, energy);
		CheckMilestone(0.75f, ref _milestone75, energy);

		_lastEnergy = energy;
	}

	private void CheckMilestone(float threshold, ref bool flag, float currentEnergy)
	{
		if (flag)
			return;

		if (currentEnergy < threshold)
			return;

		// Energia cruzou o marco
		flag = true;

		// Rolagem de chance
		if (GD.Randf() > EventChance)
			return;

		// Disparar evento aleatório
		TriggerRandomEvent();
	}

	private void TriggerRandomEvent()
	{
		int eventType = (int)GD.RandRange(0, 2); // 0 = Ki Explosion, 1 = Kaioh Voice, 2 = Energy Surge

		switch (eventType)
		{
			case 0:
				TriggerKiExplosion();
				break;
			case 1:
				TriggerKaiohVoice();
				break;
			case 2:
				TriggerEnergySurge();
				break;
		}
	}

	private void TriggerKiExplosion()
	{
		GD.Print("RandomEvents: EVENTO - Explosão de Ki! Bônus de +5% energia.");

		// Flash visual na vignette
		if (EnergyVignette != null)
			EnergyVignette.Flash(new Color("ffb020"), KiExplosionFlashStrength);

		// Bônus de energia
		if (EnergyManager != null)
		{
			float current = EnergyManager.GetCurrentEnergy();
			float newEnergy = Mathf.Min(1.0f, current + KiExplosionEnergyBonus);
			EnergyManager.SetEnergyDirect(newEnergy);
		}
	}

	private void TriggerKaiohVoice()
	{
		GD.Print("RandomEvents: EVENTO - Voz do Kaioh!");

		// Flash visual mesmo sem áudio
		if (EnergyVignette != null)
			EnergyVignette.Flash(new Color("c8f4ff"), 0.5f);

		// Tentar tocar áudio do Kaioh (se disponível)
		if (GokuVoice != null)
		{
			GokuVoice.PlayCue("kaioh");
		}
	}

	private void TriggerEnergySurge()
	{
		GD.Print("Evento: Surto de Energia! Carregamento acelerado temporariamente.");

		// Surto de energia instantâneo menor
		if (EnergyManager != null)
		{
			float current = EnergyManager.GetCurrentEnergy();
			float newEnergy = Mathf.Min(1.0f, current + 0.02f);
			EnergyManager.SetEnergyDirect(newEnergy);
		}

		// Flash sutil
		if (EnergyVignette != null)
			EnergyVignette.Flash(new Color("54d9ff"), 0.3f);
	}
}
