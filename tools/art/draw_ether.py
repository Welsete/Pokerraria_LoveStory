"""O frasco do Éter (Assets/Items/Recovery/Ethers/Ether.png), desenhado ponto a ponto.

Um frasco de rolha com um pedaço de noite dentro e uma estrela cadente acesa no meio (ele é feito com uma). Cada letra é um
pixel de arte, que vira 2x2 no arquivo, como os outros itens do mod.

    python3 tools/art/draw_ether.py            grava a imagem do item
    python3 tools/art/draw_ether.py previa.png mostra ele grande, do lado das poções
"""
import sys
from pathlib import Path
from PIL import Image

RAIZ = Path(__file__).resolve().parents[2] / 'Pokerraria/Assets/Items/Recovery'

CORES = {
    '.': (0, 0, 0, 0),
    'k': (0, 0, 0, 255), 'o': (30, 32, 78, 255),                                    # contorno
    'd': (110, 66, 48, 255), 'c': (170, 112, 70, 255), 'C': (214, 160, 104, 255),   # rolha
    'G': (132, 160, 196, 255), 'g': (190, 216, 232, 255), 'w': (255, 255, 255, 255),  # vidro
    'n': (44, 46, 122, 255), 'b': (58, 76, 170, 255), 'a': (62, 124, 200, 255),     # a noite
    't': (70, 184, 196, 255), 'l': (142, 236, 216, 255),                            # a aurora
    'y': (250, 206, 92, 255), 'Y': (255, 244, 188, 255),                            # a estrela
}

FRASCO = '''
....kkkk....
...kdcCCk...
...kdccCk...
....ogGk....
....owGk....
...ogwGGk...
..ogwbbaGk..
.ogwnbybaak.
.ognbbYbbak.
onnbyYwYyatk
onnbbYYYbatk
onnnbbYbbttk
.onnbbybatk.
.konnbbattk.
..kkottltk..
....kkkk....
'''


def desenhar():
    linhas = FRASCO.strip('\n').split('\n')
    assert len(linhas) == 16 and all(len(linha) == 12 for linha in linhas), [len(linha) for linha in linhas]
    arte = Image.new('RGBA', (12, 16))
    for y, linha in enumerate(linhas):
        for x, letra in enumerate(linha):
            arte.putpixel((x, y), CORES[letra])
    return arte.resize((24, 32), Image.NEAREST)


if __name__ == '__main__':
    item = desenhar()
    if len(sys.argv) > 1:
        perto = [Image.open(RAIZ / f'Potions/{nome}.png').convert('RGBA') for nome in ('Potion', 'SuperPotion')]
        folha = Image.new('RGBA', (560, 300), (52, 56, 84, 255))
        for i, quadro in enumerate([perto[0], item, perto[1]]):
            folha.alpha_composite(quadro.resize((quadro.width * 7, quadro.height * 7), Image.NEAREST), (14 + i * 182, 14))
        folha.save(sys.argv[1])
    else:
        (RAIZ / 'Ethers').mkdir(exist_ok=True)
        item.save(RAIZ / 'Ethers/Ether.png')
