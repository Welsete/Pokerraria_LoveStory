# Decisões de design · Pokerraria: LoveStory

Registro das decisões do Welsete. O grill-me do mod adiciona entradas aqui. Formato: data, decisão, motivo (se
houver). Perguntas ainda sem resposta ficam no fim.

## Decididas

- 2026-11-03 · A Misty fica parada no seu ponto do Ginásio. A caminhada fica guardada para depois.
- 2026-11-03 · As spritesheets de VFX são geradas no Gemini pelo Welsete a partir de `art/vfx/prompts/`; o
  Claude recorta e anima.
- 2026-11-03 · Toda mudança vai direto para a pasta Mods do PC do Welsete para ele testar antes do push.

- 2026-11-03 · Golpes básicos são desenhados por código; os avançados vão para o gerador de imagem. Economiza os dois. Critério e listas em `VFX.md`.

### LoveStory, capítulo 1 (grill-me, 2026-11-03; ideias dos mapas A Link to Terraria e The Story of Red Cloud)

- 2026-11-03 · Quem "sabia que você viria" é o próprio jogador, vindo do futuro. As pistas pelo mundo são dele, com a letra dele.
- 2026-11-03 · O "Love" da história: no futuro, a pessoa que o jogador ama ficou presa entre Kanto e Terraria; ele voltou no tempo para salvá-la.
- 2026-11-03 · Essa pessoa é a Aurora, uma treinadora rival enfrentada no começo; a rivalidade vira algo mais ao longo dos capítulos.
- 2026-11-03 · A história chega por páginas do diário do jogador do futuro (escondidas em baús e masmorras; ler dá o efeito "Hora da história", que para o nascimento de inimigos) e por encontros com a Aurora em momentos marcados (ela batalha e some de novo).
- 2026-11-03 · O plot twist é o centro da narrativa: o jogador deve achar que as páginas são da Aurora, presa entre os mundos, pedindo ajuda. A revelação (num capítulo mais à frente) é que quem escreveu foi o próprio jogador, vindo do futuro para salvar a Aurora. Regras de escrita em docs/PLOT_TWIST.md.
- 2026-11-03 · Um menu de diário anota as páginas encontradas, o que já aconteceu e para onde ir em seguida.
- 2026-11-03 · O capítulo 1 vai do começo até o Ginásio da Misty: duas insígnias, dois encontros com a Aurora e um gancho no fim.
- 2026-11-03 · Os Ginásios do Brock e da Misty ganham masmorras curtas (3 ou 4 salas) antes do líder, cada uma com uma página do diário. Brock: só uma alavanca abre, as outras soltam pedras. Misty: comportas que mudam o nível da água.
- 2026-11-04 · Masmorras obrigatórias (entre a entrada e o líder), alavanca certa sem pista, construídas pelo Claude em código com inspiração nos dois mapas. Baú: página, pedra de evolução aleatória, Ultra Balls, Potions e Repelente.

### Revisão do projeto (2026-12-23)

- 2026-12-23 · O segredo da história fica onde está, nos arquivos do repositório público.
- 2026-12-23 · O Claude faz o resto das sugestões da revisão: batalha mais ágil, clima do mundo na luta, rachadura no céu, ecos do vulto, Pokémon parceiro abrindo atalho e o teste de vídeo dentro do jogo.

Escolhas do Claude nessa primeira versão, que valem se o Welsete gostar no teste:

- Velocidade normal da batalha em pouco mais da metade do tempo de antes, com as opções Tranquila e Rápida.
- O clima do mundo dura a batalha inteira; um golpe de clima só cobre por alguns turnos.
- A rachadura abre na primeira noite limpa depois da página da Misty e volta em 1 a cada 5 noites.
- Três ecos, cada um visto uma vez por personagem: baú do Brock, praia da Misty e a primeira noite. Sem rosto e sem fala.
- Ajuda do parceiro em masmorra é sempre extra (atalho ou prêmio), nunca obrigatória.
- Numeração: a 0.6.0 é o que já está pronto e o capítulo 1 completo passa para a 0.7.0.

### Visual da batalha (2026-12-23)

- 2026-12-23 · O ritmo novo da batalha está aprovado.
- 2026-12-23 · A tela da luta estava básica: o Welsete quer a cara do projeto, com mais efeitos e animações.
- 2026-12-23 · A rachadura no céu fica na frente das montanhas.

