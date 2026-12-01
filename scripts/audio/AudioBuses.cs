using Godot;

/// <summary>
/// Garante os ônibus de áudio usados pelo jogo. Mantém a música, as vozes
/// e os efeitos em canais separados para ajuste e ducking futuro.
/// </summary>
public static class AudioBuses
{
	public const string Music = "Music";
	public const string Voice = "Voice";
	public const string Sfx = "Sfx";

	private static bool _initialized;
	private static int _activeVoices;
	private static float _musicVolumeDb;
	private static bool _musicDucked;

	public static void Ensure()
	{
		if (_initialized)
			return;

		_initialized = true;

		EnsureBus(Music);
		EnsureBus(Voice);
		EnsureBus(Sfx);
	}

	private static void EnsureBus(string name)
	{
		if (AudioServer.GetBusIndex(name) >= 0)
			return;

		int index = AudioServer.BusCount;
		AudioServer.AddBus(index);
		AudioServer.SetBusName(index, name);
		AudioServer.SetBusSend(index, "Master");
	}

	/// <summary>Define o volume-base da música antes do ducking.</summary>
	public static void SetMusicVolumeLinear(float linear)
	{
		_musicVolumeDb = linear <= 0.0001f
			? -80.0f
			: Mathf.LinearToDb(linear);

		ApplyMusicVolume();
	}

	/// <summary>Abaixa a música enquanto alguma fala está tocando.</summary>
	public static void VoiceStarted()
	{
		_activeVoices++;

		if (_activeVoices == 1)
		{
			_musicDucked = true;
			ApplyMusicVolume();
		}
	}

	public static void VoiceStopped()
	{
		_activeVoices = Mathf.Max(0, _activeVoices - 1);

		if (_activeVoices == 0)
		{
			_musicDucked = false;
			ApplyMusicVolume();
		}
	}

	private static void ApplyMusicVolume()
	{
		int index = AudioServer.GetBusIndex(Music);

		if (index < 0)
			return;

		AudioServer.SetBusVolumeDb(
			index,
			_musicVolumeDb + (_musicDucked ? -10.0f : 0.0f)
		);
	}
}
