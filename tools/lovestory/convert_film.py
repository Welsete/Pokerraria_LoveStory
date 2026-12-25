"""Transforma um vídeo qualquer (Kling, Veo, Seedance, Blender...) numa cinemática do mod.

Corta em 16:9, reduz para pixel art de poucas cores, acerta o volume e grava no formato que o jogo lê.
Uso: python3 tools/lovestory/convert_film.py video.mp4 <página> [--de 0] [--ate 12] [--altura 180] [--cores 96] [--previa previa.mp4]
Com --liso (as cenas feitas no Blender) nada disso muda: a imagem fica lisa e na proporção dela, e o som, como veio:
     python3 tools/lovestory/convert_film.py filme.mkv <página> --liso [--som som.wav] [--altura 640] [--qualidade 8]
A página é a do diário que traz a cena: Prologue, Brock ou Misty. As legendas ficam em Pokerraria/Assets/Cutscenes/<página>.txt.
Precisa de ffmpeg com libtheora e libvorbis. Detalhes em docs/CINEMATICAS.md.
"""
import argparse
import os
import subprocess
import tempfile

p = argparse.ArgumentParser()
p.add_argument("video")
p.add_argument("pagina")
p.add_argument("--de", type=float, default=0)
p.add_argument("--ate", type=float, default=15)
p.add_argument("--altura", type=int, help="180 combina com o jogo; 270 mostra mais detalhe. Lisa: 640")
p.add_argument("--cores", type=int, default=96)
p.add_argument("--previa", help="grava também um MP4 grande, para ver fora do jogo")
p.add_argument("--liso", action="store_true", help="desenho liso, sem virar pixel art")
p.add_argument("--som", help="som num arquivo separado")
p.add_argument("--qualidade", type=int, default=8, help="da imagem lisa, de 0 a 10")
o = p.parse_args()
o.altura = o.altura or (640 if o.liso else 180)

out = f"Pokerraria/Assets/Cutscenes/{o.pagina}.ogv"
os.makedirs(os.path.dirname(out), exist_ok=True)
w, h = o.altura * 16 // 9, o.altura


def run(*args):
    subprocess.run(["ffmpeg", "-y", "-v", "error", *map(str, args)], check=True)


def has_sound(path):
    r = subprocess.run(["ffprobe", "-v", "error", "-select_streams", "a", "-show_entries", "stream=index", "-of", "csv=p=0", path],
                       capture_output=True, text=True)
    return bool(r.stdout.strip())


if o.liso:
    sound = ["-t", o.ate - o.de, "-i", o.som] if o.som else []
    run("-ss", o.de, "-t", o.ate - o.de, "-i", o.video, *sound, "-map", "0:v", "-map", "1:a" if o.som else "0:a?", "-vf",
        f"fps=24,scale=-2:{h}:flags=lanczos", "-c:v", "libtheora", "-pix_fmt", "yuv420p", "-q:v", o.qualidade, "-g", 250, "-c:a", "libvorbis",
        "-ar", 44100, "-ac", 2, "-q:a", 6, out)
    print(f"{out}: {os.path.getsize(out) / 1e6:.1f} MB")
    raise SystemExit

with tempfile.TemporaryDirectory() as tmp:
    small, pal, pixels = f"{tmp}/small.mkv", f"{tmp}/pal.png", f"{tmp}/pixels.mkv"
    length = o.ate - o.de
    run("-ss", o.de, "-t", length, "-i", o.video, "-an", "-vf",
        f"fps=24,crop='min(iw,ih*16/9)':'min(ih,iw*9/16)',scale={w}:{h}:flags=area,eq=contrast=1.06:saturation=1.14", "-c:v", "ffv1", "-pix_fmt", "bgr0", small)
    # uma paleta só para a cena inteira, com pontilhado: a cara das ilustrações do diário
    run("-i", small, "-vf", f"palettegen=max_colors={o.cores}:reserve_transparent=0:stats_mode=full", pal)
    run("-i", small, "-i", pal, "-lavfi", "paletteuse=dither=bayer:bayer_scale=3", "-c:v", "ffv1", "-pix_fmt", "bgr0", pixels)
    sound = ["-ss", o.de, "-t", length, "-i", o.video] if has_sound(o.video) else ["-f", "lavfi", "-t", length, "-i", "anullsrc=r=44100:cl=stereo"]
    volume = ["-af", "loudnorm=I=-19:TP=-2:LRA=9,aresample=44100"] if has_sound(o.video) else []
    run("-i", pixels, *sound, "-map", "0:v", "-map", "1:a", *volume, "-ac", 2, "-c:v", "libtheora", "-pix_fmt", "yuv444p", "-q:v", 9, "-g", 24,
        "-c:a", "libvorbis", "-q:a", 5, "-shortest", out)
    if o.previa:
        run("-i", pixels, "-i", out, "-map", "0:v", "-map", "1:a", "-vf", f"scale={w * 4}:{h * 4}:flags=neighbor", "-c:v", "libx264", "-crf", 15, "-pix_fmt", "yuv420p",
            "-c:a", "aac", "-b:a", "192k", "-shortest", o.previa)
print(f"{out}: {os.path.getsize(out) / 1e6:.1f} MB")
