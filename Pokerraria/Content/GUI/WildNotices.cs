using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Core.Battling;
using Pokerraria.Core.Loaders.UILoading;
using Terraria.UI;

namespace Pokerraria.Content.GUI;

/// <summary>
///     Short notices over the place where something just happened in the world: a wild Pokémon that fled, or that comes for
///     whoever threw it a ball, or a ball that broke. They go up a little, and fade.
/// </summary>
public sealed class WildNotices : SmartUIState
{
    // Ticks it takes to come, stays and takes to go
    private const float Comes = 14f, Stays = 104f, Goes = 26f;

    private sealed class Notice
    {
        public string Text;
        public readonly List<(string Word, Color Color)> Marks = [];
        public Vector2 At; // In the world
        public BattlePaint.Icon Icon;
        public Color Color;
        public float Age;
    }

    private static readonly List<Notice> Notices = [];

    public override bool Visible => Notices.Count > 0;

    public override int InsertionIndex(List<GameInterfaceLayer> layers) => Math.Max(0, layers.FindIndex(layer => layer.Name.Equals("Vanilla: Entity Health Bars")));

    public override void Unload() => Notices.Clear();

    /// <param name="text">What it says, with color tags if need be.</param>
    /// <param name="at">Where, in the world: it's written right over that place.</param>
    internal static void Show(string text, Vector2 at, BattlePaint.Icon icon, Color color)
    {
        // The last one makes room
        foreach (var other in Notices)
        {
            if (MathF.Abs(other.At.X - at.X) < 160f && MathF.Abs(other.At.Y - at.Y) < 30f)
                other.At.Y -= 26f;
        }

        var notice = new Notice { At = at, Icon = icon, Color = color };
        notice.Text = BattleScreenPaint.Untag(text, notice.Marks);
        Notices.Add(notice);
    }

    public override void SafeUpdate(GameTime gameTime)
    {
        if (Main.gameMenu)
            Notices.Clear();
        for (var i = Notices.Count - 1; i >= 0; i--)
        {
            if (++Notices[i].Age > Comes + Stays + Goes)
                Notices.RemoveAt(i);
        }
    }

    public override void Draw(SpriteBatch spriteBatch)
    {
        // A battle has its own messages
        if (BattleClient.LocalBattleOngoing)
            return;
        BattleLook.Paint(spriteBatch, batch =>
        {
            var s = Math.Max(1, BattleLook.Scale - 1);
            foreach (var notice in Notices)
            {
                var come = Math.Min(1f, notice.Age / Comes);
                var shown = Math.Min(come * 1.6f, MathHelper.Clamp((Comes + Stays + Goes - notice.Age) / Goes, 0f, 1f));
                var up = -10f * BattlePaint.OutBack(come, 2f) - 0.05f * notice.Age;
                var at = Vector2.Transform(notice.At - Main.screenPosition, Main.GameViewMatrix.TransformationMatrix);
                var canvas = new Canvas(batch, (int)MathF.Round(at.X), (int)MathF.Round(at.Y + up * s), s).Faded(Math.Min(1f, shown));
                BattleScreenPaint.Notice(canvas, notice.Text, notice.Marks, notice.Icon, notice.Color, BattleLook.Time);
            }
        });
    }
}
