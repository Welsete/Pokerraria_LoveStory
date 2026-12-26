using Pokerraria.Content.Configs;
using Pokerraria.Content.Effects;
using Pokerraria.Content.GUI.Balloons;
using Pokerraria.Content.GUI.TurnBased;
using Pokerraria.Content.WorldGeneration;
using Pokerraria.Core.Battling;
using Pokerraria.Helpers;
using ReLogic.Content;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.Graphics.CameraModifiers;
using Terraria.UI;

namespace Pokerraria.Content.NPCs.Trainers;

/// <summary>
///     What closes the way in Brock's Gym until the player beats whoever is in front of it. The turnstile of Pewter's Gym,
///     that came along with it, is by Mica, and the giant whose bones go around the hall shuts its mouth by Xisto. Each
///     player has their own: only their game knows, and nothing of the world changes. It only stops who goes in, so nobody is
///     ever locked inside.
/// </summary>
[Autoload(Side = ModSide.Client)]
public sealed class GymGates : ModSystem
{
    // The turnstile, in tiles from the corner of the caves: under the rock that hangs over the first one
    private const int TurnstileColumn = 22, TurnstileRow = 22, TurnstileWide = 3;

    // The mouth, in pixels from the corner of the rock around the hall: where its front teeth are, and how tall it opens
    private const int JawsX = 202, JawsWide = 56, JawsTall = 96;

    // From how far away the mouth sees someone coming
    private const float Notices = 16f * 25f;

    // Ticks between two complaints of whoever is there
    private const int Patience = 60 * 4;

    private static Asset<Texture2D> _turnstile, _fangs;

    private static float _angle = 0.35f, _spin; // Of its arms
    private static float _green; // How much it's open: 0 with a cross on its screen, 1 with an arrow
    private static float _shake, _here; // Of the turnstile, and how much it's seen: it steps aside for battles
    private static float _shut, _fall; // How closed the mouth is, and how fast it falls
    private static float _tremble;
    private static bool _yawned = true;
    private static int _wait, _touch, _age;

    // Taken back to where they were, while nothing is seen
    private static int _veil = -1;
    private static Action _taken;
    private const int VeilIn = 14, VeilHolds = 10, VeilOut = 26;

    /// <summary>
    ///     Nobody has to beat anyone to go by (the test panel).
    /// </summary>
    internal static bool Free { get; set; }

    /// <summary>
    ///     Whether the local player is on the way back to where they were.
    /// </summary>
    internal static bool Veiled => _veil >= 0;

    /// <summary>
    ///     Whether someone still has to beat a trainer to go by them.
    /// </summary>
    internal static bool Closed(Player player, string keeper) => !Free && !(NPC.downedBoss1 && player.GetModPlayer<GymPlayer>().HasWonHere(keeper));

    private static Rectangle? Turnstile
        => BrockGymSystem.Exists && BrockGymSystem.HasDepths && BrockGymSystem.Depths is { IsEmpty: false } caves
            ? new Rectangle((caves.X + TurnstileColumn) * 16, (caves.Y + TurnstileRow) * 16, TurnstileWide * 16, (BrockDepths.Floor - TurnstileRow) * 16)
            : null;

    /// <summary>
    ///     Where the front teeth of the giant are when it shuts its mouth, or null in a hall without one.
    /// </summary>
    private static Rectangle? Jaws
        => HasMouth ? new Rectangle(BrockGymSystem.Frame.X * 16 + JawsX, BrockGymSystem.Interior.Bottom * 16 - JawsTall, JawsWide, JawsTall) : null;

    /// <summary>
    ///     Whether people come into this world's hall through the mouth of the giant.
    /// </summary>
    internal static bool HasMouth => BrockGymSystem.Exists && BrockGymSystem.HasFrame && BrockGymSystem.Gallery >= 12;

    public override void Load() => On_Main.DrawDust += DrawInFront;

    public override void Unload() => (_turnstile, _fangs, _taken) = (null, null, null);

    public override void ClearWorld()
    {
        (_shut, _fall, _tremble, _shake, _here, _spin, _wait, _touch) = (0f, 0f, 0f, 0f, 1f, 0f, 0, 0);
        (_green, _yawned, _veil, _taken) = (-1f, true, -1, null);
    }

    #region What they do

