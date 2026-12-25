using Pokerraria.Helpers;
using ReLogic.Content;
using ReLogic.Graphics;
using Terraria.GameContent;
using Terraria.GameInput;

namespace Pokerraria.Content.GUI.TurnBased;

/// <summary>
///     Lends the game's screen, fonts and textures to the battle's painters. They draw in real screen pixels, whatever
///     the interface scale is, so each of their pixels is a whole square.
/// </summary>
internal static class BattleLook
{
    private const string Folder = "Pokerraria/Assets/GUI/TurnBased/";

    private static readonly GameText Words = new();

    public static int Width => PlayerInput.RealScreenWidth;

    public static int Height => PlayerInput.RealScreenHeight;

    /// <summary>
    ///     How many screen pixels each art pixel takes: it follows the interface scale, as long as the box fits.
    /// </summary>
    public static int Scale => Math.Clamp((int)MathF.Round(2f * Main.UIScale), 1, Math.Max(1, Math.Min(Width / 620, Height / 340)));

    /// <summary>
    ///     The mouse in real screen pixels, from anywhere the interface is updated or drawn.
    /// </summary>
    public static Vector2 Mouse => Main.MouseScreen * Main.UIScale;

    public static float Time => Main.GlobalTimeWrappedHourly;

    /// <summary>
    ///     The small Poké Ball of a team's row.
    /// </summary>
    public static Texture2D Ball => ModContent.Request<Texture2D>("Pokerraria/Assets/Items/PokeBalls/PokeBallMiniItem").Value;

    /// <summary>
    ///     Gives the painters what they need, once.
    /// </summary>
    public static void Ready()
    {
        if (BattlePaint.Sheets != null)
            return;

        static Texture2D Get(string path) => ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad).Value;

        BattlePaint.Sheets = new BattleSheets
        {
            Pixel = TextureAssets.MagicPixel.Value,
            Dither = Get(Folder + "Dither"),
            Frame = Get(Folder + "StoryFrame"),
            Aurora = Get("Pokerraria/Assets/LoveStory/Aurora"),
            Icons = Get(Folder + "CommandIcons"),
            Emblems = Get(Folder + "TypeEmblems"),
            Charms = Get(Folder + "Charms"),
            Bursts = Get(Folder + "HitBursts"),
            Digits = Get(Folder + "HitDigits")
        };
        BattleScreenPaint.Text = Words;
        BattleOpeningPaint.Title = new BookTitle();
    }

    /// <summary>
    ///     Forgets the textures (they go away with the mod).
    /// </summary>
    public static void Forget()
    {
        BattlePaint.Sheets = null;
        BattleScreenPaint.Text = null;
        BattleOpeningPaint.Title = null;
    }

    /// <summary>
    ///     Paints over the screen in real pixels. The batch has to be in use, and is left as it was.
    /// </summary>
    public static void Paint(SpriteBatch batch, Action<SpriteBatch> draw)
    {
        Ready();
        batch.End(out var before);
        Begin(batch, SamplerState.PointClamp);
        try
        {
            draw(batch);
            Words.Flush(batch);
        }
        finally
        {
            batch.End();
            batch.Begin(before);
        }
    }

    /// <summary>
    ///     Paints in the world, in its own pixels (positions as in <see cref="Entity.position" />). The batch can't be in use.
    /// </summary>
    public static void PaintWorld(SpriteBatch batch, Action<SpriteBatch> draw)
    {
        Ready();
        var view = Matrix.CreateTranslation(-Main.screenPosition.X, -Main.screenPosition.Y, 0f) * Main.GameViewMatrix.TransformationMatrix;
        batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None, Main.Rasterizer, null, view);
        try
        {
            draw(batch);
        }
        finally
        {
            batch.End();
        }
    }

    private static void Begin(SpriteBatch batch, SamplerState sampler)
        => batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, sampler, DepthStencilState.None, RasterizerState.CullCounterClockwise, null, Matrix.Identity);

    // The names of the two Nidoran end in a sign that not all letterings have
    private static string Spelled(string text, Func<char, bool> has)
    {
        if (string.IsNullOrEmpty(text))
            return text;
        if (text.Contains('\u2642') && !has('\u2642'))
            text = text.Replace("\u2642", " M");
        if (text.Contains('\u2640') && !has('\u2640'))
            text = text.Replace("\u2640", " F");
        return text;
    }

    /// <summary>
    ///     Writes everything queued so far, over what was painted before it.
    /// </summary>
    public static void Flush(SpriteBatch batch) => Words.Flush(batch);

    /// <summary>
    ///     The game's own fonts. Words are kept until <see cref="Flush" />, so they're all drawn smoothed together
    ///     instead of switching back and forth with the sharp pixels.
    /// </summary>
    private sealed class GameText : IPaintText
    {
        private readonly record struct Line(string Text, Vector2 At, float Size, Color Color, Color Outline);

        private readonly List<Line> _lines = [];

        // A font, how tall its capital letters are and how far under the position it's drawn at they start. The big one
        // is used unless it would have to shrink too much
        private static (DynamicSpriteFont Font, float Capital, float Above) Pick(float size)
            => size >= 17f ? (FontAssets.DeathText.Value, 32f, 9f) : (FontAssets.MouseText.Value, 13f, 5f);

        public float Width(string text, float size)
        {
            if (string.IsNullOrEmpty(text))
                return 0f;
            var (font, capital, _) = Pick(size);
            return font.MeasureString(Spelled(text, font.IsCharacterSupported)).X * size / capital;
        }

        public void Draw(SpriteBatch batch, string text, Vector2 at, float size, Color color, Color outline)
            => _lines.Add(new Line(Spelled(text, Pick(size).Font.IsCharacterSupported), at, size, color, outline));

        public void Flush(SpriteBatch batch)
        {
            if (_lines.Count == 0)
                return;
            batch.End();
            Begin(batch, SamplerState.LinearClamp);
            foreach (var (text, at, size, color, outline) in _lines)
            {
                var (font, capital, above) = Pick(size);
                var scale = size / capital;
                var from = at - new Vector2(0f, above * scale);
                var thick = Math.Max(1f, size * 0.075f);
                for (var i = 0; i < 8; i++)
                    batch.DrawString(font, text, from + (i * MathHelper.PiOver4).ToRotationVector2() * thick, outline, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                batch.DrawString(font, text, from, color, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }

            _lines.Clear();
            batch.End();
            Begin(batch, SamplerState.PointClamp);
        }
    }

    /// <summary>
    ///     The lettering of the journal's titles, in big square pixels.
    /// </summary>
    private sealed class BookTitle : IPaintText
    {
        // Its capital letters, and how far under the position it's drawn at they start
        private const float Capital = 22f;
        private const float Above = 6f;

        private static float ScaleFor(float size)
        {
            var scale = size / Capital;
            return scale >= 2f ? MathF.Round(scale) : scale;
        }

        public float Width(string text, float size) => OldFont.Title.Measure(Spelled(text, _ => false)) * ScaleFor(size);

        public void Draw(SpriteBatch batch, string text, Vector2 at, float size, Color color, Color outline)
        {
            var scale = ScaleFor(size);
            var from = at - new Vector2(0f, Above * scale);
            text = Spelled(text, _ => false);
            outline *= color.A / 255f;
            for (var x = -1; x <= 1; x++)
            {
                for (var y = -1; y <= 1; y++)
                {
                    if (x != 0 || y != 0)
                        OldFont.Title.DrawBig(batch, text, from + new Vector2(x, y) * scale, outline, scale);
                }
            }

            OldFont.Title.DrawBig(batch, text, from, color, scale);
        }
    }
}
