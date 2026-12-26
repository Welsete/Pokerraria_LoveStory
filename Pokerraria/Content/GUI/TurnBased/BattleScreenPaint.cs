using Microsoft.Xna.Framework.Graphics;

namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     The pieces of the battle screen with their words: the message box, the commands, the moves and the Pokémon's
///     plates. Like <see cref="BattlePaint" />, nothing here knows about the game.
/// </summary>
internal static class BattleScreenPaint
{
    public static IPaintText Text;

    // Sizes in art pixels
    public const int BoxWidth = 470;
    public const int MessageHeight = 60;
    public const int MenuHeight = 112;
    public const int PlateWidth = 230;
    public const int PlateHeight = 56;
    public const int FoePlateWidth = 214;
    public const int FoePlateHeight = 50;

    private static readonly Color Shade = new(16, 12, 34);

    /// <summary>
    ///     Writes something, in art pixels. <paramref name="align" />: 0 from the left, 0.5 around the middle, 1 up to
    ///     the right. It shrinks to fit <paramref name="room" />.
    /// </summary>
    public static float Write(Canvas c, string text, float x, float y, float size, Color color, float align = 0f, float room = 0f)
    {
        if (string.IsNullOrEmpty(text))
            return 0f;
        var px = size * c.S;
        var width = Text.Width(text, px);
        if (room > 0f && width > room * c.S)
        {
            var fitted = px * room * c.S / width;
            y += (px - fitted) / 2f / c.S;
            (px, width) = (fitted, room * c.S);
        }

        var at = new Vector2(MathF.Round(c.X + x * c.S - width * align), MathF.Round(c.Y + y * c.S));
        Text.Draw(c.Batch, text, at, px, color * c.Opacity, Shade * c.Opacity);
        return width / c.S;
    }

    /// <summary>
    ///     Where a message breaks into lines: the start and length of each one. It can ask for a new line itself.
    /// </summary>
    public static List<(int Start, int Length)> Wrap(string message, float width, float size)
    {
        var lines = new List<(int, int)>();
        int start = 0, space = -1;
        for (var i = 0; i <= message.Length; i++)
        {
            if (i < message.Length && message[i] is not (' ' or '\n'))
                continue;
            if (Text.Width(message[start..i], size) > width && space > start)
            {
                lines.Add((start, space - start));
                start = space + 1;
            }

            space = i;
            if (i == message.Length || message[i] == ' ')
                continue;
            lines.Add((start, i - start));
            start = i + 1;
        }

        lines.Add((start, message.Length - start));
        return lines;
    }

    /// <summary>
    ///     A message being written out, with some of its words in color.
    /// </summary>
    /// <param name="letters">How many letters are written already.</param>
    /// <param name="tone">The color of the rest.</param>
    /// <param name="marks">Words to color, wherever they are in the message.</param>
    public static void Message(Canvas c, int x, int y, int w, int h, string message, int letters, float size, Color tone,
        IReadOnlyList<(string Word, Color Color)> marks)
    {
        if (string.IsNullOrEmpty(message))
            return;
        var lines = Wrap(message, w * c.S, size * c.S);
        var step = size * 1.85f;
        var top = y + (h - (lines.Count - 1) * step - size) / 2f;
        foreach (var (start, length) in lines)
        {
            float at = x;
            var i = start;
            while (i < Math.Min(start + length, letters))
            {
                // Up to where the color changes
                var color = ColorAt(message, i, tone, marks);
                var end = i + 1;
                while (end < start + length && ColorAt(message, end, tone, marks) == color)
                    end++;
                var run = message[i..Math.Min(end, letters)];
                Write(c, run, at, top, size, color);
                at += Text.Width(message[i..end], size * c.S) / c.S;
                i = end;
            }

            top += step;
        }
    }

    private static Color ColorAt(string message, int index, Color tone, IReadOnlyList<(string Word, Color Color)> marks)
    {
        for (var i = 0; marks != null && i < marks.Count; i++)
        {
            var (word, color) = marks[i];
            if (string.IsNullOrEmpty(word))
                continue;
            for (var from = message.IndexOf(word, StringComparison.Ordinal); from >= 0; from = message.IndexOf(word, from + 1, StringComparison.Ordinal))
            {
                if (index >= from && index < from + word.Length)
                    return color;
            }
        }

        return tone;
    }