    /// <summary>
    ///     Stops whoever can't go by yet, right before they move.
    /// </summary>
    internal static void Stop(Player player)
    {
        if (Turnstile is { } turnstile && Closed(player, nameof(Mica)) && Blocks(player, turnstile.X + 8, turnstile, out var hard) && hard)
        {
            (_shake, _spin) = (1f, 0.09f);
            SoundEngine.PlaySound(TerramonSoundID.GateClank with { PitchVariance = 0.1f, MaxInstances = 2 }, turnstile.Center.ToVector2());
            Complain<Mica>(player);
        }

        if (Jaws is { } jaws && Closed(player, nameof(Xisto)) && Blocks(player, jaws.X, jaws, out hard))
        {
            // Nobody is faster than it
            if (_shut < 1f)
                Slam(jaws);
            if (!hard)
                return;
            _tremble = 1f;
            SoundEngine.PlaySound(TerramonSoundID.JawShut with { Volume = 0.22f, Pitch = 0.5f, PitchVariance = 0.1f, MaxInstances = 2 }, jaws.Center.ToVector2());
            Complain<Xisto>(player);
        }
    }

    // Whether someone would go through this edge now, from its near side. They stay right in front of it
    private static bool Blocks(Player player, float edge, Rectangle gate, out bool hard)
    {
        hard = false;
        var front = player.position.X + player.width;
        if (player.Bottom.Y < gate.Y - 24 || player.position.Y > gate.Bottom + 24 || front > edge + 12f || front + player.velocity.X <= edge)
            return false;
        hard = player.velocity.X > 0.9f && _touch <= 0;
        if (hard)
            _touch = 24;
        player.velocity.X = Math.Min(0f, edge - front);
        return true;
    }

    // Whoever is in charge says what's missing
    private static void Complain<T>(Player player) where T : GymTrainer
    {
        var index = NPC.FindFirstNPC(ModContent.NPCType<T>());
        if (index < 0 || _wait > 0 || Talk.IsSaying(Main.npc[index]))
            return;
        _wait = Patience;
        Talk.Bark(Main.npc[index], !NPC.downedBoss1 ? "StopLocked" : player.Pokerraria().GetActivePokemon() is { HP: > 0 } ? "Stop" : "StopTired", true, player.name);
    }

    /// <summary>
    ///     Someone lost a battle that was fought past the gate: they go back to its near side, behind a black screen.
    /// </summary>
    internal static void TakeBack(Action move) => (_veil, _taken) = (0, move);

    private static void Slam(Rectangle jaws)
    {
        (_shut, _fall, _tremble, _yawned) = (1f, 0f, 1f, false);
        var middle = jaws.Center.ToVector2();
        SoundEngine.PlaySound(TerramonSoundID.JawShut, middle);
        if (!ClientConfig.Instance.ReducedMotion)
            Main.instance.CameraModifiers.Add(new PunchCameraModifier(middle, Vector2.UnitY, 7f, 7f, 18, 900f, "PokerrariaJaws"));
        for (var i = 0; i < 22; i++)
        {
            var up = i % 2 == 0;
            var dust = Dust.NewDustPerfect(new Vector2(jaws.X + Main.rand.NextFloat(-6f, jaws.Width + 6f), up ? jaws.Y + Main.rand.NextFloat(-4f, 10f) : jaws.Bottom - 4f), i % 3 == 0 ? DustID.Bone : DustID.Smoke,
                new Vector2(Main.rand.NextFloat(-1.8f, 1.8f), up ? Main.rand.NextFloat(0.2f, 1.6f) : Main.rand.NextFloat(-1.8f, -0.2f)), 110, default, Main.rand.NextFloat(0.9f, 1.4f));
            dust.noGravity = i % 3 != 0;
        }
    }

    public override void PostUpdateEverything()
    {
        if (Main.gameMenu)
            return;
        var player = Main.LocalPlayer;
        _wait = Math.Max(0, _wait - 1);
        _touch = Math.Max(0, _touch - 1);
        _age++;
        if (_veil >= 0)
        {
            if (++_veil == VeilIn)
            {
                _taken?.Invoke();
                _taken = null;
                if (Jaws != null)
                    (_shut, _yawned) = (1f, false);
            }

            if (_veil > VeilIn + VeilHolds + VeilOut)
                _veil = -1;
        }

        if (Turnstile is { } turnstile && player.DistanceSQ(turnstile.Center.ToVector2()) < 2400f * 2400f)
            Turn(player, turnstile);
        if (Jaws is { } jaws && player.DistanceSQ(jaws.Center.ToVector2()) < 2400f * 2400f)
            Bite(player, jaws);
    }