Escolhas do Claude nessa primeira versão, que valem se o Welsete gostar no teste:

- Azul da noite, aurora, latão e o coração da LoveStory, só na batalha. As outras telas ficam como estão (em novembro um tema para todas elas foi desfeito).
- Toda luta começa com o mundo rachando e vira noite de aurora enquanto dura, só para quem luta. Com sol forte na batalha o dia fica. Tem opção para desligar.
- A câmera chega perto (3x em 1440p, 2,5x em 1080p) e se afasta sozinha se os dois Pokémon estiverem longe. Era 4x e 3x; em 26/12 o Welsete achou perto demais. No salão do Ginásio do Brock é 3x e 2x, para o cenário 3D aparecer.
- A abertura e os efeitos não seguram o turno: o tempo de cada passo continua sendo o do `BattlePlayback`.
- Capturar no meio da luta ganha a mesma faixa de vencer.

### Mundo vivo e efeitos fortes (2026-12-24)

- 2026-12-23 · Referência do Welsete: três vídeos do mod Lunar Veil. Ele quer o mundo cheio de elementos, efeitos que chegam a distorcer o fundo e diálogo com NPC em balão.

Escolhas do Claude nessa primeira versão, que valem se o Welsete gostar no teste:

- Tudo feito do zero. Mod abandonado continua tendo dono: dele só vem a ideia, nunca arte ou código.
- A tela só entorta em momentos grandes (abertura da luta, golpe forte, evolução, captura, rachadura) e nunca com Movimento Reduzido ligado.
- Os balões são só dos personagens do mod. Os NPCs do Terraria continuam com a janela deles.
- As frases curtas dos personagens (cumprimento, começo e fim da luta) foram escritas pelo Claude e estão em `NPCs.<Nome>.Barks`, para o Welsete trocar à vontade.
- Os Pokémon do céu e da água são só cenário: não dá para lutar nem capturar.
- Lendários passam ao longe muito raramente, cada um no seu clima: Articuno na neve, Zapdos na chuva, Moltres no deserto ou no fim da tarde, Mew em noite de lua cheia.

### Ginásio do Brock (2026-12-24)

- 2026-12-24 · O Welsete quer os ginásios mais emocionantes, começando pelo do Brock: apertar a tecla na hora certa, efeitos do Onix, cena de cinema e um ginásio diferente, coisa nunca vista no Terraria.

Escolhas do Claude nessa primeira versão, que valem se o Welsete gostar no teste:

- A ideia do lugar é "a montanha viva": uma arena escavada na pedra, com arquibancada cheia de Pokémon de Pedra e Terra e um portão no fundo. O Onix mora atrás do portão.
- O fundo em 3D é só imagem. O chão, as paredes de verdade e a masmorra continuam sendo blocos do Terraria, então nada muda no multiplayer nem nos mundos salvos.
- Onix, Brock e a plateia são sempre os sprites que o mod já tem, dentro do cenário 3D. Nada deles é modelado ou redesenhado.
- São quatro momentos: a entrada do Onix quando o Geodude cai (pular), a chuva de pedras com 60% de vida (setas) e o choque de frente com 30% (apertar sem parar), e a vitória. O Onix não desce de 60% nem de 30% antes do momento dele, para a luta sempre ter os três.
- Acertar tira de 6% a 12% da vida do Onix e racha a Defesa dele, e ganhar o choque faz ele perder um turno. Errar tira de 12% a 17% da vida do Pokémon do jogador, e nunca o derruba.
- Na primeira vez as cenas são completas (com a apresentação e a insígnia). Na revanche são curtas. Segurar o pulo passa as que são só para assistir.
- Existe um modo automático e um fácil, para ninguém ficar preso no ginásio por causa das teclas.
- O salão novo é maior e plano (96x40 por dentro), com uma galeria baixa na chegada, para o salão se abrir de repente. O antigo continua valendo: o cenário se ajusta ao tamanho dele.

### Cenas da história (2026-12-24)

- 2026-12-24 · Ideia do Welsete: fazer as cenas da história no Blender, com cara de animação. Entre o visual liso e o pixel art, ele escolheu o liso.
- 2026-12-25 · O Welsete aprovou a mão nova do vulto e mandou animar o Prólogo inteiro nesse visual.