    /// <summary>
    ///     "Click here to skip", at the right of the box.
    /// </summary>
    public static void SkipHint(Canvas c, int w, int h, string text, float time)
    {
        const float size = 5f;
        var width = (int)(Text.Width(text, size * c.S) / c.S) + 24;
        var pill = c.At(w - width - 12, h - 19);
        var pulse = 0.5f + 0.5f * MathF.Sin(time * 4f);
        BattlePaint.Box(pill, width, 14, BattlePaint.Ink, 2);
        BattlePaint.Box(pill.At(1, 1), width - 2, 12, BattlePaint.Mix(BattlePaint.BrassDark, BattlePaint.Gold, pulse), 1);
        BattlePaint.Box(pill.At(2, 2), width - 4, 10, new Color(30, 30, 72), 1);
        Write(pill, text, 7, 4.5f, size, BattlePaint.Mix(BattlePaint.Gold, BattlePaint.GoldLight, pulse));
        for (var i = 0; i < 2; i++)
        {
            var x = width - 14 + i * 4 + (int)(pulse * 1.6f);
            for (var row = 0; row < 7; row++)
                pill.Fill(x, 3 + row, 1 + (row < 4 ? row : 6 - row), 1, BattlePaint.Gold);
        }
    }

    /// <summary>
    ///     A strip with a few words about the button under the mouse. Its bottom is at the top of the canvas and it grows
    ///     upwards, up to <paramref name="room" /> wide.
    /// </summary>
    public static void Hint(Canvas c, int room, string text, IReadOnlyList<(string Word, Color Color)> marks, float time)
    {
        const float size = 5.4f;
        const int pad = 10;
        var lines = Wrap(text, (room - pad * 2) * c.S, size * c.S);
        var widest = 0f;
        foreach (var (start, length) in lines)
            widest = Math.Max(widest, Text.Width(text.Substring(start, length), size * c.S));
        int w = Math.Min(room, (int)MathF.Ceiling(widest / c.S) + pad * 2 + 1), h = 10 + lines.Count * 10;
        var strip = c.At(0, -h);
        BattlePaint.Panel(strip, w, h, time, 0.35f, 5);
        Message(strip, pad, 0, room - pad * 2, h, text, int.MaxValue, size, new Color(226, 230, 250), marks);
    }

    /// <summary>
    ///     Something that just happened in the world: a picture and a few words. The canvas is at the middle of its bottom.
    /// </summary>
    public static void Notice(Canvas c, string text, IReadOnlyList<(string Word, Color Color)> marks, BattlePaint.Icon icon, Color color, float time)
    {
        const float size = 7f;
        const int block = 30, h = 26;
        var words = (int)MathF.Ceiling(Text.Width(text, size * c.S) / c.S);
        var w = block + words + 20;
        var strip = c.At(-w / 2, -h);
        BattlePaint.Panel(strip, w, h, time, 0.45f, 9);
        BattlePaint.Fade(strip.At(3, 3), block - 3, h - 6, BattlePaint.Mix(color, Color.White, 0.18f), BattlePaint.Mix(color, BattlePaint.Ink, 0.4f), 1);
        BattlePaint.DrawIcon(strip, icon, 6, 3);
        Message(strip, block + 7, 0, words + 12, h, text, int.MaxValue, size, BattlePaint.Cream, marks);
    }

    /// <summary>
    ///     The notice over a knocked out Pokémon that can still be caught: a Poké Ball that hops, what to do, and the time left
    ///     going down.
    /// </summary>
    /// <param name="left">Of the time, 0 to 1.</param>
    public static void LastChance(Canvas c, string text, IReadOnlyList<(string Word, Color Color)> marks, Texture2D ball, float left, float time)
    {
        const float size = 7f;
        const int block = 26, h = 31;
        var words = (int)MathF.Ceiling(Text.Width(text, size * c.S) / c.S);
        var w = block + words + 20;
        var strip = c.At(-w / 2, -h);
        var hurry = left < 0.35f ? 0.5f + 0.5f * MathF.Sin(time * 14f) : 0f;
        BattlePaint.Panel(strip, w, h, time, 0.45f, 9);
        var hop = MathF.Abs(MathF.Sin(time * (left < 0.35f ? 9f : 5f))) * 3f;
        if (ball != null)
            c.Batch.Draw(ball, new Vector2(strip.X + 17f * c.S, strip.Y + (13f - hop) * c.S), null, Color.White * c.Opacity, MathF.Sin(time * 5f) * 0.25f, new Vector2(ball.Width, ball.Height) / 2f, c.S, SpriteEffects.None, 0f);
        Message(strip, block + 5, 0, words + 12, h - 7, text, int.MaxValue, size, BattlePaint.Cream, marks);
        // What is left of it
        int room = w - 20, full = (int)MathF.Round(room * MathHelper.Clamp(left, 0f, 1f));
        strip.Fill(9, h - 9, room + 2, 5, BattlePaint.Ink);
        strip.Fill(10, h - 8, room, 3, new Color(38, 32, 66));
        var color = BattlePaint.Mix(BattlePaint.Mix(new Color(255, 104, 84), BattlePaint.Gold, left * 2f), Color.White, hurry * 0.6f);
        strip.Fill(10, h - 8, full, 3, color);
        strip.Fill(10, h - 8, full, 1, BattlePaint.Mix(color, Color.White, 0.5f));
    }

