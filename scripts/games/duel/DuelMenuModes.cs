using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Modo exibido no menu do Duelo, com textos, rota e persistência.</summary>
public sealed record DuelMenuMode(
	string Id,
	string Index,
	string Title,
	string Subtitle,
	string Description,
	string[] Tags,
	MenuEmblemKind Emblem,
	string AccentHex,
	string ScenePath,
	bool Playable,
	bool PersistsMode
);

/// <summary>Definições puras dos cinco cards do menu do Duelo.</summary>
public static class DuelMenuModes
{
	public const string DuelScene = "res://scenes/games/duel/Duel.tscn";
	public const string TrainingScene = "res://scenes/games/duel/GestureTraining.tscn";
	public const string TournamentScene = "res://scenes/games/duel/TournamentBracket.tscn";
	public const string ShellScene = "res://scenes/shell/GameSelect.tscn";

	public static IReadOnlyList<DuelMenuMode> All { get; } = new[]
	{
		new DuelMenuMode(
			"cpu",
			"01",
			"HUMANO × CPU",
			"Você carrega e dispara; Kid Buu responde",
			"Enfrente o Kid Buu sozinho. Carregue o Kamehameha e dispare no momento certo.",
			new[] { "1 JOGADOR", "CPU" },
			MenuEmblemKind.Versus,
			"ffb020",
			DuelScene,
			true,
			true
		),
		new DuelMenuMode(
			"2p",
			"02",
			"2 JOGADORES",
			"Um de cada lado do enquadramento",
			"Dois jogadores no mesmo enquadramento disputam a carga frente a frente.",
			new[] { "LOCAL", "2 JOGADORES" },
			MenuEmblemKind.Duo,
			"54d9ff",
			DuelScene,
			true,
			true
		),
		new DuelMenuMode(
			"training",
			"03",
			"TREINO DE GESTO",
			"Aprenda a carregar e disparar",
			"Repita o gesto de carga e disparo sem perder partida; ideal para estrear no totem.",
			new[] { "SEM PRESSÃO", "APRENDIZADO" },
			MenuEmblemKind.Training,
			"54d9ff",
			TrainingScene,
			false,
			false
		),
		new DuelMenuMode(
			"tournament",
			"04",
			"TORNEIO LOCAL",
			"Chave de 4 ou 8 jogadores",
			"Chave local de 4 ou 8 jogadores, com confrontos eliminatórios até a final.",
			new[] { "4–8 JOGADORES", "CHAVE" },
			MenuEmblemKind.Tournament,
			"ffd36a",
			TournamentScene,
			false,
			false
		),
		new DuelMenuMode(
			"back",
			"05",
			"VOLTAR AOS JOGOS",
			"Escolher outro jogo do projeto",
			"Volte ao terminal de missões e escolha outro jogo do DBZ Project.",
			Array.Empty<string>(),
			MenuEmblemKind.Back,
			"93aac1",
			ShellScene,
			false,
			false
		),
	};

	public static DuelMenuMode Find(string id)
	{
		if (string.IsNullOrWhiteSpace(id))
			return null;

		return All.FirstOrDefault(mode => string.Equals(mode.Id, id, StringComparison.Ordinal));
	}

	public static DuelMenuMode Resolve(string savedMode)
	{
		DuelMenuMode saved = Find(savedMode);

		if (saved != null && saved.Playable)
			return saved;

		return All[0];
	}
}
