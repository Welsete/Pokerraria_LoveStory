/* Confere o desenho das cavernas do Ginásio do Brock: alguém sem equipamento nenhum chega ao fim, e não existe lugar de
 * onde não dê para sair? Rode sempre que mudar tools/gym/plan_depths.py.
 *
 *   gcc -O2 -o /tmp/confere tools/gym/check_depths.c -lm
 *   /tmp/confere Pokerraria/Assets/Structures/BrockDepths.txt
 *
 * Com um 1 no fim é com o chão da corrida já caído: ninguém passa, e o mapa mostra até onde vai quem caiu.
 *
 * Joga por todos os caminhos possíveis com os números do jogador do Terraria (tamanho, pulo, queda e corrida), a partir
 * do pé da corda. O mapa no fim mostra "." onde se pisa e "X" onde alguém ficaria preso.
 */
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

enum { WIDE = 275, TALL = 46, NODES_X = WIDE * 8, NODES_Y = TALL * 8 + 1, NODES = NODES_X * NODES_Y };

static const double BODY_W = 20, BODY_H = 42;     /* o tamanho de quem joga, em pixels */
static const double RUN = 2.7, JUMP = 5.01;       /* um pouco menos do que se corre no jogo, para sobrar */

static char plan[TALL][WIDE + 1];
static int fallen; /* sem o chão da corrida */

/* Onde a montanha sopra: a coluna, a linha do chão e até que linha o sopro leva (BrockDepthsTraps.Mouths) */
static const struct { int left, floor, top; } mouths[] = {{80, 39, 15}, {88, 30, 10}, {96, 22, 7}};

static char at(int x, int y) { return x < 0 || y < 0 || x >= WIDE || y >= TALL ? '#' : plan[y][x]; }
static int solid(int x, int y) { char c = at(x, y); return strchr("#oc<>b", c) || (c == 'f' && !fallen); }
static int hurts(int x, int y) { char c = at(x, y); return c == '^' || c == 'L'; }
static int rib(int x, int y) { char c = at(x, y); return c == 'r' || c == 'p'; }
static int tile(double at) { return (int)floor(at / 16); }

/* Um corpo com o canto em x, y encosta em um bloco desses? */
static int touches(double x, double y, double below, int (*what)(int, int))
{
    for (int j = tile(y); j <= tile(y + BODY_H + below); j++)
        for (int i = tile(x); i <= tile(x + BODY_W - 0.01); i++)
            if (what(i, j))
                return 1;
    return 0;
}

static int blocked(double x, double y) { return touches(x, y, -0.01, solid); }
static int hurt(double x, double y) { return touches(x, y, 0.5, hurts); }

/* A linha da costela em que os pés param ao descer de from para to, ou -1 */
static int lands(double x, double from, double to)
{
    for (int j = tile(from + BODY_H - 0.01) + 1; j <= tile(to + BODY_H); j++)
        for (int i = tile(x); i <= tile(x + BODY_W - 0.01); i++)
            if (rib(i, j))
                return j;
    return -1;
}

/* A coluna da corda em que dá para se segurar, ou -1 */
static int rope(double x, double y)
{
    int i = tile(x + BODY_W / 2);
    for (int j = tile(y + 8); j <= tile(y + BODY_H - 1); j++)
        if (at(i, j) == '|')
            return i;
    return -1;
}

static int blown(double x, double y)
{
    double middle = x + BODY_W / 2, feet = y + BODY_H;
    for (int k = 0; k < 3; k++)
        if (middle >= mouths[k].left * 16 - 4 && middle <= mouths[k].left * 16 + 52 && feet >= mouths[k].top * 16 && feet <= mouths[k].floor * 16 + 6)
            return 1;
    return 0;
}

static int standing(double x, double y)
{
    if (blocked(x, y + 1))
        return 1;
    int row = tile(y + BODY_H + 1);
    if (fabs(y + BODY_H - row * 16) >= 1.5)
        return 0;
    for (int i = tile(x); i <= tile(x + BODY_W - 0.01); i++)
        if (rib(i, row))
            return 1;
    return 0;
}

/* Cada lugar é um nó, de 2 em 2 pixels, e guarda de onde se chega nele */
static int *first, *next, *from, links, room;
static int *queue, reached;
static unsigned char *seen;

static int node(double x, double feet)
{
    int i = (int)lround(x / 2), j = (int)lround(feet / 2);
    return i < 0 || i >= NODES_X || j < 0 || j >= NODES_Y ? -1 : j * NODES_X + i;
}

static void go(int a, double x, double feet)
{
    int b = node(x, feet);
    if (b < 0)
        return;
    if (links == room) {
        room *= 2;
        next = realloc(next, room * sizeof *next);
        from = realloc(from, room * sizeof *from);
    }
    from[links] = a;
    next[links] = first[b];
    first[b] = links++;
    if (!seen[b]) {
        seen[b] = 1;
        queue[reached++] = b;
    }
}