    private static void Turn(Player player, Rectangle place)
    {
        var busy = BattleGround.Taken;
        _here = busy ? 0f : Math.Min(1f, _here + 1f / 24f);
        _shake *= 0.86f;
        var open = !Closed(player, nameof(Mica));
        if (_green < 0f)
            _green = open ? 1f : 0f; // As it was when they came into the world
        if (busy || _here < 1f)
            return;
        if (open && _green == 0f)
        {
            // It takes them
            SoundEngine.PlaySound(TerramonSoundID.GateOpen, place.Center.ToVector2());
            _spin = 0.2f;
            for (var i = 0; i < 12; i++)
                Dust.NewDustPerfect(new Vector2(place.X + Main.rand.NextFloat(place.Width), place.Y + 14f), DustID.GreenTorch, new Vector2(Main.rand.NextFloat(-1.6f, 1.6f), Main.rand.NextFloat(-0.6f, 1.4f)), 60, default, 1.1f).noGravity = true;
        }

        _green = MathHelper.Clamp(_green + (open ? 1f : -1f) / 16f, 0f, 1f);
        // The arms go round with whoever goes through
        var within = player.Bottom.Y > place.Y && player.position.Y < place.Bottom && MathF.Abs(player.Center.X - place.Center.X) < place.Width * 0.5f + 6f;
        var push = within ? player.velocity.X * 0.026f : 0f;
        if (MathF.Abs(push) > MathF.Abs(_spin))
        {
            if (MathF.Abs(_spin) < 0.03f)
                SoundEngine.PlaySound(TerramonSoundID.GateTurn with { MaxInstances = 2 }, place.Center.ToVector2());
            _spin = push;
        }

        _angle += _spin;
        _spin *= 0.94f;
        // At rest they stay where nobody fits between them
        if (MathF.Abs(_spin) < 0.03f)
        {
            const float step = MathHelper.TwoPi / 3f;
            var rest = MathF.Round((_angle - 0.35f) / step) * step + 0.35f;
            _angle = MathHelper.Lerp(_angle, rest, 0.12f);
        }

        var light = Color.Lerp(new Color(255, 70, 84), new Color(90, 255, 150), _green).ToVector3() * (0.42f + 0.05f * MathF.Sin(_age * 0.09f));
        Lighting.AddLight(new Vector2(place.Center.X, place.Y + 20f), light);
    }

    private static void Bite(Player player, Rectangle place)
    {
        _tremble *= 0.88f;
        var middle = place.Center.ToVector2();
        // It only cares about those who come from outside
        var wanted = Closed(player, nameof(Xisto)) && player.Center.X < middle.X && !BattleGround.Taken;
        if (wanted && _shut < 1f && (_fall > 0f || (middle.X - player.Center.X < Notices && MathF.Abs(player.Center.Y - middle.Y) < 16f * 14f)))
        {
            // Slow for an instant, and then all at once
            _fall += 0.022f;
            _shut += _fall;
            if (_shut >= 1f)
                Slam(place);
            return;
        }

        _fall = 0f;
        // Whoever comes back later sees it close again
        if (wanted && middle.X - player.Center.X > Notices * 1.8f)
            (_shut, _yawned) = (0f, true);
        if (wanted || _shut <= 0f)
            return;
        // It waits for the battle to be over, and to be seen
        if (Veiled || BattleStage.Open)
            return;
        if (!_yawned)
        {
            _yawned = true;
            SoundEngine.PlaySound(TerramonSoundID.JawOpen, middle);
        }

        _shut = Math.Max(0f, _shut - 1f / 62f);
        _tremble = Math.Max(_tremble, 0.35f);
        if (_age % 5 == 0)
            Dust.NewDustPerfect(new Vector2(place.X + Main.rand.NextFloat(place.Width), place.Y + Main.rand.NextFloat(8f)), DustID.Smoke, new Vector2(0f, Main.rand.NextFloat(0.3f, 1.2f)), 130, default, 1.1f).noGravity = true;
    }

    #endregion

    #region How they look

    // One pixel of these pictures is two of the world
    private const int Pixel = 2;

    private static Vector2 Jitter(float much) => much < 0.05f ? Vector2.Zero : new Vector2(MathF.Round(MathF.Sin(_age * 2.3f) * much), 0f) * Pixel;