    /// <summary>
    ///     The little heart that bobs once a message is all written.
    /// </summary>
    public static void Done(Canvas c, int x, int y, float time)
        => BattlePaint.Heart(c, x, y + (int)MathF.Round(MathF.Sin(time * 6f) * 1.5f), BattlePaint.Beat(time, 1.2f));

    /// <summary>
    ///     One of the four commands (Fight, Bag, Pokémon, Run).
    /// </summary>
    public static void Command(Canvas c, int w, int h, string label, BattlePaint.Icon icon, BattlePaint.ButtonLook look, float time)
    {
        const int block = 28;
        var b = BattlePaint.Button(c, w, h, look, time, block);
        var hover = look.Off ? 0f : look.Hover;
        var bob = hover > 0f ? (int)MathF.Round(MathF.Abs(MathF.Sin(time * 8f)) * -2f * hover) : 0;
        BattlePaint.DrawIcon(b, icon, 7, (h - 20) / 2 + bob);
        Write(b, label, block + 10 + (w - block - 14) / 2f, (h - 9f) / 2f, 9f, BattlePaint.Mix(BattlePaint.Cream, Color.White, hover), 0.5f, w - block - 22);
        BattlePaint.Pointer(b, h, hover, time);
    }

    /// <summary>
    ///     What a move's button says.
    /// </summary>
    public struct MoveInfo
    {
        public string Name, Kind, Stats, PP, Effect;
        public int Emblem;
        public float PPLeft;
        public float Effectiveness; // Against the foe; 1 for normal, -1 for nothing to say
    }

    /// <summary>
    ///     A move: the drawing of its type, its name, what it is and what is left of it.
    /// </summary>
    public static void Move(Canvas c, int w, int h, MoveInfo move, BattlePaint.ButtonLook look, float time)
    {
        const int block = 34;
        var b = BattlePaint.Button(c, w, h, look, time, block);
        var hover = look.Off ? 0f : look.Hover;
        var turn = hover > 0f ? (int)MathF.Round(MathF.Sin(time * 6f) * hover) : 0;
        BattlePaint.DrawEmblem(b, move.Emblem, 5, (h - 28) / 2 + 1 + turn, BattlePaint.Mix(look.Color, BattlePaint.Ink, 0.55f), 2);
        BattlePaint.DrawEmblem(b, move.Emblem, 5, (h - 28) / 2 + turn, look.Off ? new Color(170, 170, 180) : Color.White, 2);

        const int right = 52;
        float left = block + 17, room = w - left - right - 4;
        Write(b, move.Name, left, h * 0.15f, 8.6f, look.Off ? new Color(190, 190, 200) : BattlePaint.Cream, 0f, room);
        Write(b, move.Kind, left, h * 0.52f, 5f, BattlePaint.Mix(look.Color, Color.White, 0.72f), 0f, room);
        Write(b, move.Stats, left, h * 0.76f, 5f, new Color(206, 212, 240), 0f, room);

        // PP: the number and a row of lights
        var tone = move.PPLeft > 0.5f ? BattlePaint.MintLight : move.PPLeft > 0.2f ? BattlePaint.Gold : BattlePaint.Rose;
        Write(b, move.PP, w - 8, h * 0.17f, 6f, tone, 1f, right);
        for (var i = 0; i < 10; i++)
            b.Fill(w - 8 - (10 - i) * 4, (int)(h * 0.42f), 3, 2, i < MathF.Ceiling(move.PPLeft * 10f) ? tone : new Color(20, 18, 40));

        if (move.Effectiveness < 0f || string.IsNullOrEmpty(move.Effect) || move.Effectiveness == 1f)
            return;
        var color = move.Effectiveness > 1f ? new Color(120, 255, 140) : move.Effectiveness > 0f ? new Color(255, 134, 112) : new Color(150, 150, 164);
        var width = (int)(Text.Width(move.Effect, 5.6f * c.S) / c.S) + (move.Effectiveness > 0f ? 21 : 10);
        var pill = b.At(w - 8 - width, (int)(h * 0.62f));
        BattlePaint.Pill(pill, width, 13, BattlePaint.Mix(color, BattlePaint.Ink, 0.45f));
        if (move.Effectiveness > 0f)
            BattlePaint.Chevron(pill, 2, 1 + (int)MathF.Round(MathF.Sin(time * 5f) * 0.7f), color, move.Effectiveness < 1f);
        Write(pill, move.Effect, width - 5, 3.8f, 5.6f, color, 1f);
    }

