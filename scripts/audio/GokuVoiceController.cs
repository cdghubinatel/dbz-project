using Godot;

/// <summary>Falas do Goku durante a sequência.</summary>
public partial class GokuVoiceController : VoiceController
{
	public const string CueIntro = "intro";
	public const string CueFrustration = "frustracao";
	public const string CueReceived = "recebida";
	public const string CueSuccess = "conseguiu";
	public const string CueAttackPrep = "preparacao";
	public const string CueFarewell = "despedida";

	private const string Directory = "res://assets/audio/goku/";

	protected override void LoadCues()
	{
		// Cue, arquivo, legenda
		RegisterCue(CueIntro, Directory, "01_pedido_de_energia.mp3",
			"GOKU: Por favor, escutem!... Eu imploro a todos os seres humanos da Terra... que nos deem um pouco de sua energia! Se não fizermos isso... a Terra e o universo inteiro serão destruídos por um monstro terrível! Por favor!... Levantem as suas mãos para o céu... AGORA MESMO!");
		RegisterCue(CueFrustration, Directory, "02_frustracao.mp3",
			"GOKU: Malditos... Por que eles são tão egoístas?! Nós sempre protegemos a Terra de todas as ameaças... lutamos por eles tantas vezes... E agora que precisamos de uma simples ajuda para salvar a vida deles... eles desconfiam... e não movem um dedo!");
		RegisterCue(CueReceived, Directory, "03_energia_recebida.mp3",
			"GOKU: Incrível... É incrível! Sinto uma quantidade imensa de energia vindo de todos os lados!... A energia da Terra... e de todo o universo está se reunindo!");
		RegisterCue(CueSuccess, Directory, "04_goku_conseguiu.mp3",
			"GOKU: Haha... A gente conseguiu mesmo! O tamanho dessa Genki Dama... é inacreditável!");
		RegisterCue(CueAttackPrep, Directory, "05_preparacao_ataque.mp3",
			"GOKU: Obrigado, pessoal!... Obrigado a todos vocês! Agora sim... o poder está completo! Muito bem, Kid Buu... ESTÁ PRONTO?! RECEBA A ENERGIA DE TODO O UNIVERSO!... HAAAAAAAAAA!");
		RegisterCue(CueFarewell, Directory, "06_despedida_boo.mp3",
			"GOKU: Você foi incrível. Deu o melhor de si e por isso eu o admiro... Passou por várias transformações, foi o mais forte de todos... Agora espero que renasça como uma pessoa boa... Estou esperando por isso para lutarmos de novo! Eu também vou treinar... vou treinar muito para ficar mais forte! Adeus, Boo!...");
	}
}
