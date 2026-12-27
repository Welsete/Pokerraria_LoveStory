# Roadmap · Pokerraria: LoveStory

Atualizado em 2026-12-27. Cada versão é pequena o bastante para ser testada de uma vez pelo Welsete. A ordem dentro
de uma versão é a ordem de ataque. Quem cuida de cada item está entre colchetes (agentes em `.claude/agents/`).

Legenda: `[x]` pronto · `[ ]` a fazer · `(?)` depende de decisão do Welsete (ver `docs/DECISOES.md` ou rodar o
grill-me do mod).

## 0.4.0 · Centro e Celeste (fechar o que já está pronto)

O que está em `## Next` do CHANGELOG, testado e publicado.

- [x] Centro Pokémon de dois andares com máquina de cura e PCs
- [x] Ginásio da Misty na praia, com sprite próprio, arremesso e vitória
- [x] Sprite próprio da Enfermeira Joy
- [x] 35 golpes com animação desenhada
- [x] Misty parada no Ginásio
- [x] Fontes de arte (prompts e spritesheets de VFX) no repositório
- [x] Rodada de teste completa do Welsete num mundo novo [qa-release]
- [x] Corrigir o que aparecer no teste (nada apareceu; o que surgir depois vai para a 0.4.1)
- [x] Fechar a versão: build.txt 0.4.0, CHANGELOG, README, tag `v0.4.0` [qa-release]

## 0.5.0 · Golpes de Água, Elétrico e Planta

- [ ] Gerar no Gemini as sheets dos golpes mais usados de Água, Elétrico e Planta (prompts prontos em
      `art/vfx/prompts/`) (?) quais golpes primeiro [Welsete + animador-vfx]
- [x] Primeiro lote animado: Water Gun, Hydro Pump, Bubble Beam, Aqua Jet, Thunder Shock, Thunderbolt,
      Thunder Punch e Razor Leaf [animador-vfx]
- [ ] Recortar, animar e testar cada um no painel F8 [animador-vfx]
- [x] Golpes de dois turnos com animação de carga (Solar Beam já serve de modelo: Fly, Dig, Skull Bash...)
      [programador-batalha + animador-vfx]
- [x] Golpes básicos desenhados por código, nas cores do tipo (232 golpes; regra em VFX.md) [animador-vfx]
- [ ] Gerar os golpes avançados que faltam (lista em VFX.md) [Welsete + animador-vfx]

## 0.6.0 · Batalha mais ágil e o céu da LoveStory (fechar o que está pronto)

Publicada em 2026-12-25 (seção `## 0.6.0` do CHANGELOG).

- [x] Batalha mais rápida, com opção de velocidade [programador-batalha]
- [x] Visual novo da batalha com a cara da LoveStory: abertura, tela, noite de aurora, câmera, impactos e faixas de
      vitória, derrota e captura [programador-batalha]
- [x] Clima do mundo dentro da batalha (chuva, tempestade de areia, nevasca) [programador-batalha]
- [x] Tela que entorta nos golpes fortes, na evolução, na captura e na rachadura; feixes, tornados, raios e tremores
      feitos por código, e um efeito próprio para cada um dos 18 tipos [animador-vfx + programador-batalha]
- [x] Balões de fala com rosto, nome e opções para os personagens do mod [npcs-e-sprites]
- [x] Mundo vivo: vento, folhas, vaga-lumes, cardumes, bandos de Pokémon no céu, tempestade ao longe e lendários raros
      passando [construtor-mundo]
- [x] Rachadura no céu depois da página da Misty; ecos do vulto de capuz perto das páginas [roteirista-lovestory]
- [x] Vídeo dentro do jogo, com um rascunho da cena do Prólogo (ver `docs/CINEMATICAS.md`)
- [x] Porão secreto na masmorra do Brock, aberto pelo Pokémon parceiro [construtor-mundo]
- [x] Ginásio do Brock vivo: salão em 3D dentro da montanha, plateia de Pokémon, cenas de cinema (desafio, despertar do
      Onix, vitória) e teclas na hora certa que mudam a luta [construtor-mundo + programador-batalha]
- [x] Blocos do Ginásio do Brock: o esqueleto gigante que dá a volta no salão, mural e braseiros, com botão para reformar
      o de mundo antigo [construtor-mundo]
- [x] Conversa do Brock ligada à história, que muda para quem perdeu, venceu ou veio de outro mundo [roteirista-lovestory]
- [x] Música própria para treinadores, para o Brock (muda com a luta), para a vitória e para o ginásio vazio
      [programador-batalha]
- [x] Golpes de status, clima, terreno, muros e estados com visual próprio; mudanças de atributo aparecem na tela
      [programador-batalha + animador-vfx]