### Lista de testes do Brock e da Pokédex (2026-12-24)

- 2026-12-24 · A cena do Onix, a luta e o salão em 3D do Brock estão aprovados: não mexer. O que mudou foi a estrutura de blocos em volta e as falas.
- 2026-12-24 · Os eventos de tecla têm que ser bem punitivos.
- 2026-12-24 · Arrumar o que já existe antes de começar coisas novas.
- 2026-12-24 · A Pokédex tem que ter a cara do projeto.
- 2026-12-24 · No quadro do Prólogo no Blender só a mão estava errada; o resto está aprovado.

Escolhas do Claude nessa versão, que valem se o Welsete gostar no teste:

- Errar a tecla custa 35% da vida (e o turno) no pulo, 8% por pedra e 30% na pedra grande na chuva, e 50% no choque. Pode derrubar o Pokémon. No modo Fácil custa metade e nunca derruba.
- A luta acontece em uma quadra reta feita do chão do bioma, que só existe enquanto ela dura. No Ginásio do Brock vale o chão da arena. Em 25/12 o Welsete achou o cenário das lutas pequeno: a quadra dobrou de tamanho, ficou mais funda (vista um pouco de cima, com o lugar de cada treinador marcado) e a câmera chegou mais perto.
- Esqueleto em volta do ginásio: é de um bicho antigo qualquer, que não existe em jogo nenhum. A galeria de entrada é a boca e a ponta da cauda termina nela, uma pista pequena sobre o tempo dar a volta.
- Mundo antigo não muda sozinho: o quadro novo só entra pelo botão "Reformar o salão" do F8, no mesmo lugar, sem tocar na masmorra, no baú nem na entrada.
- Vencer e perder do líder contam por mundo; a insígnia continua sendo do personagem. Por isso as cenas completas e o baú valem de novo em cada mundo.
- A rachadura no céu também é de cada mundo.
- As falas do Brock ficam em `NPCs.Brock` (`Dialogue`, `Talks` e `Barks`), para o Welsete trocar à vontade. As que tocam na história seguem `PLOT_TWIST.md`.
- Bola que falha fora da luta: vale o temperamento de cada espécie (ver "Lista de 26/12"). Shiny nunca foge.
- Na Pokédex cada Pokémon obtido acende uma estrela, e todos juntos formam um coração. As três abas "???" saíram porque não faziam nada; no lugar delas ficaram a do jogador, a shiny e a do mundo, que antes se escondiam em um botão só.
- "Obedecer sempre" é um interruptor do painel de testes. No jogo normal a regra das insígnias continua valendo.
- Cada música tem um ponto certo de volta (`seam`), achado com `tools/music/seam`. Mudou a música, tem que rodar de novo: em alguns pontos o leitor do jogo trava.

### Raridades e lugares dos 151 (2026-12-26)

- 2026-12-26 · O Welsete aprovou a tabela com a raridade, os lugares e o horário de cada um dos 151, e pediu a raridade também na Pokédex. A planilha é https://claude.ai/artifact/H12gb1Tzot4k5P8dd22XvV e no jogo ela é `Core/Systems/WildPlaces.cs`. Mudar alguém de lugar ou de raridade é decisão dele.
- Chance de cada um, igual em todo lugar: incomum 1 em 15, raro 1 em 40, muito raro 1 em 150. Os comuns dividem o que sobra. A quantidade de Pokémon, a pesca e o shiny (1 em 4.096) não mudaram.
- Quem evolui por nível aparece evoluído quando o nível do lugar chega lá, com a mesma raridade. Quem precisa de pedra ou Cordão de Conexão (20) só com o item.
- Os 14 que já nascem fortes só aparecem do nível 10 para cima.
- Lendários ficam fora do sorteio até cada um ganhar um encontro próprio. Lucario saiu da natureza (era teste de sprite).

Escolhas do Claude ao colocar no jogo, que valem se o Welsete gostar no teste:

