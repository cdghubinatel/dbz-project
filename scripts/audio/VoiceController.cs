using Godot;
using System.Collections.Generic;

/// <summary>
/// Toca uma fala por "cue" e avisa quando ela termina. As falas são
/// registradas por quem herda, mantendo o diretor da cena no controle
/// do encadeamento. Suporta legendas para acessibilidade.
/// </summary>
public abstract partial class VoiceController : Node
{
	[Signal]
	public delegate void CueStartedEventHandler(string cue, string subtitle);

	[Signal]
	public delegate void CueFinishedEventHandler(string cue);

	[Export]
	public float VolumeDb = 0.0f;

	[Export]
	public string Bus = "Voice";

	[ExportGroup("Legendas")]
	[Export]
	public bool EnableSubtitles = true;

	private readonly Dictionary<string, AudioStream> _streams = new();
	private readonly Dictionary<string, string> _subtitles = new();
	private AudioStreamPlayer _player;
	private string _current = string.Empty;
	private float _timeout = -1.0f;
	private bool _voiceRegistered;

	public string CurrentCue => _current;
	public bool IsPlaying => _current.Length > 0;

	public float GetRemainingTime()
	{
		if (!IsPlaying || _player?.Stream == null)
			return 0.0f;

		return Mathf.Max(
			(float)(_player.Stream.GetLength() - _player.GetPlaybackPosition()),
			0.0f
		);
	}

	public override void _Ready()
	{
		AudioBuses.Ensure();

		_player = new AudioStreamPlayer
		{
			Bus = Bus,
			VolumeDb = VolumeDb
		};

		AddChild(_player);
		_player.Finished += OnPlayerFinished;

		LoadCues();
	}

	/// <summary>Registra as falas do personagem. Chamado uma vez no _Ready.</summary>
	protected abstract void LoadCues();

	protected void RegisterCue(string cue, string directory, string fileName, string subtitle = "")
	{
		AudioStream stream = GD.Load<AudioStream>(directory + fileName);

		if (stream == null)
		{
			GD.PrintErr($"VoiceController: falha ao carregar '{directory}{fileName}'.");
			return;
		}

		_streams[cue] = stream;

		if (!string.IsNullOrEmpty(subtitle))
			_subtitles[cue] = subtitle;
	}

	public void PlayCue(string cue)
	{
		if (!_streams.TryGetValue(cue, out AudioStream stream))
		{
			GD.PrintErr($"VoiceController: cue '{cue}' não registrado.");
			return;
		}

		if (_voiceRegistered)
		{
			AudioBuses.VoiceStopped();
			_voiceRegistered = false;
		}

		_player.Stop();
		_player.Stream = stream;
		_player.Play();

		_current = cue;
		_voiceRegistered = true;
		AudioBuses.VoiceStarted();

		// Rede de segurança caso o sinal Finished não dispare
		// (por exemplo, em execução headless).
		_timeout = (float)stream.GetLength() + 0.4f;

		// Emit signal with subtitle if available
		string subtitle = EnableSubtitles && _subtitles.TryGetValue(cue, out string sub) ? sub : string.Empty;
		EmitSignal(SignalName.CueStarted, cue, subtitle);

		GD.Print($"Voz: tocando '{cue}'.");
	}

	public void Stop()
	{
		_player.Stop();
		_current = string.Empty;
		_timeout = -1.0f;

		if (_voiceRegistered)
		{
			AudioBuses.VoiceStopped();
			_voiceRegistered = false;
		}
	}

	public override void _Process(double delta)
	{
		if (_timeout < 0.0f)
			return;

		_timeout -= (float)delta;

		if (_timeout <= 0.0f)
			Finish();
	}

	private void OnPlayerFinished()
	{
		Finish();
	}

	private void Finish()
	{
		if (_current.Length == 0)
			return;

		string finished = _current;

		_current = string.Empty;
		_timeout = -1.0f;

		if (_voiceRegistered)
		{
			AudioBuses.VoiceStopped();
			_voiceRegistered = false;
		}

		EmitSignal(SignalName.CueFinished, finished);
	}

	public override void _ExitTree()
	{
		if (_voiceRegistered)
		{
			AudioBuses.VoiceStopped();
			_voiceRegistered = false;
		}
	}
}
