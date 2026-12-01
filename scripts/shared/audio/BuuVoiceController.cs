using Godot;

/// <summary>Falas/grunhidos do Kid Buu durante a sequência.</summary>
public partial class BuuVoiceController : VoiceController
{
	public const string CueArrival = "entrada";
	public const string CueMove = "movimenta";
	public const string CueNotices = "percebe";
	public const string CueHit = "atingido";
	public const string CueImpact = "impacto";

	private const string Directory = "res://assets/audio/buu/";

	protected override void LoadCues()
	{
		// Kid Buu não fala - apenas grunhidos/rosnados
		// Legendas descritivas para acessibilidade
		RegisterCue(CueArrival, Directory, "01_entrada_buu.mp3",
			"[BUU ROSNA AMEAÇADORAMENTE]");
		RegisterCue(CueMove, Directory, "02_buu_movimenta.mp3",
			"[BUU GRUNHE AO SALTAR]");
		RegisterCue(CueNotices, Directory, "04_buu_percebe_genkidama.mp3",
			"[BUU ROSNA SURPRESO]");
		RegisterCue(CueHit, Directory, "05_buu_atingido.mp3",
			"[BUU GRITA DE DOR]");
		RegisterCue(CueImpact, Directory, "03_buu_recebe_impacto.mp3",
			"[BUU GRITA AO SER ATINGIDO]");
	}
}
