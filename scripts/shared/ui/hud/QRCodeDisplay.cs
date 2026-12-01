using Godot;

/// <summary>
/// Exibe um QR Code ao lado do sensor de Ki durante o modo de rede.
/// As pessoas escaneiam para acessar a página de doação de energia.
/// </summary>
public partial class QRCodeDisplay : Control
{
	[Export] public string ServerUrl = "http://127.0.0.1:8080";
	[Export] public int ModuleSize = 6; // pixels por módulo
	[Export] public Color DarkColor = Colors.Black;
	[Export] public Color LightColor = Colors.White;

	private bool[,] _modules;
	private bool _visible;

	public bool VisibleQR
	{
		get => _visible;
		set
		{
			_visible = value;
			if (_visible && _modules == null)
				_GenerateQR();
			QueueRedraw();
		}
	}

	public override void _Ready()
	{
		MouseFilter = MouseFilterEnum.Ignore;
	}

	public void SetUrl(string url)
	{
		ServerUrl = url;
		_GenerateQR();
		QueueRedraw();
	}

	private void _GenerateQR()
	{
		if (string.IsNullOrEmpty(ServerUrl))
			return;

		_modules = QRCodeGenerator.Generate(ServerUrl);

		// Ajustar tamanho do controle baseado na matriz
		int size = _modules.GetLength(0);
		CustomMinimumSize = new Vector2(size * ModuleSize + 20, size * ModuleSize + 20);
		Size = CustomMinimumSize;
	}

	public override void _Draw()
	{
		if (_modules == null || !_visible)
			return;

		int size = _modules.GetLength(0);
		float offsetX = 10.0f;
		float offsetY = 10.0f;

		for (int row = 0; row < size; row++)
		{
			for (int col = 0; col < size; col++)
			{
				DrawRect(
					new Rect2(offsetX + col * ModuleSize, offsetY + row * ModuleSize, ModuleSize, ModuleSize),
					_modules[row, col] ? DarkColor : LightColor
				);
			}
		}

		// Borda branca ao redor
		float total = size * ModuleSize;
		DrawRect(
			new Rect2(offsetX - 2, offsetY - 2, total + 4, 2),
			LightColor
		);
		DrawRect(
			new Rect2(offsetX - 2, offsetY + total, total + 4, 2),
			LightColor
		);
		DrawRect(
			new Rect2(offsetX - 2, offsetY - 2, 2, total + 4),
			LightColor
		);
		DrawRect(
			new Rect2(offsetX + total, offsetY - 2, 2, total + 4),
			LightColor
		);
	}
}