- O jogador está sempre em um lugar só. Quando dois se misturam, vale nesta ordem: Masmorra, Submundo, Meteorito, Espaço, Cemitério, Cogumelos, Gemas, Mármore, Granito, Praia, Corrupção ou Carmim, Consagrado, Selva, Neve, Deserto, e por fim Floresta, Subterrâneo ou Cavernas pela profundidade.
- Dia e noite só contam na superfície e no Espaço, como na tabela. Na Corrupção e no Consagrado de baixo da terra todos aparecem a qualquer hora.
- Os lugares que só valem com chuva, lua cheia ou Lua de Sangue não olham o horário.
- Na Pokédex a raridade é uma pedra com a cor dela (cinza, verde, azul, roxa e dourada), e o sol ou a lua aparecem ao lado de cada lugar em que o horário importa. Vale também para quem só foi visto, para ajudar a achar.
- A opção "Estágio de Aparecimento" saiu das configurações, porque agora cada um tem a sua regra.

### Lista de 26/12: lutas e capturas (2026-12-26)

- 2026-12-26 · Fugir de um selvagem tem que poder falhar, e de líder ou treinador não dá para fugir.
- 2026-12-26 · Bola que erra um selvagem tem que poder se perder.
- 2026-12-26 · Selvagem em que a bola é jogada direto tem que poder fugir ("fugiu!", com animação) ou começar a luta, conforme a agressividade dele. Se ele derrotar a equipe toda, também vai embora.
- 2026-12-26 · Nada nasce dentro do Ginásio.
- 2026-12-26 · Focus Energy merece animação, e o Onix tem que voltar para a bola do Brock.

Escolhas do Claude, que valem se o Welsete gostar no teste (os números ficam em `Core/Battling/Fleeing.cs`, `Core/Systems/WildTempers.cs` e no `BreakChance` de cada bola):

- Fuga: 62% com a mesma velocidade, até 95% para quem é bem mais rápido e 30% para quem é bem mais lento, e mais 14% a cada tentativa. Falhou, perde a vez. Fantasmas e quem tem Run Away sempre escapam. Se a luta travar por 12 segundos, o botão deixa sair de qualquer jeito.
- Temperamentos (chance de fugir e de atacar depois de uma bola que falha): Dócil 6% e 5%, Desconfiado 16% e 18%, Arisco 45% e 4%, Bravo 7% e 45%, Feroz 3% e 72%. Cada bola a mais aumenta em 35% as duas. Abra quase sempre some, Metapod e Kakuna nunca saem do lugar, e shiny nunca foge.
- Cada um foge do seu jeito: corre, voa, cava, mergulha, some no ar (Abra) ou desaparece aos poucos (Fantasmas).
- Bola que erra quebra em 50% das vezes (Poké e Premier), 40% (Grande), 30% (Ultra e Cherish) e nunca (Mestra). A que não quebra fica no chão.
- Clicar na caixa da luta só pula o tempo de leitura. O golpe, a vida descendo e o desmaio sempre aparecem.

### Lista de 26/12: o ginásio inteiro e a história do Brock (2026-12-26)

- 2026-12-26 · A sala do Brock está aprovada. O ginásio inteiro tem que ficar nesse nível: entrada, armadilhas e caminho.
- 2026-12-26 · Tem que fazer sentido o Brock pedir o Olho de Cthulhu antes, ele estar ali embaixo, o baú dele e a ida para a Misty (ele não sabe por quê, mas sente que já viveu isso). O resto da conversa dele está aprovado.
- 2026-12-26 · O baú do Brock fica atrás dele.
- 2026-12-26 · As músicas estão ótimas.

Escolhas do Claude, que valem se o Welsete gostar no teste:

- A ideia do lugar é um cemitério de gigantes com alguém morando nele. Quem mora ali nunca aparece inteiro: só os olhos, os passos e o que cai por causa dele. É o Onix, mas ninguém diz.
- São sete partes no lugar exato da masmorra de tijolo: a queda, as costelas, o sopro, a escada, as alavancas, a corrida e a boca do salão. A chave de cada uma é se mexer na hora certa, e não ter equipamento: dá para passar por todas só pulando, e de nenhuma ninguém fica sem saída.
- As três alavancas continuam sem pista. O olho em cima delas segue quem chega, fica bravo com a errada e fecha quando o portão abre, mas não ajuda.
- Menos morcegos do que antes, porque agora já tem muita coisa acontecendo.
- O porão com o segundo baú continua, embaixo do chão rachado das alavancas, para quem tem um Pokémon que cava ou muito forte.
- Mundo antigo não muda sozinho: "Reformar o ginásio" no F8 troca tudo no mesmo lugar, e o que estava nos baús vai para os novos.
- O motivo do Olho: ele passa a noite virado para a montanha, e o Onix não escuta ninguém enquanto isso. E era o sinal que deram ao Brock de que a pessoa certa ia chegar.
- O eco que guarda a página agora acontece no baú atrás do Brock, visto do outro lado do salão. Ele não percebe nada, e só cumprimenta depois que o vulto some.
- O motivo do baú: alguém de capuz deixou com ele e pediu para não sair de perto. Por isso um ginásio ali embaixo. As falas seguem `PLOT_TWIST.md`.

