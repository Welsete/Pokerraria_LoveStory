# Masmorras do Brock e da Misty

Decisão do grill-me (2026-11-03): os Ginásios do Brock e da Misty ganham masmorras curtas (3 ou 4 salas) antes do
líder, cada uma com uma página do diário num baú. Brock: só uma alavanca abre, as outras soltam pedras. Misty: comportas
que mudam o nível da água. A do Brock está pronta (a de hoje é a de "As cavernas do Brock", logo abaixo). A da Misty
ainda é só a **proposta** que está mais para baixo.

Pontos marcados com **(?)** são escolhas do Welsete.

## As cavernas do Brock (0.6.2, 2026-12-26)

O ginásio inteiro no visual do salão: um cemitério de gigantes, com profundidade de verdade atrás da pedra, e alguém que
mora lá e não gosta de visita. Quem mora ali nunca é visto inteiro. Fica no lugar exato da masmorra de tijolo, que continua
nos mundos feitos até a 0.6.1 até alguém usar "Reformar o ginásio" (painel F8, aba Ginásios).

| Parte | O que acontece |
|---|---|
| Entrada (superfície) | O crânio de um gigante saindo de uma colina, com a boca aberta segurada por madeira. A corda desce pela garganta. De vez em quando alguém olha de dentro do olho. |
| 1. A queda | O fundo da corda. Dois olhos em uma toca, uma placa, e a **Mica**, a primeira treinadora (Diglett 13, Sandshrew 14), do lado da **catraca** que só abre para quem vence ela. |
| 2. As costelas | Um abismo com espinhos no fundo. As costelas soltas caem pouco depois da primeira pisada e voltam em uns 5 segundos. |
| 3. O sopro | A montanha respira por três bocas. Quem fica em cima na hora certa sobe. |
| 4. A escada | Um pedregulho cai e rola atrás de quem desce. Um buraco no meio da escada serve de abrigo, e no fim tem um fosso para pular. |
| 5. As alavancas | Três iguais, sem pista: uma abre o portão, as outras soltam uma pedra. Um olho esculpido acorda, segue quem chega, fica bravo com a errada e fecha quando o portão abre. Embaixo do chão rachado, o porão com o segundo baú. |
| 6. A corrida | O chão cai atrás de quem corre, com alguém passando por baixo. Quem cai acha uma corda no começo. |
| 7. A boca do salão | A última placa, e a galeria de entrada do salão, que é a boca de um gigante. Quem toma conta é o **Xisto** (Kabuto 13, Omanyte 14): ela fecha quando alguém chega perto e só abre para quem vence ele. |
| A arena | A luta com o Xisto é na metade de cá. Depois dela, o Brock. |
| O baú | Atrás do Brock, em dois degraus de pedra. Só abre para quem venceu ele naquele mundo. Poucas coisas, cada uma valendo a viagem: página do diário, uma pedra de evolução, Faixa do Foco, um Doce Raro e uma Prata Antiga (`BrockDungeon.FillLoot`). |

Regras que valem para qualquer mudança:

- Dá para chegar ao fim sem equipamento nenhum, só andando e pulando, e não existe lugar de onde não dê para sair. Quem
  confere isso é `tools/gym/check_depths.c`.
- Nada de cair por azar: antes de cada perigo tem um aviso (o chão treme, sai fumaça, sai um ronco).
- Tudo volta ao lugar quando ninguém está mais lá dentro. O chão rachado do porão fica aberto.

Os dois treinadores (`Content/NPCs/Trainers/GymTrainer.cs`) chamam o jogador assim que veem ele, uma vez por mundo. Quem
perde precisa se afastar uns 40 blocos antes de ser chamado de novo, ou falar com eles. Antes do Olho de Cthulhu os dois só
conversam. Os Pokémon deles aguentam mais e batem mais forte do que os selvagens (`Stoutness.Trained` e `Force`, em
`Core/Battling/BattleShell.cs`), só nessas lutas. A dificuldade foi medida no motor da batalha, em centenas de lutas: de 6 a 9
turnos cada uma, com a Mica mais fácil que o Xisto e o Xisto um pouco abaixo do Brock. Vencem a Mica e o Xisto: um time de 4 no
nível 13, quase sempre e 8 em 10; um inicial sozinho no nível 16, 6 em 10 e metade; um time de 3 no nível 10, 6 em 10 e 1 em 4.