    /// <summary>
    ///     What a card says: a Pokémon of the team or an item of the Bag.
    /// </summary>
    public struct CardInfo
    {
        public string Title, Corner, Note, Status;
        public Color StatusColor;
        public Texture2D Picture;
        public Rectangle Source;
        public float Zoom; // Art pixels for each of the picture's
        public float HpPart; // -1 for no HP bar
        public bool Marked; // The one in battle
    }

    /// <summary>
    ///     A card with a picture: a Pokémon with its HP, or an item with how many there are.
    /// </summary>
    public static void Card(Canvas c, int w, int h, CardInfo card, BattlePaint.ButtonLook look, float time)
    {
        const int block = 34;
        var b = BattlePaint.Button(c, w, h, look, time, block);
        var hover = look.Off ? 0f : look.Hover;
        if (card.Picture != null)
        {
            var bob = hover > 0f ? MathF.Abs(MathF.Sin(time * 8f)) * -2f * hover : 0f;
            var size = card.Zoom * c.S;
            b.Batch.Draw(card.Picture, new Vector2(b.X + (block / 2f + 4f) * b.S, b.Y + (h / 2f + bob) * b.S), card.Source,
                (look.Off ? new Color(120, 120, 134) : Color.White) * b.Opacity, 0f, new Vector2(card.Source.Width, card.Source.Height) / 2f, size, SpriteEffects.None, 0f);
        }
        else
            BattlePaint.DrawIcon(b, BattlePaint.Icon.Skip, 10, (h - 20) / 2);

        const int left = block + 15;
        var room = w - left - 7;
        var tone = look.Off ? new Color(176, 176, 190) : BattlePaint.Cream;
        if (card.HpPart < 0f)
        {
            Write(b, card.Title, left, h * 0.24f, 7f, tone, 0f, room);
            Write(b, card.Note, left, h * 0.6f, 5.6f, look.Off ? tone : BattlePaint.GoldLight, 0f, room);
            return;
        }

        var corner = Write(b, card.Corner, w - 7, h * 0.16f, 5f, look.Off ? tone : BattlePaint.GoldLight, 1f);
        Write(b, card.Title, left, h * 0.14f, 6.6f, tone, 0f, room - corner - 4f);
        BattlePaint.HpBar(b, left - 1, (int)(h * 0.42f), room - 4, 5, card.HpPart, card.HpPart, time);
        Write(b, card.Note, w - 7, h * 0.7f, 5f, tone, 1f);
        if (!string.IsNullOrEmpty(card.Status))
        {
            var width = (int)(Text.Width(card.Status, 4.6f * c.S) / c.S) + 8;
            BattlePaint.Pill(b.At(left - 1, (int)(h * 0.66f)), width, 10, card.StatusColor);
            Write(b, card.Status, left - 1 + width / 2f, h * 0.66f + 2.8f, 4.6f, Color.White, 0.5f);
        }

        if (card.Marked)
            BattlePaint.Heart(b, -4, -4, BattlePaint.Beat(time, 1.2f));
    }

    /// <summary>
    ///     Takes the chat color tags ("[c/ff9a6a:Pikachu]") out of a text, keeping which words they color.
    /// </summary>
    public static string Untag(string text, List<(string Word, Color Color)> marks)
    {
        marks.Clear();
        if (string.IsNullOrEmpty(text) || !text.Contains("[c/"))
            return text ?? string.Empty;
        var clean = new System.Text.StringBuilder(text.Length);
        var i = 0;
        while (i < text.Length)
        {
            var colon = i + 9;
            var end = text[i] == '[' && colon < text.Length && text[i + 1] == 'c' && text[i + 2] == '/' && text[colon] == ':' ? text.IndexOf(']', colon) : -1;
            if (end < 0 || !uint.TryParse(text.AsSpan(i + 3, 6), System.Globalization.NumberStyles.HexNumber, null, out var rgb))
            {
                clean.Append(text[i++]);
                continue;
            }

            var word = text[(colon + 1)..end];
            marks.Add((word, new Color((int)(rgb >> 16), (int)(rgb >> 8 & 255), (int)(rgb & 255))));
            clean.Append(word);
            i = end + 1;
        }

        return clean.ToString();
    }