### Lista de 26/12, 14:55: a luta de longe, o Onix e os prédios antigos (2026-12-26)

- 2026-12-26 · O ginásio e as construções novas estão aprovados ("de tirar o fôlego").
- 2026-12-26 · O zoom das lutas ainda estava muito perto e os Pokémon muito juntos, no Brock também. É para pensar nos Pokémon maiores.
- 2026-12-26 · O Onix tem que ser mais parrudo, numa batalha emocionante, com mais vida, sem virar esponja de dano.
- 2026-12-26 · Tirar as estruturas antigas de ginásio.
- 2026-12-26 · Com o painel F8 aberto nenhum item é usado.
- 2026-12-26 · Os diálogos mostram quanto ainda tem para ler.
- 2026-12-26 · Ideia para guardar: quebra de realidade, como espelhos se partindo, no final do jogo ou num evento de algum lendário.

Escolhas do Claude, que valem se o Welsete gostar no teste:

- Câmera da luta em 2x numa tela de 1440p e 1,5x numa de 1080p (era 3x e 2,5x), com a opção Câmera da Batalha: Perto, Normal ou Longe. Entre os dois Pokémon ficam de 17 a 27 blocos, conforme o tamanho deles.
- Com essa distância, quem usa golpe de contato corre até o rival, bate e pula de volta (`Core/Battling/BattleLunge.cs`). Os golpes de longe continuam de longe.
- Onix com o dobro da vida e placas de pedra em volta. Cada golpe tira de 10% a 15% da vida dele, ou de 16% a 22% se for super eficaz, seja quem for que bateu; sem as placas, 40% a mais. Em milhares de lutas simuladas isso dá de 4 a 7 turnos com um time bom e uns 9 com um time fraco, contra 3 de antes, e quase não muda a chance de vencer. Os números ficam em `Core/Battling/BattleShell.cs`.
- Devolver a pedra gigante também faz o Onix perder a vez.
- Saíram dos mundos novos o ginásio de telhado vermelho e a Liga de mármore. Quem ainda não tem ginásio próprio vem pelo item de desafio, e cada insígnia avisa quem é o próximo. Nos mundos que já existem os prédios saem com o botão "Tirar os prédios antigos" do F8.

### O Ginásio de Pewter que caiu do céu (2026-12-26)

- 2026-12-26 · O ginásio parece de outra realidade, e isso entra na história: o Brock estava em Kanto e de repente estava ali.
- 2026-12-26 · Dois treinadores no ginásio antes do líder, como nos jogos. O visual e o jeito deles ficaram com o Claude.
- 2026-12-26 · Não dá para lutar com eles antes do Olho de Cthulhu, e ninguém passa por eles sem vencer.
- 2026-12-26 · Os Pokémon deles têm que ser parrudos, mas só na luta. "Não quero bater com um dugtrio bombado pela floresta."
- 2026-12-26 · Depois de lutar com os dois: o ataque dos Pokémon deles também sobe, só na luta. Aguentar sem machucar vira a esponja de dano que ele não quer.
- 2026-12-26 · O motivo de um pedaço de Kanto ter vindo parar aqui está decidido, com o final que vem dele. Está em `PLOT_TWIST.md` (é segredo do jogo).
- 2026-12-26 · O Centro Pokémon também vai ser refeito nesse nível.

Escolhas do Claude. O Welsete jogou no mesmo dia e, fora os três pontos dos treinadores aí em cima, "até agora está tudo ótimo":

