using Godot;

/// <summary>
/// Paleta e fontes compartilhadas pelas telas de menu do DBZ Project.
/// As fontes são carregadas sob demanda e cacheadas.
/// </summary>
public static class MenuTheme
{
	public static readonly Color Gold = new Color("ffb020");
	public static readonly Color GoldSoft = new Color("ffd36a");
	public static readonly Color Orange = new Color("ff7a1a");
	public static readonly Color Cyan = new Color("54d9ff");
	public static readonly Color Text = new Color("eaf6ff");
	public static readonly Color Muted = new Color("93aac1");
	public static readonly Color Danger = new Color("ff5a3c");

	private static Font _title;
	private static Font _body;
	private static Font _bodyBold;

	public static Font Title => _title ??= GD.Load<FontFile>("res://assets/fonts/Bangers-Regular.ttf");

	public static Font Body =>
		_body ??= GD.Load<FontFile>("res://assets/fonts/Rajdhani-SemiBold.ttf");

	public static Font BodyBold =>
		_bodyBold ??= GD.Load<FontFile>("res://assets/fonts/Rajdhani-Bold.ttf");
}
