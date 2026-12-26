using ReLogic.Content;
using Pokerraria.Core.Systems;
using Pokerraria.Helpers;
using Pokerraria.ID;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Localization;

namespace Pokerraria.Content.NPCs.Town;

/// <summary>
///     The healing machine on Nurse Joy's counter, to her right, like in the games: it's always there, and when she heals
///     the party its Poké Balls go into the slots one by one, glow while the healing jingle plays, and then she hands
///     them back. Only the local player sees their own heal.
/// </summary>
public class HealingMachine : ModSystem
{
    private const int FirstBallTime = 12;
    private const int BallInterval = 14;
    private const int PopTime = 10;
    private const int GlowTime = 152; // The length of the jingle
    private const int HoldTime = 30;
    private const int FadeTime = 12;

    private static readonly Color HealPink = new(255, 120, 190);

    private static Asset<Texture2D> _glow;

    private static readonly List<BallID> Balls = [];
    private static int _joy = -1;
    private static int _age;
    private static bool _healed;

    /// <summary>
    ///     Whether the machine is healing the local player's party right now.
    /// </summary>
    public static bool Busy => _joy >= 0;

    /// <summary>
    ///     How bright the balls on it are right now, 0 to 1.
    /// </summary>
    internal static float Shine => Busy && _age >= GlowStart && _age < GlowStart + GlowTime ? Glow(_age - GlowStart) : 0f;

    private static int GlowStart => FirstBallTime + (Balls.Count - 1) * BallInterval + PopTime + 14;
    private static int EndTime => GlowStart + GlowTime + HoldTime + FadeTime;

    public override void Unload() => _glow = null;

    public override void OnWorldUnload() => Stop();

    private static void Stop()
    {
        Balls.Clear();
        _joy = -1;
    }

    /// <summary>
    ///     Puts the local player's party in Joy's machine, and heals it when the balls light up.
    /// </summary>
    public static void Start(NPC joy)
    {
        var player = Main.LocalPlayer;
        Balls.Clear();
        foreach (var data in player.Pokerraria().Party)
        {
            if (data != null)
                Balls.Add(data.Ball);
        }

        if (Balls.Count == 0)
            return;

        _joy = joy.whoAmI;
        _age = 0;
        _healed = false;
    }

    public override void PostUpdateEverything()
    {
        if (!Busy || Main.dedServ)
            return;

        var joy = Main.npc[_joy];
        if (!joy.active || joy.type != ModContent.NPCType<NurseJoy>())
        {
            Heal();
            Stop();
            return;
        }

        _age++;
        for (var i = 0; i < Balls.Count; i++)
        {
            if (_age == FirstBallTime + i * BallInterval)
                SoundEngine.PlaySound(TerramonSoundID.CatchClick with { Volume = 0.45f, Pitch = -0.2f + i * 0.08f },
                    Machine(joy));
        }

        if (_age == GlowStart)
        {
            SoundEngine.PlaySound(TerramonSoundID.PokeCenterHeal);
            Heal();
        }

        if (_age >= GlowStart && _age < GlowStart + GlowTime)
        {
            var light = Glow(_age - GlowStart);
            Lighting.AddLight(Machine(joy) - new Vector2(0f, 14f), 0.9f * light, 0.35f * light, 0.6f * light);
        }

        if (_age < EndTime)
            return;

        var player = Main.LocalPlayer;
        if (player.talkNPC == _joy)
            Main.npcChatText = Language.GetTextValue("Mods.Pokerraria.NPCs.NurseJoy.Dialogue.Healed");
        Stop();
    }

    private static void Heal()
    {
        if (_healed)
            return;
        _healed = true;
        Main.LocalPlayer.GetModPlayer<PartyHealingPlayer>().HealParty(false);
    }

    // Middle of the machine's bottom edge: on the counter (or table) to Joy's right, on top of whatever stands there
    private static Vector2 Machine(NPC joy)
    {
        var x = joy.Bottom.X + 64f;
        var column = (int)(x / 16f);
        var row = (int)(joy.Bottom.Y / 16f) - 1;
        // The new Center has its counter in a picture (see NurseJoy)
        var surface = joy.Bottom.Y - (WorldGeneration.PokemonCenterSystem.Frame.IsEmpty ? 32f : 28f);
        if (!WorldGeneration.PokemonCenterSystem.Frame.IsEmpty)
            return new Vector2(x, surface);
        for (var y = row; y > row - 4 && WorldGen.InWorld(column, y); y--)
        {
            var tile = Main.tile[column, y];
            if (!tile.HasTile)
            {
                // Empty right next to the floor: keep looking up for a counter top
                if (y >= row - 1)
                    continue;
                break;
            }

            surface = y * 16f + (tile.IsHalfBlock ? 8f : 0f);
        }

        return new Vector2(x, surface);
    }

    // How bright the balls are during the glow: three pulses that fade out
    private static float Glow(int t)
    {
        var progress = t / (float)GlowTime;
        var pulse = 0.5f + 0.5f * MathF.Sin(progress * MathHelper.TwoPi * 3f - MathHelper.PiOver2);
        return pulse * (1f - progress * 0.4f);
    }