A catraca e a boca (`Content/NPCs/Trainers/GymGates.cs`) não são blocos. Cada jogo segura só o próprio jogador, e só quem
vem de fora: o mundo não muda, e ninguém fica preso lá dentro. Se mexer no desenho desses dois lugares, o teto ali tem que
continuar baixo (até 8 blocos), para ninguém passar por cima. Nos mundos com a masmorra de tijolo não tem catraca nem Mica,
só a boca. Para testar o resto sem lutar: F8, Ginásios, "Passar sem lutar".

Onde está cada coisa:

- **O desenho** é `Assets/Structures/BrockDepths.txt`, uma letra para cada bloco, feito por `tools/gym/plan_depths.py` (as
  letras estão explicadas lá). Mudou o desenho, rode de novo `tools/gym/draw_depths.py`, que pinta a pedra por cima.
- **Construir:** `BrockDepths`. **O que se mexe:** `BrockDepthsTraps` (os números de tempo e velocidade ficam no começo de
  cada parte). **O que se vê atrás:** `Content/Depth/CaveDepth` e `BrockCaves`.
- **A entrada:** `BrockDigSite` (blocos), `JawDepth` e `BrockJaw` (o que se vê dentro do crânio), arte em
  `tools/gym/draw_jaw.py`.
- **A catraca e os dentes:** arte em `tools/gym/draw_gates.py`.
- Corda, costela e buraco: quem joga ocupa mais de um bloco de largura. Deixe sempre um bloco livre de cada lado.

## Como as duas são feitas (técnico)

- Geradas junto com o Ginásio, entre a entrada e o salão do líder: quem quer a insígnia passa pela masmorra.
- Tudo com a fiação vermelha do próprio Terraria (alavancas, placas de pressão, atuadores, armadilhas de pedra), igual
  às armadilhas que o Ginásio do Brock já tem. Nada de mecânica nova em C#: fica estável e funciona no multiplayer.
- Blocos protegidos (`ProtectedAreas`), para ninguém atravessar a masmorra cavando.
- Mundos antigos: a masmorra só aparece em mundos novos; nos antigos, o baú com a página vai direto para dentro do
  Ginásio (para ninguém ficar sem a página).
- Construção pelo Blueprint Builder (como o Ginásio da Misty) ou por código (como o do Brock). **(?)** Se o Welsete quiser
  desenhar as salas no Blueprint Builder, eu ligo a fiação e as armadilhas por código depois.

## Brock: "Pedra por pedra" (a primeira proposta, de novembro)

```
 corda
   |
 [1 Entrada] -> [2 Sala das alavancas] -> [3 Corredor das pedras] -> [4 Baú da página] -> salão do Brock
```

1. **Entrada:** túnel curto com tochas e uma placa: "Nem toda alavanca diz a verdade." (eco da página do Brock).
2. **Sala das alavancas:** uma porta de pedra (blocos com atuador) e **3 alavancas**. Só uma abre a porta; as outras duas
   soltam pedregulhos do teto (armadilha de pedra do Terraria). A certa muda de lugar a cada mundo.
   **(?)** Uma pista visual para a certa: a única com uma tocha ao lado, igual à ilustração do diário (a alavanca que
   brilha). Assim quem leu a página tem vantagem.
3. **Corredor das pedras:** placas de pressão escondidas no chão que soltam pedras do teto; dá para pular por cima.
4. **Câmara do baú:** um baú de pedra com a **página do Brock** e alguns itens úteis (poções, Poké Bolas). **(?)** Os itens.

Tamanho: umas 60 x 20 tiles a mais. A entrada do salão do Brock passa a ser no fim da masmorra.

## Misty: "A água sobe e desce" (embaixo do deck da praia)

```
 deck do Ginásio
   |  alçapão
 [1 Câmara alagada] -> [2 Comportas] -> [3 Poço fundo] -> [4 Baú da página]
```

1. **Câmara alagada:** desce por um alçapão no deck. A sala está cheia de água até o teto: precisa nadar (ou usar
   poção de guelras) até a primeira alavanca.
2. **Comportas:** duas salas lado a lado separadas por paredes com atuador. A alavanca abre a comporta e a água passa de
   uma sala para a outra: o nível baixa onde você está e sobe na vizinha. O jogo é abrir na ordem certa para secar o
   caminho.
3. **Poço fundo:** um poço onde a água sobe e desce (comporta aberta/fechada) e as plataformas só ficam ao alcance em
   um dos níveis.
4. **Câmara do baú:** baú de coral com a **página da Misty**, debaixo do aquário. **(?)** Uma janela de vidro para o
   aquário do Ginásio, para dar o clima.