- É o Ginásio de Pewter inteiro que veio parar ali, numa noite em que o céu acendeu. O Brock deixou os irmãos em casa com a janta no fogo, e procura o caminho de volta. O Onix tinha ficado para fora e cavou até achar ele: por isso o portão, e por isso alguém mora nas cavernas.
- **Mica** (primeira caverna, perto da corda): pulou a catraca para ver uma luta sem pagar e veio junto. Quer ser Líder. Diglett nível 13 e Sandshrew nível 14.
- **Xisto** (na entrada do salão): vigia noturno do Museu de Pewter, entrou para apagar uma luz que não era lâmpada. Os dois fósseis da vitrine acordaram. Kabuto nível 13 e Omanyte nível 14.
- Na primeira vez em cada mundo eles veem o jogador ("!"), andam até ele e chamam para a luta, como nos jogos. Quem perde só é chamado de novo depois de se afastar, ou quando fala com eles.
- O que fecha o caminho é do próprio lugar, em vez de uma parede invisível. A **catraca** é a que a Mica pulou: veio junto e parou na primeira caverna, e o Brock pôs ela para tomar conta. A **boca do gigante** em volta do salão é um fóssil que a mesma luz acordou, só um pouco: fecha na cara de quem vem de fora e abre quando o Xisto assobia. Quem está dentro sempre consegue sair. Quem perde do Xisto volta para o lado de fora da boca.
- As duas olham o Olho de Cthulhu e a vitória naquele mundo, e cada jogador tem as suas (`Content/NPCs/Trainers/GymGates.cs`). Sem Pokémon de pé ninguém é chamado, e também não passa. Enquanto está fechado, o botão Batalhar não aparece. Para testar o Brock direto: F8, Ginásios, "Passar sem lutar".
- Os quatro Pokémon têm 1,7 vez a vida de um igual (1,8 os do Xisto) e cada golpe tira de 24% a 40% dela, ou de 34% a 48% se for super eficaz. Em lutas simuladas isso dá de 6 a 9 turnos, contra 2 a 5 de antes, perto do que dura a luta do Brock. São um pouco maiores que os selvagens. Os números ficam em `Core/Battling/BattleShell.cs` (`Stoutness.Trained`), e nada disso vale fora da luta deles.
- No ataque, cada um bate 10% mais forte e como se tivesse até 5 níveis a mais, quando o Pokémon da frente tem. Um golpe tira no máximo metade da vida de quem está na frente (62% se for super eficaz), para ninguém cair em um só. O Kabuto trocou Harden por Scratch: com a vida limitada por golpe, subir a defesa só gastava a vez dele. Um Ivysaur nível 21 sozinho termina com uns 49% da vida na Mica e 44% no Xisto, em 24 lutas dentro do mod; antes eram uns 66% e 73% (simulação), e na partida dele foram 89% e 82%.
- Dão um item que serve no ginásio e poções: Areia Macia (Mica) e Pedra Dura (Xisto). Mudou em 27/12, na lista de baixo.

### O Centro Pokémon de Viridian (2026-12-26)

Escolhas do Claude, aprovadas no mesmo teste:

- É o Centro Pokémon de Viridian, que caiu na mesma noite que o Ginásio de Pewter. Veio inteiro, com um pedaço da rua de cada lado e o chão de Kanto preso embaixo (canos, raízes, fios). Onde os dois mundos se encostam corre uma luz de aurora.
- As portas da frente dão para o Terraria, e são cortinas de luz. As janelas de trás continuam em Viridian, sempre na mesma noite: a noite em que o céu acendeu. O relógio do salão parou nela.
- Os Pokémon que o jogador guarda no PC passeiam pelo salão: no tapete, no sofá, nas camas da enfermaria, andando. Quando ele volta depois de um tempo, são outros. Com o PC vazio aparecem alguns clientes de sempre.
- Na cura as luzes baixam e o coração atrás do balcão bate: cada batida acende o salão inteiro e todo mundo pula.
- A Joy tem nove assuntos, e um puxa o outro: como funciona, a janela, a porta dos fundos, quem acena da rua, o relógio, a família, os Pokémon do PC (só com Pokémon guardado), o Brock (só depois de vencer ele) e a volta para casa.
- De vez em quando, uma vez a cada 6 a 14 minutos lá dentro, alguém de capuz para do outro lado da rua. O botão "Eco na rua do Centro" do F8 chama na hora.
- O prédio tem um andar só, no lugar dos dois de antes, e ocupa a mesma largura (96 blocos). Os mundos que já existem ficam com o antigo até alguém apertar "Reformar o Centro" no F8.
- A marca do lugar é um coração com uma linha de batimento, desenho nosso. A música do Centro continua a mesma.

