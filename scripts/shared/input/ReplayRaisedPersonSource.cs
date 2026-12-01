using Godot;
using System;
using System.Collections.Generic;
using System.Text.Json;

/// <summary>
/// Fonte de desenvolvimento que reproduz uma sequência de contagens
/// gravada em JSON. Permite testar o gate de participação e a HUD sem
/// câmera, sem modelo e sem plateia.
/// </summary>
public partial class ReplayRaisedPersonSource : RaisedPersonSource
{
	[Export]
	public string ReplayPath = "res://replays/participation_demo.json";

	[Export]
	public bool Loop = true;

	[Export]
	public float Speed = 1.0f;

	[Export]
	public bool AllowResetKey = true;

	private readonly List<ReplayFrame> _frames = new();
	private int _index;
	private float _time;
	private int _detected;
	private int _raised;
	private RaisedPersonSourceStatus _status = RaisedPersonSourceStatus.WarmingUp;

	public override int RaisedCount => _raised;

	public override int DetectedCount => _detected;

	public override RaisedPersonSourceStatus Status => _status;

	public override void _Ready()
	{
		InputActions.Ensure();
		LoadFrames();

		if (_frames.Count == 0)
		{
			_status = RaisedPersonSourceStatus.Offline;
			GD.PrintErr($"ReplayRaisedPersonSource: nenhum frame em '{ReplayPath}'.");
			return;
		}

		_status = RaisedPersonSourceStatus.Ok;
		GD.Print(
			$"ReplayRaisedPersonSource: {_frames.Count} frames de '{ReplayPath}'."
		);
	}

	public override void _Process(double delta)
	{
		if (_frames.Count == 0 || Speed <= 0.0f)
			return;

		_time += (float)delta * Speed;

		while (_index < _frames.Count && _time >= _frames[_index].Time)
		{
			ApplyFrame(_frames[_index]);
			_index++;
		}

		if (_index < _frames.Count)
			return;

		if (Loop)
		{
			_time = 0.0f;
			_index = 0;
		}
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!AllowResetKey)
			return;

		if (@event is InputEventKey key && key.Echo)
			return;

		if (@event.IsActionPressed(InputActions.EnergyReset))
		{
			Reset();
			EmitSignal(SignalName.ResetRequested);
		}
	}

	public override void Reset()
	{
		_time = 0.0f;
		_index = 0;
		SetCounts(0, 0);
		SetStatus(RaisedPersonSourceStatus.WarmingUp);
	}

	private void LoadFrames()
	{
		if (!FileAccess.FileExists(ReplayPath))
		{
			GD.PrintErr($"ReplayRaisedPersonSource: arquivo não encontrado: {ReplayPath}");
			return;
		}

		try
		{
			string json = FileAccess.GetFileAsString(ReplayPath);
			var options = new JsonSerializerOptions
			{
				PropertyNameCaseInsensitive = true,
			};

			List<ReplayFrame> frames =
				JsonSerializer.Deserialize<List<ReplayFrame>>(json, options);

			if (frames == null)
				return;

			foreach (ReplayFrame frame in frames)
			{
				if (frame == null || frame.Time < 0.0f)
					continue;

				_frames.Add(frame);
			}

			_frames.Sort((a, b) => a.Time.CompareTo(b.Time));
		}
		catch (Exception exception)
		{
			GD.PrintErr($"ReplayRaisedPersonSource: falha ao ler JSON: {exception.Message}");
			_frames.Clear();
		}
	}

	private void ApplyFrame(ReplayFrame frame)
	{
		SetCounts(
			Mathf.Max(0, frame.Detected),
			Mathf.Max(0, frame.Raised)
		);

		RaisedPersonSourceStatus status = ParseStatus(frame.Status);

		if (status != _status)
			SetStatus(status);
	}

	private void SetCounts(int detected, int raised)
	{
		raised = Mathf.Clamp(raised, 0, Mathf.Max(0, detected));

		bool raisedChanged = raised != _raised;
		_detected = detected;
		_raised = raised;

		if (raisedChanged)
			EmitSignal(SignalName.CountChanged, _raised);
	}

	private void SetStatus(RaisedPersonSourceStatus status)
	{
		if (_status == status)
			return;

		_status = status;
		EmitSignal(SignalName.StatusChanged, (int)_status);
	}

	private static RaisedPersonSourceStatus ParseStatus(string value)
	{
		return value?.ToLowerInvariant() switch
		{
			"offline" => RaisedPersonSourceStatus.Offline,
			"stale" => RaisedPersonSourceStatus.Stale,
			"warming_up" => RaisedPersonSourceStatus.WarmingUp,
			_ => RaisedPersonSourceStatus.Ok,
		};
	}

	public sealed class ReplayFrame
	{
		public float Time { get; set; }
		public int Detected { get; set; }
		public int Raised { get; set; }
		public string Status { get; set; } = "ok";
	}
}