    private static bool OnScreen(Rectangle place)
        => new Rectangle((int)Main.screenPosition.X - 80, (int)Main.screenPosition.Y - 80, Main.screenWidth + 160, Main.screenHeight + 160).Intersects(place);

    // Behind whoever goes through it
    public override void PostDrawTiles()
    {
        if (Main.gameMenu || Turnstile is not { } place || _here <= 0f || !OnScreen(place))
            return;
        _turnstile ??= ModContent.Request<Texture2D>("Pokerraria/Assets/Gym/Turnstile", AssetRequestMode.ImmediateLoad);
        BattleLook.PaintWorld(Main.spriteBatch, batch =>
        {
            var corner = Corner(place);
            Slices(batch, _turnstile.Value, corner);
            Screen(batch, corner);
            Arms(batch, corner, place, false);
        });
    }

    // Of the picture of the turnstile, that has its floor 50 pixels down
    private static Vector2 Corner(Rectangle place) => new Vector2(place.Center.X - _turnstile.Width(), place.Bottom - 50 * Pixel) + Jitter(_shake);

    // Its arms on this side, and the teeth, go in front of everyone
    private static void DrawInFront(On_Main.orig_DrawDust orig, Main self)
    {
        orig(self);
        if (Main.gameMenu)
            return;
        var arms = Turnstile is { } turnstile && _here > 0f && _turnstile != null && OnScreen(turnstile);
        var teeth = Jaws is { } jaws && _shut > 0f && OnScreen(jaws);
        if (!arms && !teeth)
            return;
        BattleLook.PaintWorld(Main.spriteBatch, batch =>
        {
            if (arms)
                Arms(batch, Corner(Turnstile.Value), Turnstile.Value, true);
            if (teeth)
                Teeth(batch, Jaws.Value);
        });
    }

    // The picture in pieces, each under the light of its place
    private static void Slices(SpriteBatch batch, Texture2D picture, Vector2 corner)
    {
        const int piece = 8;
        for (var y = 0; y < picture.Height; y += piece)
        {
            for (var x = 0; x < picture.Width; x += piece)
            {
                var at = corner + new Vector2(x, y) * Pixel;
                var light = Lighting.GetColor((int)((at.X + piece) / 16f), (int)((at.Y + piece) / 16f));
                batch.Draw(picture, at, new Rectangle(x, y, Math.Min(piece, picture.Width - x), Math.Min(piece, picture.Height - y)), light * _here, 0f, Vector2.Zero, Pixel, SpriteEffects.None, 0f);
            }
        }
    }

    private static readonly string[] Cross = ["#...#", ".#.#.", "..#..", ".#.#.", "#...#"], Arrow = ["..#..", "...#.", "#####", "...#.", "..#.."];