### Rodada de simulação (2026-12-27)

- 2026-12-26 · O Welsete pediu para o Claude jogar as lutas sozinho, arrumar o que estiver quebrado e trazer sugestões de features.

Escolhas do Claude, que valem se o Welsete gostar no teste:

- O que estava quebrado foi consertado direto. O que muda a dificuldade ou acrescenta algo ficou como sugestão no `ROADMAP.md`, esperando ele escolher.
- Pokémon de nove treinadores ganharam golpes escolhidos, porque antes eram sorteados a cada luta ou não tinham ataque: Starmie da Misty (Brine, Rapid Spin, Confuse Ray, Recover), Raichu do Surge (Thunderbolt, Quick Attack, Iron Tail, Thunder Wave), Vileplume da Erika (Giga Drain, Moonblast, Sleep Powder, Grassy Terrain), Mr. Mime da Sabrina (Psybeam, Encore, Light Screen, Reflect), Arcanine do Blaine e do Blue (Flare Blitz, Crunch, Play Rough, Extreme Speed), Nidoqueen e Nidoking do Giovanni, Dewgong, Cloyster e Slowbro da Lorelei, Arbok e o último Gengar da Agatha. Ficam em `MovesOf`, no arquivo de cada um. A força foi escolhida para a luta ficar no meio do que o sorteio dava.
- Abra selvagem some da luta com Teleport, a não ser que algo segure ele. Roar e Whirlwind espantam o selvagem, se ele não estiver num nível maior. Shiny nunca vai embora.
- Pay Day dá o que daria nos jogos, na mesma taxa das lojas do mod: 4 pratas e 50 cobres por acerto no nível 15.
- O Compartilhador de Exp. agora soma: quem lutou ganha tudo, e os outros dividem mais metade. Ligado ou desligado aparece nele e fica salvo.

### Respostas às sugestões da simulação (2026-12-27, 01:15)

- 2026-12-27 · Os outros treinadores são só o escopo: ainda não têm lugar, e só o Brock está praticamente fechado. Não mexer neles agora.
- 2026-12-27 · Compartilhador de Exp. já no Brock: sim. Mas o ginásio tem que dar menos coisas, porque lá já dá muita.
- 2026-12-27 · Éter: sim.
- 2026-12-27 · Os dez tesouros com lugar no mundo: sim, para depois.
- 2026-12-27 · Os lendários viram eventos completos no futuro, com começo, meio e fim, no espírito do "proteja o Pikachu".
- 2026-12-27 · Botão no F8 que joga a luta sozinho: não precisa.
- 2026-12-27 · Evento do Pikachu: como no anime, quem joga se sacrifica para proteger ele, e ele reage contra os Spearow e o Fearow. Pensar a forma e o escopo. O resto fica anotado para montar um roadmap das ideias.

Escolhas do Claude, que valem se o Welsete gostar no teste:

- O que o ginásio dá agora. **Brock:** insígnia e Compartilhador de Exp. (era 5 Great Balls). **Baú dele:** página do diário, uma pedra de evolução, Faixa do Foco, um Doce Raro e uma Prata Antiga (eram 15 coisas). **Porão secreto:** Garra Rápida, 2 Éteres e uma Pepita (eram 8). **Mica:** 2 Éteres (eram Areia Macia e 3 Poções). **Xisto:** Pedra Dura (era também 2 Super Poções). O que saiu dá para fazer ou comprar em outro lugar.
- Os doces dos dois baús davam uns 23 mil de EXP. Um time de 4 precisa de uns 21.700 para ir do limite do Brock ao da Misty: o baú já resolvia tudo, e o Compartilhador não faria diferença. Ficou só um Doce Raro.
- Quem venceu o Brock antes disso recebe o Compartilhador dele na revanche. O Surge passa a dar a Pedra do Trovão, como a Misty, a Erika e o Blaine já dão a deles.
- Éter: 10 PP, sempre no golpe mais gasto, para não precisar de mais uma tela de escolha. Custa 50 de prata no vendedor, desde o começo. Receita: 1 Estrela Caída, 1 Raiz Brilhante e 2 Águas Engarrafadas fazem 2. Nos mundos novos, um em cada cinco baús embaixo da terra tem 1 ou 2. O frasco é desenho nosso (`tools/art/draw_ether.py`).
- O evento do Pikachu inteiro está em `docs/EVENTOS.md`, com o molde para os próximos. Nada dele está no jogo.

