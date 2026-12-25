using Pokerraria.Content.Effects;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Core.Battling;
using Pokerraria.Content.WorldGeneration;
using Terraria.Graphics.Capture;

namespace Pokerraria.Content.Tiles.Gym;

/// <summary>
///     The two fires of the gallery of Brock's Gym, one on each side of the wall of the challengers. Their bowls are in the
///     picture on the wall (see <see cref="GymPicture" />).
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class GymFires : ModSystem
{
    // Where each one burns, in the pixels of the picture
    private static readonly Vector2[] Bowls = [new(33f, 371f), new(111f, 371f)];

    private static readonly Motes Flames = new(110);
    private static int _ticks;

    public override void Load() => On_Main.DrawDust += Draw;

    public override void ClearWorld() => Flames.Clear();

    public override void OnWorldUnload() => Flames.Clear();

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu || !BrockGymSystem.HasFrame)
            return;
        var corner = BrockGymSystem.Frame.TopLeft() * 16f;
        if (Vector2.DistanceSquared(corner + Bowls[0] * 2f, Main.LocalPlayer.Center) > 2400f * 2400f)
        {
            Flames.Clear();
            return;
        }

        _ticks++;
        for (var i = 0; i < Bowls.Length; i++)
        {
            var at = corner + Bowls[i] * 2f;
            var flicker = 0.88f + 0.07f * MathF.Sin(_ticks * 0.21f + i * 2f) + 0.05f * MathF.Sin(_ticks * 0.47f + i);
            Lighting.AddLight(at - new Vector2(0f, 14f), 1.05f * flicker, 0.72f * flicker, 0.42f * flicker);
            if ((_ticks + i * 2) % 3 == 0)
                Flames.Add(new Mote
                {
                    Look = Look.Flame, At = at + new Vector2(Main.rand.NextFloat(-7f, 7f), Main.rand.NextFloat(-3f, 1f)), Move = new Vector2(Main.rand.NextFloat(-0.12f, 0.12f), -Main.rand.NextFloat(0.5f, 1.05f)), Length = Main.rand.NextFloat(16f, 30f),
                    Size = Main.rand.NextBool(3) ? 1.4f : 2f, Color = Color.Lerp(new Color(255, 128, 44), new Color(255, 222, 120), Main.rand.NextFloat()), Light = true, Seed = (byte)Main.rand.Next(256)
                });
            if ((_ticks + i * 7) % 16 == 0)
                Flames.Add(new Mote { Look = Look.Dot, At = at, Move = new Vector2(Main.rand.NextFloat(-0.4f, 0.4f), -Main.rand.NextFloat(0.9f, 1.7f)), Sway = 0.4f, Length = Main.rand.NextFloat(30f, 54f), Size = 2f, Color = new Color(255, 186, 90), Light = true, Seed = (byte)Main.rand.Next(256) });
        }

        Flames.Update();
    }

    private static void Draw(On_Main.orig_DrawDust orig, Main self)
    {
        if (!Main.gameMenu && Flames.Count > 0 && !CaptureManager.Instance.IsCapturing)
        {
            BattleLook.PaintWorld(Main.spriteBatch, batch =>
            {
                MoveShows.Prepare();
                foreach (var bowl in Bowls)
                    PowerPaint.Glow(batch, BrockGymSystem.Frame.TopLeft() * 16f + bowl * 2f - new Vector2(0f, 12f), 54f, new Color(255, 150, 60), 0.42f);
                Flames.Draw(batch);
            });
        }

        orig(self);
    }
}