- [x] Quadra larga e funda para a luta, Pokémon mais claros à noite e líder que chama o Pokémon caído de volta
      [programador-batalha]
- [x] Captura: selvagem que foge ou ataca quando a bola falha, e a bola que volta para o treinador [programador-batalha]
- [x] Pokédex refeita: o céu que acende, página com o lugar onde cada Pokémon vive, abas e filtros novos
      [programador-batalha]
- [x] Rodada de teste do Welsete. A última parte (blocos do Ginásio, conversa do Brock, Pokédex e quadra maior) saiu antes de ele
      jogar: o que aparecer vai para a 0.6.1 [qa-release]
- [x] Fechar a versão: build.txt, CHANGELOG, README, tag `v0.6.0` [qa-release]

## 0.6.1 · Correções da 0.6.0

Publicada em 2026-12-25 (seção `## 0.6.1` do CHANGELOG). Saiu da revisão completa da 0.6.0: código, textos, mundos, personagens
antigos e peso.

- [x] Luta na água não leva mais para o fundo nem afoga; lava, espinhos, veneno e fogo não machucam durante a luta
      [programador-batalha]
- [x] Sair para o menu no meio da luta não trava mais as próximas [programador-batalha]
- [x] Luta que acabava sozinha no começo ("encerrada à força"), e sempre com Hidden Power [programador-batalha]
- [x] Os 22 itens segurados funcionam nas lutas (nunca tinham funcionado); o que um golpe tira volta no fim da luta
      [programador-batalha]
- [x] Golpes com hífen ou apóstrofo no nome mostram a animação [animador-vfx]
- [x] Brock conta tudo desde o começo para cada personagem [npcs-e-sprites]
- [x] Textos do painel F8 com o nome certo dos botões, e os documentos em dia
- [ ] Teste do Welsete: os blocos do Ginásio, a conversa do Brock, a Pokédex e a quadra maior [qa-release]

## 0.6.2 · O Prólogo, a casa de cada Pokémon e o ginásio inteiro

Pronta no `main`, falta publicar.

- [x] Prólogo animado no Blender, com música própria [roteirista-lovestory]
- [x] Raridade, lugares e horário de cada um dos 151, no lugar da regra por tipo (tabela aprovada em 2026-12-26)
      [construtor-mundo]
- [x] Pokédex com a raridade, onde e quando achar cada um [programador-batalha]
- [x] Fuga com chance de falhar, e proibida contra líder e treinador [programador-batalha]
- [x] Temperamento de cada espécie: o que o selvagem faz quando a bola falha ou quando vence, com animação de fuga; bola
      que pode quebrar [programador-batalha]
- [x] Câmera mais afastada, Pokémon mais longe um do outro, ninguém flutuando, e nenhum golpe pulado ao clicar
      [programador-batalha]
- [x] Focus Energy com animação e marca enquanto dura; Onix voltando para a bola do Brock [animador-vfx]
- [x] Nada nasce dentro dos Ginásios e do Centro Pokémon [construtor-mundo]
- [x] Busca do painel F8 que entende sinônimos, acentos e erros de digitação
- [x] Ginásio do Brock inteiro no visual do salão: entrada pela boca de um crânio, cavernas novas no lugar da masmorra de
      tijolo, com armadilhas, alguém que mora lá e música própria [construtor-mundo]
- [x] Baú atrás do Brock, e a história dele: por que está ali, por que espera o Olho de Cthulhu e por que manda para a
      Misty [roteirista-lovestory]
- [x] Câmera da luta bem mais longe (com opção), Pokémon mais separados, e quem usa golpe de contato corre até o rival
      [programador-batalha]
- [x] Onix com o dobro da vida e placas de pedra que cada golpe quebra [programador-batalha]
- [x] Aviso com o tempo que falta em cima do selvagem desmaiado; contador nas conversas; nenhum item usado com o F8 aberto
      [programador-batalha]
- [x] Sem os prédios antigos de ginásio e Liga nos mundos novos, e um botão no F8 que tira eles dos outros
      [construtor-mundo]
- [x] História do Brock: ele estava em Kanto e de repente apareceu ali [roteirista-lovestory]
- [x] Dois treinadores no Ginásio do Brock, antes dele: a Mica e o Xisto (níveis 13 e 14) [npcs-e-sprites +
      programador-batalha]
- [x] Ninguém luta com os dois antes do Olho de Cthulhu nem passa sem vencer: a catraca da Mica e a boca do gigante. Os
      Pokémon deles são parrudos, só na luta deles [programador-batalha + construtor-mundo]
- [x] Centro Pokémon refeito no nível do ginásio: o Centro de Viridian que caiu do céu, com salão em 3D, janelas que
      ainda dão para Kanto, os Pokémon do PC passeando lá dentro, cura nova e nove conversas da Joy [construtor-mundo]
