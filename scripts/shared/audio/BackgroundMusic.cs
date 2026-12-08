using Godot;

/// <summary>Música de fundo em loop, com fade-in suave.</summary>
public partial class BackgroundMusic : AudioStreamPlayer
{
	[Export]
	public string StreamPath = "res://assets/audio/music/dbz_soundtrack.mp3";

	[Export]
	public float TargetVolumeDb = -8.0f;

	[Export]
	public float FadeInSeconds = 2.5f;

	[Export]
	public bool Loop = true;

	[Export]
	public string AudioBus = "Music";

	public override void _Ready()
	{
		AudioBuses.Ensure();
		Bus = AudioBus;

		AudioStream stream = GD.Load<AudioStream>(StreamPath);

		if (stream == null)
		{
			GD.PrintErr($"BackgroundMusic: falha ao carregar '{StreamPath}'.");
			return;
		}

		if (stream is AudioStreamMP3 mp3)
			mp3.Loop = Loop;
		else if (stream is AudioStreamOggVorbis ogg)
			ogg.Loop = Loop;

		Stream = stream;
		VolumeDb = FadeInSeconds > 0.0f ? -60.0f : TargetVolumeDb;

		Play();

		if (FadeInSeconds > 0.0f)
		{
			var tween = CreateTween();
			tween.TweenProperty(this, "volume_db", TargetVolumeDb, FadeInSeconds)
				.SetTrans(Tween.TransitionType.Sine)
				.SetEase(Tween.EaseType.Out);
		}

		GD.Print($"BackgroundMusic: tocando '{StreamPath}' em loop.");
	}

	public override void _ExitTree()
	{
		Stop();
		Stream = null;
	}
}
