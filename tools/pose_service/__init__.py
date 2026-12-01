"""Serviço local de pose do Genki Dama.

O serviço fica entre a câmera/modelo e o Godot: captura frames, aplica ROI,
detecta pessoas com as mãos levantadas, estabiliza a contagem e publica o
protocolo JSON via UDP em 127.0.0.1:5005.

O jogo não conhece câmera nem modelo; ele só consome `detected` e `raised`.
"""

__version__ = "0.1.0"