- [x] Rodada de simulação (2026-12-27): os 396 golpes que se aprende usados em luta, os 151 subindo do nível 2 ao 66, e
      milhares de lutas de Brock até Blue. Consertado: luta que travava quando acabava o PP, Ditto que só usava o
      primeiro golpe copiado, Compartilhador de Exp. que cortava o EXP pela metade, líderes com golpes sorteados ou sem
      ataque, Mr. Mime que virava um Pokémon que não existe no nível 42, Abra, Roar, Whirlwind e Pay Day fazendo o que o
      texto deles promete, e aviso para tudo que acontece na luta [programador-batalha]
- [ ] Teste do Welsete: o Prólogo com som, os Pokémon de cada lugar, a página nova da Pokédex, as lutas, o ginásio inteiro
      e o Centro novo [qa-release]

### Sugestões que saíram da simulação (esperando o Welsete escolher)

De cada 100 lutas, quantas o jogador vence com 4 Pokémon no limite de insígnias, sem poção nem troca: Brock 96, Misty 79,
Surge 94, Erika 95, Koga 72, Sabrina 76, Blaine 94, Giovanni 90, Lorelei 43, Bruno 88, Agatha 23, Lance 13, Blue 1.

- [ ] **Curva dos líderes:** depois da Misty, metade deles vira passeio. Com o time encostado no limite e golpes escolhidos:
      Surge 77, Erika 84, Blaine 80 (com o Arcanine um pouco mais resistente), Giovanni 73, Bruno 62 (?) se é essa a
      dificuldade que ele quer [programador-batalha]
- [ ] **Compartilhador de Exp. mais cedo:** do limite do Brock ao da Misty, um time de 4 pede uns 21.700 de EXP. Uma luta
      com selvagem da superfície dá uns 100, um zumbi uns 10, e um chefe uns 2.400 em doces: só com lutas seriam 215. Com o
      compartilhador, 140 (?) se o Brock entrega ele no lugar das 5 Great Balls, e o Surge passa a dar a Pedra do Trovão,
      como a Misty, a Erika e o Blaine já dão a pedra deles [programador-batalha]
- [ ] **Éter:** PP volta no Centro, dormindo numa cama ou com a Enfermeira do Terraria, mas nenhum item da mochila devolve
      PP. Um para levar na masmorra (?) onde se acha [programador-batalha]
- [ ] **Dez tesouros sem lugar:** já existem com desenho e preço, e nada no jogo entrega: Pérola, Pérola Grande, Pepita
      Grande, Cogumelo Pequeno, Cogumelo Grande, Folha de Ouro, Folha de Prata, Peixe-Doce Raro, Cobre Antigo e Ouro Antigo
      (?) onde se acha cada um [construtor-mundo]
- [ ] **Os cinco lendários:** são os únicos dos 151 que ninguém consegue achar. Cada um com o seu encontro (?) qual vem
      primeiro, e qual deles fica com a quebra de realidade [construtor-mundo + programador-batalha]
- [ ] **Luta sozinha no F8:** um botão que joga a luta por ele, para olhar enquanto acontece (?) se ajuda
      [programador-batalha]

## 0.7.0 · LoveStory capítulo 1 (até o Ginásio da Misty)

Decisões em `docs/DECISOES.md` (grill-me de 2026-11-03).

- [x] Definir o enredo do capítulo 1: o jogador do futuro, a Aurora presa entre os mundos [grill-me]
- [x] Menu de diário (J): páginas encontradas, o que já aconteceu e para onde ir [programador-batalha]
- [x] Páginas do diário como itens, com o efeito "Hora da história" (Prólogo, Brock, Misty)
- [ ] Colocar as páginas do Brock e da Misty nos baús das masmorras (quando as masmorras existirem) [construtor-mundo]
- [ ] Encontros com a Aurora entram como passos do capítulo em `Journal.Chapter1` [programador-batalha]
- [ ] Aurora: NPC rival com sprite, dois encontros com batalha (?) onde, quando e com que time [npcs-e-sprites + roteirista-lovestory]
- [x] Masmorra curta do Brock (4 salas, alavancas: só uma abre, as outras soltam pedras; baú com a página) [construtor-mundo]
- [ ] Masmorra curta da Misty (comportas que mudam o nível da água) [construtor-mundo]
- [ ] Cinemática "Aquela risada" (página do Brock); as da Aurora depois do visual dela
- [ ] Gancho no fim do capítulo (?) qual [roteirista-lovestory]
- [ ] Textos pt-BR e en-US: páginas, falas da Aurora, entradas do diário [roteirista-lovestory]