/* Um pulo (ou uma queda): para um lado, e depois de um tempo para o outro */
static void fly(int a, double x, double y, int way, int hold, int turns, int then, int jumps)
{
    double vx = way * RUN, vy = jumps ? -JUMP : 0;
    for (int t = 0; t < 400; t++) {
        double want = (t < turns ? way : then) * RUN;
        vx = vx < want ? fmin(want, vx + 0.2) : fmax(want, vx - 0.2);
        if (jumps && hold > 0) {
            vy = -JUMP;
            hold--;
        } else
            vy = fmin(10, vy + 0.4);
        if (blown(x, y))
            vy = fmax(vy - 1.7, -6.8);

        double nx = x + vx;
        if (blocked(nx, y)) {
            while (fabs(nx - x) > 0.5 && blocked(nx, y))
                nx -= vx > 0 ? 0.5 : -0.5;
            if (blocked(nx, y))
                nx = x;
            vx = 0;
        }
        x = nx;

        double ny = y + vy;
        int row = vy > 0 ? lands(x, y, ny) : -1;
        if (row >= 0 && !blocked(x, row * 16 - BODY_H)) {
            if (!hurt(x, row * 16 - BODY_H))
                go(a, x, row * 16);
            return;
        }
        if (blocked(x, ny)) {
            if (vy > 0) {
                y = floor((ny + BODY_H) / 16) * 16 - BODY_H;
                while (blocked(x, y))
                    y -= 16;
                if (!hurt(x, y))
                    go(a, x, y + BODY_H);
                return;
            }
            ny = ceil(ny / 16) * 16;
            if (blocked(x, ny))
                ny = y;
            vy = hold = 0;
        }
        y = ny;
        if (hurt(x, y) || y > TALL * 16 || x < 0)
            return;
        int column = rope(x, y);
        double held = column * 16 + 8 - BODY_W / 2;
        if (column >= 0 && t > 6 && !blocked(held, y) && !hurt(held, y))
            go(a, held, y + BODY_H);
    }
}

/* Tudo o que dá para fazer em um lugar */
static void leave(int a)
{
    double x = a % NODES_X * 2, feet = a / NODES_X * 2, y = feet - BODY_H;
    int column = rope(x, y), ground = standing(x, y);
    if (column >= 0)
        for (int way = -1; way <= 1; way += 2) {
            double held = column * 16 + 8 - BODY_W / 2, ny = y + way * 4;
            if (way > 0 && blocked(held, ny) && !blocked(held, y))
                ny = floor((ny + BODY_H) / 16) * 16 - BODY_H;
            if (!blocked(held, ny) && !hurt(held, ny) && (standing(held, ny) || rope(held, ny) >= 0))
                go(a, held, ny + BODY_H);
        }

    if (ground)
        for (int way = -1; way <= 1; way += 2) {
            double nx = x + way * 2;
            if (blocked(nx, y)) {
                if (!blocked(nx, y - 16) && !hurt(nx, y - 16)) /* um degrau */
                    go(a, nx, feet - 16);
            } else if (standing(nx, y)) {
                if (!hurt(nx, y))
                    go(a, nx, feet);
            } else {
                fly(a, nx, y, way, 0, 999, way, 0);
                fly(a, nx, y, way, 0, 2, 0, 0);
                fly(a, nx, y, way, 0, 8, -way, 0);
                fly(a, nx, y, way, 0, 20, -way, 0);
            }
        }

    if (!ground && (column < 0 || a / NODES_X % 4 != 0))
        return;
    static const int holds[] = {2, 5, 8, 11, 15}; /* por quanto tempo se segura o pulo */
    for (int h = 0; h < 5; h++)
        for (int way = -1; way <= 1; way++) {
            fly(a, x, y, way, holds[h], 999, way, 1);
            for (int turns = 6; turns <= 42; turns += 9)
                for (int then = -1; then <= 1; then++)
                    if (then != way)
                        fly(a, x, y, way, holds[h], turns, then, 1);
        }
}

int main(int count, char **args)
{
    FILE *file = count > 1 ? fopen(args[1], "r") : NULL;
    char line[WIDE + 8];
    if (!file) {
        fputs("diga onde está o desenho\n", stderr);
        return 2;
    }
    fallen = count > 2 && atoi(args[2]);
    for (int j = 0; j < TALL && fgets(line, sizeof line, file); j++)
        memcpy(plan[j], line, WIDE);
    fclose(file);

    room = 1 << 20;
    first = malloc(NODES * sizeof *first);
    memset(first, -1, NODES * sizeof *first);
    next = malloc(room * sizeof *next);
    from = malloc(room * sizeof *from);
    queue = malloc(NODES * sizeof *queue);
    seen = calloc(NODES, 1);
    int start = node(8 * 16, 28 * 16);
    seen[start] = 1;
    queue[reached++] = start;
    for (int k = 0; k < reached; k++)
        leave(queue[k]);

    /* Do fim para trás: de onde ainda se chega nele */
    unsigned char *out = calloc(NODES, 1);
    int *back = malloc(NODES * sizeof *back), free_ones = 0, ends;
    for (int k = 0; k < reached; k++)
        if (queue[k] % NODES_X * 2 >= 272 * 16 - 10) {
            out[queue[k]] = 1;
            back[free_ones++] = queue[k];
        }
    ends = free_ones;
    for (int k = 0; k < free_ones; k++)
        for (int e = first[back[k]]; e >= 0; e = next[e])
            if (!out[from[e]]) {
                out[from[e]] = 1;
                back[free_ones++] = from[e];
            }

    /* Um bloco conta como preso quando não se sai de nenhum lugar dele */
    int stuck = 0;
    for (int pass = 0; pass < 2; pass++)
        for (int k = 0; k < reached; k++) {
            int a = queue[k], x = tile(a % NODES_X * 2 + BODY_W / 2), y = a / NODES_X * 2 / 16 - 1;
            if (y >= 0 && x < WIDE && out[a] == pass)
                plan[y][x] = pass ? '.' : 'X';
        }
    for (int j = 0; j < TALL; j++) {
        for (int i = 0; i < WIDE; i++)
            stuck += plan[j][i] == 'X';
        puts(plan[j]);
    }
    printf("%s, e são %d os lugares de onde não se sai\n", ends ? "Dá para chegar ao fim" : "NÃO dá para chegar ao fim", stuck);
    return ends && !stuck ? 0 : 1;
}
