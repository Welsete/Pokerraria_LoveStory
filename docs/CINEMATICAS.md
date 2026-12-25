# Cinemáticas da LoveStory

São dois tipos: os vídeos das páginas do diário (abaixo) e as cenas feitas dentro do jogo, como as do Ginásio do Brock (no
fim deste documento).

Vídeos curtos (10 a 15 s) que tocam dentro do jogo quando o jogador lê uma página do diário pela primeira vez. Dá para
pular (segurar Espaço, Enter, Esc ou o clique), desligar em Configurações, Cenas da História, e rever no diário (J).

## Como funciona no mod

- Código: `Pokerraria/Content/LoveStory/Cutscenes.cs`. Vídeo: `Pokerraria/Assets/Cutscenes/<página>.ogv`. A página é
  `Prologue`, `Brock` ou `Misty`: basta o arquivo existir para a cena tocar quando a página é lida.
- Legendas: `<página>.txt`, uma por linha, com início, fim (segundos) e chave (`0.7 4.0 Line1`). Os textos ficam em
  `Localization`, chave `LoveStory.Cutscenes.<página>`, em pt-BR e en-US. Nunca escreva texto dentro do vídeo.
- Formato das cenas em desenho (Blender): Ogg Theora, 1408x640, 24 quadros por segundo. A imagem é mais larga que a tela, então
  sobra uma tarja preta em cima e outra embaixo, e a legenda fica na de baixo. Uma cena de 15 s pesa uns 14 MB.
- Formato das cenas em pixel art: 320x180, cor 4:4:4. O jogo amplia em pixels nítidos. Uma cena de 12 s pesa uns 1,5 a 2 MB.
  O jogo sabe qual é qual pela altura: a partir de 360 linhas a imagem é lisa (`SmoothFrom` em `Cutscenes.cs`).
- Um jogador: o mundo pausa. Multiplayer: só quem leu vê a cena, parado e sem levar dano.

## Como é feita uma cena no Blender

Tudo em `tools/lovestory/blender/`, em código, para poder mudar qualquer coisa e fazer de novo. O visual é o do quadro que o
Welsete aprovou em 2026-12-24: cor chapada, uma sombra só, traço de tinta escuro e luz de lampião.

- `estudio.py`: materiais, formas, luzes, câmera e traço, iguais em todos os planos. `vulto.py` e `mao.py`: quem escreve,
  sempre sem rosto. Comece uma cena nova por eles.
- `plano1.py` a `plano4.py`: um arquivo por plano do Prólogo (escrivaninha, cabana, página, mochila). O que se mexe é
  desenhado 12 vezes por segundo, como em desenho animado.
- `ceu.py` e `manha.py`: céus, aurora, montanhas, fenda, nuvens e folhas, pintados sem o Blender.
- `monta.py`: junta tudo em 24 quadros por segundo, com a câmera, as faíscas, os brilhos e os cortes (`CUTS`).
- `som.py`: música e sons. Usa os instrumentos de `tools/music/band.py` e a melodia da esperança da LoveStory, a mesma do meio
  da última fase da luta do Brock.
- `filme.sh`: faz tudo, do zero ao filme, e continua de onde parou. No fim ele mostra o comando que põe o filme no jogo.

## Como transformar um vídeo de IA em cena

1. Gere em 16:9, 720p ou mais, sem marca d'água e sem texto. Regras do segredo em `PLOT_TWIST.md`. Só elementos
   originais: nada de Pokémon nas cinemáticas.
2. Rode, na raiz do repo:
   `python3 tools/lovestory/convert_film.py video.mp4 Brock --de 0 --ate 12 --previa previa.mp4`
3. Escreva as legendas no `.txt` e nos dois idiomas, compile e teste com o F8 (aba História, "Ver a primeira
   cena") ou lendo a página.

## Estado

| Página | Cena | Estado |
| --- | --- | --- |
| Prologue | A passagem | Pronta, no Blender (15 s). O rascunho em pixel art ficou na 0.6.1 (`tools/lovestory/make_passage.py`) |
| Brock | Aquela risada | A fazer |
| Misty | Rachadura no céu | Virou evento no céu do mundo (`SkyRift.cs`), sem vídeo |

As cenas com a Aurora (a rival, ela some, gancho) esperam o visual dela.

O que o Prólogo conta sem dizer: quem escreve conta os dias na parede, e a mão com a pena fica transparente quando a aurora
acende. Na cabana é noite e tem neve; do lado da mochila é manhã, com a grama verde. Tudo vale nas duas leituras do
`PLOT_TWIST.md`.

# Cenas feitas dentro do jogo

As do Ginásio do Brock não são vídeo: são o próprio cenário 3D (`Content/Depth/`) com uma câmera livre, os sprites do mod
e um roteiro. Por isso mostram o Pokémon que o jogador está usando, pesam quase nada e podem pedir teclas.

## Como escrever uma

- Cada cena é um método que devolve `IEnumerable` em `Content/Cinema/GymShow*.cs`. Cada `yield return null` é um tique
  (60 por segundo) e `yield return Wait(30)` espera meio segundo. `foreach (var t in Take(40))` anda 40 tiques com `t` de
  0 a 1.
- Câmera: `Cut` (corte) e `Glide` (desliza). Sempre dois pontos: onde ela está e para onde olha. X para a direita, Y para
  baixo, Z para o fundo.
- Personagens: `Cast(nome, lugar, olhando para a direita)`, depois `.Do("Attack", Now, true)`. Só com os sprites do mod.
- Falas: `Say("Chave")` na barra de baixo e `Call("Chave")` em letras grandes. Os textos ficam em `Localization`,
  `BrockGym.Scenes`, em pt-BR e en-US.
- Teclas: `Ask(Key.Jump, lugar, tiques até a hora certa)`; com `needed`, é de apertar várias vezes. O resultado vai para
  `Outcome`, e quem muda a luta é `Core/Battling/BattleMoments.cs`.
- Aviso antes da tecla: `Guide` mostra o que vai ser pedido e para o tempo um pouco, para dar para entender. `Tug` é a barra
  do cabo de guerra (o choque de frente).
- O que errar custa: a cena só anota em `Toll` o que passou (cada pedra, a pedra grande); quanto isso tira de vida está em
  `BattleMoments.cs`.
- Música: `Tune` diz o que a cena quer que se ouça (silêncio, a peça seguinte do líder, a da vitória). As peças do Brock
  têm entradas com o tamanho exato da cena: do portão estourando até o rugido são 380 tiques.
- `Calm` (Movimento Reduzido) tira tremor, giro e ondas. Toda cena precisa funcionar com ele ligado.
- Para ver no jogo sem lutar: F8, aba Ginásios, "Cenas do Brock". Cada cena tem o seu botão.

| Cena | Quando |
| --- | --- |
| `Challenge` | Primeiro desafio ao Brock |
| `Awakening` | O Geodude cai e o Onix acorda (curta na revanche), e termina no pulo (`Dive`) |
| `Rain` | Onix com 60% da vida: quebrar as pedras e devolver a maior |
| `Clash` | Onix com 30% da vida: apertar sem parar. Quem perde derruba uma pilastra, o Onix ou o seu Pokémon |
| `Victory` | O Onix cai; na primeira vez, a insígnia |