### Começo do evento do Pikachu (2026-12-28, 02:32)

- 2026-12-28 · O evento começa porque o jogador mexeu com um Spearow, como no anime, e não com uma tempestade qualquer. A culpa é dele, e proteger o Pikachu pesa mais.

### Tela de golpe novo e doces de EXP (2026-12-27, 13:22)

- 2026-12-27 · A tela de escolher o golpe que sai quando o Pokémon sobe de nível estava muito básica: trazer para a cara do projeto.
- 2026-12-27 · Os doces de EXP estavam dando EXP demais: rever.
- 2026-12-27, 15:34 · No lugar do botão "Não aprender", um aviso de que dá para mudar o golpe depois.

Escolhas do Claude, que valem se o Welsete gostar no teste:

- A ideia da tela: cada golpe que ele sabe é uma estrela da noite em cima dele, e o golpe novo é uma que cai. Quem esquece um golpe apaga uma estrela. A contagem "1, 2 e... Puf!" já existia no chat; agora ela acontece na tela.
- Com o mouse em um golpe, a carta do golpe novo mostra a diferença de poder, precisão e PP. O mundo para enquanto o jogador pensa (com amigos não dá). A tela espera o perigo passar, e abrir o inventário é o jeito de escolher já. Quem quer ficar com os quatro de antes aperta Esc: o aviso de baixo diz isso no canto, para ninguém ser obrigado a trocar.
- Nada se perde: o Resumo ensina de novo qualquer golpe que ele já podia saber por nível, agora também os de antes de evoluir (Ninetales, Clefable, Poliwrath, Victreebel e mais oito perdiam alguns para sempre).
- Quanto os doces davam: contando bichos, chefes e baús, de 133% a 218% do EXP que um time de 4 precisa entre uma insígnia e a próxima. Ninguém precisava lutar. O maior culpado era o Doce Raro (um nível inteiro): 1 em cada 32 bichos, até coelho e bicho de estátua, 5 do Olho de Cthulhu, e uns 136 nos baús de um mundo pequeno.
- Agora os doces são de 25% a 35% em todos os trechos, uns dois níveis por Pokémon entre duas insígnias. P, M, G e GG dão 400, 1500, 4000 e 10000 (eram 800, 3000, 10000 e 30000), perto de meio nível na época em que cada um aparece; a dica do item diz o número. Chefe dá de 1 a 3 (de 2 a 3 nas bolsas) e um Doce Raro, dois da Plantera em diante. Bicho tem Doce Raro 1 vez em 400. Baú de mundo novo: uns 13 em um mundo pequeno. Os números ficam em `Core/Systems/ProgressionLoot.cs`, `Content/Items/Vitamins/ExpCandies.cs` e `Content/WorldGeneration/TerramonItemPass.cs`.
- Do Brock à Misty, com 4 Pokémon e o Compartilhador, sobram umas 75 lutas com selvagens na superfície ou 35 nas cavernas antes do segundo chefe, e umas 40 ou 20 depois dele (contas, não medidas em jogo de verdade).

## Em aberto

- Evento do Pikachu (`docs/EVENTOS.md`): no fim ele vira parceiro sem bola ou fica livre? Em que versão entra?
- A ordem do roadmap das ideias (fim do `ROADMAP.md`).
- Capítulo 1: onde e como acontece cada encontro com a Aurora?
- Capítulo 1: que time a Aurora usa nas batalhas?
- Capítulo 1: qual é o gancho no fim (depois da Misty)?
- Capítulo 1: o texto de cada página do diário. Rascunhos do Claude no jogo (Prólogo, "Pedra por pedra", "Rachadura no céu"), reescritos como pista falsa da Aurora; esperando o Welsete aprovar. Ficam em Localization, chave LoveStory.Pages.
- Em que bioma fica cada Ginásio que ainda não tem prédio próprio?
- Eventos (Equipe Rocket, Torre de Lavender): em que versão entram e se fazem parte da história do capítulo 1?
- Chefes Pokémon no estilo Terraria (Gengar da Torre de Lavender, Mewtwo final em duas batalhas): ataques, fases e em que versão entram.
- Multiplayer é prioridade em alguma versão antes da 1.0?