    // What its little screen says
    private static void Screen(SpriteBatch batch, Vector2 corner)
    {
        var pixel = TextureAssets.MagicPixel.Value;
        var go = _green >= 0.5f;
        var color = (go ? new Color(110, 255, 160) : new Color(255, 84, 96)) * (_here * (0.84f + 0.16f * MathF.Sin(_age * 0.12f)));
        var rows = go ? Arrow : Cross;
        // The arrow keeps going
        var slide = go ? _age / 9 % 4 - 1 : 0;
        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 5; x++)
            {
                if (rows[y + (y > 1 ? 1 : 0)][x] == '#')
                    batch.Draw(pixel, corner + new Vector2(12 + x + slide, 3 + y) * Pixel, new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, Pixel, SpriteEffects.None, 0f);
            }
        }

        // And the one where the ticket goes
        batch.Draw(pixel, corner + new Vector2(2, 29) * Pixel, new Rectangle(0, 0, 1, 1), color, 0f, Vector2.Zero, Pixel, SpriteEffects.None, 0f);
    }

    private static readonly int[] Heights = [15, 20, 25, 30, 35, 40, 45];

    // The pole in the middle and three rows of arms around it. Only those on this side, or only the rest
    private static void Arms(SpriteBatch batch, Vector2 corner, Rectangle place, bool front)
    {
        var pixel = TextureAssets.MagicPixel.Value;
        const float middle = 14.5f, length = 10f;
        var tile = place.Center.X / 16;

        void Box(float x, float y, float wide, float tall, Color color)
        {
            var light = Lighting.GetColor(tile, (int)((place.Bottom + (y - 50f) * Pixel) / 16f));
            batch.Draw(pixel, corner + new Vector2(MathF.Round(x), y) * Pixel, new Rectangle(0, 0, 1, 1), color.MultiplyRGB(light) * _here, 0f, Vector2.Zero, new Vector2(MathF.Max(1f, MathF.Round(wide)), tall) * Pixel, SpriteEffects.None, 0f);
        }

        if (!front)
        {
            Box(13f, 11f, 4f, 37f, new Color(25, 26, 43));
            Box(14f, 11f, 1f, 37f, new Color(163, 176, 207));
            Box(15f, 11f, 1f, 37f, new Color(71, 79, 115));
        }

        for (var k = 0; k < 3; k++)
        {
            var (sin, cos) = MathF.SinCos(_angle + k * MathHelper.TwoPi / 3f);
            if (cos > 0f != front)
                continue;
            var near = MathF.Abs(cos);
            var tone = front ? Color.Lerp(new Color(163, 176, 207), new Color(226, 235, 250), near) : Color.Lerp(new Color(88, 98, 140), new Color(60, 66, 100), near);
            var reach = sin * length;
            foreach (var y in Heights)
            {
                var from = Math.Min(middle, middle + reach);
                Box(from, y + 1f, MathF.Abs(reach) + 1f, 1f, new Color(25, 26, 43));
                Box(from, y, MathF.Abs(reach) + 1f, 1f, tone);
                // The end of it, rounder the more it points this way
                Box(middle + reach - 0.5f, y - (front ? 1f : 0f), 2f, front ? 3f : 2f, front ? new Color(224, 82, 94) : new Color(120, 48, 70));
            }
        }
    }

    private static void Teeth(SpriteBatch batch, Rectangle place)
    {
        _fangs ??= ModContent.Request<Texture2D>("Pokerraria/Assets/Gym/Fangs", AssetRequestMode.ImmediateLoad);
        var picture = _fangs.Value;
        int wide = picture.Width / 4, tall = picture.Height;
        // They leave the gums little by little, and stop where the others begin
        var eased = _shut * _shut * (3f - 2f * _shut);
        var trembles = Jitter(_tremble * 0.8f);
        for (var i = 0; i < 4; i++)
        {
            var up = i >= 2;
            var shown = (int)MathF.Round(tall * eased);
            if (shown <= 0)
                continue;
            // From left to right: one from above, one from below, and again. The gum above goes up towards the front
            var x = place.X + (up ? 11 : -1) + i % 2 * 24;
            var part = up ? new Rectangle(i * wide, 0, wide, shown) : new Rectangle(i * wide, tall - shown, wide, shown);
            var y = up ? place.Bottom + 2 - shown * Pixel : place.Y - 48 - i * 8;
            const int piece = 8;
            for (var k = 0; k < part.Height; k += piece)
            {
                var cut = new Rectangle(part.X, part.Y + k, wide, Math.Min(piece, part.Height - k));
                var at = new Vector2(x, y + k * Pixel);
                batch.Draw(picture, at + trembles, cut, Lighting.GetColor((int)((at.X + wide) / 16f), (int)((at.Y + piece) / 16f)), 0f, Vector2.Zero, Pixel, SpriteEffects.None, 0f);
            }
        }
    }

    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
    {
        if (_veil < 0)
            return;
        var dark = _veil < VeilIn ? _veil / (float)VeilIn : 1f - MathHelper.Clamp((_veil - VeilIn - VeilHolds) / (float)VeilOut, 0f, 1f);
        var at = layers.FindIndex(layer => layer.Name == "Vanilla: Mouse Text");
        layers.Insert(at < 0 ? layers.Count : at, new LegacyGameInterfaceLayer("Pokerraria: Gym Veil", () =>
        {
            Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value, new Rectangle(0, 0, Main.screenWidth + 1, Main.screenHeight + 1), new Rectangle(0, 0, 1, 1), new Color(8, 7, 18) * dark);
            return true;
        }, InterfaceScaleType.None));
    }

    #endregion
}

/// <summary>
///     Whoever comes to a gate that's still closed to them.
/// </summary>
public class GymGatePlayer : ModPlayer
{
    public override void PreUpdateMovement()
    {
        if (Main.dedServ || Player.whoAmI != Main.myPlayer)
            return;
        if (GymGates.Veiled)
            Player.velocity.X = 0f;
        else if (!BattleGround.Taken)
            GymGates.Stop(Player);
    }
}
