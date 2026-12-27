# Pokerraria: LoveStory · Guia para o Claude

Mod de Pokémon para Terraria (tModLoader, C#), fork do [Terramon](https://github.com/JamzOJamz/Terramon) 0.1.3.1.
Dono: **Welsete**. Ele é iniciante em programação: fale em português do Brasil, direto, sem enrolação, e
**nunca use o caractere travessão longo** em nada que ele vá ler (textos, docs, commits, comentários).

Leia também: [VFX.md](VFX.md) (quais golpes são feitos por código e quais vão para o gerador de imagem), [ROADMAP.md](ROADMAP.md) (o que fazer e em que ordem), [docs/DECISOES.md](docs/DECISOES.md) (decisões
de design já tomadas, alimentadas pelo grill-me), [docs/EVENTOS.md](docs/EVENTOS.md) (o molde dos eventos do mundo e o
primeiro deles, ainda só no papel) e [CHANGELOG.md](CHANGELOG.md).

## Mapa do código (`Pokerraria/`)

| Pasta | O que tem |
| --- | --- |
| `Core/Battling/` | Batalha por turno via Pokémon Showdown: `BattleManager`, `BattleShell` (`Stoutness`: quem é mais parrudo na luta de um treinador, e quanto cada golpe tira), `BattleField`, `BattlePokemon`, `MoveVisuals` (animações de golpe), `BattlePlayback` (tempo de cada passo do turno), `BattleStage` (noite de aurora, câmera, luzes e sons da luta, só para quem luta), `BattleCourt` (a quadra reta da luta, com o chão do bioma que `BattleGround` descobre), `BattleMood` (o que fica na luta: atributos, clima, terreno, muros, armadilhas e estados), `WorldWeather` (clima do mundo na batalha), `BattleLog` (a frase de cada coisa que acontece na luta; o que não tem frase fica mudo, então evento novo do Showdown ganha chave em `Localization`, `Battle.Log`), `Cheats` (o que o painel F8 muda na luta) |
| `Content/GUI/TurnBased/` | Tela da batalha. `TestUI.cs` (`TestBattleUI`: menus e regras), `BattleUI` (abertura), `ParticipantPanel` (placas), `BattleLogUI` (histórico) e `BattleLook` são a ponte com o jogo. `BattleBox`, `BattlePlate`, `BattleFx` e os `*Paint.cs` não conhecem o jogo: só contas e desenho, em pixels de arte, para poderem ser vistos fora dele. Arte: `tools/battle/draw_battle.py` |
| `Content/GUI/AdminPanelUI.cs` | Painel de testes (F8). A busca (`PanelSearch`) conhece sinônimos: eles ficam em `Localization`, `GUI.AdminPanel.SearchWords`, um grupo por linha. Botão novo com nome diferente do que se fala? Põe a palavra lá |
| `Content/GUI/HubUI.cs` e `Content/GUI/Dex/` | Pokédex. `HubUI` é a janela (lista, filtros, abas, mouse e controle) e desenha tudo em pixels de tela, guardando onde cada coisa ficou para saber em que o mouse está. `DexPaint` são as peças (não conhece o jogo), `DexEntry` o texto da página de um Pokémon, `DexPlaces` os lugares (um desenho para cada lugar de `WildPlaces`) e `DexPictures` os desenhos pequenos. Arte: `tools/gui/draw_dex.py` |
| `Content/GUI/MoveLearnUI.cs` e `Content/GUI/Learn/` | A tela de trocar um golpe por outro. `MoveLearnUI` decide quando ela abre (`Ask`: espera o perigo passar), o que cada clique faz e os sons; `LearnPaint` é só desenho, com os tempos do "1, 2 e... Puf!". A troca vale na hora do clique; o resto é só para os olhos |
| `Content/Effects/` | O que se vê no mundo além dos sprites. `ScreenWarp` entorta a tela (ondas, calor, puxão, redemoinho; `WarpPaint` faz a malha), `LivingWorld*.cs` é o mundo vivo (ar, céu ao longe, cardumes, o que cada Pokémon solta), `PowerFx`/`PowerPaint` são os feixes, tornados e raios, `Elements` o que cada um dos 18 tipos deixa no ar e `Motes` as partículas. Quem escolhe o efeito de cada golpe é a tabela de `Core/Battling/MoveShows.cs`. `MoodFx`/`MoodPaint` desenham o que `BattleMood` guarda. Só `ScreenWarp` e `LivingWorld` conhecem o jogo. Arte: `tools/effects/draw_motes.py` e `draw_moods.py` |
| `Content/GUI/Balloons/` | Balões de fala dos personagens do mod: `Talk` (conversa no lugar da janela do Terraria, cumprimentos, falas de batalha) e `TalkPaint` (desenho). Falas curtas em `Localization`, `NPCs.<Nome>.Barks` |
| `Content/Depth/` | Cenário 3D atrás dos blocos, desenhado em uma imagem pequena (1 pixel de arte = 2 do mundo). `Model` (peças), `Diorama` (câmera e desenho; Z = 0 é o plano do jogo), `BrockHall` e `BrockHallLife` (o salão do Brock e o que acontece nele), `BrockCaves` e `BrockCavesLife` (as cavernas antes dele), `BrockJaw` (dentro do crânio da entrada), `Pieces` (ossos, cristais, fogo) e `Rubble` (pedra solta, poeira, vapor). O Centro Pokémon é `CenterHall` e `CenterHallLife` (o salão e o que se mexe nele), `CenterView` (Viridian pelas janelas) e `CenterGuests` (os Pokémon do PC que passeiam lá dentro). Só `GymDepth` (salão), `CaveDepth` (cavernas), `JawDepth` (entrada), `CenterDepth` (Centro) e `Backdrop` (põe um cenário atrás dos blocos de um lugar) conhecem o jogo. Pokémon e treinadores entram como figuras planas, sempre com os sprites do mod. Texturas: `tools/gym/draw_stone.py` e `tools/center/draw_stuff.py` |
| `Content/Cinema/` | Cenas de cinema feitas dentro do jogo e teclas na hora certa: `GymShow*` (roteiros), `Prompt` (regras das teclas), `CinemaPaint` (barras, letreiros, teclas), `SceneScreen` (imagem da cena). Só `GymScenes` conhece o jogo. Como escrever uma: `docs/CINEMATICAS.md` |
| `Core/Battling/BattleMoments.cs` | O que as cenas do ginásio mudam na luta: quando cada uma acontece, a couraça do Onix e o resultado das teclas, aplicado no Showdown com `>eval` |
| `Content/Scenes/BattleMusic.cs` | A música das lutas. As peças são escritas em código em `tools/music` (`compose.py`, com a banda em `band.py`); a volta de cada uma é conferida com `tools/music/seam` e tem que ser conferida de novo se a peça mudar |
| `Content/Tiles/Gym/` | Os blocos do Ginásio do Brock: quadros inteiros (`Assets/Gym/`: `Frame` em volta do salão, `Depths` nas cavernas, `Jaw` no crânio da entrada, `Dais` nos degraus do baú), em que cada bloco mostra o seu pedaço pelo lugar em que está (`GymBlocks`), e os braseiros (`GymFires`). Arte: `tools/gym/draw_frame.py`, `draw_depths.py`, `draw_jaw.py` e `draw_dais.py` |
| `Content/Tiles/Center/` | O mesmo para o Centro Pokémon: o bloco (`CenterBlock`), o que é só figura em volta dele (`CenterThings`) e as paredes de dentro (`CenterWall`, que mostram uma foto do salão para quem joga sem o Cenário 3D). Arte em `Assets/Center/`, por `tools/center/` |
| `Content/NPCs/Trainers/` | Líderes, Elite dos Quatro e Campeão (`GymLeader`, `LeagueMember`, `TrainerNPC`, um arquivo por treinador). `GymTrainer` são os treinadores que ficam no ginásio antes do líder (Mica e Xisto): chamam o jogador assim que veem ele. `GymGates` é o que fecha o caminho até alguém vencer os dois (a catraca e a boca do gigante): só segura o jogador, sem mudar o mundo. `TrainerTalk` é a conversa: assuntos que viram o segundo botão, e o que muda para quem perdeu, venceu ou veio de outro mundo. `TrainerRecall` chama o Pokémon caído de volta. Quem evolui por pedra quase não aprende golpe por nível: num time de treinador ele precisa de golpes escolhidos (`MovesOf`), senão eles são sorteados. `GymPlayer` guarda insígnias (do personagem) e vitórias e derrotas (de cada mundo) |
| `Core/Systems/WildPlaces.cs` | A tabela de raridade, lugares e horário dos 151 (aprovada linha por linha pelo Welsete: não mude sem perguntar), em que lugar o jogador está e quem aparece ali. `Content/NPCs/WildSpawns.cs` põe isso no sorteio do Terraria, `WildPokemonLevels` decide o nível e a evolução, e a Pokédex lê a mesma tabela. A pesca é à parte (`FishingPool`) |
| `Core/Systems/ProgressionLoot.cs` | O que bichos, chefes e bolsas dão: os doces de EXP e o Doce Raro (somando os baús, de 25% a 35% do EXP que um time precisa entre duas insígnias; mexeu em um número, refaça a conta) e algumas pedras de evolução |
| `Core/Systems/WildTempers.cs` | O temperamento de cada espécie e as chances de fugir ou atacar quando a bola falha. O que o selvagem faz (susto, corrida, voo, mergulho...) está em `Content/NPCs/WildReactions.cs`, e o aviso na tela em `Content/GUI/WildNotices.cs` |
| `Core/Battling/Fleeing.cs` | A chance de fugir de uma luta, e o selvagem que vai embora por um golpe (Teleport, Roar, Whirlwind) |
| `Content/NPCs/Town/` | Enfermeira Joy (o balcão é desenhado junto com ela; as conversas são `Topics`), máquina de cura, Chansey e Blissey do Centro, vendedor |
| `Content/NPCs/ProfessorOak.cs` | Professor Carvalho e a jornada inicial |
| `Content/LoveStory/` | História: `Journal` (páginas e passos do capítulo), `JournalPlayer` (o que o jogador leu, salvo no personagem); a tela é `Content/GUI/JournalUI.cs` (tecla J, livro aberto; arte desenhada por `tools/lovestory/draw_journal.py` em `Assets/GUI/Journal/`, uma ilustração `Page<Id>.png` por página), as páginas são `Content/Items/KeyItems/DiaryPage.cs` e a Hora da história é `Content/Buffs/StoryTime.cs`. Textos em `Localization`, chave `LoveStory` |
| `Content/LoveStory/` (cenas) | `Cutscenes` (vídeos `.ogv` de `Assets/Cutscenes/`, ver `docs/CINEMATICAS.md`), `SkyRift` (rachadura no céu depois da página da Misty), `Echoes` (vulto de capuz). Os `*Painter.cs` só desenham. Arte: `tools/lovestory/draw_sky.py` e `draw_echo.py` |
| `Content/WorldGeneration/` | Estruturas geradas no mundo: `Blueprint.cs` (lê designs do Blueprint Builder), `PokemonCenter` (pelo desenho de `Assets/Structures/PokemonCenter.txt`; `Renew` troca o prédio de dois andares dos mundos feitos até a 0.6.1), `MistyGym`, `BrockGym`. `GymBuildings` só conhece os dois prédios antigos (ginásio de telhado vermelho e Liga), que saíram dos mundos novos, e sabe tirar eles dos outros. As cavernas do Ginásio do Brock são `BrockDepths` (construir, pelo desenho de `Assets/Structures/BrockDepths.txt`) e `BrockDepthsTraps` (o que se mexe), e a entrada é `BrockDigSite`. `BrockDungeon` é a masmorra de tijolo dos mundos feitos até a 0.6.1. Tudo em `docs/MASMORRAS.md` |
| `Content/Pokemon/*.hjson` | Dados de cada Pokémon |
| `Assets/Moves/` | Animações desenhadas de golpe: `<Golpe>.png` (tira de frames) + `<Golpe>.txt` (parâmetros, ver `MoveVisuals.cs`) |
| `Assets/NPCs/` | Sprites de NPC (Joy, Carvalho, Misty, Brock...) |
| `Assets/Structures/*.json` | Blueprints das estruturas |
| `Localization/<idioma>/` | Textos. **Sempre** atualize `pt-BR` e `en-US` juntos |

Outros projetos: `TmonRuntimes/` (mod dependência com o runtime do Showdown), `EasyPacketsLib/`, `Terramon.DataGen/`.

## Ferramentas (`tools/`)

- `tools/music/compose.py`: a música das lutas (precisa de `fluidsynth` e dos dois bancos de instrumentos citados em `band.py`).
- `tools/gui/draw_dex.py`: os lugares e os desenhos pequenos da Pokédex.
- `tools/art/draw_ether.py`: o frasco do Éter. `tools/eventos/quadros.py`: os seis momentos do evento do Pikachu (`docs/EVENTOS.md`), pintados antes de existir no jogo; serve de molde para o quadro de outro evento.
- `tools/gym/`: a arte do Ginásio do Brock. Rode da raiz do repo com `PYTHONPATH=tools/gym`. `plan_depths.py` faz o desenho das cavernas; depois dele, sempre `draw_depths.py` e `check_depths.c`, que confere se dá para chegar ao fim sem equipamento e se ninguém fica preso.
- `tools/center/`: a arte do Centro Pokémon, rodada da raiz do repo: `draw_stuff.py` (materiais do salão), `draw_city.py` (Viridian e o céu), `draw_front.py` (o prédio por fora e o desenho dos blocos), `draw_counter.py` (balcão e máquina) e `cut_inside.py` (a foto do salão para as paredes).
- `tools/vfx/draw_charge_moves.py`: turno de carga dos golpes de dois turnos (`Assets/Moves/Charge/<MoveID>.png`, toca no usuário quando o Showdown manda o golpe "parado").
- `tools/vfx/convert.py` e `tools/vfx/beams.py`: transformam as spritesheets geradas no Gemini (fundo magenta
  `#FF00FF`) nas tiras de frames de `Assets/Moves/`. Cada golpe novo vira uma linha na lista `SHEETS`.
- `tools/sprites/cut_frames.py`: corta frames de NPC. `tools/structures/*.py`: estruturas. `tools/logo/logo.py`.
- `tools/build/build_local.sh`: compila o mod no shell Linux do PC e copia os `.tmod` para a pasta Mods.

## Estruturas (Ginásios, Centro Pokémon)

O Ginásio do Brock e o Centro Pokémon são quadros desenhados por código (`tools/gym`, `tools/center`), com o cenário 3D
atrás. As outras, como o Ginásio da Misty, são desenhadas com o mod **Blueprint Builder** e salvas em JSON (formatVersion 1). O `Blueprint.cs` lê esse JSON e
constrói a estrutura em mundos novos, sem precisar do Blueprint Builder instalado.
- Designs do Welsete no jogo: `C:\Users\Welsete\Documents\My Games\Terraria\tModLoader\BlueprintBuilder\Designs`
  (conectar à sessão). Tem conceitos do Centro e do Ginásio da Misty, e uma biblioteca de prédios (castelo, arena
  mágica, vila do deserto, tavernas...) para Ginásios e arenas futuras. Desde 2026-11-03 o nome de cada arquivo é igual ao
  campo `name` do design; mantenha assim ao salvar designs novos.
- Versão final que vai no mod: `Pokerraria/Assets/Structures/<Nome>.json`, gerada/ajustada pelos scripts de
  `tools/structures/` (que usam `terraria-ids.txt` para validar nomes de itens).
- Para o Welsete ver um design no jogo: copie o JSON para a pasta Designs e ele abre no Blueprint Builder.

## Arte (`art/`, não vai para dentro do mod)

- `art/vfx/prompts/`: catálogo mestre de prompts de VFX por tipo (paletas de 6 tons, contagem de frames, regras de
  pixel art). Use ao pedir/gerar spritesheets novas.
- `art/vfx/sheets/`: spritesheets originais vindas do Gemini (fonte do `convert.py`).
- `art/npcs/`, `art/references/`: frames e referências de NPC e estruturas.

## Fluxo de trabalho (sessão do Cowork ligada ao PC do Welsete)

1. Trabalhe num clone do repo no shell do PC (`device_bash`), em `$HOME/repo`.
2. Compile com `bash tools/build/build_local.sh "$HOME/mnt/tModLoader/Mods"` (a pasta
   `Documentos/My Games/Terraria/tModLoader` precisa estar conectada à sessão). O build leva uns 30 s.
3. O Welsete testa no jogo: menu Mods, **Recarregar mods** (ou reabrir o tModLoader).
4. Funcionou: commit em `main` e push. O CI publica os `.tmod` no release `build-main`; tags `v*` geram release
   de versão com a seção do CHANGELOG.

Painel do projeto (dashboard no claude.ai): https://claude.ai/artifact/9NgURoGYbuDrwcqVPDp1mG. Depois de cada push,
rode `python3 tools/painel/gerar_dados.py "$HOME/mnt/Pokerraria/painel"`, suba cada JSON alterado ao painel
(Artifact `asset: true`) e atualize o `source.url` e o `updated` do dataset correspondente (`roadmap`, `golpes`,
`commits`, `builds`).

ffmpeg 7 (com libvpx-vp9 e libx264, exigido pelas partes de vídeo do agent-sprite-forge) fica em `$HOME/bin`, fora
do PATH padrão do shell: use `export PATH="$HOME/bin:$PATH"` antes. Se o ambiente for recriado, baixe de novo o build
estático em johnvansickle.com/ffmpeg (o do sistema é 4.4).

Commits: mensagem curta em inglês, no estilo dos existentes ("Misty stands at her Gym spot again"), descrevendo o
que muda para quem joga. Toda mudança visível vai para a seção `## Next` do CHANGELOG.

## Regras do projeto

- Não quebre mundos salvos: estruturas novas também precisam de um jeito de serem construídas em mundos antigos
  (aba Ginásios ou Mundo do painel F8).
- Textos de jogo em pt-BR e en-US sempre juntos.
- Decisões de estilo, nomes e humor são do Welsete. Na dúvida, pergunte (ou rode o grill-me do mod).
- A Misty fica **parada** no Ginásio (a caminhada foi deixada de lado). Os frames de andar continuam no sprite.
- VFX: o Welsete gera as spritesheets no Gemini a partir de `art/vfx/prompts/`; o Claude recorta, anima e
  ajusta o `.txt`.

## Equipe (`.claude/agents/`)

| Agente | Cuida de |
| --- | --- |
| `animador-vfx` | Spritesheets de golpe: prompts, recorte, `.txt`, teste no painel F8 |
| `programador-batalha` | Showdown, regras de batalha, IA dos treinadores, interface da batalha |
| `construtor-mundo` | Ginásios, Centros Pokémon, estruturas por blueprint, geração de mundo |
| `npcs-e-sprites` | Sprites e comportamento de NPCs (líderes, Joy, Carvalho), retratos |
| `roteirista-lovestory` | História, diálogos, textos e traduções pt-BR/en-US |
| `qa-release` | Build, revisão de código, checklist de teste para o Welsete, CHANGELOG e versões |
| `cacador-de-skills` | Avalia repositórios de skills (nota 1 a 10) e instala as com nota 9 ou 10 |

## Skills (`.claude/skills/`)

`handoff` (fim de sessão, salva em `docs/handoffs/`), `diagnosing-bugs` (bug relatado no teste), `teach` (ensinar o
Welsete com o código do mod, em `docs/aprendizado/`), `writing-for-agents` (ao editar este arquivo, agentes ou
skills), `generate2dsprite` e `generate2dmedia` (sprites; o keyer dela é o que o `convert.py` usa). Leia o `SKILL.md` direto pelo caminho quando o caso aparecer. Lista e avaliações: `.claude/skills/README.md`.

O Claude principal é o líder: quebra cada item do roadmap em tarefas, chama os agentes certos (em paralelo quando
não mexem nos mesmos arquivos) e passa tudo pelo `qa-release` antes de entregar.