## Eventos no mundo (ideias do Welsete, 2026-11-03; ainda sem versão)

Eventos no estilo das invasões do Terraria (como o Exército Goblin): aparecem de vez em quando ou quando uma condição
é cumprida, têm barra de progresso e uma recompensa no fim.

- [ ] **Equipe Rocket pelo mapa:** grupos de recrutas da Rocket aparecem em pontos do mapa, roubam Pokémon ou itens
      e fogem; vencer as batalhas devolve o que levaram. Pode crescer até uma invasão com Jessie, James e Meowth no
      dirigível (?) quando começa e o que roubam [programador-batalha + npcs-e-sprites + construtor-mundo]
- [ ] **Invasão dos Spearow:** um bando de Spearow ataca um Pikachu ferido; o jogador protege o Pikachu até a barra
      do evento encher; no fim o Pikachu pode se juntar à equipe (?) gatilho e recompensa [programador-batalha]
- [ ] **Torre Pokémon de Lavender:** estrutura gerada no mundo com andares de Pokémon Fantasma, névoa e um chefe no
      topo (o espírito da Marowak); de noite fica mais perigosa (?) bioma e se precisa do Silph Scope
      [construtor-mundo + roteirista-lovestory]

- [ ] **Quebra de realidade (ideia de 2026-12-26):** a tela se parte como um espelho e cada caco mostra outro lugar ou
      outro tempo. Para o final do jogo ou para o evento de algum lendário (?) qual dos dois. O final que o Welsete aprovou tem
      um lugar para ela (`docs/PLOT_TWIST.md`, tem spoiler) [animador-vfx + roteirista-lovestory]

## Chefes Pokémon no estilo Terraria (ideia do Welsete, 2026-11-03; ainda sem versão)

Pokémon gigantes lutando como os chefes do Terraria (tipo o Olho de Cthulhu): luta em tempo real, barra de vida de
chefe, padrões de ataque próprios, item para invocar e recompensas. Diferente da batalha por turno do Showdown.

- [ ] **Base de chefes:** um molde de chefe Pokémon (fases por vida, ataques com animação dos golpes, música, barra
      de chefe, item de invocação, recompensas) para os próximos reaproveitarem [programador-batalha + animador-vfx]
- [ ] **Gengar gigante:** chefe final da Torre de Lavender. Some e reaparece pela sombra, solta Shadow Ball, chama
      fantasmas menores, usa Hypnosis para deixar o jogador lento (?) ataques e fases [programador-batalha]
- [ ] **Mewtwo, chefe final:** duas batalhas seguidas. Primeiro a batalha Pokémon por turno (Showdown); depois a luta
      de ação estilo Terraria, com ataques próprios (Psystrike, barreiras, clones) (?) ordem das fases e onde
      acontece [programador-batalha + roteirista-lovestory]
- [ ] Chefes para outros eventos (Equipe Rocket, invasões) (?) quais [programador-batalha]

## 0.8.0 · Ginásios e treinadores vivos

- [ ] Levar para os outros Ginásios o que o do Brock ganhou na 0.6.0: salão em 3D, cenas e teclas na hora certa, cada um
      com a sua ideia (?) começar pelo da Misty [construtor-mundo + programador-batalha]
- [ ] Sprites próprios para os 6 líderes restantes no padrão da Misty (Surge, Erika, Koga, Sabrina, Blaine,
      Giovanni) [npcs-e-sprites]
- [ ] Ginásios temáticos por blueprint para cada líder, no bioma que combina (?) bioma de cada um
      [construtor-mundo]
- [ ] NPCs com dicas no caminho [roteirista-lovestory + npcs-e-sprites]
- [ ] Mais Centros Pokémon para construir depois de 4 insígnias [construtor-mundo]

## 0.9.0 · Batalhas com cara de lugar

- [ ] Arenas de batalha por bioma (fundo/chão conforme onde a batalha começa) [programador-batalha + construtor-mundo]
- [ ] Mais 3 tipos de golpes animados (?) quais [animador-vfx]

## 0.10.0 · Criação de Pokémon

- [ ] Ovos e Creche [programador-batalha + construtor-mundo]
- [ ] Itens para treinar EVs e melhorar IVs [programador-batalha]

## 1.0.0 · Jornada completa

- [ ] Montar, surfar, voar e cavar com Pokémon
- [ ] Mega Evolução com o Mega Bracelete
- [ ] Barra de emotes para o Pokémon fazer poses
- [ ] Todos os tipos de golpe com animações desenhadas para os golpes principais

## Sempre que der

- [ ] Limpar branches antigas no GitHub (`tools/dump-ids` e as `feature/*` já incorporadas)
- [x] Resolver os avisos RCS1242 do build (o build compila sem nenhum aviso)
