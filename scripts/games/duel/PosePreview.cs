using Godot;
using System.Collections.Generic;

/// <summary>
/// Mini preview do que a câmera de pose está vendo: desenha as caixas
/// normalizadas e identifica cada jogador pelo slot.
/// </summary>
public partial class PosePreview : Control
{
	private readonly List<(Rect2 Rect, string Label, Color Color)> _boxes = new();
	private string _status = "SEM SINAL";

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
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

		foreach (DuelPerson person in frame.People)
		{
			if (person.Box == null || person.Box.Length < 4)
				continue;

			Rect2 rect = new(
				new Vector2(person.Box[0], person.Box[1]) * Size,
				new Vector2(person.Box[2] - person.Box[0], person.Box[3] - person.Box[1]) * Size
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
		DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.01f, 0.02f, 0.04f, 0.85f));
		DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.35f, 0.75f, 0.95f, 0.55f), false, 2.0f);

		Font font = GetThemeDefaultFont();
		int fontSize = 14;

		DrawString(
			font,
			new Vector2(10, 20),
			$"CÂMERA DE POSE  //  {_status}",
			HorizontalAlignment.Left,
			-1,
			fontSize,
			new Color(0.55f, 0.8f, 0.95f)
		);

		foreach ((Rect2 rect, string label, Color color) in _boxes)
		{
			DrawRect(rect, color, false, 2.0f);

			if (!string.IsNullOrEmpty(label))
			{
				DrawString(
					font,
					new Vector2(rect.Position.X + 4, Mathf.Max(18.0f, rect.Position.Y + 16)),
					label,
					HorizontalAlignment.Left,
					-1,
					fontSize,
					color
				);
			}
		}

		if (_boxes.Count == 0)
		{
			DrawString(
				font,
				new Vector2(10, Size.Y - 14),
				"NENHUMA PESSOA DETECTADA",
				HorizontalAlignment.Left,
				-1,
				fontSize - 2,
				new Color(0.6f, 0.68f, 0.78f)
			);
		}
	}
}