Cuidado: no Terraria a água se espalha sozinha; a masmorra é fechada (paredes protegidas) para a água não vazar para o
oceano nem para o mundo.

## Ordem sugerida

1. Brock primeiro (a fiação de armadilhas já existe no Ginásio dele).
2. Misty depois (a água precisa de mais testes).
3. As páginas do Brock e da Misty saem do painel F8 e passam a vir só dos baús (o botão continua para testes).

## Respostas do Welsete (2026-11-04)

- **Sem pistas** para a alavanca certa (as três são iguais; a certa muda a cada mundo).
- **Baú (generoso):** a página, uma pedra de evolução aleatória, 5 Ultra Balls, 3 Potions, 2 Repelentes, Pedra Dura,
  Faixa de Foco, 2 Revives, 2 Doces Raros, Doces de EXP (3 P e 2 M), 3 Oran e 2 Sitrus Berry, 2 Pepitas, Relíquia de
  Cobre, 5 Poções de Cura, 3 de Pele de Obsidiana, Bússola e 100 de corda.
- **Construção:** o Claude constrói por código, inspirado nos mapas A Link to Terraria (Earth Temple, Water Dungeon) e
  The Story of Red Cloud (portões de alavanca, placas narrando).
- **Obrigatória:** a masmorra fica entre a entrada e o líder.

## Estado

- Brock, na 0.6.2 (2026-12-26): as cavernas novas (acima) no lugar da masmorra de tijolo, e o baú atrás dele. O que está
  abaixo conta como foi até a 0.6.1, e ainda vale para os mundos que não foram reformados.
- Brock, na 0.6.0 (2026-12-24): o baú só abre para quem venceu o Brock naquele mundo, e dá um item de cada
  (`BrockDungeon.FillLoot`). O corredor das pedras ganhou um chão rachado que só um Pokémon que cava, ou muito forte, abre:
  embaixo tem um porão com outro baú (`BrockDungeonCellar`). É opcional, e só existe em mundos novos.
- **Brock: encerrado (2026-11-04).** Entrada nova (colina com fóssil e túnel de mina, `BrockDigSite.cs`), masmorra de
  10 salas que reseta quando fica vazia, dardos por tempo, baú generoso que abre uma vez por jogador, lugares só no
  mapa depois de encontrados (`Discoveries.cs`).

- Brock: **versão 4** (2026-11-04): dardos por tempo (`BrockDungeonDarts`, a cada 2 s, direita e esquerda alternando,
  só com alguém perto), salão dos dardos antes do baú (60 de largura, chão rebaixado, dardos em 3 alturas nas duas
  paredes, abrigos de pedra que cobrem dos dois lados) e pedregulhos caindo ao abrir o baú (`BrockDungeonChestTrap`,
  no máximo a cada 30 s).
- Reset (2026-11-04): quando ninguém está mais dentro (saiu, chegou no Brock ou morreu), `BrockDungeonReset` fecha o
  portão e o chão falso, desliga as alavancas e põe as pedras de volta. Interruptor atrás do portão para voltar.
- Brock (versão 3): (2026-11-04, "bem maior, cheia de armadilha, dardo, lava, morcego"): 9 salas, ~208 blocos.
  Chegada; alavancas (24 de altura); fosso de espinhos com pilares; galeria de dardos (dardos no chão, dos dois lados);
  corredor alto das pedras; chão falso sobre espinhos (corda do outro lado); fosso de lava com pilares de 1 bloco e dardo
  cruzando; poço até uma galeria escura com lava e dardos (corda para descer e outra para subir); baú. Morcegos 8x mais
  e morcegos do inferno. Salas definidas em `Plan` (largura e altura de cada uma, fácil de mudar).
- Brock (versão 2): (2026-11-04, depois do primeiro teste do Welsete: mais difícil e maior). Seis salas: chegada;
  salão das alavancas com 24 de altura (pedras caem do escuro); fosso de espinhos com pilares; corredor alto com pedras
  escondidas; fosso de lava com pilares de 1 bloco; baú. Morcegos nascem mais lá dentro. O portão não abria porque o
  Terraria não aciona atuador embaixo de bloco protegido; `ProtectedActuators` libera isso.
- Brock (versão 1): (`Content/WorldGeneration/BrockDungeon.cs`), em mundos novos ou com "Construir aqui" no painel F8
  (aba Ginásios). Botão "Ir à masmorra" para testar. Em mundos antigos a página aparece ao entrar no salão.
- Misty: falta. Até lá, a página da Misty aparece ao entrar no Ginásio dela.