    /// <summary>
    ///     What a Pokémon's plate says.
    /// </summary>
    public struct PlateInfo
    {
        public string Name, Level, LevelLabel, Hp, Status;
        public Color StatusColor, Trim, SecondTrim;
        public int Emblem, SecondEmblem; // -1 for none
        public int Gender; // 0 male, 1 female, -1 none
        public float HpPart, HpGhost, Exp;
        public float[] Marks; // Where its armor holds (see BattleShell), or null
        public bool ShowExp, Shiny;
        public float Flash, Gray;
        public List<(string Stat, int Stage)> Boosts;
    }

    public static void PokemonPlate(Canvas c, bool foe, PlateInfo info, float time)
    {
        int w = foe ? FoePlateWidth : PlateWidth, h = foe ? FoePlateHeight : PlateHeight;
        BattlePaint.Plate(c, w, h, foe, info.Trim, time, info.Flash, info.Gray);

        // The types' drawings, by the edge of the screen
        var column = foe ? w - 23 : 5;
        TypeBlock(c, column, 5, info.Emblem, info.Trim, info.Gray);
        if (info.SecondEmblem >= 0)
            TypeBlock(c, column, h / 2 + 2, info.SecondEmblem, info.SecondTrim, info.Gray);

        var left = foe ? 39 : 28;
        var barWidth = foe ? 136 : 158;
        var level = foe ? w - 28 : w - 24;
        // Name, gender and shiny stars at the left; the level at the right
        var number = Write(c, info.Level, level, 5.5f, 9.5f, BattlePaint.GoldLight, 1f);
        var label = Write(c, info.LevelLabel, level - number - 2, 9f, 5.6f, BattlePaint.Gold, 1f);
        var nameLeft = left + (foe ? 3 : 0);
        var name = Write(c, info.Name, nameLeft, 6f, 9f, BattlePaint.Mix(BattlePaint.Cream, new Color(170, 170, 180), info.Gray), 0f,
            level - number - label - nameLeft - 26);
        var next = (int)(nameLeft + name) + 4;
        if (info.Gender >= 0)
        {
            c.Sprite(BattlePaint.Sheets.Charms, new Rectangle(55 + info.Gender * 11, 0, 11, 11), next, 5, Color.White);
            next += 13;
        }

        if (info.Shiny)
        {
            for (var i = 0; i < 2; i++)
                BattlePaint.Star(c, next + i * 6, 2 + i * 4, BattlePaint.Mix(BattlePaint.Gold, Color.White, 0.5f + 0.5f * MathF.Sin(time * 5f + i * 2f)), i == 1);
        }

        const int barY = 21;
        BattlePaint.HpBar(c, left, barY, barWidth, 9, info.HpPart, info.HpGhost, time);
        if (info.Marks != null)
        {
            foreach (var mark in info.Marks)
                BattlePaint.HpMark(c, left + 2 + (int)(barWidth * mark), barY, 9, info.HpPart > mark + 0.001f, time);
        }

        Write(c, info.Hp, left + barWidth, barY + 13f, 6.2f, BattlePaint.Cream, 1f);
        if (!string.IsNullOrEmpty(info.Status))
        {
            var width = (int)(Text.Width(info.Status, 5f * c.S) / c.S) + 10;
            BattlePaint.Pill(c.At(left - 2, barY + 12), width, 12, info.StatusColor);
            Write(c, info.Status, left - 2 + width / 2f, barY + 15.4f, 5f, Color.White, 0.5f);
        }

        if (info.ShowExp)
            BattlePaint.ExpBar(c, left - 2, h - 8, barWidth, info.Exp, time);

        Boosts(c, foe, w, h, info.Boosts);
    }

