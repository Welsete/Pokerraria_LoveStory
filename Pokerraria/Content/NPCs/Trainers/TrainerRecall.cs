using Pokerraria.Content.GUI.Balloons;
using Pokerraria.Core.Battling;
using Pokerraria.Helpers;
using Terraria.Audio;
using Terraria.GameContent;

namespace Pokerraria.Content.NPCs.Trainers;

// A Pokémon of theirs that can't go on goes back to its ball: they say a few words to it, and a red light brings it in
public abstract partial class TrainerNPC
{
    // Ticks it lies there, the light takes to get to it, and it takes to be brought in
    private const int Lies = 46, Reaches = 9, Brought = 26;

    /// <summary>
    ///     How long all of it takes (ticks).
    /// </summary>
    internal const int RecallTicks = Lies + Reaches + Brought;

    private PokemonData _recalled;
    private uint _recallStart;

    // The ball in their hand
    private Vector2 Hand => NPC.Center + new Vector2(NPC.direction * 13f, -4f + NPC.gfxOffY);

    /// <summary>
    ///     One of theirs just fell.
    /// </summary>
    internal void CallBack(PokemonData mon)
    {
        (_recalled, _recallStart) = (mon, Main.GameUpdateCount);
        Talk.Bark(NPC, "Recall", true, mon.DisplayName);
    }

    // How long ago it fell, or -1 when it isn't on its way back
    private int RecallAge(PokemonData mon) => mon != null && mon == _recalled ? (int)(Main.GameUpdateCount - _recallStart) : -1;

    private bool HoldsOutBall => RecallAge(_recalled) is >= Lies - 6 and < RecallTicks + 8;

    // What's heard and lit up meanwhile
    private void UpdateRecall(PokemonData mon)
    {
        var age = RecallAge(mon);
        if (age < Lies || age > RecallTicks)
            return;
        Lighting.AddLight(Hand, 0.9f, 0.25f, 0.28f);
        Lighting.AddLight(BattlePokemonFeet - new Vector2(0f, 20f), 0.8f, 0.2f, 0.24f);
        if (age == Lies)
            SoundEngine.PlaySound(TerramonSoundID.PkmnRecall, NPC.Center);
        if (age != RecallTicks)
            return;
        // In, and the ball shuts
        SoundEngine.PlaySound(TerramonSoundID.CatchClick, NPC.Center);
        for (var i = 0; i < 10; i++)
            Dust.NewDustPerfect(Hand, DustID.TreasureSparkle, (MathHelper.TwoPi * i / 10f).ToRotationVector2() * 1.8f).noGravity = true;
    }

    /// <summary>
    ///     Draws the light between the ball and a fallen Pokémon.
    /// </summary>
    /// <param name="to">The middle of the Pokémon right now.</param>
    private void DrawRecall(SpriteBatch batch, Vector2 screen, Vector2 to, int age)
    {
        var reach = MathHelper.Clamp((age - Lies) / (float)Reaches, 0f, 1f);
        if (reach <= 0f || age > RecallTicks)
            return;
        Vector2 from = Hand, line = to - from;
        var dots = Math.Max(1, (int)(line.Length() / 4f));
        var side = Vector2.Normalize(line + new Vector2(0.01f)).RotatedBy(MathHelper.PiOver2);
        var pixel = TextureAssets.MagicPixel.Value;
        var one = new Rectangle(0, 0, 1, 1);
        foreach (var (size, color) in (ReadOnlySpan<(float, Color)>)[(8f, new Color(168, 10, 24, 0)), (4f, new Color(255, 58, 62, 0)), (2f, new Color(255, 206, 196, 0))])
        {
            for (var i = 0; i <= dots * reach; i++)
            {
                var t = i / (float)dots;
                var wave = MathF.Sin(t * 13f - age * 0.9f) * 3.2f * MathF.Sin(t * MathHelper.Pi);
                var at = (from + line * t + side * wave - screen) / 2f;
                batch.Draw(pixel, new Vector2(MathF.Floor(at.X) * 2f, MathF.Floor(at.Y) * 2f), one, color, 0f, new Vector2(0.5f), size, SpriteEffects.None, 0f);
            }
        }

        // The ball it comes out of
        var shine = 5f + 2f * MathF.Sin(age * 0.8f);
        batch.Draw(pixel, from - screen, one, new Color(255, 180, 176, 0), MathHelper.PiOver4, new Vector2(0.5f), shine, SpriteEffects.None, 0f);
    }
}
