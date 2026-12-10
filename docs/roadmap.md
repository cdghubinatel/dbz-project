# Roadmap

## Em desenvolvimento (esta rodada)

- **A. Experiência — concluída**
  - Modo treino de gestos, com feedback ao vivo de carga e disparo.
  - Aviso visual de carga completa.
  - Juice do disparo: impacto, hit-stop, tremor de câmera e números de dano.
- **B. Confronto de feixes — concluída**
  - Quando os dois disparam juntos, os feixes se encontram e disputam por ~0,9 s
    antes do resultado (`DuelRules.ClashDamage`).
  - O ponto de encontro desliza do centro na direção do vencedor, com tremor que
    diminui até o resultado.
- **C. Arcade/totem — concluída**
  - Modo atração: CPU × CPU no menu, com “pressione para jogar”.
  - Ranking do duelo focado em torneios: torneios, lutas e melhor carga.
  - Revanche rápida no fim da partida.
  - Torneio local de 4/8 jogadores com chave e campeão.

## Próximos passos

- (a definir)

## Fora de escopo (decidido)

- **Defesa com braços cruzados** e **esquiva por inclinação**: a pose de defesa
  é incompatível com carregar e disparar ao mesmo tempo, e o custo de regras,
  protocolo e HUD não se paga. Não entram no roadmap.

## Depois

- Atordoamento e janela de contra-ataque.
- Power-ups (Kaio-ken/transformação) com custo de carga.
- Novos personagens e arenas.
- Áudio dedicado para carga, impacto e confronto.
