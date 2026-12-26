"""Recorta a foto do salão do Centro Pokémon para quem joga sem o cenário 3D: ela vai para as paredes de dentro.

A foto é o que Content/Depth/CenterHall.cs desenha, vista do meio (768x440, um pixel para cada dois do mundo). Se o salão mudar
bastante, tire outra e rode de novo, da raiz do repo: python3 tools/center/cut_inside.py <foto.png>
"""
import sys

import numpy as np
from PIL import Image

OUT = "Pokerraria/Assets/Center/"
W, H = 768, 440
yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
photo = np.asarray(Image.open(sys.argv[1]).convert("RGB"))
front = np.asarray(Image.open(OUT + "Front.png").convert("RGBA"))
# Até o meio da grossura do telhado e das paredes: o que passa disso fica embaixo dos blocos
hall = np.hypot((xx + 0.5 - 384) / 184, (yy + 0.5 - 240) / 160) < 1
hall &= yy < 241
rooms = (yy >= 232) & (yy < 344) & (xx >= 120) & (xx < 648)
doors = (yy >= 300) & (yy < 344) & (xx >= 112) & (xx < 656)
show = hall | rooms | doors
out = np.zeros((H, W, 4), np.uint8)
out[show, :3] = photo[show]
out[show, 3] = 255
Image.fromarray(out).save(OUT + "Inside.png")
Image.new("RGBA", (8, 8)).save(OUT + "InsideGlow.png")
Image.new("RGBA", (W // 8, H // 8 * 2), (0, 0, 0, 255)).save(OUT + "InsideCells.png")
print("ok", show.mean())
