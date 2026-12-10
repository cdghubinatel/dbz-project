using Godot;
using System.Collections.Generic;

/// <summary>
/// Preview da câmera de pose: busca o JPEG no serviço local e desenha as
/// caixas normalizadas por cima, identificando P1/P2 pelo slot.
/// </summary>
public partial class PosePreview : Control
{
	private const string PreviewUrl = "http://127.0.0.1:5007/preview.jpg";
	private const float RefreshSeconds = 1.0f / 24.0f;
	private const float HeaderHeight = 24.0f;

	private readonly List<(Rect2 Rect, string Label, Color Color)> _boxes = new();
	private string _status = "SEM SINAL";
	private float _fps;
	private HttpRequest _http;
	private Texture2D _feed;
	private float _elapsed;
	private bool _busy;
	private bool _enabled;
	private readonly PreviewRetry _retry = new();
	private float _retryDelay;

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;

		_http = new HttpRequest { Name = "PreviewHttp", Timeout = 2.0f };
		AddChild(_http);
		_http.RequestCompleted += OnRequestCompleted;
	}

	public void SetEnabled(bool enabled)
	{
		_enabled = enabled;
		_retry.ObserveSuccess();
		_retryDelay = 0.0f;
	}

	public override void _Process(double delta)
	{
		_elapsed += (float)delta;

		if (!_enabled || _busy || _elapsed < RefreshSeconds || _elapsed < _retryDelay)
			return;

		_elapsed = 0.0f;
		_busy = true;

		if (_http.Request(PreviewUrl) != Error.Ok)
		{
			_busy = false;
			RegisterFailure();
		}
	}

	private void RegisterFailure()
	{
		_retry.ObserveFailure();
		_retryDelay = _retry.Delay;
	}

	private void OnRequestCompleted(
		long result,
		long responseCode,
		string[] headers,
		byte[] body
	)
	{
		_busy = false;

		if (result != (long)HttpRequest.Result.Success)
		{
			RegisterFailure();
			return;
		}

		// 404 = serviço no ar, ainda sem frame. Consulta rápida de novo.
		if (responseCode == 404)
		{
			_retry.ObserveMissingFrame();
			_retryDelay = _retry.Delay;
			return;
		}

		if (responseCode != 200 || body.Length == 0)
		{
			RegisterFailure();
			return;
		}

		_retry.ObserveSuccess();
		_retryDelay = 0.0f;

		Image image = new();

		if (image.LoadJpgFromBuffer(body) != Error.Ok)
			return;

		_feed = ImageTexture.CreateFromImage(image);
		QueueRedraw();
	}

	public void SetFrame(DuelPoseFrame frame, bool twoPlayers)
	{
		_boxes.Clear();

		if (frame == null)
		{
			_status = "SEM SINAL";
			QueueRedraw();
			return;
		}

		_status = frame.Status?.ToUpperInvariant() ?? "OK";
		_fps = frame.Fps;

		foreach (DuelPerson person in frame.People)
		{
			if (person.Box == null || person.Box.Length < 4)
				continue;

			Rect2 video = VideoRect();

			Rect2 rect = new(
				video.Position
					+ new Vector2(person.Box[0], person.Box[1]) * video.Size,
				new Vector2(person.Box[2] - person.Box[0], person.Box[3] - person.Box[1])
					* video.Size
			);

			(string label, Color color) = person.Slot switch
			{
				"left" => ("P1", new Color(0.4f, 0.85f, 1.0f)),
				"right" => ("P2", new Color(1.0f, 0.45f, 0.45f)),
				"center" => (twoPlayers ? "?" : "VOCÊ", new Color(0.4f, 0.85f, 1.0f)),
				_ => ("", new Color(0.6f, 0.7f, 0.8f)),
			};

			_boxes.Add((rect, label, color));
		}

		QueueRedraw();
	}

	public override void _Draw()
	{
		DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.01f, 0.02f, 0.04f, 0.92f));
		DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.35f, 0.75f, 0.95f, 0.55f), false, 2.0f);

		Font font = GetThemeDefaultFont();

		DrawString(
			font,
			new Vector2(10, 18),
			$"CÂMERA DE POSE  //  {_status}  //  {_fps:0.0} fps",
			HorizontalAlignment.Left,
			-1,
			14,
			_fps > 0.0f && _fps < 5.0f
				? new Color(1.0f, 0.55f, 0.35f)
				: new Color(0.55f, 0.8f, 0.95f)
		);

		Rect2 video = VideoRect();

		if (_feed != null)
			DrawTextureRect(_feed, video, false);
		else
			DrawRect(video, new Color(0.03f, 0.05f, 0.08f, 1.0f));

		foreach ((Rect2 rect, string label, Color color) in _boxes)
		{
			DrawRect(rect, color, false, 2.0f);

			if (!string.IsNullOrEmpty(label))
			{
				DrawString(
					font,
					new Vector2(rect.Position.X + 4, Mathf.Max(video.Position.Y + 16, rect.Position.Y + 16)),
					label,
					HorizontalAlignment.Left,
					-1,
					14,
					color
				);
			}
		}

		if (_feed == null)
		{
			DrawString(
				font,
				new Vector2(video.Position.X + 8, video.End.Y - 10),
				"AGUARDANDO IMAGEM DA CÂMERA",
				HorizontalAlignment.Left,
				-1,
				12,
				new Color(0.6f, 0.68f, 0.78f)
			);
		}
	}

	private Rect2 VideoRect()
	{
		Rect2 area = new(
			4.0f,
			HeaderHeight,
			Mathf.Max(1.0f, Size.X - 8.0f),
			Mathf.Max(1.0f, Size.Y - HeaderHeight - 4.0f)
		);

		if (_feed == null)
			return area;

		float textureAspect = _feed.GetWidth() / (float)_feed.GetHeight();
		float areaAspect = area.Size.X / area.Size.Y;

		if (textureAspect > areaAspect)
		{
			float height = area.Size.X / textureAspect;
			return new Rect2(area.Position.X, area.Position.Y + (area.Size.Y - height) / 2.0f, area.Size.X, height);
		}

		float width = area.Size.Y * textureAspect;
		return new Rect2(area.Position.X + (area.Size.X - width) / 2.0f, area.Position.Y, width, area.Size.Y);
	}
}