    // Where a ball sits, from the machine's bottom middle: three slots in the back row, three in the front
    private static Vector2 Slot(int index) => new(-24f + index % 3 * 16f, index < 3 ? -28f : -18f);

    private static float Snap(float value) => 2f * MathF.Round(value / 2f);

    public override void Load()
    {
        if (Main.dedServ)
            return;
        _glow = Mod.Assets.Request<Texture2D>("Assets/Misc/Evolution/Glow");

        // Drawn with the NPCs, just before them, so Chansey and Blissey walk in front of it
        On_Main.DrawNPCs += (orig, self, behindTiles) =>
        {
            if (!behindTiles)
                DrawWithBalls(Main.spriteBatch);
            orig(self, behindTiles);
        };
    }

    private static NPC FindJoy()
    {
        if (Busy)
            return Main.npc[_joy].active ? Main.npc[_joy] : null;
        var index = NPC.FindFirstNPC(ModContent.NPCType<NurseJoy>());
        return index >= 0 ? Main.npc[index] : null;
    }

    private static Vector2 Bottom(NPC joy) =>
        // A little lower, so its dark base overlaps the counter's top edge instead of floating over it
        (Machine(joy) - Main.screenPosition).Floor() + new Vector2(0f, 4f);

    private static void DrawWithBalls(SpriteBatch spriteBatch)
    {
        if (FindJoy() is not { } joy)
            return;

        var origin = Machine(joy);
        if (!new Rectangle((int)Main.screenPosition.X - 64, (int)Main.screenPosition.Y - 64, Main.screenWidth + 128,
                Main.screenHeight + 128).Contains(origin.ToPoint()))
            return;

        var bottom = Bottom(joy);
        var shade = Lighting.GetColor(origin.ToTileCoordinates() - new Point(0, 1));
        var glowing = Busy && _age >= GlowStart && _age < GlowStart + GlowTime + HoldTime;
        DrawMachine(spriteBatch, bottom, shade, glowing ? Glow(Math.Min(_age - GlowStart, GlowTime - 1)) : 0f);

        if (!Busy)
            return;

        var fade = 1f - MathHelper.Clamp((_age - (EndTime - FadeTime)) / (float)FadeTime, 0f, 1f);
        var ballShade = Color.Lerp(shade, Color.White, 0.35f) * fade;
        for (var i = 0; i < Balls.Count; i++)
        {
            var since = _age - (FirstBallTime + i * BallInterval);
            if (since < 0)
                continue;

            var pop = MathHelper.Clamp(since / (float)PopTime, 0f, 1f);
            var position = bottom + Slot(i) + new Vector2(0f, Snap((1f - pop) * -12f));
            spriteBatch.Draw(BallTexture(Balls[i]), position, null, ballShade * pop, 0f, new Vector2(8f, 16f), 1f,
                SpriteEffects.None, 0f);
        }
    }

    // The heal's glow, over everything
    public override void PostDrawTiles()
    {
        if (!Busy || _age < GlowStart || _age >= GlowStart + GlowTime + HoldTime || FindJoy() is not { } joy)
            return;

        var spriteBatch = Main.spriteBatch;
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.Additive, Main.DefaultSamplerState,
            DepthStencilState.None, Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);
        var bottom = Bottom(joy);
        var t = _age - GlowStart;
        var glow = t < GlowTime ? Glow(t) : 0.15f * (1f - (t - GlowTime) / (float)HoldTime);
        for (var i = 0; i < Balls.Count; i++)
        {
            // Each ball lights a little after the one before it, so the light runs along the slots
            var wave = 0.75f + 0.25f * MathF.Sin(t * 0.3f - i * 0.9f);
            var position = bottom + Slot(i);
            spriteBatch.Draw(_glow.Value, position - new Vector2(0f, 8f), null, HealPink * (0.55f * glow * wave), 0f,
                _glow.Size() / 2f, 0.33f, SpriteEffects.None, 0f);
            spriteBatch.Draw(BallTexture(Balls[i]), position, null, Color.White * (0.6f * glow * wave), 0f,
                new Vector2(8f, 16f), 1f, SpriteEffects.None, 0f);
        }

        spriteBatch.End();
    }

    // The machine and, next to it in its picture, what lights up on it (tools/center/draw_counter.py)
    private static void DrawMachine(SpriteBatch spriteBatch, Vector2 bottom, Color shade, float glow)
    {
        var picture = ModContent.Request<Texture2D>("Pokerraria/Assets/Center/Machine").Value;
        var foot = new Vector2(21f, 34f);
        spriteBatch.Draw(picture, bottom, new Rectangle(0, 0, 40, 34), shade, 0f, foot, 2f, SpriteEffects.None, 0f);
        spriteBatch.Draw(picture, bottom, new Rectangle(40, 0, 40, 34), Color.White with { A = 0 } * (0.22f + 0.78f * glow), 0f, foot, 2f, SpriteEffects.None, 0f);
    }

    private static Texture2D BallTexture(BallID ball)
    {
        var path = $"Pokerraria/Assets/Items/PokeBalls/{ball}MiniItem";
        if (!ModContent.HasAsset(path))
            path = "Pokerraria/Assets/Items/PokeBalls/PokeBallMiniItem";
        return ModContent.Request<Texture2D>(path, AssetRequestMode.ImmediateLoad).Value;
    }
}