    private static void TypeBlock(Canvas c, int x, int y, int emblem, Color color, float gray)
    {
        color = BattlePaint.Mix(color, new Color(96, 96, 110), gray);
        BattlePaint.Box(c.At(x, y), 18, 18, BattlePaint.Ink, 2);
        BattlePaint.Box(c.At(x + 1, y + 1), 16, 16, BattlePaint.Mix(color, Color.White, 0.35f), 1);
        BattlePaint.Box(c.At(x + 2, y + 2), 14, 14, BattlePaint.Mix(color, BattlePaint.Ink, 0.22f), 1);
        BattlePaint.DrawEmblem(c, emblem, x + 2, y + 2, Color.White);
    }

    /// <summary>
    ///     How far down the tags of the stats that changed go (the plate's own pixels).
    /// </summary>
    public static int TagsHeight(int many) => (many + TagsInRow - 1) / TagsInRow * 14;

    private const int TagsInRow = 4;

    /// <summary>
    ///     Stats going up or down, as rows of tags under the plate.
    /// </summary>
    private static void Boosts(Canvas c, bool foe, int w, int h, List<(string Stat, int Stage)> boosts)
    {
        if (boosts == null)
            return;
        var x = 0;
        for (var i = 0; i < boosts.Count; i++)
        {
            var (stat, stage) = boosts[i];
            if (i % TagsInRow == 0)
                (x, h) = (foe ? w - 6 : 6, i == 0 ? h : h + 14);
            var text = $"{stat} {Math.Abs(stage)}";
            var width = (int)(Text.Width(text, 5f * c.S) / c.S) + 16;
            var at = foe ? x - width : x;
            var color = stage > 0 ? new Color(96, 226, 138) : new Color(255, 116, 110);
            BattlePaint.Pill(c.At(at, h + 3), width, 13, BattlePaint.Mix(color, BattlePaint.Ink, 0.5f));
            BattlePaint.Chevron(c, at + 2, h + 4, color, stage < 0);
            Write(c, text, at + 14, h + 7f, 5f, Color.White);
            x += foe ? -width - 2 : width + 2;
        }
    }

    /// <summary>
    ///     The Poké Balls of a team, coming out of the side of the screen one by one.
    /// </summary>
    /// <param name="states">For each of the six: -1 empty, 0 knocked out, 1 ready.</param>
    /// <param name="shown">How far out each one is, 0 to 1.</param>
    public static void Team(Canvas c, bool foe, int w, int y, Texture2D ball, int[] states, float[] shown)
    {
        for (var i = 0; i < 6; i++)
        {
            if (shown[i] <= 0f)
                continue;
            var x = 5 + i * 14 - (int)((1f - BattlePaint.OutBack(shown[i])) * 40f);
            if (foe)
                x = w - x - 13;
            BattlePaint.Box(c.At(x, y), 13, 13, BattlePaint.Ink, 3);
            BattlePaint.Box(c.At(x + 1, y + 1), 11, 11, states[i] < 0 ? new Color(30, 30, 62) : BattlePaint.Brass, 2);
            BattlePaint.Box(c.At(x + 2, y + 2), 9, 9, new Color(22, 22, 52), 1);
            if (states[i] >= 0 && ball != null)
                c.Batch.Draw(ball, new Vector2(c.X + (x + 6.5f) * c.S, c.Y + (y + 6.5f) * c.S), null, (states[i] == 0 ? new Color(74, 74, 88) : Color.White) * c.Opacity, 0f,
                    new Vector2(ball.Width, ball.Height) / 2f, c.S / 2f, SpriteEffects.None, 0f);
        }
    }

    /// <summary>
    ///     A small button with a word, like "Back" or the battle history's.
    /// </summary>
    public static int SmallButtonWidth(string text, int s) => (int)(Text.Width(text, 6f * s) / s) + 32;

    public static void SmallButton(Canvas c, int w, int h, string text, BattlePaint.Icon icon, float hover)
    {
        BattlePaint.Box(c.At(0, 2), w, h, Color.Black * 0.35f, 3);
        BattlePaint.Box(c, w, h, BattlePaint.Ink, 3);
        BattlePaint.Box(c.At(1, 1), w - 2, h - 2, BattlePaint.Mix(BattlePaint.BrassDark, BattlePaint.Gold, hover), 2);
        BattlePaint.Fade(c.At(2, 2), w - 4, h - 4, BattlePaint.Mix(BattlePaint.NightHigh, BattlePaint.Lilac, hover * 0.3f), BattlePaint.NightLow, 1, 4);
        BattlePaint.DrawIcon(c, icon, 4, (h - 20) / 2);
        Write(c, text, 26, (h - 6f) / 2f, 6f, BattlePaint.Mix(BattlePaint.Cream, BattlePaint.GoldLight, hover));
    }
}
